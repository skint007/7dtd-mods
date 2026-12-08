using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Standing for supply chest donations. What a player puts in a base's supply chest is noted
    /// per item, and earns nothing until repairs use it: then the donors of that item are paid,
    /// oldest donation first, at its trader value. Every <see cref="DukesPerStanding"/> dukes used
    /// is 1 standing with the base's owner, at most <see cref="MaxPerDay"/> a game day per faction;
    /// the rest waits, as does what offline donors earn. Taking items back out, or the chest
    /// breaking, takes them off the tally, so the credit never exceeds what repairs used. It all
    /// lives on the player's record (<see cref="PlayerStore"/>). Server only.
    /// </summary>
    internal static class Donations
    {
        internal const double DukesPerStanding = 250;
        internal const int MaxPerDay = 10;

        // Donors whose donations to a base were used since its last payout, by chest.
        private static readonly Dictionary<Vector3i, HashSet<PlayerRecord>> used = new Dictionary<Vector3i, HashSet<PlayerRecord>>();

        internal static void Clear() => used.Clear();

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

        /// <summary>
        /// Notes what a player put in or took out of a chest between two counts of it. Items taken
        /// out come off their own newest donations first. Past those they weren't theirs: they come
        /// off everyone's newest, so the tally never exceeds what's in the chest, and the player
        /// owes them back. Items put in pay that back first, which gives the donations back to
        /// whoever made them, in their old place: moving someone else's donation out and in again
        /// neither earns the mover anything nor costs the donor. The rest are the player's own,
        /// given to the base's owner (none for a fallen base).
        /// </summary>
        internal static void Moved(EntityPlayer player, Vector3i chest, Faction owner, Dictionary<string, int> before, Dictionary<string, int> after)
        {
            if (!PlayerStore.Active)
            {
                return;
            }

            PlayerRecord record = PlayerStore.Of(player);
            foreach (string item in before.Keys.Union(after.Keys))
            {
                int had = before.TryGetValue(item, out int b) ? b : 0;
                int has = after.TryGetValue(item, out int a) ? a : 0;
                // The oldest debts first; what nobody had given (Seq long.MaxValue) last. Taken from any
                // chest: a donation moved to another base is still its donor's, there.
                foreach (Donation debt in record.Taken.Where(d => d.Item == item).OrderBy(d => d.Seq).ToList())
                {
                    if (has <= had)
                    {
                        break;
                    }

                    int repaid = Mathf.Min(debt.Count, has - had);
                    had += repaid;
                    debt.Count -= repaid;
                    if (debt.Count == 0)
                    {
                        record.Taken.Remove(debt);
                    }

                    if (PlayerStore.ById(debt.Owner) is PlayerRecord giver)
                    {
                        Donation lot = giver.Donations.FirstOrDefault(d => d.Chest == chest && d.Item == item && d.Seq == debt.Seq);
                        if (lot != null)
                        {
                            lot.Count += repaid;
                        }
                        else
                        {
                            giver.Donations.Add(new Donation { Chest = chest, Faction = debt.Faction, Item = item, Count = repaid, Seq = debt.Seq });
                        }
                    }

                    PlayerStore.Dirty = true;
                }

                if (has > had && owner != null)
                {
                    // Topping up their lot when it's the newest donation of all keeps the list short;
                    // one given since, even if taken out for now, keeps its place ahead of the rest.
                    Donation last = record.Donations.FirstOrDefault(d => d.Seq == PlayerStore.LastDonation && d.Chest == chest && d.Item == item && d.Faction == owner.Id);
                    if (last != null)
                    {
                        last.Count += has - had;
                    }
                    else
                    {
                        record.Donations.Add(new Donation { Chest = chest, Faction = owner.Id, Item = item, Count = has - had, Seq = ++PlayerStore.LastDonation });
                    }

                    PlayerStore.Dirty = true;
                }
                else if (has < had)
                {
                    int back = had - has;
                    foreach (Donation lot in record.Donations.Where(d => d.Chest == chest && d.Item == item).OrderByDescending(d => d.Seq).ToList())
                    {
                        int take = Mathf.Min(back, lot.Count);
                        Reduce(record, lot, take);
                        back -= take;
                        if (back == 0)
                        {
                            break;
                        }
                    }

                    foreach ((PlayerRecord giver, Donation part) in Trim(Lots(chest, item), has))
                    {
                        Owe(record, chest, item, part.Count, PlayerStore.IdOf(giver), part.Faction, part.Seq);
                        back -= part.Count;
                    }

                    // Past every donation: items nobody gave, which they still owe before giving more.
                    Owe(record, chest, item, back, null, null, long.MaxValue);
                }
            }
        }

        /// <summary>
        /// Repairs took <paramref name="count"/> of an item from a base's chest: credits its
        /// donors, oldest donation first. Donations given while another faction owned the base
        /// are used up without credit. The donors are paid by <see cref="Pay(FactionBase, Vector3i)"/>.
        /// </summary>
        internal static void Used(FactionBase b, Vector3i chest, TEFeatureStorage storage, ItemClass item, int count)
        {
            if (!PlayerStore.Active)
            {
                return;
            }

            List<(PlayerRecord record, Donation lot)> lots = Lots(chest, item.Name);
            // Anything that left the chest unnoticed can't be paid for.
            Trim(lots, storage.CountItem(item) + count);
            double value = Value(item);
            foreach ((PlayerRecord record, Donation lot) in lots)
            {
                if (count == 0)
                {
                    break;
                }

                int take = Mathf.Min(count, lot.Count);
                if (take == 0)
                {
                    continue;
                }

                count -= take;
                Reduce(record, lot, take);
                if (b.Owner != null && lot.Faction == b.Owner.Id && value > 0)
                {
                    CreditWith(record, b.Owner).Dukes += take * value;
                    if (!used.TryGetValue(chest, out HashSet<PlayerRecord> donors))
                    {
                        used[chest] = donors = new HashSet<PlayerRecord>();
                    }

                    donors.Add(record);
                }
            }
        }

        /// <summary>Pays the online donors whose donations a base's repairs just used.</summary>
        internal static void Pay(FactionBase b, Vector3i chest)
        {
            if (used.TryGetValue(chest, out HashSet<PlayerRecord> donors))
            {
                used.Remove(chest);
                foreach (EntityPlayer player in GameManager.Instance.World.Players.list)
                {
                    if (b.Owner != null && donors.Contains(PlayerStore.Of(player)))
                    {
                        Pay(player, b.Owner, $"Your donations repaired {b.Label}.");
                    }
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

        // Turns a player's credit with a faction into standing, as far as today's cap allows.
        private static void Pay(EntityPlayer player, Faction faction, string reason)
        {
            if (!PlayerStore.Of(player).Credit.TryGetValue(faction.Id, out DonationCredit credit))
            {
                return;
            }

            int day = GameUtils.WorldTimeToDays(GameManager.Instance.World.worldTime);
            if (credit.Day != day)
            {
                credit.Day = day;
                credit.Earned = 0;
                PlayerStore.Dirty = true;
            }

            // A hair over, so dukes that add up to exactly 250 in floating point still count.
            int standing = Mathf.Min((int)(credit.Dukes / DukesPerStanding + 1e-9), MaxPerDay - credit.Earned);
            if (standing <= 0)
            {
                return;
            }

            credit.Dukes -= standing * DukesPerStanding;
            credit.Earned += standing;
            Standing.Change(player, faction, standing, reason);
        }

        /// <summary>
        /// Drops every donation to a chest that's gone. What players took out of it earlier is
        /// still owed: those items are in their hands, not spilled.
        /// </summary>
        internal static void Forget(Vector3i chest)
        {
            if (!PlayerStore.Active)
            {
                return;
            }

            foreach (PlayerRecord record in PlayerStore.All)
            {
                if (record.Donations.RemoveAll(d => d.Chest == chest) > 0)
                {
                    PlayerStore.Dirty = true;
                }
            }

            used.Remove(chest);
        }

        /// <summary>Items given to a chest and not used yet, by item name.</summary>
        internal static Dictionary<string, int> Waiting(Vector3i chest) => PlayerStore.All.SelectMany(r => r.Donations).Where(d => d.Chest == chest)
            .GroupBy(d => d.Item).ToDictionary(g => g.Key, g => g.Sum(d => d.Count));

        // Notes that a player took out items they owe back: a donation of someone else's, or none.
        private static void Owe(PlayerRecord record, Vector3i chest, string item, int count, string giver, string faction, long seq)
        {
            if (count <= 0)
            {
                return;
            }

            Donation debt = record.Taken.FirstOrDefault(d => d.Chest == chest && d.Item == item && d.Seq == seq && d.Owner == giver);
            if (debt != null)
            {
                debt.Count += count;
            }
            else
            {
                record.Taken.Add(new Donation { Chest = chest, Faction = faction, Item = item, Count = count, Seq = seq, Owner = giver });
            }

            PlayerStore.Dirty = true;
        }

        private static DonationCredit CreditWith(PlayerRecord record, Faction faction)
        {
            if (!record.Credit.TryGetValue(faction.Id, out DonationCredit credit))
            {
                record.Credit[faction.Id] = credit = new DonationCredit();
            }

            PlayerStore.Dirty = true;
            return credit;
        }

        // Every donation of an item to a chest, oldest first.
        private static List<(PlayerRecord record, Donation lot)> Lots(Vector3i chest, string item) => PlayerStore.All
            .SelectMany(r => r.Donations.Where(d => d.Chest == chest && d.Item == item).Select(d => (r, d)))
            .OrderBy(x => x.d.Seq).ToList();

        // Takes donations off the newest first until the chest holds at least what's left of them.
        // Returns what it took, by donor.
        private static List<(PlayerRecord record, Donation part)> Trim(List<(PlayerRecord record, Donation lot)> lots, int holds)
        {
            List<(PlayerRecord, Donation)> taken = new List<(PlayerRecord, Donation)>();
            int excess = lots.Sum(x => x.lot.Count) - holds;
            for (int i = lots.Count - 1; i >= 0 && excess > 0; i--)
            {
                Donation lot = lots[i].lot;
                int take = Mathf.Min(excess, lot.Count);
                if (take > 0)
                {
                    taken.Add((lots[i].record, new Donation { Chest = lot.Chest, Faction = lot.Faction, Item = lot.Item, Count = take, Seq = lot.Seq }));
                }

                Reduce(lots[i].record, lot, take);
                excess -= take;
            }

            return taken;
        }

        private static void Reduce(PlayerRecord record, Donation lot, int count)
        {
            if (count <= 0)
            {
                return;
            }

            lot.Count -= count;
            if (lot.Count <= 0)
            {
                record.Donations.Remove(lot);
            }

            PlayerStore.Dirty = true;
        }
    }
}
