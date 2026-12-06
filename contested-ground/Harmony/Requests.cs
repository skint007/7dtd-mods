using System.IO;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    internal enum RequestType : byte
    {
        Standing,
        Join,
        Leave,
        Contract,
        AbandonContract,
        // Arg: how many mutant samples the client took out of the player's inventory.
        TurnIn,
        // Position: the trader compound that gave the quest. Arg: quest tier.
        QuestDone,
    }

    /// <summary>
    /// Things a player asks the server for, from the quartermaster dialog, the faction
    /// console command, or a finished quest. The server works out the result and tells the
    /// player. Inventory and quests live on the client, so turn-ins and quest completions
    /// are taken on trust, the same as vanilla quest rewards.
    /// </summary>
    internal static class Requests
    {
        internal const int MaxTurnIn = 10;

        /// <summary>Sends a request for the local player, or handles it directly on a host.</summary>
        internal static void Send(RequestType type, int arg = 0, Vector3 position = default)
        {
            ConnectionManager connections = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (connections.IsServer)
            {
                Handle(GameManager.Instance.World.GetPrimaryPlayer(), type, arg, position);
            }
            else
            {
                connections.SendToServer(NetPackageManager.GetPackage<NetPackageCgRequest>().Setup(type, arg, position));
            }
        }

        /// <summary>Handles a request on the server and returns the reply it showed the player.</summary>
        internal static string Handle(EntityPlayer player, RequestType type, int arg, Vector3 position)
        {
            if (player == null || !FactionServer.Running)
            {
                return null;
            }

            string reply = null;
            FactionBase here = FactionServer.Territory.At(player.position, 30f);
            switch (type)
            {
                case RequestType.Standing:
                    reply = StandingReport(player);
                    break;
                case RequestType.Join:
                    if (here?.Owner == null)
                    {
                        reply = "You can only join a faction at one of its bases.";
                    }
                    else
                    {
                        reply = Standing.Join(player, here.Owner);
                    }

                    break;
                case RequestType.Leave:
                    reply = Standing.Leave(player);
                    break;
                case RequestType.Contract:
                    reply = Contracts.Offer(player);
                    break;
                case RequestType.AbandonContract:
                    reply = Contracts.Abandon(player);
                    break;
                case RequestType.TurnIn:
                    // Only to a faction that would deal with the player (Traders.WontDeal).
                    int counted = Mathf.Clamp(arg, 0, MaxTurnIn);
                    if (here?.Owner != null && Standing.RankWith(player, here.Owner) != Rank.Hostile && counted > 0)
                    {
                        Standing.Change(player, here.Owner, counted * 3, $"{here.Owner.Name} took {counted} mutant sample{(counted == 1 ? "" : "s")}.");
                    }
                    else if (counted > 0)
                    {
                        // The base fell, changed hands, or the player moved off before this
                        // arrived: the client already took the samples, so hand them back.
                        GameManager.Instance.ItemDropServer(new ItemStack(ItemClass.GetItem(SpecialZombies.SampleItem), counted), player.GetPosition() + Vector3.up, Vector3.zero, _lifetime: 300f);
                        reply = "Nobody here to take the samples. They're at your feet.";
                    }

                    break;
                case RequestType.QuestDone:
                    // The quest keeps the compound's corner (its prefab position), which is what
                    // bases are recorded by.
                    FactionBase giver = FactionServer.Territory.Bases.Find(b =>
                        Mathf.Abs(b.Position.x - position.x) < 1f && Mathf.Abs(b.Position.z - position.z) < 1f);
                    if (giver?.Owner != null)
                    {
                        Standing.Change(player, giver.Owner, 4 + 2 * Mathf.Clamp(arg, 0, 6), $"You finished a job for {giver.Owner.Name}.");
                        FactionServer.AddStrength(giver, 5f);
                    }

                    break;
            }

            if (reply != null)
            {
                Standing.Notify(player, reply);
            }

            return reply;
        }

        internal static string StandingReport(EntityPlayer player)
        {
            Faction member = Standing.MemberOf(player);
            System.Text.StringBuilder text = new System.Text.StringBuilder(member != null ? $"Member of {member.Name}." : "No faction.");
            foreach (Faction faction in Factions.All)
            {
                int standing = Standing.Get(player, faction);
                text.Append($" {faction.Name}: {Factions.RankOf(standing)} ({standing}).");
            }

            return text.ToString();
        }
    }

    /// <summary>Client to server: a <see cref="RequestType"/> for the sending player.</summary>
    [Preserve]
    public class NetPackageCgRequest : NetPackage
    {
        private RequestType type;
        private int arg;
        private Vector3 position;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

        internal NetPackageCgRequest Setup(RequestType _type, int _arg, Vector3 _position)
        {
            type = _type;
            arg = _arg;
            position = _position;
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            type = (RequestType)_reader.ReadByte();
            arg = _reader.ReadInt32();
            position = new Vector3(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle());
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter writer = _writer;
            writer.Write((byte)type);
            writer.Write(arg);
            writer.Write(position.x);
            writer.Write(position.y);
            writer.Write(position.z);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            // Only trust the sender's own player.
            if (_world != null && Sender != null && _world.GetEntity(Sender.entityId) is EntityPlayer player)
            {
                Requests.Handle(player, type, arg, position);
            }
        }
    }
}
