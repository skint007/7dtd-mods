using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;

namespace ContestedGround
{
    /// <summary>Some of one item a player put in a supply chest, not used by repairs yet.</summary>
    internal sealed class Donation
    {
        internal Vector3i Chest;
        // The faction that owned the base when it was given: only that faction pays for it.
        internal string Faction;
        internal string Item;
        internal int Count;
        // When it was given, across all players: repairs use the oldest first.
        internal long Seq;
        // In a list of what a player took out (PlayerRecord.Taken): the id of whose donation it
        // was, or null for items nobody gave.
        internal string Owner;
    }

    /// <summary>A player's credit with one faction for donations its repairs used.</summary>
    internal sealed class DonationCredit
    {
        // Value of what was used and not yet paid as standing, kept to the fraction.
        internal double Dukes;
        // The game day Earned counts for.
        internal int Day;
        internal int Earned;
    }

    /// <summary>
    /// The books of the supply chests: who gave what, who took it out again and owes it, and what
    /// repairs using it has earned. It knows chests only as positions with counts of items, so it
    /// can be tested without one. What it keeps lives on the players' records. The rule it holds
    /// to: a chest's donations never add up to more than it holds, so nobody is paid twice for
    /// an item by moving it out and in.
    /// </summary>
    internal sealed class DonationLedger
    {
        internal const double DukesPerStanding = 250;
        internal const int MaxPerDay = 10;
        // The place of an item nobody gave, in what a player took out: after every donation.
        private const long Nobody = long.MaxValue;

        private readonly Func<IEnumerable<PlayerRecord>> records;
        private readonly Func<string, PlayerRecord> byId;
        private readonly Func<PlayerRecord, string> idOf;
        private readonly Action changed;
        // The order number of the newest donation.
        private long newest;
        // Donors whose donations to a chest were used since its last payout.
        private readonly Dictionary<Vector3i, HashSet<PlayerRecord>> used = new Dictionary<Vector3i, HashSet<PlayerRecord>>();

        /// <summary>
        /// Keeps the books on these records, found by id and back. <paramref name="changed"/> is
        /// called whenever one changes.
        /// </summary>
        internal DonationLedger(Func<IEnumerable<PlayerRecord>> records, Func<string, PlayerRecord> byId, Func<PlayerRecord, string> idOf, Action changed)
        {
            this.records = records;
            this.byId = byId;
            this.idOf = idOf;
            this.changed = changed;
        }

        /// <summary>
        /// Starts from what the records say: at world start, and once a save is read. Donations taken
        /// out for now count too, so one given back keeps a place no new one shares.
        /// </summary>
        internal void Open(IEnumerable<PlayerRecord> from)
        {
            newest = from.SelectMany(r => r.Donations.Concat(r.Taken)).Select(d => d.Seq).Where(seq => seq != Nobody).DefaultIfEmpty(0).Max();
            used.Clear();
        }

        /// <summary>
        /// Notes what a player put in or took out of a chest between two counts of it. Items taken
        /// out come off their own newest donations first. Past those they weren't theirs: they come
        /// off everyone's newest, and the player owes them back. Items put in pay that back first,
        /// which gives the donations back to whoever made them, in their old place: moving someone
        /// else's donation out and in again neither earns the mover anything nor costs the donor. The
        /// rest are the player's own, given to <paramref name="faction"/> (null for a fallen base's
        /// chest, which takes none).
        /// </summary>
        internal void Moved(PlayerRecord record, Vector3i chest, string faction, Dictionary<string, int> before, Dictionary<string, int> after)
        {
            foreach (string item in before.Keys.Union(after.Keys))
            {
                int had = before.TryGetValue(item, out int b) ? b : 0;
                int has = after.TryGetValue(item, out int a) ? a : 0;
                if (has > had)
                {
                    had += Repay(record, chest, item, has - had);
                    if (has > had && faction != null)
                    {
                        Give(record, chest, faction, item, has - had);
                    }
                }
                else if (has < had)
                {
                    TakeOut(record, chest, item, had - has, has);
                }
            }
        }

        // The oldest debts first; what nobody had given last. Taken from any chest: a donation moved
        // to another base is still its donor's, there. Returns how many it took.
        private int Repay(PlayerRecord record, Vector3i chest, string item, int count)
        {
            int left = count;
            foreach (Donation debt in record.Taken.Where(d => d.Item == item).OrderBy(d => d.Seq).ToList())
            {
                if (left == 0)
                {
                    break;
                }

                int repaid = Math.Min(debt.Count, left);
                left -= repaid;
                debt.Count -= repaid;
                if (debt.Count == 0)
                {
                    record.Taken.Remove(debt);
                }

                if (byId(debt.Owner) is PlayerRecord giver)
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

                changed();
            }

            return count - left;
        }

        private void Give(PlayerRecord record, Vector3i chest, string faction, string item, int count)
        {
            // Topping up their lot when it's the newest donation of all keeps the list short;
            // one given since, even if taken out for now, keeps its place ahead of the rest.
            Donation last = record.Donations.FirstOrDefault(d => d.Seq == newest && d.Chest == chest && d.Item == item && d.Faction == faction);
            if (last != null)
            {
                last.Count += count;
            }
            else
            {
                record.Donations.Add(new Donation { Chest = chest, Faction = faction, Item = item, Count = count, Seq = ++newest });
            }

            changed();
        }

        private void TakeOut(PlayerRecord record, Vector3i chest, string item, int count, int left)
        {
            foreach (Donation lot in record.Donations.Where(d => d.Chest == chest && d.Item == item).OrderByDescending(d => d.Seq).ToList())
            {
                int take = Math.Min(count, lot.Count);
                Reduce(record, lot, take);
                count -= take;
                if (count == 0)
                {
                    break;
                }
            }

            foreach ((PlayerRecord giver, Donation part) in Trim(Lots(chest, item), left))
            {
                Owe(record, chest, item, part.Count, idOf(giver), part.Faction, part.Seq);
                count -= part.Count;
            }

            // Past every donation: items nobody gave, which they still owe before giving more.
            Owe(record, chest, item, count, null, null, Nobody);
        }

        /// <summary>
        /// Repairs took <paramref name="count"/> of an item, worth <paramref name="value"/> dukes each,
        /// from a chest that has <paramref name="left"/> of it now: credits its donors, oldest donation
        /// first. Donations given while another faction owned the base are used up without credit.
        /// </summary>
        internal void Used(Vector3i chest, string faction, string item, int count, int left, double value)
        {
            List<(PlayerRecord record, Donation lot)> lots = Lots(chest, item);
            // Anything that left the chest unnoticed can't be paid for.
            Trim(lots, left + count);
            foreach ((PlayerRecord record, Donation lot) in lots)
            {
                int take = Math.Min(count, lot.Count);
                if (take == 0)
                {
                    continue;
                }

                count -= take;
                Reduce(record, lot, take);
                if (faction == null || lot.Faction != faction || value <= 0)
                {
                    continue;
                }

                if (!record.Credit.TryGetValue(faction, out DonationCredit credit))
                {
                    record.Credit[faction] = credit = new DonationCredit();
                }

                credit.Dukes += take * value;
                if (!used.TryGetValue(chest, out HashSet<PlayerRecord> donors))
                {
                    used[chest] = donors = new HashSet<PlayerRecord>();
                }

                donors.Add(record);
                changed();
            }
        }

        /// <summary>The donors whose donations to a chest were used since this was last asked.</summary>
        internal ICollection<PlayerRecord> DonorsUsed(Vector3i chest)
        {
            if (!used.TryGetValue(chest, out HashSet<PlayerRecord> donors))
            {
                return Array.Empty<PlayerRecord>();
            }

            used.Remove(chest);
            return donors;
        }

        /// <summary>
        /// Turns a player's credit with a faction into standing, as far as a day's cap allows. Returns
        /// how much, now paid: the caller has to give it to them.
        /// </summary>
        internal int Cash(PlayerRecord record, string faction, int day)
        {
            if (!record.Credit.TryGetValue(faction, out DonationCredit credit))
            {
                return 0;
            }

            if (credit.Day != day)
            {
                credit.Day = day;
                credit.Earned = 0;
                changed();
            }

            // A hair over, so dukes that add up to exactly 250 in floating point still count.
            int standing = Math.Min((int)(credit.Dukes / DukesPerStanding + 1e-9), MaxPerDay - credit.Earned);
            if (standing <= 0)
            {
                return 0;
            }

            credit.Dukes -= standing * DukesPerStanding;
            credit.Earned += standing;
            changed();
            return standing;
        }

        /// <summary>
        /// Drops every donation to a chest that's gone. What players took out of it earlier is
        /// still owed: those items are in their hands, not spilled.
        /// </summary>
        internal void ChestGone(Vector3i chest)
        {
            foreach (PlayerRecord record in records())
            {
                if (record.Donations.RemoveAll(d => d.Chest == chest) > 0)
                {
                    changed();
                }
            }

            used.Remove(chest);
        }

        /// <summary>A faction is gone: what was given to it pays nobody, rather than a new one in its slot.</summary>
        internal void FactionGone(string faction)
        {
            foreach (PlayerRecord record in records())
            {
                record.Credit.Remove(faction);
                record.KillGains.Remove(faction);
                record.Donations.Where(d => d.Faction == faction).ToList().ForEach(d => d.Faction = "");
                record.Taken.Where(d => d.Faction == faction).ToList().ForEach(d => d.Faction = null);
            }

            changed();
        }

        /// <summary>Items given to a chest and not used yet, by item name.</summary>
        internal Dictionary<string, int> Waiting(Vector3i chest) => records().SelectMany(r => r.Donations).Where(d => d.Chest == chest)
            .GroupBy(d => d.Item).ToDictionary(g => g.Key, g => g.Sum(d => d.Count));

        // Notes that a player took out items they owe back: a donation of someone else's, or none.
        private void Owe(PlayerRecord record, Vector3i chest, string item, int count, string giver, string faction, long seq)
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

            changed();
        }

        // Every donation of an item to a chest, oldest first.
        private List<(PlayerRecord record, Donation lot)> Lots(Vector3i chest, string item) => records()
            .SelectMany(r => r.Donations.Where(d => d.Chest == chest && d.Item == item).Select(d => (r, d)))
            .OrderBy(x => x.d.Seq).ToList();

        // Takes donations off the newest first until the chest holds at least what's left of them.
        // Returns what it took, by donor.
        private List<(PlayerRecord record, Donation part)> Trim(List<(PlayerRecord record, Donation lot)> lots, int holds)
        {
            List<(PlayerRecord, Donation)> taken = new List<(PlayerRecord, Donation)>();
            int excess = lots.Sum(x => x.lot.Count) - holds;
            for (int i = lots.Count - 1; i >= 0 && excess > 0; i--)
            {
                Donation lot = lots[i].lot;
                int take = Math.Min(excess, lot.Count);
                if (take > 0)
                {
                    taken.Add((lots[i].record, new Donation { Chest = lot.Chest, Faction = lot.Faction, Item = lot.Item, Count = take, Seq = lot.Seq }));
                }

                Reduce(lots[i].record, lot, take);
                excess -= take;
            }

            return taken;
        }

        private void Reduce(PlayerRecord record, Donation lot, int count)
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

            changed();
        }

        // ---- Saving, on the player's element ----

        internal static void Read(XmlElement player, PlayerRecord record)
        {
            foreach (XmlElement d in player.SelectNodes("Donation"))
            {
                record.Donations.Add(new Donation { Chest = Vector3i.Parse(d.GetAttribute("chest")), Faction = d.GetAttribute("faction"),
                    Item = d.GetAttribute("item"), Count = Int(d, "count"), Seq = Long(d, "seq") });
            }

            foreach (XmlElement t in player.SelectNodes("Taken"))
            {
                record.Taken.Add(new Donation { Chest = Vector3i.Parse(t.GetAttribute("chest")), Faction = NullIfEmpty(t.GetAttribute("faction")), Item = t.GetAttribute("item"),
                    Count = Int(t, "count"), Seq = Long(t, "seq"), Owner = NullIfEmpty(t.GetAttribute("owner")) });
            }

            foreach (XmlElement c in player.SelectNodes("Credit"))
            {
                record.Credit[c.GetAttribute("faction")] = new DonationCredit { Dukes = double.Parse(c.GetAttribute("dukes"), CultureInfo.InvariantCulture),
                    Day = Int(c, "day"), Earned = Int(c, "earned") };
            }
        }

        internal static void Write(XmlElement player, PlayerRecord record)
        {
            foreach (Donation donation in record.Donations)
            {
                Append(player, "Donation", ("chest", At(donation)), ("faction", donation.Faction), ("item", donation.Item), ("count", donation.Count), ("seq", donation.Seq));
            }

            foreach (Donation taken in record.Taken)
            {
                Append(player, "Taken", ("chest", At(taken)), ("item", taken.Item), ("count", taken.Count), ("seq", taken.Seq), ("faction", taken.Faction), ("owner", taken.Owner));
            }

            foreach (KeyValuePair<string, DonationCredit> credit in record.Credit)
            {
                Append(player, "Credit", ("faction", credit.Key), ("dukes", credit.Value.Dukes.ToString("R", CultureInfo.InvariantCulture)), ("day", credit.Value.Day), ("earned", credit.Value.Earned));
            }
        }

        private static void Append(XmlElement player, string name, params (string name, object value)[] attributes)
        {
            XmlElement e = player.OwnerDocument.CreateElement(name);
            foreach ((string attribute, object value) in attributes)
            {
                e.SetAttribute(attribute, Convert.ToString(value, CultureInfo.InvariantCulture) ?? "");
            }

            player.AppendChild(e);
        }

        private static string At(Donation d) => $"{d.Chest.x},{d.Chest.y},{d.Chest.z}";

        private static string NullIfEmpty(string value) => string.IsNullOrEmpty(value) ? null : value;

        private static int Int(XmlElement e, string name) => int.Parse(e.GetAttribute(name), CultureInfo.InvariantCulture);

        private static long Long(XmlElement e, string name) => long.Parse(e.GetAttribute(name), CultureInfo.InvariantCulture);
    }
}
