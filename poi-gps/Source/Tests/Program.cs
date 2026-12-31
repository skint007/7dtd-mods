using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PoiGps;

/// <summary>Checks the rotation of POIs, the walking rules and how a way joins a maker's route. Exits with 1 when something is off.</summary>
internal static class Program
{
    private static int failed, passed;

    private static int Main()
    {
        Rotation();
        Files();
        Shapes();
        Walking();
        Doors();
        Joining();
        MissedSwitch();
        Wires();
        UnknownEnd();
        Progress();
        Following();
        Watching();
        PrefabTriggers();
        Console.WriteLine($"{passed} checks passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    private static void Check(bool ok, string what)
    {
        if (ok)
        {
            passed++;
        }
        else
        {
            failed++;
            Console.WriteLine("FAILED: " + what);
        }
    }

    // ---- where a placed POI's cells are ------------------------------------------------------------

    // Prefab.offsetToCoordRotated in the game (V3.5): where the block at an offset of the file ends up, with
    // the size as it is after the turn. The mod's transform has to agree with this for every cell.
    private static (int X, int Y, int Z) Game(int offset, int rotation, int sizeX, int sizeY, int sizeZ)
    {
        int across = rotation % 2 == 0 ? sizeX : sizeZ;
        int slab = offset / (across * sizeY), rest = offset % (across * sizeY);
        int y = rest / across, along = rest % across;
        return rotation switch
        {
            0 => (along, y, slab),
            1 => (sizeX - 1 - slab, y, along),
            2 => (sizeX - 1 - along, y, sizeZ - 1 - slab),
            _ => (slab, y, sizeZ - 1 - along),
        };
    }

    private static void Rotation()
    {
        const int X = 7, Y = 3, Z = 4;
        for (int rotation = 0; rotation < 4; rotation++)
        {
            int sizeX = rotation % 2 == 0 ? X : Z, sizeZ = rotation % 2 == 0 ? Z : X;
            var frame = new PoiFrame(100, 50, -200, sizeX, Y, sizeZ, rotation);
            bool same = true, back = true;
            for (int offset = 0; offset < X * Y * Z; offset++)
            {
                int x = offset % X, y = offset / X % Y, z = offset / (X * Y);
                frame.ToWorld(x, y, z, out int wx, out int wy, out int wz);
                same &= (wx - 100, wy - 50, wz + 200) == Game(offset, rotation, sizeX, Y, sizeZ);
                frame.ToLocal(wx, wy, wz, out int lx, out int ly, out int lz);
                back &= (lx, ly, lz) == (x, y, z);
            }

            Check(same, $"rotation {rotation} puts blocks where the game does");
            Check(back, $"rotation {rotation} and back");
        }
    }

    private static void Files()
    {
        List<int[]> route = RouteFile.Parse(new[] { "# comment", "", "3,4,5", " 6, 7 ,8 " }, 10, 10, 10);
        Check(route.Count == 2 && route[1].SequenceEqual(new[] { 6, 7, 8 }), "route file");
        Check(Refused("0,0,0", "nonsense"), "a route line that isn't a point");
        Check(Refused("0,0,0", "-2147483648,0,0"), "a route point far below zero");
        Check(Refused("0,0,0", "3,3,10"), "a route point outside the prefab");
        Check(Refused("0,0,0"), "a route of one point");
    }

    private static bool Refused(params string[] lines)
    {
        try
        {
            RouteFile.Parse(lines, 10, 10, 10);
            return false;
        }
        catch (FormatException)
        {
            return true;
        }
    }

    // ---- block shapes ------------------------------------------------------------------------------

    private static BlockShapeInfo Block(string name, float health, BlockTraits traits, float x0, float y0, float z0, float x1, float y1, float z1)
    {
        var voxels = new Voxels(new List<int[]> { new[] { 0, 0, 0 } });
        voxels.Box(new[] { (x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2 }, new[] { (x1 - x0) / 2, 0, 0 }, new[] { 0, (y1 - y0) / 2, 0 }, new[] { 0, 0, (z1 - z0) / 2 });
        return new BlockShapeInfo { Name = name, Health = health, Traits = traits, Cells = voxels.ToCells() };
    }

    private static readonly BlockShapeInfo Cube = Block("cube", 5000, BlockTraits.None, 0, 0, 0, 1, 1, 1);
    private static readonly BlockShapeInfo Crate = Block("crate", 100, BlockTraits.None, 0, 0, 0, 1, 1, 1);
    private static readonly BlockShapeInfo Slab = Block("slab", 5000, BlockTraits.None, 0, 0.5f, 0, 1, 1, 1);
    private static readonly BlockShapeInfo Plate = Block("plate", 5000, BlockTraits.None, 0, 0, 0, 1, 0.05f, 1);
    private static readonly BlockShapeInfo Rail = Block("rail", 1000, BlockTraits.None, 0, 0, 0, 1, 1, 0.05f);
    private static readonly BlockShapeInfo Door = Block("door", 1000, BlockTraits.Door, 0, 0, 0.4f, 1, 1, 0.6f);
    private static readonly BlockShapeInfo Hatch = Block("trap", 100, BlockTraits.FalseFloor, 0, 0, 0, 1, 1, 1);
    private static readonly BlockShapeInfo Ladder = Block("ladder", 500, BlockTraits.Ladder, 0, 0, 0.9f, 1, 1, 1);
    private static readonly BlockShapeInfo Switch = Block("switch", 7000, BlockTraits.None, 0, 0.4f, 0.9f, 1, 0.6f, 1);

    private static void Shapes()
    {
        CellShape cube = Cube.Cells[0], plate = Plate.Cells[0], rail = Rail.Cells[0];
        Check(cube.MiddleBits == 0xFF && cube.EastBits == 0xFF && cube.SouthBits == 0xFF, "a cube fills its cell");
        Check(plate.MiddleBits == 1 && plate.WestBits == 1, "a plate lies on the bottom");
        Check(rail.MiddleBits == 0 && rail.NorthBits == 0 && rail.SouthBits == 0xFF, "a rail is on one side only");
    }

    // ---- little worlds: one string per layer from the bottom, rows separated by / from north to south -------

    private static PoiGrid World(params string[] layers)
    {
        string[] first = layers[0].Split('/');
        var grid = new PoiGrid(first[0].Length, layers.Length + 4, first.Length);
        for (int y = 0; y < layers.Length; y++)
        {
            string[] rows = layers[y].Split('/');
            for (int r = 0; r < rows.Length; r++)
            {
                for (int x = 0; x < rows[r].Length; x++)
                {
                    int z = rows.Length - 1 - r;
                    BlockShapeInfo block = rows[r][x] switch
                    {
                        '#' => Cube, 'c' => Crate, '^' => Slab, '_' => Plate, '-' => Rail, 'D' => Door, 'K' => Door, 'F' => Hatch, 'H' => Ladder, 's' => Switch,
                        _ => null,
                    };
                    if (block != null)
                    {
                        grid.Put(x, y, z, block);
                        if (rows[r][x] == 'K')
                        {
                            grid.Locked.Add(grid.Index(x, y, z));
                        }
                    }
                }
            }
        }

        return grid;
    }

    private static (GuideResult Result, List<Step> Way, Guide Guide) Go(PoiGrid grid, (int X, int Y, int Z) from, (int X, int Y, int Z) to)
    {
        // Straight to one cell: a route of a single point is the plainest way to ask.
        var guide = new Guide(grid);
        GuideResult result = guide.AlongRoute(grid.Index(from.X, from.Y, from.Z), new List<int> { grid.Index(to.X, to.Y, to.Z) }, -1);
        return (result, guide.Way, guide);
    }

    private static bool Passes(PoiGrid grid, List<Step> way, int x, int y, int z) => way.Exists(s => s.Cell == grid.Index(x, y, z));

    private static void Walking()
    {
        PoiGrid flat = World("#########", ".........", ".........");
        Check(Go(flat, (0, 1, 0), (8, 1, 0)).Way.Count == 9, "a walk across a floor");

        PoiGrid step = World("#########", "....#####", ".........", ".........");
        Check(Go(step, (0, 1, 0), (8, 2, 0)).Way.Count == 9, "up a block");

        PoiGrid wall = World("#########", "....#....", "....#....", "....#....", "....#....", "....#....", "....#....");
        Check(Go(wall, (0, 1, 0), (8, 1, 0)).Result == GuideResult.NoWay, "not over or through a sound wall");

        PoiGrid low = World("#########", ".........", "...^^^...", "...###...", "...###...");
        var crawl = Go(low, (0, 1, 0), (8, 1, 0));
        Check(crawl.Way.Count == 9, "crouched under a ceiling one and a half blocks up");
        PoiGrid lower = World("#########", ".........", "...###...", "...###...", "...###...", "...###...");
        Check(Go(lower, (0, 1, 0), (8, 1, 0)).Result == GuideResult.NoWay, "not through a gap one block high");

        PoiGrid ledge = World("#########", "####.....", "####.....", "####.....", "####.....", ".........", ".........");
        var down = Go(ledge, (0, 5, 0), (8, 1, 0));
        Check(down.Result == GuideResult.Found && down.Way.Exists(s => s.Kind == StepKind.Drop), "a drop of four");
        Check(Go(ledge, (8, 1, 0), (0, 5, 0)).Result == GuideResult.NoWay, "but not back up");

        PoiGrid ladder = World("#########", "####H....", "####H....", "####H....", "####H....", "....H....", ".........");
        var up = Go(ladder, (8, 1, 0), (0, 5, 0));
        Check(up.Result == GuideResult.Found && up.Way.Count(s => s.Kind == StepKind.Climb) >= 4, "up a ladder");

        // Nothing under the gap for ten blocks, so there's no going down and up again.
        string[] chasm = Enumerable.Repeat(".........", 12).ToArray();
        chasm[9] = "####.####";
        var leap = Go(World(chasm), (0, 10, 0), (8, 10, 0));
        Check(leap.Result == GuideResult.Found && leap.Way.Exists(s => s.Kind == StepKind.Leap), "over a gap in a floor");

        PoiGrid trap = World("#########", ".........", ".........", "####F####", ".........", ".........");
        var fall = Go(trap, (0, 4, 0), (8, 1, 0));
        Check(fall.Result == GuideResult.Found && !fall.Way.Exists(s => s.Smash != null), "down through a false floor");
        Check(Go(trap, (0, 4, 0), (8, 4, 0)).Result == GuideResult.NoWay, "nobody walks over one");
    }

    private static void Doors()
    {
        PoiGrid door = World("#########", "....D....", "....D....", "....#....", "....#....", "....#....", "....#....");
        var open = Go(door, (0, 1, 0), (8, 1, 0));
        Check(open.Result == GuideResult.Found && !open.Way.Exists(s => s.Smash != null), "through a closed door");

        PoiGrid crate = World("#########", "....c....", "....c....", "....#....", "....#....", "....#....", "....#....");
        var smash = Go(crate, (0, 1, 0), (8, 1, 0));
        Check(smash.Way.SelectMany(s => s.Smash ?? Array.Empty<int>()).Distinct().Count() == 2, "both crates in the way are marked");

        // A corridor with a locked door, and the switch for it down a side passage.
        string[] rooms = { "###########/###########/###########", "s...#######/....K....../###########", "....#######/....K....../###########", "###########/###########/###########" };
        PoiGrid keyed = World(rooms);
        int lower = keyed.Index(4, 1, 1), upper = keyed.Index(4, 2, 1), source = keyed.Index(0, 1, 2);
        Opens(keyed, source, lower);
        Opens(keyed, source, upper);
        var guide = new Guide(keyed);
        GuideResult result = guide.ToStash(keyed.Index(3, 1, 1), new List<int> { keyed.Index(10, 1, 1) });
        Check(result == GuideResult.Found && !guide.Way.Exists(s => s.Smash != null) && guide.Way.Exists(s => s.Cell == keyed.Index(1, 1, 1) || s.Cell == keyed.Index(1, 1, 2) || s.Cell == keyed.Index(2, 1, 2)),
            "by the switch first when a door is locked");
        Check(Uses(guide, source) == 1, "and the switch is marked, once");
        var near = new Guide(keyed);
        Check(near.ToStash(keyed.Index(3, 1, 1), new List<int> { keyed.Index(5, 1, 1) }) != GuideResult.Arrived, "not arrived while a locked door is ahead");
        PoiGrid shut = World("######", "..D...", "..D...", "######");
        Check(new Guide(shut).ToStash(0 + shut.Index(0, 1, 0), new List<int> { shut.Index(5, 1, 0) }) == GuideResult.Found, "nor in front of a closed one");
        var arrived = new Guide(keyed);
        Check(arrived.ToStash(keyed.Index(8, 1, 1), new List<int> { keyed.Index(10, 1, 1) }) == GuideResult.Arrived, "arrived in the loot room");
        LockedShortCut();
    }

    // The loot is right behind a locked door, and a long way round leads there too.
    private static void LockedShortCut()
    {
        const int Long = 200;
        string solid = new string('#', Long), hall = new string('.', Long), wall = "." + new string('#', Long - 2) + ".";
        // Two halls side by side, joined at the far end only. The near end has the locked door, or a wall, between them.
        PoiGrid Halls(char near, char far)
        {
            string between = near + wall.Substring(1, Long - 2) + far, floor = solid + "/" + solid + "/" + solid, rooms = hall + "/" + between + "/" + hall;
            return World(floor, rooms, rooms, floor);
        }

        (GuideResult Result, Guide Guide) Plan(PoiGrid grid)
        {
            var guide = new Guide(grid);
            return (guide.ToStash(grid.Index(0, 1, 0), new List<int> { grid.Index(0, 1, 2) }), guide);
        }

        PoiGrid open = Halls('K', '.');
        var (result, round) = Plan(open);
        Check(result == GuideResult.Found && round.Way.Count > 2 * Long - 10 && !round.ThroughLock && !round.Way.Exists(s => s.Smash != null), "the long way round, not through the locked door");

        PoiGrid blocked = Halls('K', '#');
        var (forced, through) = Plan(blocked);
        Check(forced == GuideResult.Found && through.ThroughLock, "through the locked door when there is no other way, and it says so");

        PoiGrid crates = Halls('K', 'c');
        Check(!Plan(crates).Guide.ThroughLock, "past crates rather than through the locked door");

        PoiGrid cracked = Halls('K', '#');
        cracked.Damage[cracked.Index(0, 1, 1)] = cracked.Damage[cracked.Index(0, 2, 1)] = 950;
        var (broken, smashed) = Plan(cracked);
        Check(broken == GuideResult.Found && !smashed.ThroughLock && smashed.Way.Exists(s => s.Smash != null), "a locked door that is nearly broken is there to be smashed");
    }

    // ---- joining a route ---------------------------------------------------------------------------

    private static void Joining()
    {
        // A corridor that doubles back: east along the south side, round the end, west along the north side to
        // the loot room. The wall between the two is one block thick.
        const string Floor = "############/############/############", Halls = "............/###########./............", Roof = "############/############/############";
        PoiGrid grid = World(Floor, Halls, Halls, Halls, Roof);
        var route = new List<int[]> { new[] { 0, 1, 0 }, new[] { 4, 1, 0 }, new[] { 8, 1, 0 }, new[] { 11, 1, 1 }, new[] { 8, 1, 2 }, new[] { 4, 1, 2 }, new[] { 0, 1, 2 } };
        List<int> cells = route.ConvertAll(c => grid.Index(c[0], c[1], c[2]));

        var start = new Guide(grid);
        Check(start.AlongRoute(cells[0], cells, -1) == GuideResult.Found && start.JoinedAt == 0, "joins at the start from the entrance");
        Check(start.Way[^1].Cell == cells[6] && start.Complete && !start.Way.Exists(s => s.Smash != null), "and goes on to the end");

        var across = new Guide(grid);
        across.AlongRoute(grid.Index(4, 1, 0), cells, 1);
        Check(across.JoinedAt == 1 && Passes(grid, across.Way, 11, 1, 1), "round the end, not through the wall to the part behind it");

        var part = new Guide(grid);
        part.AlongRoute(cells[0], cells, -1, 6f);
        Check(!part.Complete && part.Way.Count >= 7 && part.Way.Count < 20, "only as much of the way as asked for");

        // A one-way drop on the route: standing below it, the part above is out of reach, so the way starts below.
        PoiGrid cliff = World("##########", "#####.....", "#####.....", "#####.....", "..........", "..........");
        var over = new List<int> { cliff.Index(0, 4, 0), cliff.Index(4, 4, 0), cliff.Index(5, 1, 0), cliff.Index(9, 1, 0) };
        var top = new Guide(cliff);
        Check(top.AlongRoute(over[0], over, -1) == GuideResult.Found && top.Way.Exists(s => s.Kind == StepKind.Drop), "a drop on the route");
        var below = new Guide(cliff);
        Check(below.AlongRoute(cliff.Index(6, 1, 0), over, 1) == GuideResult.Found && below.JoinedAt >= 2, "joins ahead of the furthest point after a fall");

        // Same place, but one who never set foot in it: still ahead, since nothing before it can be reached.
        var fresh = new Guide(cliff);
        Check(fresh.AlongRoute(cliff.Index(9, 1, 0), over, -1) == GuideResult.Arrived || fresh.JoinedAt >= 2, "at the end of the route");
    }

    // A hall with a switch at the west end, a locked door in the middle and the loot in the east. The wall over
    // the door goes up to the roof, and the walls are too tough to smash.
    private static PoiGrid Hall(out int door, out int control, bool pit)
    {
        PoiGrid grid = pit
            ? World("##############", "#####...#.....", "#####...#.....", "#####...K.....", "s.......K.....", "........#.....", "##############")
            : World("##############", "s.......K.....", "........K.....", "##############");
        int y = pit ? 3 : 1;
        door = grid.Index(8, y, 0);
        control = grid.Index(0, pit ? 4 : 1, 0);
        Opens(grid, control, door);
        Opens(grid, control, grid.Index(8, y + 1, 0));
        return grid;
    }

    private static void MissedSwitch()
    {
        PoiGrid hall = Hall(out int door, out int control, false);
        var route = new List<int> { hall.Index(1, 1, 0), hall.Index(5, 1, 0), hall.Index(12, 1, 0) };
        var past = new Guide(hall);
        GuideResult result = past.AlongRoute(route[0], route, -1);
        Check(result == GuideResult.Found && !past.Way.Exists(s => s.Smash != null) && Uses(past, control) == 1, "a route by the switch goes through its door, and marks the switch");

        // The route doesn't name the switch's place, and joins beyond it: the way goes back for it by itself.
        var missed = new Guide(hall);
        result = missed.AlongRoute(hall.Index(6, 1, 0), new List<int> { hall.Index(5, 1, 0), hall.Index(12, 1, 0) }, 0);
        Check(result == GuideResult.Found && Uses(missed, control) == 1 && !missed.Way.Exists(s => s.Smash != null), "goes back for a switch the route has missed");

        // Fallen into a pit past the switch: no way back up, so the door has to be broken, and says so.
        PoiGrid deep = Hall(out door, out control, true);
        var fallen = new Guide(deep);
        result = fallen.AlongRoute(deep.Index(6, 1, 0), new List<int> { deep.Index(1, 4, 0), deep.Index(4, 4, 0), deep.Index(12, 1, 0) }, 1);
        Check(result != GuideResult.Found || fallen.Way.Exists(s => s.Smash != null), "never through a locked door unmarked");
        Check(!fallen.Way.Exists(s => s.Use != null), "nor marked with a switch out of reach");
    }

    private static void Opens(PoiGrid grid, int control, int door) => grid.OpenedBy[door] = new List<int[]> { new[] { control } };

    private static int Uses(Guide guide, int control) => guide.Way.Sum(s => s.Use?.Count(u => u == control) ?? 0);

    // ---- which control opens what -------------------------------------------------------------------

    private static PrefabFile.Trigger Wire(int x, byte[] fires, byte[] firedBy, bool any = false) =>
        new PrefabFile.Trigger { Cell = new[] { x, 1, 0 }, Fires = fires, FiredBy = firedBy, AnyWillDo = any };

    private static readonly byte[] None = new byte[0];

    // Three switches at 0, 2 and 4, a door at 8 and a lamp at 6.
    private static PoiGrid Wired(bool any, Dictionary<int, ControlState> states, params PrefabFile.Trigger[] more)
    {
        PoiGrid grid = World("############", "........K...", "........K...", "############");
        var triggers = new List<PrefabFile.Trigger>
        {
            Wire(0, new byte[] { 1 }, None), Wire(2, new byte[] { 2 }, None), Wire(4, new byte[] { 3 }, None),
            Wire(8, None, new byte[] { 1, 2, 3 }, any), Wire(6, None, new byte[] { 1 }),
        };
        triggers.AddRange(more);
        var live = states.ToDictionary(s => grid.Index(s.Key, 1, 0), s => s.Value);
        Wiring.Connect(grid, triggers, live, c => grid.Index(c[0], c[1], c[2]));
        // The door's upper half is a block of its own in this little world.
        if (grid.OpenedBy.TryGetValue(grid.Index(8, 1, 0), out List<int[]> needs))
        {
            grid.OpenedBy[grid.Index(8, 2, 0)] = needs;
        }

        return grid;
    }

    private static Dictionary<int, ControlState> All(ControlState first = ControlState.Ready) =>
        new Dictionary<int, ControlState> { [0] = first, [2] = ControlState.Ready, [4] = ControlState.Ready };

    private static void Wires()
    {
        PoiGrid grid = Wired(false, All());
        int door = grid.Index(8, 1, 0);
        Check(grid.OpenedBy[door].Count == 3 && !grid.OpenedBy.ContainsKey(grid.Index(6, 1, 0)), "a door that listens to three channels needs all three, and a lamp isn't a door");
        var guide = new Guide(grid);
        GuideResult result = guide.ToStash(grid.Index(5, 1, 0), new List<int> { grid.Index(11, 1, 0) });
        Check(result == GuideResult.Found && !guide.Way.Exists(s => s.Smash != null) && new[] { 0, 2, 4 }.All(x => Uses(guide, grid.Index(x, 1, 0)) == 1), "all three are used on the way, each marked");

        Check(Wired(true, All()).OpenedBy[door].Count == 1, "any one will do where the door says so");
        Check(Wired(false, All(ControlState.On)).OpenedBy[door].Count == 2, "a switch that has been used is done");
        Check(!Wired(true, All(ControlState.On)).OpenedBy.ContainsKey(door), "one used is enough where any will do");

        Dictionary<int, ControlState> gone = All();
        gone.Remove(2);
        PoiGrid broken = Wired(false, gone);
        Check(!broken.OpenedBy.ContainsKey(door), "a switch that is gone opens nothing");
        var force = new Guide(broken);
        result = force.ToStash(broken.Index(5, 1, 0), new List<int> { broken.Index(11, 1, 0) });
        Check(result == GuideResult.Found && force.Way.Exists(s => s.Smash != null) && !force.Way.Exists(s => s.Use != null), "its door has to be broken, and no switch is marked");

        // The first switch is dead until one at 1 is used, then either of two on the same channel will do.
        Dictionary<int, ControlState> chained = All(ControlState.Unpowered);
        PoiGrid dead = Wired(false, chained);
        Check(!dead.OpenedBy.ContainsKey(door), "a dead switch nothing brings to life");
        chained[1] = ControlState.Ready;
        PoiGrid live = World("############", "........K...", "........K...", "############");
        Wiring.Connect(live, new List<PrefabFile.Trigger> { Wire(1, new byte[] { 9 }, None), Wire(4, new byte[] { 1 }, new byte[] { 9 }), Wire(8, None, new byte[] { 1 }) },
            new Dictionary<int, ControlState> { [live.Index(1, 1, 0)] = ControlState.Ready, [live.Index(4, 1, 0)] = ControlState.Unpowered }, c => live.Index(c[0], c[1], c[2]));
        live.OpenedBy[live.Index(8, 2, 0)] = live.OpenedBy[door];
        var chain = new Guide(live);
        result = chain.ToStash(live.Index(6, 1, 0), new List<int> { live.Index(11, 1, 0) });
        Check(result == GuideResult.Found && Uses(chain, live.Index(1, 1, 0)) == 1 && Uses(chain, live.Index(4, 1, 0)) == 1, "a switch that needs another one first");

        // Both in reach of one spot: neither marker may push out the other.
        PoiGrid pair = World("######", "..K...", "..K...", "######");
        int lower = pair.Index(2, 1, 0);
        pair.OpenedBy[lower] = pair.OpenedBy[pair.Index(2, 2, 0)] = new List<int[]> { new[] { pair.Index(0, 1, 0) }, new[] { pair.Index(0, 2, 0) } };
        var both = new Guide(pair);
        result = both.ToStash(pair.Index(0, 1, 0), new List<int> { pair.Index(5, 1, 0) });
        Check(result == GuideResult.Found && both.Way.Exists(s => s.Use?.Length == 2), "two switches used from the same spot are both marked");
    }

    private static void Watching()
    {
        var watch = new ProgressWatch();
        Check(!watch.StillOn(0, 0), "nothing is watched before the first press");
        watch.Pressed(100);
        Check(watch.StillOn(101, 0) && watch.StillOn(300, 10), "watched in and right next to the building");
        Check(!watch.StillOn(301, 40) && !watch.StillOn(302, 0), "over for good once the player has left");
        watch.Pressed(400);
        Check(watch.StillOn(690, 0) && !watch.StillOn(701, 0), "or some minutes after the last press");
    }

    private static void UnknownEnd()
    {
        PoiGrid grid = World("##########", "..........", "..........");
        int start = grid.Index(0, 1, 0);
        var near = new Guide(grid);
        Check(near.AlongRoute(start, new List<int> { start, grid.Index(3, 1, 0), -1 }, -1) == GuideResult.Found && !near.Complete, "a route whose end isn't loaded is shown as far as it goes");
        var only = new Guide(grid);
        Check(only.AlongRoute(start, new List<int> { start, -1 }, -1) == GuideResult.NoWay, "and the entrance is never the loot room");
        // The end is known, but in a part of the world that isn't loaded, right beside floor that is.
        var gone = new BlockShapeInfo { Name = "not loaded", Traits = BlockTraits.Unbreakable | BlockTraits.NotLoaded, Cells = Cube.Cells };
        PoiGrid half = World("##########", "..........", "..........");
        for (int y = 0; y < half.SizeY; y++)
        {
            half.Put(6, y, 0, gone);
        }

        int beside = half.Index(5, 1, 0), end = half.Index(6, 1, 0);
        var edge = new Guide(half);
        Check(edge.AlongRoute(beside, new List<int> { half.Index(0, 1, 0), beside, end }, 1) == GuideResult.NoWay, "the floor beside an unloaded end isn't the end");
        Check(new Guide(half).ToStash(beside, new List<int> { end }) == GuideResult.NoWay, "nor beside an unloaded stash");
        var whole = new Guide(grid);
        Check(whole.AlongRoute(start, new List<int> { start, grid.Index(9, 1, 0) }, -1) == GuideResult.Found && whole.Complete, "one that is loaded is whole");
    }

    private static void Following()
    {
        var follower = new Follower();
        follower.Asked(0, 0, 0);
        follower.Shown(false);
        int asked = 0;
        for (float time = 0; time < 12; time += 0.02f)
        {
            asked += follower.Step(time, 0.1f, 0, 0, 5, 0.2f, 36, false) == Follower.Next.Keep ? 0 : 1;
            asked += follower.Step(time, 0.1f, 0, 0, 5, 5, 36, false) == Follower.Next.Keep ? 0 : 1;
        }

        Check(asked == 0, "standing still asks for nothing, however short the line");
        Check(follower.Step(20, 7, 0, 0, 5, 0.2f, 36, false) == Follower.Next.Replan, "walking on along part of a way asks for more");
        follower.Asked(7, 0, 0);
        follower.Shown(true);
        Check(follower.Step(21, 12, 0, 0, 5, 5, 36, false) == Follower.Next.Keep && follower.Step(22, 12, 0, 0, 5, 5, 36, false) == Follower.Next.Replan, "leaving the line for a while asks again");
        follower.Shown(true);
        Check(follower.Step(23, 12, 0, 0, 1, 0.5f, 36, true) == Follower.Next.Keep, "not there while something is in the way");
        Check(follower.Step(24, 12, 0, 0, 1, 0.5f, 36, false) == Follower.Next.Arrived, "arrived at the end of the line");
        Check(follower.Step(25, 12, 0, 0, 1, 0.5f, 36, false) == Follower.Next.Keep, "said once");
        follower.Shown(false);
        Check(follower.Step(26, 12, 0, 0, 0, 0, 36, false) != Follower.Next.Arrived, "the end of part of a way isn't the loot room");
    }

    // A prefab file of 3x1x1 with a tile entity to skip, a key rack, a door on its channel and a lamp on another.
    private static void PrefabTriggers()
    {
        string path = Path.Combine(Path.GetTempPath(), "poigps_" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var names = new BinaryWriter(File.Create(path + ".blocks.nim")))
            {
                names.Write(1);
                names.Write(3);
                foreach ((int id, string name) in new[] { (300, "keyRackWood01"), (301, "ironDoorGrey"), (302, "lamp") })
                {
                    names.Write(id);
                    names.Write(name);
                }
            }

            using (var tts = new BinaryWriter(File.Create(path + ".tts")))
            {
                tts.Write(new[] { 't', 't', 's', '\0' });
                tts.Write(19u);
                tts.Write((short)3);
                tts.Write((short)1);
                tts.Write((short)1);
                foreach (uint block in new uint[] { 300, 301, 302 })
                {
                    tts.Write(block);
                }

                tts.Write(new byte[3 + 6]);
                tts.Write(0);
                tts.Write(0);
                tts.Write((short)1);
                tts.Write((short)5);
                tts.Write((byte)25);
                tts.Write(new byte[5]);
                tts.Write((short)3);
                Record(tts, 0, new byte[] { 4 }, new byte[0], false);
                Record(tts, 1, new byte[0], new byte[] { 2, 4 }, false);
                Record(tts, 2, new byte[0], new byte[] { 7 }, true);
            }

            PrefabFile prefab = PrefabFile.Load(path);
            List<PrefabFile.Trigger> read = prefab.Triggers;
            Check(read.Count == 3 && read[0].Fires.SequenceEqual(new byte[] { 4 }) && read[1].FiredBy.SequenceEqual(new byte[] { 2, 4 }) && read[1].Cell[0] == 1, "triggers from the prefab file");
            Check(read[2].AnyWillDo && !read[1].AnyWillDo, "with whether any one will do");
        }
        finally
        {
            File.Delete(path + ".tts");
            File.Delete(path + ".blocks.nim");
        }
    }

    private static void Record(BinaryWriter tts, int x, byte[] fires, byte[] firedBy, bool any)
    {
        tts.Write((short)(2 + 1 + 3 + fires.Length + firedBy.Length + 3));
        tts.Write(x);
        tts.Write(0);
        tts.Write(0);
        tts.Write((ushort)5);
        tts.Write((byte)0);
        foreach (byte[] channels in new[] { fires, firedBy, new byte[0] })
        {
            tts.Write((byte)channels.Length);
            tts.Write(channels);
        }

        tts.Write(false);
        tts.Write(any);
        tts.Write(false);
    }

    private static void Progress()
    {
        // Out and back past the same spot: being there the first time isn't being there the second.
        var route = new List<int[]>();
        for (int x = 0; x <= 40; x += 4)
        {
            route.Add(new[] { x, 0, 0 });
        }

        for (int x = 40; x >= 0; x -= 4)
        {
            route.Add(new[] { x, 0, 6 });
        }

        for (int x = 0; x <= 8; x += 4)
        {
            route.Add(new[] { x, 0, 1 });
        }

        var progress = new RouteProgress();
        progress.Pass(route, 0, 0, 0);
        progress.Pass(route, 4, 0, 0);
        Check(progress.Furthest <= 2, "a later pass by the same spot doesn't count yet");
        progress.Joined(12);
        Check(progress.Furthest == 11, "sent further on");
        progress.Pass(route, 0, 0, 0);
        Check(progress.Furthest == 0, "back at the entrance is a new start");
    }
}
