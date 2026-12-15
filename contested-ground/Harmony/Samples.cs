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
    /// if the player dropped or stored some in between, and once the server's copy shows that
    /// many gone too it pays for them, never more than it asked for: standing with the base's
    /// faction and research for it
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
            // How many the server's copy held when the handover started.
            internal int Before;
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
        internal static int Count(EntityPlayer player, out bool known)
        {
            ItemValue sample = ItemClass.GetItem(SpecialZombies.SampleItem);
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
        /// Starts handing in the player's samples at a base: up to <see cref="MaxTurnIn"/> of
        /// them. Returns why not, or null once it's under way (the player hears the result).
        /// </summary>
        internal static string TurnIn(EntityPlayer player, FactionBase here)
        {
            Faction owner = here?.Owner;
            if (owner == null)
            {
                return "Turn samples in at a faction base.";
            }

            if (Standing.RankWith(player, owner) == Rank.Hostile)
            {
                return $"{owner.Name} won't deal with you.";
            }

            if (handovers.ContainsKey(player.entityId))
            {
                return "You're already handing samples over.";
            }

            // The dialog needs one, so a turn-in from anywhere else in the base is refused.
            if (!GameManager.Instance.World.Entities.list.OfType<EntityCgNpc>().Any(n => n.Role == NpcRole.Quartermaster && n.Faction == owner && n.IsAlive()
                && (n.position - player.position).sqrMagnitude < QuartermasterRange * QuartermasterRange))
            {
                return $"Hand the samples to {Story.Possessive(owner.Name)} quartermaster.";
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

            handovers[player.entityId] = new Handover { Count = count, Before = have, BaseId = here.Id, Faction = owner, Until = Time.time + HandoverSeconds };
            client.SendPackage(NetPackageManager.GetPackage<NetPackageCgStoryToClient>().Setup(StoryOp.TakeSamples, count));
            return null;
        }

        /// <summary>
        /// The player's game took samples out for the handover the server started, and says how
        /// many: fewer than asked if the player dropped or stored some meanwhile. Those are paid
        /// for, never more than the server asked for, once the server's copy of the inventory
        /// shows them gone too (see <see cref="Confirm"/>). Server only.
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
                return;
            }

            Confirm(player);
        }

        // Pays once both the player's game has said how many it took and the server's copy of
        // their inventory (sent 0.1 s after the change, or in a full player save) shows that
        // many fewer than at the start. Until the copy arrives the server's save still has the
        // samples, so a player cut off in between keeps them and isn't paid, rather than both.
        private static void Confirm(EntityPlayer player)
        {
            if (!handovers.TryGetValue(player.entityId, out Handover handover) || handover.Reported <= 0)
            {
                return;
            }

            int now = Count(player, out bool known);
            if (known && handover.Before - now >= handover.Reported)
            {
                Settle(player, handover, handover.Reported);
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
            string research = added > 0f ? $" Research +{added:0.#} ({Research.Get(faction):0}%)." : Research.Blocked(faction) is string why ? $" {why}" : "";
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

        private static void Arrived(ClientInfo sender)
        {
            if (handovers.Count > 0 && FactionServer.Running && sender != null && GameManager.Instance.World?.GetEntity(sender.entityId) is EntityPlayer player)
            {
                Confirm(player);
            }
        }
    }
}
