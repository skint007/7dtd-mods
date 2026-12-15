using System.Collections.Generic;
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
        // Opens the contract window: the offers here, or the player's contract.
        Contract,
        AbandonContract,
        // Arg: how many mutant samples the client took out of the player's inventory.
        TurnIn,
        // Args: the picked offer's contract type plus its giver's index times 256, and its target
        // base id.
        TakeContract,
        // The client took a Bandit job note out of the player's inventory to read it.
        ReadNote,
        // Args: the entity id of an NPC the player talks to, and the topic (0 starts talking; NpcTalk.cs).
        Talk,
    }

    /// <summary>
    /// Things a player asks the server for, from the quartermaster dialog, a Bandit dead drop, a
    /// job note, talking to an NPC, or the faction console command. The server works out the result and tells the
    /// player. Inventory lives on the client, so turn-ins are taken on trust, the same as
    /// vanilla quest rewards.
    /// </summary>
    internal static class Requests
    {
        internal const int MaxTurnIn = 10;

        /// <summary>Sends a request for the local player, or handles it directly on a host.</summary>
        internal static void Send(RequestType type, int arg = 0, int arg2 = 0)
        {
            ConnectionManager connections = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (connections.IsServer)
            {
                Handle(GameManager.Instance.World.GetPrimaryPlayer(), type, arg, arg2);
            }
            else
            {
                connections.SendToServer(NetPackageManager.GetPackage<NetPackageCgRequest>().Setup(type, arg, arg2));
            }
        }

        /// <summary>Handles a request on the server and returns the reply it showed the player.</summary>
        internal static string Handle(EntityPlayer player, RequestType type, int arg, int arg2)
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
                    List<ContractOffer> offers = Contracts.Offers(player, out string why);
                    if (offers.Count > 0 || Contracts.TypeOf(player) != ContractType.None)
                    {
                        // The window lists the offers, or shows the contract the player has.
                        ContractPicker.SendTo(player, offers);
                    }
                    else
                    {
                        reply = why;
                    }

                    break;
                case RequestType.TakeContract:
                    reply = Contracts.Take(player, (ContractType)(arg & 255), arg2, arg >> 8);
                    break;
                case RequestType.AbandonContract:
                    reply = Contracts.Abandon(player);
                    break;
                case RequestType.ReadNote:
                    reply = BanditJobs.ReadNote(player);
                    break;
                case RequestType.Talk:
                    reply = NpcTalk.Handle(player, arg, arg2);
                    break;
                case RequestType.TurnIn:
                    // Only to a faction that would deal with the player.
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
            foreach (Faction faction in Factions.Active)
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
        private int arg2;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

        internal NetPackageCgRequest Setup(RequestType _type, int _arg, int _arg2)
        {
            type = _type;
            arg = _arg;
            arg2 = _arg2;
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            type = (RequestType)_reader.ReadByte();
            arg = _reader.ReadInt32();
            arg2 = _reader.ReadInt32();
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter writer = _writer;
            writer.Write((byte)type);
            writer.Write(arg);
            writer.Write(arg2);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            // Only trust the sender's own player.
            if (_world != null && Sender != null && _world.GetEntity(Sender.entityId) is EntityPlayer player)
            {
                Requests.Handle(player, type, arg, arg2);
            }
        }
    }
}
