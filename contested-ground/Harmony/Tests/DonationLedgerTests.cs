using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using Xunit;

namespace ContestedGround.Tests
{
    public class DonationLedgerTests
    {
        private static readonly Vector3i Chest = new Vector3i(10, 40, 10);
        private static readonly Vector3i Other = new Vector3i(900, 40, 10);
        private const string Mix = "resourceConcreteMix";

        private readonly Dictionary<string, PlayerRecord> records = new Dictionary<string, PlayerRecord> { ["ann"] = new PlayerRecord(), ["bob"] = new PlayerRecord(), ["cat"] = new PlayerRecord() };
        // What each chest really holds.
        private readonly Dictionary<Vector3i, Dictionary<string, int>> chests = new Dictionary<Vector3i, Dictionary<string, int>>();
        private readonly DonationLedger ledger;

        public DonationLedgerTests()
        {
            ledger = new DonationLedger(() => records.Values, id => id != null && records.TryGetValue(id, out PlayerRecord r) ? r : null, r => records.First(e => e.Value == r).Key, () => { });
            chests[Chest] = new Dictionary<string, int>();
            chests[Other] = new Dictionary<string, int>();
        }

        private int Holds(Vector3i chest, string item) => chests[chest].TryGetValue(item, out int n) ? n : 0;

        // A player puts in (or with a negative count takes out) some of an item.
        private void Move(string who, int count, Vector3i? at = null, string item = Mix, string faction = "duke")
        {
            Vector3i chest = at ?? Chest;
            Dictionary<string, int> before = new Dictionary<string, int>(chests[chest]);
            chests[chest][item] = Holds(chest, item) + count;
            ledger.Moved(records[who], chest, faction, before, chests[chest]);
        }

        private void Repair(int count, string faction = "duke", string item = Mix, double value = 10)
        {
            chests[Chest][item] = Holds(Chest, item) - count;
            ledger.Used(Chest, faction, item, count, Holds(Chest, item), value);
        }

        private double Dukes(string who, string faction = "duke") => records[who].Credit.TryGetValue(faction, out DonationCredit c) ? c.Dukes : 0;

        private int Given(string who) => records[who].Donations.Sum(d => d.Count);

        [Fact]
        public void Repairs_pay_the_oldest_donation_first()
        {
            Move("ann", 10);
            Move("bob", 10);
            Repair(15);
            Assert.Equal(100, Dukes("ann"));
            Assert.Equal(50, Dukes("bob"));
            Assert.Equal(new[] { records["ann"], records["bob"] }.ToHashSet(), ledger.DonorsUsed(Chest).ToHashSet());
            Assert.Empty(ledger.DonorsUsed(Chest));
        }

        [Fact]
        public void Moving_someone_elses_donation_out_and_in_earns_nothing_and_costs_nobody()
        {
            Move("ann", 10);
            Move("bob", -10);
            Assert.Equal(0, Given("ann"));
            Move("bob", 10);
            Assert.Equal(10, Given("ann"));
            Assert.Equal(0, Given("bob"));
            Repair(10);
            Assert.Equal(100, Dukes("ann"));
            Assert.Equal(0, Dukes("bob"));
        }

        [Fact]
        public void A_donation_moved_to_another_bases_chest_is_still_its_donors()
        {
            Move("ann", 10);
            Move("bob", -10);
            Move("bob", 10, Other);
            Assert.Equal(10, Given("ann"));
            Assert.Equal(Other, records["ann"].Donations.Single().Chest);
        }

        [Fact]
        public void Items_nobody_gave_are_owed_before_new_ones_count()
        {
            chests[Chest][Mix] = 5;
            Move("bob", -5);
            Move("bob", 8);
            Assert.Equal(3, Given("bob"));
        }

        [Fact]
        public void A_donation_to_the_old_owner_pays_nobody()
        {
            Move("ann", 10);
            Repair(10, "whiteriver");
            Assert.Equal(0, Dukes("ann") + Dukes("ann", "whiteriver"));
        }

        [Fact]
        public void A_disbanded_factions_donations_pay_nobody_in_its_old_slot()
        {
            Move("ann", 10, faction: "player1");
            ledger.FactionGone("player1");
            Repair(10, "player1");
            Assert.Equal(0, Dukes("ann", "player1"));
        }

        [Fact]
        public void A_day_pays_only_so_much_and_the_rest_waits()
        {
            records["ann"].Credit["duke"] = new DonationCredit { Dukes = 250 * 12 + 100 };
            Assert.Equal(DonationLedger.MaxPerDay, ledger.Cash(records["ann"], "duke", 5));
            Assert.Equal(0, ledger.Cash(records["ann"], "duke", 5));
            Assert.Equal(2, ledger.Cash(records["ann"], "duke", 6));
            Assert.Equal(100, Dukes("ann"), 6);
        }

        // Whatever anyone does, in any order: no chest has more donations than items, nothing goes
        // negative, and all credit ever paid is for items repairs used.
        [Fact]
        public void The_books_never_exceed_the_chest()
        {
            string[] people = records.Keys.ToArray(), items = { Mix, "resourceWood" }, factions = { "duke", "whiteriver", null };
            for (int seed = 0; seed < 300; seed++)
            {
                foreach (string who in people)
                {
                    records[who] = new PlayerRecord();
                }

                chests[Chest].Clear();
                chests[Other].Clear();
                ledger.Open(records.Values);
                Random random = new Random(seed);
                double used = 0;
                for (int step = 0; step < 60; step++)
                {
                    string item = items[random.Next(items.Length)];
                    Vector3i chest = random.Next(3) == 0 ? Other : Chest;
                    int holds = Holds(chest, item);
                    switch (random.Next(5))
                    {
                        case 0 when holds > 0 && chest == Chest:
                            int count = random.Next(1, holds + 1);
                            used += count;
                            Repair(count, factions[random.Next(2)], item);
                            break;
                        case 1 when holds > 0:
                            Move(people[random.Next(3)], -random.Next(1, holds + 1), chest, item, factions[random.Next(3)]);
                            break;
                        case 2 when holds > 0:
                            // Gone without anyone noticing.
                            chests[chest][item] = random.Next(holds);
                            Move(people[random.Next(3)], 1, chest, item, null);
                            break;
                        default:
                            Move(people[random.Next(3)], random.Next(1, 20), chest, item, factions[random.Next(3)]);
                            break;
                    }

                    Assert.All(records.Values.SelectMany(r => r.Donations.Concat(r.Taken)), d => Assert.True(d.Count > 0));
                }

                // The next look at a chest settles what left it unnoticed.
                foreach (string item in items)
                {
                    foreach (Vector3i chest in chests.Keys.ToList())
                    {
                        chests[chest][item] = Holds(chest, item) + 1;
                        Move("ann", -1, chest, item);
                        Assert.True((ledger.Waiting(chest).TryGetValue(item, out int waiting) ? waiting : 0) <= Holds(chest, item), $"seed {seed}");
                    }
                }

                Assert.True(records.Values.Sum(r => r.Credit.Values.Sum(c => c.Dukes)) <= used * 10 + 1e-6, $"seed {seed}");
            }
        }

        [Fact]
        public void The_books_read_back_as_written()
        {
            Move("ann", 10);
            Move("bob", -4);
            chests[Other][Mix] = 3;
            Move("bob", -3, Other);
            Repair(2, value: 1.1);
            foreach (PlayerRecord record in records.Values)
            {
                string saved = Save(record);
                XmlDocument doc = new XmlDocument();
                doc.LoadXml(saved);
                PlayerRecord read = new PlayerRecord();
                DonationLedger.Read(doc.DocumentElement, read);
                Assert.Equal(saved, Save(read));
            }

            Assert.Contains("<Taken chest=\"10,40,10\" item=\"resourceConcreteMix\" count=\"4\" seq=\"1\" faction=\"duke\" owner=\"ann\" />", Save(records["bob"]));
        }

        private static string Save(PlayerRecord record)
        {
            XmlDocument doc = new XmlDocument();
            XmlElement player = doc.CreateElement("Player");
            DonationLedger.Write(player, record);
            return player.OuterXml;
        }
    }
}
