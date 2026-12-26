using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Handing mutant samples to a quartermaster, checked on the server. Server (or host) only.
    ///
    /// The server counts the samples in its own copy of the player's toolbelt and pack (the
    /// copy their game sends 0.1 s after any change, which vanilla saves the player from), then
    /// tells their game to take that many out. Their game says how many it took, which is fewer
    /// if the player dropped or stored some in between, and once the server has a copy of the
    /// inventory from after that it pays for them, never more than it asked for: standing with
    /// the base's faction and research for it
    /// (<see cref="Research.AddFromPlayers"/>). A game that never answers within the time limit
    /// isn't paid, and one that says it has samples it hasn't sent the server can't hand them
    /// in. The host's own player has no copy to check: their inventory is right there.
    /// </summary>
    internal static class Samples
    {
        internal const int MaxTurnIn = 10;
        // Standing each sample pays.
        internal const int StandingPerSample = 3;
        // How long the player's game has to take the samples out. Long, so a game that stalls
        // still gets paid when it catches up, since by then it has taken them.
        private const float HandoverSeconds = 120f;
        // How close a living quartermaster of the base's faction must be.
        private const float QuartermasterRange = 10f;

        private sealed class Handover
        {
            internal int Count;
            // How many the player's game says it took out, or -1 before it answers.
            internal int Reported = -1;
            internal int BaseId;
            internal Faction Faction;
            internal float Until;
        }

        // Player entity id -> the samples on their way out of the player's inventory.
        private static readonly Dictionary<int, Handover> handovers = new Dictionary<int, Handover>();

        internal static ClientInfo ClientOf(EntityPlayer player) => SingletonMonoBehaviour<ConnectionManager>.Instance?.Clients?.ForEntityId(player.entityId);

        /// <summary>
        /// Samples in a player's toolbelt and pack, as the server sees them. Known is false when
        /// the server has no copy of a remote player's inventory yet.
        /// </summary>
        internal static int Count(EntityPlayer player, out bool known) => CountItem(player, SpecialZombies.SampleItem, out known);

        /// <summary>
        /// Any item in a player's toolbelt and pack, as the server sees them (story contracts use
        /// it for what they send players to fetch). Known is false when the server has no copy of
        /// a remote player's inventory yet.
        /// </summary>
        internal static int CountItem(EntityPlayer player, string item, out bool known)
        {
            ItemValue sample = ItemClass.GetItem(item);
            known = true;
            if (sample.IsEmpty())
            {
                return 0;
            }

            ClientInfo client = ClientOf(player);
            if (client == null)
            {
                return player.bag.GetItemCount(sample) + player.inventory.GetItemCount(sample);
            }

            PlayerDataFile data = client.latestPlayerData;
            if (data == null)
            {
                known = false;
                return 0;
            }

            return CountIn(data.bagData, sample.type, ref known) + CountIn(data.inventoryData, sample.type, ref known);
        }

        // Reads one item grid as Bag.Write and Inventory.Write save it: a format byte, then the
        // grid (ItemStackGrid.Write): its own version, size, slot count and the slots.
        private static int CountIn(MemoryStream blob, int type, ref bool known)
        {
            int total = 0;
            try
            {
                StreamUtils.FromBlob(blob, reader =>
                {
                    reader.ReadByte();
                    reader.ReadUInt16();
                    StreamUtils.ReadVector2i(reader);
                    int slots = reader.ReadInt16();
                    for (int i = 0; i < slots; i++)
                    {
                        ItemStack stack = new ItemStack().Read(reader);
                        if (stack.itemValue.type == type)
                        {
                            total += stack.count;
                        }
                    }
                });
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[ContestedGround] Couldn't read a player's inventory for samples: {ex.Message}");
                known = false;
            }

            return total;
        }

        /// <summary>
        /// Starts handing in the player's samples to the quartermaster they're talking to (by
        /// entity id, 0 for the nearest one, for the admin command): up to
        /// <see cref="MaxTurnIn"/> of them. Returns why not, or null once it's under way (the
        /// player hears the result).
        /// </summary>
        internal static string TurnIn(EntityPlayer player, FactionBase here, int quartermasterId)
        {
            Faction owner = here?.Owner;
            if (owner == null)
            {
                return "Turn samples in at a faction base.";
            }

            // The one the player is talking to, so a base changing hands while their dialog was
            // open doesn't send the samples to the new owner instead.
            World world = GameManager.Instance.World;
            EntityCgNpc quartermaster = quartermasterId != 0 ? world.GetEntity(quartermasterId) as EntityCgNpc
                : world.Entities.list.OfType<EntityCgNpc>().Where(n => n.Role == NpcRole.Quartermaster && n.Faction == owner).OrderBy(n => (n.position - player.position).sqrMagnitude).FirstOrDefault();
            if (quartermaster == null || quartermaster.Role != NpcRole.Quartermaster || quartermaster.Faction != owner || !quartermaster.IsAlive()
                || (quartermaster.position - player.position).sqrMagnitude > QuartermasterRange * QuartermasterRange)
            {
                return $"Hand the samples to {Story.Possessive(owner.Name)} quartermaster.";
            }

            if (Standing.RankWith(player, owner) == Rank.Hostile)
            {
                return $"{owner.Name} won't deal with you.";
            }

            if (handovers.ContainsKey(player.entityId))
            {
                return "You're already handing samples over.";
            }

            int have = Count(player, out bool known);
            if (!known)
            {
                return "Hang on a moment and try again.";
            }

            if (have == 0)
            {
                return "You don't have any mutant samples.";
            }

            int count = Mathf.Min(have, MaxTurnIn);
            ClientInfo client = ClientOf(player);
            if (client == null)
            {
                ItemValue sample = ItemClass.GetItem(SpecialZombies.SampleItem);
                int fromBag = player.bag.DecItem(sample, count);
                int fromBelt = fromBag < count ? player.inventory.DecItem(sample, count - fromBag) : 0;
                Pay(player, here, fromBag + fromBelt);
                return null;
            }

            handovers[player.entityId] = new Handover { Count = count, BaseId = here.Id, Faction = owner, Until = Time.time + HandoverSeconds };
            client.SendPackage(NetPackageManager.GetPackage<NetPackageCgStoryToClient>().Setup(StoryOp.TakeSamples, count));
            return null;
        }

        /// <summary>
        /// The player's game took samples out for the handover the server started, and says how
        /// many: fewer than asked if the player dropped or stored some meanwhile. Those are paid
        /// for, never more than the server asked for, once the server has a copy of the
        /// inventory from after the removal (see <see cref="Arrived"/>). Server only.
        /// </summary>
        internal static void Removed(EntityPlayer player, int removed)
        {
            if (!handovers.TryGetValue(player.entityId, out Handover handover) || handover.Reported >= 0)
            {
                return;
            }

            handover.Reported = Mathf.Clamp(removed, 0, handover.Count);
            if (handover.Reported == 0)
            {
                handovers.Remove(player.entityId);
                Standing.Notify(player, "You don't have the samples any more.");
            }
        }

        // Pays for the samples the player's game took out, or drops them at their feet if the
        // base's faction is gone from it.
        private static void Settle(EntityPlayer player, Handover handover, int gone)
        {
            handovers.Remove(player.entityId);
            FactionBase b = FactionServer.Territory?.Find(handover.BaseId);
            if (b?.Owner != handover.Faction || Standing.RankWith(player, handover.Faction) == Rank.Hostile)
            {
                // The base fell or changed hands meanwhile: the samples are already out of the
                // player's inventory, so they land at their feet.
                GameManager.Instance.ItemDropServer(new ItemStack(ItemClass.GetItem(SpecialZombies.SampleItem), gone), player.GetPosition() + Vector3.up, Vector3.zero, _lifetime: 300f);
                Standing.Notify(player, "Nobody here to take the samples. They're at your feet.");
                return;
            }

            Pay(player, b, gone);
        }

        // Standing and research for samples the faction has in hand.
        private static void Pay(EntityPlayer player, FactionBase b, int count)
        {
            Faction faction = b.Owner;
            float added = Research.AddFromPlayers(faction, count * Settings.SampleResearch, $"{count} samples from {player.EntityName}");
            string research = added > 0f ? $" Research +{added:0.#} ({Mathf.FloorToInt(Research.Get(faction))}%)." : Research.Blocked(faction) is string why ? $" {why}" : "";
            Standing.Change(player, faction, count * StandingPerSample, $"{faction.Name} took {count} mutant sample{(count == 1 ? "" : "s")}.{research}");
            // Vanilla may save the player without the samples before our next save: don't let a
            // crash in between lose what they were paid.
            FactionServer.SaveSoon();
        }

        /// <summary>Gives up on handovers the player's game never answered.</summary>
        internal static void Update()
        {
            if (handovers.Count == 0)
            {
                return;
            }

            float now = Time.time;
            World world = GameManager.Instance.World;
            foreach (KeyValuePair<int, Handover> entry in handovers.Where(e => e.Value.Until < now).ToList())
            {
                handovers.Remove(entry.Key);
                if (world.GetEntity(entry.Key) is EntityPlayer player)
                {
                    Standing.Notify(player, "The samples weren't handed over. Try again.");
                }
            }
        }

        internal static void Clear() => handovers.Clear();

        [HarmonyPatch(typeof(NetPackagePlayerInventory), nameof(NetPackagePlayerInventory.ProcessPackage))]
        private static class WatchInventory
        {
            private static void Postfix(NetPackagePlayerInventory __instance) => Arrived(__instance.Sender);
        }

        // A full player save replaces the server's copy too, and takes over the inventory update
        // the player's game had pending (GameManager.doSendLocalPlayerData).
        [HarmonyPatch(typeof(NetPackagePlayerData), nameof(NetPackagePlayerData.ProcessPackage))]
        private static class WatchPlayerData
        {
            private static void Postfix(NetPackagePlayerData __instance) => Arrived(__instance.Sender);
        }

        // Pays when the first copy of the inventory after the player's game reported the removal
        // arrives. Its game sends the report as it takes the samples out and the copy 0.1 s
        // later (or in a full player save), on the same ordered connection, and a copy is read
        // from the inventory when it goes out, so this one shows the samples gone whatever else
        // the player picked up or put away meanwhile. Until it's here the server's save still
        // has the samples, so a player cut off in between keeps them and isn't paid, rather
        // than both.
        private static void Arrived(ClientInfo sender)
        {
            if (handovers.Count > 0 && FactionServer.Running && sender != null && handovers.TryGetValue(sender.entityId, out Handover handover)
                && handover.Reported > 0 && GameManager.Instance.World?.GetEntity(sender.entityId) is EntityPlayer player)
            {
                Settle(player, handover, handover.Reported);
            }
        }
    }
}
