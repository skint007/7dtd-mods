using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Xunit;

namespace ContestedGround.Tests
{
    public class TerritoryTests
    {
        private static readonly List<Faction> NpcFactions = Factions.All.Where(f => !f.PlayerMade).ToList();
        private static readonly Faction Duke = Factions.ById("duke");
        private static readonly Faction Whiteriver = Factions.ById("whiteriver");
        private static readonly Faction Traders = Factions.ById("traders");

        // Bases in a grid, 1000 m apart.
        private static Territory Map(int bases, int seed = 1)
        {
            Territory territory = new Territory(seed);
            for (int i = 0; i < bases; i++)
            {
                territory.Bases.Add(new FactionBase { Id = i + 1, Position = new Vector3i(i % 4 * 1000, 40, i / 4 * 1000), Size = new Vector3i(42, 20, 42), Strength = 80f });
            }

            return territory;
        }

        [Fact]
        public void Assign_gives_every_base_an_owner_and_shares_them_evenly()
        {
            Territory territory = Map(14);
            territory.Assign(NpcFactions);
            int[] counts = NpcFactions.Select(f => territory.Bases.Count(b => b.Owner == f)).ToArray();
            Assert.Equal(14, counts.Sum());
            Assert.True(counts.Max() - counts.Min() <= 1, string.Join(",", counts));
        }

        [Fact]
        public void The_same_seed_gives_the_same_split_and_the_same_war()
        {
            string Play()
            {
                Territory territory = Map(12, 7);
                territory.Assign(NpcFactions);
                for (int i = 0; i < 200; i++)
                {
                    territory.Tick(NpcFactions);
                }

                return string.Join(";", territory.Bases.Select(b => $"{b.Id} {b.Owner?.Id} {b.Strength:0.000}"));
            }

            Assert.Equal(Play(), Play());
        }

        [Fact]
        public void Every_forts_gate_is_on_its_edge_and_faces_out_however_its_turned()
        {
            Vector3[] turns = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
            foreach (BasePrefab prefab in BasePrefab.All)
            {
                for (int rotation = 0; rotation < 4; rotation++)
                {
                    // Not square, as the relay station isn't: odd turns swap its sides.
                    Vector3i size = (rotation & 1) != 0 ? new Vector3i(110, 40, 100) : new Vector3i(100, 40, 110);
                    FactionBase b = new FactionBase { Prefab = prefab.Name, Position = new Vector3i(-500, 40, 300), Size = size, Rotation = rotation, GroundY = 43 };
                    Assert.True(b.TryGetGate(out Vector3 gate, out Vector3 outward));
                    Assert.Equal(turns[rotation], outward);
                    Assert.True(b.InCompound(gate) && !b.InCompound(gate + outward), $"{prefab.Name} turned {rotation}: gate at {gate}");
                    Assert.True(prefab.Gate.x > 0f, $"{prefab.Name} has no gate");
                }
            }

            Assert.False(new FactionBase { Prefab = "house_old_01" }.TryGetGate(out _, out _));
        }

        [Fact]
        public void A_contract_squad_gathers_in_front_of_the_gate_out_of_the_sentries_sight_and_inside_the_live_range()
        {
            foreach (BasePrefab prefab in BasePrefab.All)
            {
                for (int rotation = 0; rotation < 4; rotation++)
                {
                    FactionBase b = new FactionBase { Prefab = prefab.Name, Position = new Vector3i(-500, 40, 300), Size = new Vector3i(100, 40, 100), Rotation = rotation, GroundY = 43 };
                    Assert.True(b.TryGetGate(out Vector3 gate, out Vector3 outward));
                    Assert.Equal(outward, (b.Rally - gate).normalized);
                    Assert.False(b.InCompound(b.Rally, 65f));
                    Assert.True(b.DistanceTo(b.Rally) < FactionServer.LiveRange - 50f);
                }
            }
        }

        [Fact]
        public void A_long_war_keeps_strength_in_range_and_allies_at_peace()
        {
            Territory territory = Map(16, 3);
            territory.Assign(NpcFactions);
            for (int i = 0; i < 2000; i++)
            {
                foreach (BaseEvent e in territory.Tick(NpcFactions))
                {
                    Assert.False(e.Captured && e.PreviousOwner != null && !e.Attacker.IsRivalOf(e.PreviousOwner));
                }

                Assert.All(territory.Bases, b => Assert.InRange(b.Strength, 0f, Territory.MaxStrength));
            }
        }

        [Fact]
        public void A_live_base_is_raided_by_a_squad_and_not_by_numbers()
        {
            Territory territory = Map(2);
            territory.RaidChance = 1f;
            territory.Bases[0].Owner = Duke;
            territory.Bases[1].Owner = Whiteriver;
            territory.Bases[1].Live = true;
            BaseEvent raid = Assert.Single(territory.Tick(new[] { Duke, Whiteriver }));
            Assert.True(raid.LiveRaid);
            Assert.Same(territory.Bases[1], raid.Base);
            Assert.Equal(80f, territory.Bases[1].Strength);
        }

        [Fact]
        public void A_base_at_zero_goes_to_the_attacker_and_falls_without_one()
        {
            Territory territory = Map(2);
            FactionBase a = territory.Bases[0], b = territory.Bases[1];
            a.Owner = Duke;
            b.Owner = Whiteriver;
            BaseEvent? taken = territory.AddStrength(b, -100f, Duke);
            Assert.True(taken.Value.Captured);
            Assert.Same(Duke, b.Owner);
            Assert.Equal(Territory.CapturedStrength, b.Strength);

            BaseEvent? fallen = territory.AddStrength(b, -100f);
            Assert.True(fallen.Value.Fell);
            Assert.Null(b.Owner);
        }

        [Fact]
        public void A_broken_faction_takes_nothing_by_force()
        {
            Territory territory = Map(2);
            territory.Bases[0].Owner = territory.Bases[1].Owner = Whiteriver;
            Assert.True(territory.IsBroken(Duke));
            Assert.True(territory.AddStrength(territory.Bases[0], -100f, Duke).Value.Fell);
        }

        [Fact]
        public void Blood_moon_spares_defended_and_live_bases()
        {
            Territory territory = Map(3);
            territory.Bases.ForEach(b => b.Owner = Traders);
            territory.Bases[0].DefendedTonight = true;
            territory.Bases[1].Live = true;
            territory.BloodMoon();
            Assert.Equal(80f, territory.Bases[0].Strength);
            Assert.Equal(80f, territory.Bases[1].Strength);
            Assert.InRange(territory.Bases[2].Strength, 40f, 70f);
        }
    }
}
