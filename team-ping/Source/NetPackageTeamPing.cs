using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Scripting;

namespace TeamPing
{
    /// <summary>
    /// Carries one ping. Client to server: a ping the client placed. Server to client: a party
    /// member's ping to display. The server always uses the connection's entity as the sender.
    /// </summary>
    [Preserve]
    public class NetPackageTeamPing : NetPackage
    {
        private int senderEntityId;
        private Vector3 position;
        private int targetEntityId;

        public NetPackageTeamPing Setup(int _senderEntityId, Vector3 _position, int _targetEntityId)
        {
            senderEntityId = _senderEntityId;
            position = _position;
            targetEntityId = _targetEntityId;
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            senderEntityId = _reader.ReadInt32();
            position = StreamUtils.ReadVector3(_reader);
            targetEntityId = _reader.ReadInt32();
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            // The game's writer adds Span overloads the net48 reference assemblies lack; resolving
            // against BinaryWriter still dispatches to the game's overrides.
            BinaryWriter writer = _writer;
            writer.Write(senderEntityId);
            StreamUtils.Write(_writer, position);
            writer.Write(targetEntityId);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (_world == null)
            {
                return;
            }

            if (SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
            {
                if (Sender != null)
                {
                    PingRelay.Relay(_world, Sender.entityId, position, targetEntityId);
                }

                return;
            }

            Pings.Show(senderEntityId, position, targetEntityId);
        }

        public override int GetLength()
        {
            return 20;
        }
    }

    /// <summary>
    /// Server-side forwarding of a ping to the sender's party members.
    /// </summary>
    internal static class PingRelay
    {
        // Pings can come from just outside the sender's range check because of movement.
        private const float RangeTolerance = 16f;

        // A running zombie moves a few metres between the client's raycast and the server check.
        private const float TargetTolerance = 8f;

        // Pings a sender can relay back to back before the server throttles them.
        private const float Burst = 4f;

        private struct Allowance
        {
            public float Tokens;
            public float UpdatedAt;
        }

        private static readonly Dictionary<int, Allowance> allowances = new Dictionary<int, Allowance>();

        internal static void Relay(World world, int senderEntityId, Vector3 position, int targetEntityId)
        {
            if (!(world.GetEntity(senderEntityId) is EntityPlayer sender) || sender.IsDead() || sender.Party == null)
            {
                return;
            }

            // Written so NaN positions fail the check too.
            if (!(Vector3.Distance(sender.position, position) <= PingInput.MaxRange + RangeTolerance))
            {
                return;
            }

            if (!TryConsumeAllowance(senderEntityId))
            {
                return;
            }

            // Only relay an enemy target that is a live enemy at the pinged spot, so a modified
            // client can't attach a marker to an arbitrary entity elsewhere in the world.
            if (targetEntityId != -1 &&
                !(world.GetEntity(targetEntityId) is EntityEnemy target && target.IsAlive() &&
                  Vector3.Distance(target.position, position) <= TargetTolerance))
            {
                targetEntityId = -1;
            }

            foreach (EntityPlayer member in sender.Party.MemberList)
            {
                if (member == null || member.entityId == senderEntityId)
                {
                    continue;
                }

                if (member is EntityPlayerLocal)
                {
                    // Listen-server host.
                    Pings.Show(senderEntityId, position, targetEntityId);
                    continue;
                }

                SingletonMonoBehaviour<ConnectionManager>.Instance.SendPackage(
                    NetPackageManager.GetPackage<NetPackageTeamPing>().Setup(senderEntityId, position, targetEntityId),
                    _onlyClientsAttachedToAnEntity: false,
                    _attachedToEntityId: member.entityId);
            }
        }

        internal static void Clear()
        {
            allowances.Clear();
        }

        // Token bucket that refills at the client cooldown rate. Pings that arrive bunched after a
        // lag stall still relay, so party members see the sender's latest ping, while sustained
        // spam from a modified client is dropped.
        private static bool TryConsumeAllowance(int senderEntityId)
        {
            float now = Time.time;
            Allowance allowance = allowances.TryGetValue(senderEntityId, out Allowance existing)
                ? existing
                : new Allowance { Tokens = Burst, UpdatedAt = now };

            allowance.Tokens = Mathf.Min(Burst, allowance.Tokens + (now - allowance.UpdatedAt) / PingInput.Cooldown);
            allowance.UpdatedAt = now;

            bool allowed = allowance.Tokens >= 1f;
            if (allowed)
            {
                allowance.Tokens -= 1f;
            }

            allowances[senderEntityId] = allowance;
            return allowed;
        }
    }
}
