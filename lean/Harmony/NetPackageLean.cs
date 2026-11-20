using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Scripting;

namespace Lean
{
    /// <summary>
    /// Carries one player's lean. Client to server: the client's own lean. Server to client:
    /// another player's lean to show on their model. The server always uses the connection's
    /// entity as the sender, so a client can only lean itself.
    /// </summary>
    [Preserve]
    public class NetPackageLean : NetPackage
    {
        private int entityId;
        private sbyte lean;

        public NetPackageLean Setup(int _entityId, sbyte _lean)
        {
            entityId = _entityId;
            lean = _lean;
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            entityId = _reader.ReadInt32();
            lean = _reader.ReadSByte();
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            // The game's writer adds Span overloads the net48 reference assemblies lack; resolving
            // against BinaryWriter still dispatches to the game's overrides.
            BinaryWriter writer = _writer;
            writer.Write(entityId);
            writer.Write(lean);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (_world == null)
            {
                return;
            }

            if (SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
            {
                // A connection that hasn't spawned a player yet has no entity to lean.
                if (Sender != null && Sender.entityId != -1)
                {
                    LeanSync.RelayFromClient(Sender.entityId, lean);
                }

                return;
            }

            Leans.Set(entityId, lean);
        }
    }

    /// <summary>
    /// Sends the local player's lean to everyone else, and relays clients' leans on the server.
    /// </summary>
    internal static class LeanSync
    {
        // Sends at most this often while the lean is moving. Other players' models ease between
        // updates, so the steps don't show.
        private const float SendInterval = 0.1f;

        // Repeats the lean this often, even when upright, so a player who joins sees it, and a
        // player who left mid-lean and rejoined doesn't stay tilted on everyone else's screen.
        private const float RepeatInterval = 1f;

        // The server relays each client's lean at most this often: half the client's send
        // interval, so an honest client is never held back.
        private const float MinRelayInterval = SendInterval / 2f;

        private static sbyte lastSent;
        private static double lastSentAt = double.NegativeInfinity;

        // Server side: when each client's lean was last relayed, and the newest value waiting
        // for its turn, if any.
        private struct RelayState
        {
            // Double: a float game clock is too coarse for 50 ms after about 12 days of uptime.
            public double LastAt;
            public bool HasPending;
            public sbyte Pending;
        }

        private static readonly Dictionary<int, RelayState> relays = new Dictionary<int, RelayState>();
        private static readonly List<int> due = new List<int>();

        /// <summary>Called every frame with the local player's lean, from -1 to 1.</summary>
        internal static void Update(EntityPlayerLocal player, float lean)
        {
            ConnectionManager connections = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (connections == null || connections.IsSinglePlayer)
            {
                return;
            }

            sbyte value = (sbyte)Mathf.RoundToInt(Mathf.Clamp(lean, -1f, 1f) * Leans.NetScale);
            double now = Time.timeAsDouble;
            if (now < lastSentAt + (value != lastSent ? SendInterval : RepeatInterval))
            {
                return;
            }

            lastSent = value;
            lastSentAt = now;
            if (connections.IsServer)
            {
                Relay(player.entityId, value);
            }
            else if (ServerHasLean())
            {
                connections.SendToServer(NetPackageManager.GetPackage<NetPackageLean>().Setup(player.entityId, value));
            }
        }

        // A client only knows the packages the server listed when it joined. Sending one the
        // server doesn't have fails in the send thread and disconnects the player, so on a
        // server without Lean you still lean on your own screen and nobody else sees it.
        private static bool ServerHasLean()
        {
            return NetPackageManager.packageClassToPackageId?.ContainsKey(typeof(NetPackageLean)) == true;
        }

        /// <summary>
        /// Server side: relays a client's lean at most every <see cref="MinRelayInterval"/>, so a
        /// broken or modified client can't flood everyone else. An update that comes too soon
        /// replaces any waiting one, and <see cref="FlushPending"/> sends the newest once its turn
        /// comes, so the final value is never lost when packets arrive bunched together.
        /// </summary>
        internal static void RelayFromClient(int entityId, sbyte lean)
        {
            double now = Time.timeAsDouble;
            if (relays.TryGetValue(entityId, out RelayState state) && now < state.LastAt + MinRelayInterval)
            {
                state.HasPending = true;
                state.Pending = lean;
                relays[entityId] = state;
                return;
            }

            relays[entityId] = new RelayState { LastAt = now };
            Relay(entityId, lean);
        }

        /// <summary>Server side, every frame: relays waiting leans whose turn has come.</summary>
        internal static void FlushPending()
        {
            double now = Time.timeAsDouble;
            foreach (KeyValuePair<int, RelayState> entry in relays)
            {
                if (entry.Value.HasPending && now >= entry.Value.LastAt + MinRelayInterval)
                {
                    due.Add(entry.Key);
                }
            }

            foreach (int entityId in due)
            {
                sbyte lean = relays[entityId].Pending;
                relays[entityId] = new RelayState { LastAt = now };
                Relay(entityId, lean);
            }

            due.Clear();
        }

        /// <summary>Server side: shows a player's lean to the host and forwards it to every other client.</summary>
        internal static void Relay(int entityId, sbyte lean)
        {
            Leans.Set(entityId, lean);
            SingletonMonoBehaviour<ConnectionManager>.Instance.SendPackage(
                NetPackageManager.GetPackage<NetPackageLean>().Setup(entityId, lean),
                _onlyClientsAttachedToAnEntity: true,
                _allButAttachedToEntityId: entityId);
        }

        internal static void Clear()
        {
            lastSent = 0;
            lastSentAt = double.NegativeInfinity;
            relays.Clear();
        }
    }
}
