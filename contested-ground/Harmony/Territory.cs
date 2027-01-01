using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// A faction base: a placed copy of one of the base POIs (<see cref="BasePrefab"/>). Owner is
    /// null while the base has fallen and is open for anyone to take.
    /// </summary>
    internal sealed class FactionBase
    {
        internal int Id;
        // The POI's bounding box as placed, and how many quarter turns world generation gave it.
        internal Vector3i Position;
        internal Vector3i Size;
        internal string Prefab;
        internal int Rotation;
        // Feet height of the fort's ground floor: where the terrain meets the POI.
        internal int GroundY;
        internal Faction Owner;
        internal float Strength;
        // Where the server put the base's supply chest (SupplyChest.cs), once it has.
        internal Vector3i? Chest;
        // Where the server put the cook's pantry (Kitchen.cs), once it has, and what members told the cook.
        internal Vector3i? Pantry;
        internal KitchenState Kitchen = new KitchenState();

        // Set by the server each update: true while a player is close enough to see the base,
        // so its fights happen live instead of as numbers.
        internal bool Live;

        // The faction whose NPC squad is attacking this base right now, if any. If the base
        // drops to 0 strength while they attack, they take it.
        internal Faction RaidingFaction;

        // Whether a player was near the base at any point during the current blood moon.
        internal bool DefendedTonight;

        // When a player was last near the base, in real seconds (Time.time).
        internal float LastPlayerNear = float.NegativeInfinity;

        internal Vector3 Center => new Vector3(Position.x + Size.x / 2f, GroundY, Position.z + Size.z / 2f);

        internal float Radius => Mathf.Max(Size.x, Size.z) / 2f;

        private Vector3[] posts;
        private RoundPoint[] route;

        /// <summary>1 to 5, from the fort it is. See <see cref="BasePrefab.Tier"/>.</summary>
        internal int Tier => BasePrefab.Find(Prefab)?.Tier ?? 1;

        /// <summary>Where sentries start on the watch towers, in the world.</summary>
        internal Vector3[] Posts => posts ??= System.Array.ConvertAll(BasePrefab.Find(Prefab)?.Posts ?? new Vector3[0],
            p => BasePrefab.ToWorld(p, Position, Size, Rotation));

        /// <summary>The sentries' round from tower to tower, in the world.</summary>
        internal RoundPoint[] Route => route ??= System.Array.ConvertAll(BasePrefab.Find(Prefab)?.Route ?? new RoundPoint[0],
            w => new RoundPoint(BasePrefab.ToWorld(w.At, Position, Size, Rotation), w.Tower));

        /// <summary>
        /// Where the gate opens on the fort's front edge, in the world, and which way is out of it (level, 1 long).
        /// False if it isn't one of our forts.
        /// </summary>
        internal bool TryGetGate(out Vector3 gate, out Vector3 outward)
        {
            BasePrefab prefab = BasePrefab.Find(Prefab);
            if (prefab == null)
            {
                gate = outward = Vector3.zero;
                return false;
            }

            gate = BasePrefab.ToWorld(prefab.Gate, Position, Size, Rotation);
            outward = BasePrefab.ToWorld(prefab.Gate + Vector3.back, Position, Size, Rotation) - gate;
            return true;
        }

        /// <summary>
        /// The ground a raid contract's squad gathers around, well out in front of the gate. The
        /// middle of the base if it isn't one of our forts. Its height is the fort's, not the land's there.
        /// </summary>
        internal Vector3 Rally => TryGetGate(out Vector3 gate, out Vector3 outward) ? gate + outward * 85f : Center;

        internal string Label => Owner != null ? $"{Owner.Name} base #{Id}" : $"Fallen base #{Id}";

        internal float DistanceTo(Vector3 pos)
        {
            Vector3 c = Center;
            float dx = c.x - pos.x;
            float dz = c.z - pos.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        internal bool Contains(Vector3 pos, float margin = 0f) => DistanceTo(pos) <= Radius + margin;

        /// <summary>Inside the compound itself, corners included, allowing a margin.</summary>
        internal bool InCompound(Vector3 pos, float margin = 0f)
        {
            Vector3 c = Center;
            return Mathf.Abs(pos.x - c.x) <= Size.x / 2f + margin && Mathf.Abs(pos.z - c.z) <= Size.z / 2f + margin;
        }
    }

    /// <summary>What happened to a base during a war tick or a blood moon.</summary>
    internal readonly struct BaseEvent
    {
        internal readonly FactionBase Base;
        internal readonly Faction Attacker;
        internal readonly Faction PreviousOwner;
        internal readonly bool Captured;
        internal readonly bool Fell;
        // The attacker picked a live base: the server sends a squad instead of rolling dice.
        internal readonly bool LiveRaid;

        internal BaseEvent(FactionBase b, Faction attacker, Faction previousOwner, bool captured, bool fell, bool liveRaid = false)
        {
            Base = b;
            Attacker = attacker;
            PreviousOwner = previousOwner;
            Captured = captured;
            Fell = fell;
            LiveRaid = liveRaid;
        }
    }

    /// <summary>
    /// The numbers side of the war. Pure logic with no game calls apart from vector types, so
    /// the server decides when to run it and what to do with the results.
    ///
    /// Bases near a player are live: they skip this and change hands only through what
    /// actually happens there (guards dying, quests, a player capturing them).
    /// </summary>
    internal sealed class Territory
    {
        internal const float MaxStrength = 100f;
        internal const float CapturedStrength = 30f;

        // Strength each owned base regains per war tick.
        internal float RegenPerTick = 4f;
        // Bases further apart than this never raid each other.
        internal float RaidRange = 2500f;
        // Chance per tick that a base raids its nearest target.
        internal float RaidChance = 0.25f;
        // A broken faction's chance per tick to retake a fallen base, as a share of RaidChance.
        internal float RegroupShare = 0.4f;

        internal readonly List<FactionBase> Bases = new List<FactionBase>();

        // The id the next new base gets. Ids are never reused, so a contract saved against a
        // base that's gone can't point at a new one.
        internal int NextId = 1;
        private readonly System.Random random;

        internal Territory(int seed)
        {
            random = new System.Random(seed);
        }

        internal FactionBase Find(int id) => Bases.Find(b => b.Id == id);

        /// <summary>The base whose area contains the position, allowing a margin, or null.</summary>
        internal FactionBase At(Vector3 pos, float margin = 0f)
        {
            FactionBase best = null;
            float bestDistance = float.MaxValue;
            foreach (FactionBase b in Bases)
            {
                float d = b.DistanceTo(pos);
                if (d <= b.Radius + margin && d < bestDistance)
                {
                    best = b;
                    bestDistance = d;
                }
            }

            return best;
        }

        /// <summary>
        /// Whether a faction has lost every base it held: it's "broken". It keeps its members and
        /// standing, sends no fighters and gives no contracts, and comes back when it holds a base
        /// again. A world with no bases at all breaks nobody.
        /// </summary>
        internal bool IsBroken(Faction faction) => faction != null && Bases.Count > 0 && !Bases.Any(b => b.Owner == faction);

        /// <summary>The nearest base to a position, or null when there are none.</summary>
        internal FactionBase Nearest(Vector3 pos) => Bases.OrderBy(b => b.DistanceTo(pos)).FirstOrDefault();

        /// <summary>
        /// Splits fresh bases between the factions as contiguous regions. Picks one seed base per
        /// faction from the highest tier: each faction's tier 5 base when there are enough, else
        /// the best of the rest, each as far as possible from the seeds already picked. Then the
        /// regions grow from the seeds. Bases are sorted by position first, so the same world
        /// always gets the same split.
        /// </summary>
        internal void Assign(IList<Faction> factions)
        {
            if (Bases.Count == 0)
            {
                return;
            }

            List<FactionBase> sorted = Bases.OrderBy(b => b.Position.x).ThenBy(b => b.Position.z).ToList();
            List<FactionBase> seeds = new List<FactionBase>();
            // A faction with a fort built for it (BasePrefab.Seat, the Duke's casino) starts from one of those. The
            // other seeds spread out from it as usual.
            List<Faction> seated = new List<Faction>();
            foreach (Faction faction in factions)
            {
                FactionBase seat = sorted.FirstOrDefault(b => !seeds.Contains(b) && BasePrefab.Find(b.Prefab)?.Seat == faction.Id);
                if (seat != null)
                {
                    seeds.Add(seat);
                    seated.Add(faction);
                }
            }

            while (seeds.Count < factions.Count && seeds.Count < sorted.Count)
            {
                int tier = sorted.Where(b => !seeds.Contains(b)).Max(b => b.Tier);
                FactionBase next = sorted
                    .Where(b => !seeds.Contains(b) && b.Tier == tier)
                    .OrderByDescending(b => seeds.Count == 0 ? 0f : seeds.Min(s => s.DistanceTo(b.Center)))
                    .First();
                seeds.Add(next);
            }

            // Shuffle which faction gets which of the other seeds, so a faction doesn't always start in the same corner.
            List<Faction> order = seated.Concat(factions.Where(f => !seated.Contains(f)).OrderBy(_ => random.Next())).ToList();
            foreach (FactionBase b in Bases)
            {
                b.Owner = null;
            }

            for (int i = 0; i < seeds.Count; i++)
            {
                seeds[i].Owner = order[i];
            }

            // Grow from the seeds in turns: each faction takes the free base nearest to any base it
            // already holds. Regions stay contiguous and counts differ by at most one.
            // The turns go round in a shuffled order too, so a seated faction doesn't always pick first.
            List<Faction> turns = order.Take(seeds.Count).OrderBy(_ => random.Next()).ToList();
            while (Bases.Any(b => b.Owner == null))
            {
                foreach (Faction faction in turns)
                {
                    List<FactionBase> owned = Bases.Where(b => b.Owner == faction).ToList();
                    FactionBase next = sorted
                        .Where(b => b.Owner == null)
                        .OrderBy(b => owned.Min(o => o.DistanceTo(b.Center)))
                        .FirstOrDefault();
                    if (next == null)
                    {
                        break;
                    }

                    next.Owner = faction;
                }
            }

            foreach (FactionBase b in Bases)
            {
                b.Strength = MaxStrength * 0.6f + random.Next(0, 40);
            }
        }

        /// <summary>
        /// One round of the distant war. Owned bases regain some strength, then each may raid the
        /// nearest base held by a rival or left fallen. A raid on a live base is returned as a
        /// LiveRaid event for the server to play out with NPCs. Live bases don't regain strength
        /// or raid here. Then each broken faction may gather its scattered people and retake a
        /// fallen base nobody is near. Returns captures and live raids; losses that don't capture
        /// aren't reported.
        /// </summary>
        internal List<BaseEvent> Tick(IList<Faction> factions)
        {
            // Only factions already broken coming in regroup, so one that loses its last base
            // this round is broken for a while, and told so, before it can come back. Player
            // factions only come back by a member's claim: they have nobody scattered to gather.
            List<Faction> broken = factions.Where(f => IsBroken(f) && !f.PlayerMade).ToList();
            List<BaseEvent> events = new List<BaseEvent>();
            foreach (FactionBase b in Bases.Where(b => b.Owner != null && !b.Live))
            {
                b.Strength = Mathf.Min(MaxStrength, b.Strength + RegenPerTick);
            }

            foreach (FactionBase attacker in Bases.OrderBy(_ => random.Next()).ToList())
            {
                if (attacker.Owner == null || attacker.Live || attacker.Strength < 40f || random.NextDouble() >= RaidChance)
                {
                    continue;
                }

                // A fallen base near a player is left to players to claim, so raids look past it.
                FactionBase target = Bases
                    .Where(t => t != attacker && (t.Owner == null ? !t.Live : attacker.Owner.IsRivalOf(t.Owner)))
                    .Where(t => t.DistanceTo(attacker.Center) <= RaidRange)
                    .OrderBy(t => t.DistanceTo(attacker.Center))
                    .FirstOrDefault();
                if (target == null)
                {
                    continue;
                }

                if (target.Live)
                {
                    events.Add(new BaseEvent(target, attacker.Owner, target.Owner, captured: false, fell: false, liveRaid: true));
                    continue;
                }

                // The raid costs the attacker a little and the defender more, scaled by how much
                // stronger the attacker is.
                float damage = (10f + (float)random.NextDouble() * 20f) * Mathf.Clamp(attacker.Strength / Mathf.Max(20f, target.Strength), 0.5f, 2f);
                attacker.Strength = Mathf.Max(0f, attacker.Strength - damage * 0.3f);
                Faction previous = target.Owner;
                target.Strength -= damage;
                if (target.Strength <= 0f)
                {
                    target.Owner = attacker.Owner;
                    target.Strength = CapturedStrength;
                    events.Add(new BaseEvent(target, attacker.Owner, previous, captured: true, fell: false));
                }
            }

            // With no base to raid from, a broken faction's only way back is a base nobody holds.
            foreach (Faction faction in broken.OrderBy(_ => random.Next()).ToList())
            {
                if (random.NextDouble() >= RaidChance * RegroupShare)
                {
                    continue;
                }

                FactionBase target = Bases.Where(t => t.Owner == null && !t.Live).OrderBy(_ => random.Next()).FirstOrDefault();
                if (target != null)
                {
                    events.Add(Capture(target, faction));
                }
            }

            return events;
        }

        /// <summary>
        /// Blood moon losses for bases nobody defended during the night. Each loses 10 to 40
        /// strength, and a base that drops to 0 falls and is open for anyone to take.
        /// </summary>
        internal List<BaseEvent> BloodMoon()
        {
            List<BaseEvent> events = new List<BaseEvent>();
            foreach (FactionBase b in Bases.Where(b => b.Owner != null && !b.Live && !b.DefendedTonight))
            {
                b.Strength -= 10f + random.Next(0, 31);
                if (b.Strength <= 0f)
                {
                    events.Add(Fall(b));
                }
            }

            return events;
        }

        /// <summary>
        /// Changes a base's strength. When an owned base hits 0 it goes to the attacking faction:
        /// <paramref name="attacker"/> if given, else the faction raiding it. With neither, it falls.
        /// A broken faction takes nothing this way: its stragglers, its members, and contracts it
        /// gave can bring a base down, but it only comes back by a claim or the war tick.
        /// </summary>
        internal BaseEvent? AddStrength(FactionBase b, float amount, Faction attacker = null)
        {
            if (b.Owner == null)
            {
                return null;
            }

            b.Strength = Mathf.Clamp(b.Strength + amount, 0f, MaxStrength);
            if (b.Strength > 0f)
            {
                return null;
            }

            // A raid still on the books against a base an ally of the raiders took since doesn't count.
            Faction raider = b.RaidingFaction != null && !b.RaidingFaction.IsAllyOf(b.Owner) && !IsBroken(b.RaidingFaction) ? b.RaidingFaction : null;
            Faction taker = attacker != null && attacker != b.Owner && !IsBroken(attacker) ? attacker : raider;
            return taker != null && taker != b.Owner ? Capture(b, taker) : Fall(b);
        }

        /// <summary>Gives a base to a faction, as when a member captures it.</summary>
        internal BaseEvent Capture(FactionBase b, Faction faction)
        {
            Faction previous = b.Owner;
            b.Owner = faction;
            b.Strength = CapturedStrength;
            return new BaseEvent(b, faction, previous, captured: true, fell: false);
        }

        private static BaseEvent Fall(FactionBase b)
        {
            Faction previous = b.Owner;
            b.Owner = null;
            b.Strength = 0f;
            return new BaseEvent(b, null, previous, captured: false, fell: true);
        }
    }
}
