using System.Collections.Generic;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Standing for supply chest donations. What a player puts in a base's supply chest is noted
    /// per item, and earns nothing until repairs use it: then the donors of that item are paid,
    /// oldest donation first, at its trader value. Every <see cref="DonationLedger.DukesPerStanding"/>
    /// dukes used is 1 standing with the base's owner, at most <see cref="DonationLedger.MaxPerDay"/> a
    /// game day per faction; the rest waits, as does what offline donors earn. The books are the
    /// <see cref="DonationLedger"/>'s; this counts chests for it and pays players. Server only.
    /// </summary>
    internal static class Donations
    {
        /// <summary>An item's trader value per unit, as the trader prices it.</summary>
        internal static double Value(ItemClass item)
        {
            bool block = item.IsBlock();
            float value = block ? Block.list[item.Id].EconomicValue : item.EconomicValue;
            int bundle = block ? Block.list[item.Id].EconomicBundleSize : item.EconomicBundleSize;
            return Mathf.Max(0f, value) / (double)Mathf.Max(1, bundle);
        }

        /// <summary>How many of each item a chest holds, by item name.</summary>
        internal static Dictionary<string, int> Count(TEFeatureStorage storage)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>();
            for (int i = 0; i < storage.ItemGrid.Length; i++)
            {
                ItemStack stack = storage.ItemGrid[i];
                if (!stack.IsEmpty() && stack.itemValue.ItemClass is ItemClass item)
                {
                    counts[item.Name] = counts.TryGetValue(item.Name, out int n) ? n + stack.count : stack.count;
                }
            }

            return counts;
        }

        /// <summary>Notes what a player put in or took out of a base's chest between two counts of it.</summary>
        internal static void Moved(EntityPlayer player, Vector3i chest, Faction owner, Dictionary<string, int> before, Dictionary<string, int> after)
        {
            if (PlayerStore.Active)
            {
                PlayerStore.Ledger.Moved(PlayerStore.Of(player), chest, owner?.Id, before, after);
            }
        }

        /// <summary>
        /// Repairs took <paramref name="count"/> of an item from a base's chest: credits its donors,
        /// who are paid by <see cref="Pay(FactionBase, Vector3i)"/>.
        /// </summary>
        internal static void Used(FactionBase b, Vector3i chest, TEFeatureStorage storage, ItemClass item, int count)
        {
            if (PlayerStore.Active)
            {
                PlayerStore.Ledger.Used(chest, b.Owner?.Id, item.Name, count, storage.CountItem(item), Value(item));
            }
        }

        /// <summary>Pays the online donors whose donations a base's repairs just used.</summary>
        internal static void Pay(FactionBase b, Vector3i chest)
        {
            ICollection<PlayerRecord> donors = PlayerStore.Ledger.DonorsUsed(chest);
            if (donors.Count == 0 || b.Owner == null)
            {
                return;
            }

            foreach (EntityPlayer player in GameManager.Instance.World.Players.list)
            {
                if (donors.Contains(PlayerStore.Of(player)))
                {
                    Pay(player, b.Owner, $"Your donations repaired {b.Label}.");
                }
            }
        }

        /// <summary>
        /// Pays online players what they're still owed: what they earned while offline, or past
        /// a day's cap once a new day starts.
        /// </summary>
        internal static void PayOwed()
        {
            if (!PlayerStore.Active)
            {
                return;
            }

            foreach (EntityPlayer player in GameManager.Instance.World.Players.list)
            {
                foreach (Faction faction in Factions.All)
                {
                    Pay(player, faction, $"Your donations to {faction.Name} were put to use.");
                }
            }
        }

        private static void Pay(EntityPlayer player, Faction faction, string reason)
        {
            int standing = PlayerStore.Ledger.Cash(PlayerStore.Of(player), faction.Id, GameUtils.WorldTimeToDays(GameManager.Instance.World.worldTime));
            if (standing > 0)
            {
                Standing.Change(player, faction, standing, reason);
            }
        }

        /// <summary>A chest is gone, and what was in it spilled.</summary>
        internal static void Forget(Vector3i chest)
        {
            if (PlayerStore.Active)
            {
                PlayerStore.Ledger.ChestGone(chest);
            }
        }

        /// <summary>Items given to a chest and not used yet, by item name.</summary>
        internal static Dictionary<string, int> Waiting(Vector3i chest) => PlayerStore.Ledger.Waiting(chest);
    }
}
