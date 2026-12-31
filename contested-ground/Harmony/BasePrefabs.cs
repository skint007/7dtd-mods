using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>A point on a sentry's round. At a tower stop they stand watch for a while.</summary>
    internal readonly struct RoundPoint
    {
        internal readonly Vector3 At;
        internal readonly bool Tower;

        internal RoundPoint(Vector3 at, bool tower)
        {
            At = at;
            Tower = tower;
        }
    }

    /// <summary>
    /// The hand-built base POIs (Prefabs/POIs/cg_base_*). Every placed copy becomes a faction
    /// base. Positions are feet positions in the prefab's own coordinates (as the prefab editor
    /// shows them, before world generation turns the POI).
    /// </summary>
    internal sealed class BasePrefab
    {
        // Each fort's tier and its sentries' round: from tower (T) to tower along the catwalk,
        // through the cells given (W: stair feet and tops, corners). A round that isn't a loop
        // (the watch post's and the truck stop's gates split their walls) is walked to its end and
        // back. The routes were worked out from the prefab files and checked for standing room and
        // a walkable way between each pair of points.
        internal static readonly BasePrefab[] All =
        {
            // The rail yard (Harmony/FortGen/railyard.py, which checks this round): the walk runs on top of the
            // crib wall of ties (feet y 9) on the west, south and north sides, over the gate on the signal gantry,
            // and along the roofs of the freight cars that close the east side, so the round is a loop. The signal
            // box's operating room is level with the walk; the crib tower, the water tower's deck under the tank
            // and the floodlight tower (feet y 12) are three steps up from it. The quartermaster stands at the
            // depot's ticket window.
            // The cook: the old baggage room's kitchen, at the range; the pantry in the far corner.
            new BasePrefab("cg_base_railyard", 5, true, null, D(34, 3, 26),
                T(9, 9, 11), W(13, 9, 10), W(16, 9, 10), W(40, 9, 10), W(53, 9, 10), W(78, 9, 10), W(79, 9, 10), W(83, 12, 10),
                T(87, 12, 12), W(88, 12, 16), W(88, 9, 20), W(88, 9, 40), W(88, 9, 60), W(88, 9, 79), W(88, 12, 83),
                T(87, 12, 87), W(83, 12, 89), W(79, 9, 89), W(16, 9, 89), W(12, 12, 89),
                T(9, 12, 86), W(6, 12, 83), W(6, 9, 79), W(6, 9, 16), W(6, 9, 14))
                .WithGate(41, 52)
                .WithKitchen(D(35, 3, 38), D(36, 3, 35)),
            // The fortified farmstead (Harmony/FortGen/farmstead.py, which checks this round): a plank fighting step
            // (feet y 7) inside the palisade on all four sides, crossing the gate on a bridge, so the round is a
            // loop; each corner blockhouse's deck (feet y 10) is three steps up from it on both sides. The
            // quartermaster stands behind the counter in the farm office.
            // The cook: the farmhouse kitchen: at the range, the pantry in the corner by the sink.
            new BasePrefab("cg_base_farmstead", 2, true, null, D(10, 3, 35),
                T(4, 10, 4), W(7, 10, 4), W(10, 7, 4), W(41, 7, 4), W(44, 10, 4),
                T(47, 10, 4), W(47, 10, 7), W(47, 7, 10), W(47, 7, 41), W(47, 10, 44),
                T(47, 10, 47), W(44, 10, 47), W(41, 7, 47), W(10, 7, 47), W(7, 10, 47),
                T(4, 10, 47), W(4, 10, 44), W(4, 7, 41), W(4, 7, 10), W(4, 10, 7))
                .WithGate(35, 38)
                .WithKitchen(D(20, 3, 40), D(22, 3, 40)),
            // The roadside watch post (Harmony/FortGen/watchpost.py, which checks this round): its rampart walk
            // (feet y 5) runs round three sides, each corner tower's deck (feet y 8) three steps up from it; the
            // south side is split by the gate, so the round goes SE to SW and back. The quartermaster stands
            // behind the shop counter.
            // No kitchen: the cook stands behind the same counter at its far end, the pantry against the wall.
            new BasePrefab("cg_base_watchpost", 1, false, null, D(12, 3, 25),
                T(29, 8, 4), W(30, 8, 7), W(30, 5, 10), W(30, 5, 24), W(30, 8, 27),
                T(29, 8, 29), W(27, 8, 30), W(24, 5, 30), W(10, 5, 30), W(7, 8, 30),
                T(4, 8, 29), W(4, 8, 27), W(4, 5, 24), W(4, 5, 10), W(4, 8, 7),
                T(4, 8, 4))
                .WithGate(16, 18)
                .WithKitchen(D(15, 3, 25), D(17, 3, 25)),
            // The truck stop (Harmony/FortGen/truckstop.py, which checks this round): its wall walk is a tread-plate
            // deck on the containers (feet y 6) along the west, north and east sides; each corner lookout (feet y 9)
            // stands on two stacked containers, three steps up from the walk. The south side is the two trailers
            // and the truck gate, so the round goes SE to SW and back. The quartermaster stands behind the diner
            // counter.
            // The cook: the diner's kitchen: at the ranges, the pantry beside the prep tables.
            new BasePrefab("cg_base_truckstop", 3, false, null, D(27, 3, 46),
                T(53, 9, 4), W(54, 9, 6), W(54, 6, 11), W(54, 6, 48), W(54, 9, 53),
                T(53, 9, 55), W(50, 9, 55), W(45, 6, 55), W(14, 6, 55), W(9, 9, 55),
                T(6, 9, 55), W(5, 9, 53), W(5, 6, 48), W(5, 6, 11), W(5, 9, 6),
                T(6, 9, 4))
                .WithGate(25, 34)
                .WithKitchen(D(27, 3, 49), D(29, 3, 48)),
            // The radio relay station (Harmony/FortGen/relay.py, which checks this round): a concrete wall-top walk
            // (feet y 7) behind the T-walls all the way round, through a guard tower in the middle of each side;
            // each tower's lookout (feet y 11) is four steps up from the walk inside it. The south tower is the
            // gatehouse over the gate, so the round is a loop. The quartermaster stands behind the dispatch
            // counter.
            // The cook: the station's mess: at the range, the pantry in the corner by the fridge.
            new BasePrefab("cg_base_relay", 4, true, null, D(24, 3, 49),
                T(31, 11, 13), W(34, 11, 11), W(29, 7, 11), W(36, 7, 13), W(56, 7, 14), W(56, 7, 33), W(59, 7, 35), W(59, 11, 40),
                T(57, 11, 37), W(59, 11, 40), W(59, 7, 35), W(57, 7, 42), W(57, 7, 61), W(36, 7, 61), W(29, 7, 64), W(34, 11, 64),
                T(31, 11, 62), W(34, 11, 64), W(29, 7, 64), W(27, 7, 61), W(7, 7, 61), W(7, 7, 42), W(4, 7, 35), W(4, 11, 40),
                T(6, 11, 37), W(4, 11, 40), W(4, 7, 35), W(6, 7, 33), W(6, 7, 14), W(27, 7, 13), W(29, 7, 11), W(34, 11, 11))
                .WithGate(29, 34)
                .WithKitchen(D(13, 3, 47), D(13, 3, 51)),
            // Whiteriver's relief station (Harmony/FortGen/relief.py, which checks this round): built for Whiteriver, who
            // start from it when a world has one. The walk runs on top of the HESCO baskets (feet y 5) round the camp,
            // the round on its middle lane (the inner one carries the rail); the two gate towers and the two back
            // corner towers (feet y 8) are three steps up from it. The gate splits the south wall, so the round goes
            // from the west gate tower round to the east one and back. The quartermaster stands behind the issue
            // counter in the command post, the lab three cells behind.
            // The cook: at the field kitchen trailer's serving hatch, the pantry against the trailer.
            new BasePrefab("cg_base_relief", 5, false, "whiteriver", D(35, 3, 37),
                T(41, 8, 11), W(39, 8, 11), W(35, 5, 11), W(5, 5, 11), W(5, 5, 83), W(5, 8, 87),
                T(6, 8, 89), W(8, 8, 90), W(12, 5, 90), W(83, 5, 90), W(87, 8, 90),
                T(89, 8, 89), W(90, 8, 87), W(90, 5, 83), W(90, 5, 11), W(60, 5, 11), W(56, 8, 11),
                T(54, 8, 11))
                .WithGate(44, 51)
                .WithKitchen(D(12, 3, 75), D(14, 3, 75)),
            // The Free Traders' mill market (Harmony/FortGen/mill.py, which checks this round): built for the Free
            // Traders, who start from it when a world has one. The walk runs on top of the lumber packs (feet y 7)
            // behind the sheet wall, on its middle lane, and through the sawmill shed's loft gallery on the north
            // side. The crib lookout west of the gate, the grain elevator's gallery and the grain bin's lid (feet y 10)
            // are three steps up from it; the scale house's watch room east of the gate is level with it, and the
            // walk runs in at its east wall. The gate splits the south wall, so the round goes from the crib lookout
            // round to the scale house and back. The quartermaster stands behind the exchange's counter, the assay
            // room three cells behind.
            // The cook: the tavern kitchen: at the stove, the pantry in the corner beside it.
            new BasePrefab("cg_base_mill", 5, false, "traders", D(48, 3, 56),
                T(40, 10, 9), W(38, 10, 9), W(34, 7, 9), W(5, 7, 9), W(5, 7, 81), W(5, 10, 85),
                T(7, 10, 88), W(10, 10, 90), W(14, 7, 90), W(49, 7, 90), W(81, 7, 90), W(83, 7, 90), W(87, 10, 90),
                T(89, 10, 89), W(90, 10, 87), W(90, 7, 83), W(90, 7, 9), W(61, 7, 9), W(60, 7, 9),
                T(56, 7, 11))
                .WithGate(44, 51)
                .WithKitchen(D(72, 3, 38), D(71, 3, 39)),
            // The Bandits' salvage yard (Harmony/FortGen/scrapyard.py, which checks this round): built for the Bandits,
            // who start from it when a world has one. The walk runs on the scrap-steel bales (feet y 7) behind the
            // crushed-car wall, on its middle lane (the inner one carries the rail), and crosses the gate on a steel
            // bridge, so the round is a loop. The four corner towers (feet y 10) are three steps up from it: the car
            // stack's hut, the baler's cab, the crane's cab and the deck beside the bus on its stilts. The
            // quartermaster stands behind the barred parts counter; every cell three out from it is a wall, the
            // cage's door or the lab's front row, so the scientist is in the lab at every placement.
            // The cook: the cookhouse: at the stove, the pantry between the stove and the fridge.
            new BasePrefab("cg_base_scrapyard", 5, true, "bandits", D(48, 3, 48),
                T(7, 10, 11), W(7, 10, 14), W(7, 7, 18), W(7, 7, 81), W(7, 10, 85),
                T(7, 10, 88), W(10, 10, 88), W(14, 7, 88), W(81, 7, 88), W(85, 10, 88),
                T(87, 10, 87), W(88, 10, 85), W(88, 7, 81), W(88, 7, 18), W(88, 10, 14),
                T(88, 10, 12), W(85, 10, 11), W(81, 7, 11), W(52, 7, 11), W(43, 7, 11), W(14, 7, 11), W(10, 10, 11))
                .WithGate(45, 50)
                .WithKitchen(D(47, 3, 77), D(48, 3, 78)),
            // The Duke's casino: built for the Duke, who starts from it when a world has one. Its wall walk runs round
            // the lot on a deck (feet y 8), each corner tower's deck (feet y 11) up three steps from both walks.
            // The cook: the casino's kitchen: at the ranges, the pantry in the corner by the fridge.
            new BasePrefab("cg_base_casino", 5, true, "duke",
                T(5, 11, 5), W(8, 11, 3), W(12, 8, 3), W(87, 8, 3), W(91, 11, 3),
                T(94, 11, 5), W(96, 11, 8), W(96, 8, 12), W(96, 8, 87), W(96, 11, 91),
                T(94, 11, 94), W(91, 11, 96), W(87, 8, 96), W(12, 8, 96), W(8, 11, 96),
                T(5, 11, 94), W(3, 11, 91), W(3, 8, 87), W(3, 8, 12), W(3, 11, 8))
                .WithGate(46, 53)
                .WithKitchen(D(43, 3, 73), D(46, 3, 74)),
        };

        // Longer straight stretches of walk get points in between, so each walk is a short path.
        private const float MaxHop = 16f;

        internal readonly string Name;
        // 1 to 5. Sets the garrison size, and each faction's region grows from a tier 5 base.
        internal readonly int Tier;
        // The faction this fort was built for (a Faction id), or null. That faction's first base is one of these
        // when the world has one (Territory.Assign).
        internal readonly string Seat;
        // Where the quartermaster stands (prefab-local feet), or null: then the ground-floor spot nearest
        // the middle (NpcSpawner.QuartermasterSpot). The supply chest and the scientist go near it.
        internal readonly Vector3? Desk;
        // Where the cook stands (prefab-local feet) and the pantry's cell beside them, in the fort's kitchen; null
        // in a fort without one: then the cook stands near the desk (Kitchen.CookSpot) and the pantry goes on the
        // nearest free floor out of the way.
        internal Vector3? Cook { get; private set; }
        internal Vector3? Pantry { get; private set; }
        // The middle of the gate's opening, on the prefab's front edge. Raids come at it (Npcs.FindBeforeGate).
        internal Vector3 Gate { get; private set; }
        // Where sentries start, one per tower, in the order they're manned.
        internal readonly Vector3[] Posts;
        // The full round, ending where it starts.
        internal readonly RoundPoint[] Route;

        private BasePrefab(string name, int tier, bool loop, params RoundPoint[] route)
            : this(name, tier, loop, null, null, route)
        {
        }

        private BasePrefab(string name, int tier, bool loop, string seat, params RoundPoint[] route)
            : this(name, tier, loop, seat, null, route)
        {
        }

        private BasePrefab(string name, int tier, bool loop, string seat, Vector3? desk, params RoundPoint[] route)
        {
            Name = name;
            Tier = tier;
            Seat = seat;
            Desk = desk;
            Posts = route.Where(w => w.Tower).Select(w => w.At).ToArray();
            List<RoundPoint> round = route.ToList();
            if (!loop)
            {
                // Back the way it came, without stopping twice at the far end.
                round.AddRange(route.Reverse().Skip(1).Take(route.Length - 2));
            }

            List<RoundPoint> full = new List<RoundPoint>();
            for (int i = 0; i < round.Count; i++)
            {
                RoundPoint a = round[i], b = round[(i + 1) % round.Count];
                full.Add(a);
                Vector3 step = b.At - a.At;
                float length = new Vector2(step.x, step.z).magnitude;
                if (step.y == 0f && length > MaxHop)
                {
                    int parts = Mathf.CeilToInt(length / MaxHop);
                    for (int j = 1; j < parts; j++)
                    {
                        Vector3 p = a.At + step * j / parts;
                        full.Add(new RoundPoint(new Vector3(Mathf.Floor(p.x) + 0.5f, p.y, Mathf.Floor(p.z) + 0.5f), false));
                    }
                }
            }

            Route = full.ToArray();
        }

        private BasePrefab WithKitchen(Vector3 cook, Vector3 pantry)
        {
            Cook = cook;
            Pantry = pantry;
            return this;
        }

        // The cells the gate's opening spans on the south wall, where every fort has its front (its prefab's
        // RotationToFaceNorth is 2), so world generation turns that side to the road.
        private BasePrefab WithGate(int fromX, int toX)
        {
            Gate = new Vector3((fromX + toX + 1) / 2f, 3f, 0f);
            return this;
        }

        // A feet position in the middle of a prefab cell.
        private static Vector3 D(int x, int y, int z) => new Vector3(x + 0.5f, y, z + 0.5f);

        // Tower stop and walk point, by prefab cell: feet in the middle of the cell.
        private static RoundPoint T(int x, int y, int z) => new RoundPoint(new Vector3(x + 0.5f, y, z + 0.5f), true);

        private static RoundPoint W(int x, int y, int z) => new RoundPoint(new Vector3(x + 0.5f, y, z + 0.5f), false);

        internal static BasePrefab Find(string name) => System.Array.Find(All, p => p.Name == name);

        /// <summary>
        /// A prefab-local position in the world, for a copy placed at <paramref name="origin"/>
        /// (its bounding box corner) with <paramref name="size"/> (as placed) and
        /// <paramref name="rotation"/> quarter turns. The game turns a prefab one quarter at a time,
        /// each turn taking (x, z) to (size z - z, x) (Prefab.RotateY, as it moves the prefab's
        /// entities).
        /// </summary>
        internal static Vector3 ToWorld(Vector3 local, Vector3i origin, Vector3i size, int rotation)
        {
            // Size before any turn: odd turns swapped x and z.
            float sx = (rotation & 1) != 0 ? size.z : size.x;
            float sz = (rotation & 1) != 0 ? size.x : size.z;
            float x = local.x, z = local.z;
            for (int i = 0; i < (rotation & 3); i++)
            {
                float turned = sz - z;
                z = x;
                x = turned;
                (sx, sz) = (sz, sx);
            }

            return new Vector3(origin.x + x, origin.y + local.y, origin.z + z);
        }
    }
}
