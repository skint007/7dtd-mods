using System;
using System.Collections.Generic;

namespace PoiGps
{
    internal enum GuideResult
    {
        Found,
        Arrived,
        NoGoal,
        NoWay,
    }

    /// <summary>
    /// Works out the way from where the player stands to the loot room: along the maker's route if the POI
    /// has one, otherwise the cheapest way the <see cref="Planner"/> finds. No game types, so it runs on any
    /// thread and in the tests.
    /// </summary>
    internal sealed class Guide
    {
        /// <summary>Walking this little to the stash, with nothing shut in between, means you're there.</summary>
        internal const float ArrivedWithin = 7f;
        private const float MostCost = 2500f;
        // More sound blocks than this to smash, or any from outside, and it isn't a way anyone built.
        private const int MostSoundBlocks = 2;
        private const float WeakDoor = 500f;
        private const float ForKeys = 300f;
        // So many tries at finding a way by keys in one go, or a big place would take seconds.
        private const int MostTries = 24;
        // A key behind a door with a key: this deep, and no deeper.
        private const int MostNested = 2;
        // Going back to a part of the route already done costs this much extra, so it's only for when there's no way ahead.
        private const float GoingBack = 12f;
        // Joining a route past the switch for a door that is still locked: walking back to it is nearly always better.
        private const float MissedControl = 300f;

        private readonly PoiGrid grid;
        private readonly Planner planner;
        private HashSet<int> controls;
        private int tries;
        // Whether locked doors and sound walls may be forced. ToStash tries without first.
        private bool forcing = true;
        private readonly Dictionary<int, HashSet<int>> reach = new Dictionary<int, HashSet<int>>();

        internal Guide(PoiGrid grid, PlannerCosts costs = null)
        {
            this.grid = grid;
            planner = new Planner(grid, costs);
        }

        internal Planner Planner => planner;

        /// <summary>The last way that was found but takes too much force.</summary>
        internal List<Step> Refused { get; private set; }

        internal List<Step> Way { get; private set; } = new List<Step>();

        /// <summary>Whether <see cref="Way"/> goes all the way to the loot room.</summary>
        internal bool Complete { get; private set; } = true;

        /// <summary>Whether the way goes through a locked door that nobody means to be smashed, for want of a better one.</summary>
        internal bool ThroughLock => Way.Exists(step => step.Smash != null && Array.Exists(step.Smash, block => grid.Locked.Contains(block) && planner.Firm(block)));

        /// <summary>The route point the way joins at, or -1 without a route.</summary>
        internal int JoinedAt { get; private set; } = -1;

        /// <summary>The way to a stash, for a POI without a route.</summary>
        internal GuideResult ToStash(int start, List<int> stash)
        {
            HashSet<int> goals = Around(stash);
            if (goals.Count == 0)
            {
                return stash.Count == 0 ? GuideResult.NoGoal : GuideResult.NoWay;
            }

            start = Ground(start);
            if (start < 0)
            {
                return GuideResult.NoWay;
            }

            // First a way that forces nothing solid, however long. The locked door near a loot room is mostly the short
            // cut back out, and next to the long way in it would nearly always be the cheaper one.
            forcing = false;
            List<Step> way = Find(start, goals, new Keys(), MostCost);
            forcing = true;
            if (way == null || Forced(way))
            {
                tries = 0;
                way = Find(start, goals, new Keys(), MostCost);
            }

            Refused = way;
            if (way == null || Forced(way))
            {
                return GuideResult.NoWay;
            }

            MarkControls(way);
            Way = way;
            return Near(way) ? GuideResult.Arrived : GuideResult.Found;
        }

        private bool BreaksWall(Step step) => step.Smash != null && Array.Exists(step.Smash, planner.Sound);

        private bool Forced(List<Step> way)
        {
            int sound = 0;
            for (int i = 1; i < way.Count; i++)
            {
                foreach (int block in way[i].Smash ?? Array.Empty<int>())
                {
                    // A door with a key that can't be got at from here is a way out, not in. A house door gives in either way.
                    if (grid.OpenedBy.ContainsKey(block) && grid.HealthLeft(block) >= WeakDoor)
                    {
                        return true;
                    }

                    if (planner.Sound(block) && (++sound > MostSoundBlocks || (planner.Outside(way[i - 1].Cell) && !planner.Outside(way[i].Cell))))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private bool Near(List<Step> way)
        {
            if (way[way.Count - 1].Cost > ArrivedWithin || way.Exists(s => s.Smash != null || s.Use != null || s.Kind == StepKind.Drop))
            {
                return false;
            }

            // Nor on the far side of a door, open or not: that's outside the loot room still.
            for (int i = 1; i < way.Count; i++)
            {
                if (grid.Info(way[i].Cell).Has(BlockTraits.Door) || grid.Info(way[i].Cell + grid.Layer).Has(BlockTraits.Door))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// The way along a route. It joins at the point that is nearest by real walking distance, so never
        /// through a wall because a part of the route is right behind it, and ahead of the furthest point
        /// reached unless the only way on is to walk some of it again.
        /// </summary>
        /// <param name="furthest">The furthest point reached so far, or -1.</param>
        /// <param name="enough">How much of the way to work out, in what it costs to walk.</param>
        internal GuideResult AlongRoute(int start, List<int> route, int furthest, float enough = float.MaxValue)
        {
            start = Ground(start);
            var points = new List<int>();
            foreach (int cell in route)
            {
                // Not even next to it: the floor beside an unloaded spot can be another room.
                points.Add(grid.Loaded(cell) ? Ground(cell) : -1);
            }

            // Where the route ends is where the loot is. When that part isn't loaded yet, or nobody can stand
            // there, an earlier point is only as far as the way can be shown, never the place to arrive.
            int last = points.FindLastIndex(p => p >= 0);
            bool endKnown = last == points.Count - 1;
            if (start < 0 || last < 0)
            {
                return GuideResult.NoWay;
            }

            // How far along the route each point is.
            var along = new float[points.Count];
            for (int i = 1; i <= last; i++)
            {
                along[i] = along[i - 1] + (route[i - 1] < 0 || route[i] < 0 ? 0f : Length(route[i - 1], route[i]));
            }

            furthest = Math.Min(furthest, last);
            List<Step> best = null;
            foreach (bool smashing in new[] { false, true })
            {
                using var search = new Planner.Search { Smashing = smashing, MostCost = smashing ? 400f : float.MaxValue };
                planner.Run(search, start, null);
                float bestCost = float.MaxValue;
                for (int i = 0; i <= last; i++)
                {
                    if (points[i] < 0 || !search.Reached(points[i]))
                    {
                        continue;
                    }

                    // Joining behind the furthest point means walking that part again. Someone who hasn't
                    // started yet begins at the start, unless they are really well inside.
                    float cost = search.CostTo(points[i]) + LockedAfter(points, i, last)
                        + (furthest < 0 ? 0.25f * along[i] : i < furthest ? along[furthest] - along[i] + GoingBack : 0f);
                    if (cost < bestCost)
                    {
                        bestCost = cost;
                        JoinedAt = i;
                    }
                }

                if (bestCost < float.MaxValue)
                {
                    best = search.WayTo(points[JoinedAt]);
                    break;
                }
            }

            if (best == null)
            {
                return GuideResult.NoWay;
            }

            if (JoinedAt == last && Near(best))
            {
                Way = best;
                Complete = endKnown;
                return endKnown ? GuideResult.Arrived : GuideResult.NoWay;
            }

            // Doors the way so far has passed the key or switch for.
            var keys = new Keys();
            PassControls(best, 0, keys);
            for (int i = JoinedAt, next = i + 1; next <= last && best[best.Count - 1].Cost < enough; next++)
            {
                if (points[next] < 0 || points[next] == points[i])
                {
                    continue;
                }

                List<Step> leg = Leg(points[i], points[next], keys);
                if (leg == null)
                {
                    // Blocked since, or a point nobody can stand at: go for the one after.
                    if (next == last)
                    {
                        return GuideResult.NoWay;
                    }

                    continue;
                }

                int before = best.Count;
                Append(best, leg);
                PassControls(best, before, keys);
                i = next;
            }

            MarkControls(best);
            Way = best;
            Complete = endKnown && best[best.Count - 1].Cell == points[last];
            return GuideResult.Found;
        }

        // Doors on the route that are locked and whose key or switch the route has already passed at this
        // point: joining here means having missed it, so the door would have to be smashed.
        private float LockedAfter(List<int> points, int from, int last)
        {
            float extra = 0f;
            foreach (KeyValuePair<int, List<int[]>> door in grid.OpenedBy)
            {
                int through = points.FindLastIndex(p => p >= 0 && Close(p, door.Key));
                bool missed = through >= from && grid.Locked.Contains(door.Key) && door.Value.Exists(need =>
                {
                    int passed = points.FindIndex(p => p >= 0 && Array.Exists(need, control => Reaches(p, control)));
                    return passed >= 0 && passed < from;
                });
                if (missed)
                {
                    extra += MissedControl;
                }
            }

            return extra;
        }

        private bool Close(int a, int b) =>
            Math.Abs(grid.X(a) - grid.X(b)) + Math.Abs(grid.Z(a) - grid.Z(b)) <= 3 && Math.Abs(grid.Y(a) - grid.Y(b)) <= 2;

        // Whether someone standing here can work this key rack or switch: near it, and not through a wall.
        private bool Reaches(int cell, int control)
        {
            if (!reach.TryGetValue(control, out HashSet<int> cells))
            {
                reach[control] = cells = Around(new List<int> { control });
            }

            return cells.Contains(cell);
        }

        /// <summary>What has been used along the way so far, and which doors that opened.</summary>
        private sealed class Keys
        {
            internal readonly HashSet<int> Worked, Opened;

            internal Keys()
            {
                Worked = new HashSet<int>();
                Opened = new HashSet<int>();
            }

            internal Keys(Keys other)
            {
                Worked = new HashSet<int>(other.Worked);
                Opened = new HashSet<int>(other.Opened);
            }

            internal bool Meets(List<int[]> needs) => needs.TrueForAll(need => Array.Exists(need, Worked.Contains));

            internal void Take(Keys other)
            {
                Worked.UnionWith(other.Worked);
                Opened.UnionWith(other.Opened);
            }
        }

        // Every control some door or switch waits for.
        private HashSet<int> Controls()
        {
            if (controls == null)
            {
                controls = new HashSet<int>();
                foreach (Dictionary<int, List<int[]>> waiting in new[] { grid.OpenedBy, grid.PoweredBy })
                {
                    foreach (List<int[]> needs in waiting.Values)
                    {
                        needs.ForEach(controls.UnionWith);
                    }
                }
            }

            return controls;
        }

        private bool Powered(int control, Keys keys) => !grid.PoweredBy.TryGetValue(control, out List<int[]> needs) || keys.Meets(needs);

        // Uses every control along the way that works by the time the player gets there.
        private void PassControls(List<Step> way, int from, Keys keys)
        {
            if (Controls().Count == 0)
            {
                return;
            }

            bool any = false;
            for (int i = from; i < way.Count; i++)
            {
                // One may bring another to life right beside it.
                bool more = true;
                while (more)
                {
                    more = false;
                    foreach (int control in Controls())
                    {
                        if (!keys.Worked.Contains(control) && Reaches(way[i].Cell, control) && Powered(control, keys))
                        {
                            keys.Worked.Add(control);
                            more = any = true;
                        }
                    }
                }
            }

            if (any)
            {
                foreach (KeyValuePair<int, List<int[]>> door in grid.OpenedBy)
                {
                    if (keys.Meets(door.Value))
                    {
                        keys.Opened.Add(door.Key);
                    }
                }
            }
        }

        private List<Step> Leg(int from, int to, Keys keys)
        {
            float far = 40f + (4f * Length(from, to));
            var goal = new HashSet<int> { to };
            using (var search = new Planner.Search { Smashing = false, MostCost = far, Opened = keys.Opened })
            {
                int end = planner.Run(search, from, goal);
                if (end >= 0)
                {
                    return search.WayTo(end);
                }
            }

            // Something is shut or in the way: by its key or switch if there is one, or else by force.
            return Find(from, goal, keys, far + 1500f);
        }

        private float Length(int a, int b) =>
            Math.Abs(grid.X(a) - grid.X(b)) + Math.Abs(grid.Z(a) - grid.Z(b)) + (0.5f * Math.Abs(grid.Y(a) - grid.Y(b)));

        private static void Append(List<Step> way, List<Step> leg)
        {
            float before = way[way.Count - 1].Cost;
            for (int i = 1; i < leg.Count; i++)
            {
                Step step = leg[i];
                step.Cost += before;
                way.Add(step);
            }
        }

        // The cheapest way, taking the detour by a door's key or switch where that beats smashing the door.
        // What it uses on the way is added to the keys.
        private List<Step> Find(int start, HashSet<int> goals, Keys keys, float mostCost, int depth = 0)
        {
            var way = new List<Step>();
            for (int round = 0; ; round++)
            {
                using var search = new Planner.Search { Opened = keys.Opened, MostCost = mostCost, Forcing = forcing };
                int end = planner.Run(search, start, goals);
                if (end < 0 && forcing)
                {
                    return null;
                }

                List<Step> direct = end < 0 ? null : search.WayTo(end);
                int key = -1;
                if (round < 4 && depth < MostNested && (direct == null || direct.Exists(step => step.Smash != null)))
                {
                    // Keys are what the builder meant, so going round for them may cost more than breaking a sound
                    // wall, and anything within reason where force wouldn't do at all.
                    float cost = direct == null ? float.MaxValue : search.CostTo(end), toBeat = direct == null || Forced(direct) ? mostCost : cost + (direct.Exists(BreaksWall) ? ForKeys : 0f);
                    // Doors whose key is out of reach, or too far off to be worth it.
                    var hopeless = new HashSet<int>();
                    int door;
                    while (key < 0 && hopeless.Count < 5 && tries++ < MostTries && (door = DoorWorthOpening(start, goals, keys, hopeless, toBeat)) >= 0)
                    {
                        key = ByKey(start, goals, keys, door, cost, toBeat, way, depth);
                        hopeless.Add(door);
                    }
                }

                if (key < 0 && direct == null)
                {
                    return null;
                }

                if (key < 0)
                {
                    Join(way, direct);
                    return way;
                }

                start = key;
            }
        }

        // Goes round what opens a door, nearest first, if that beats the best other way, and returns the cell to go on from, or -1.
        private int ByKey(int start, HashSet<int> goals, Keys keys, int door, float direct, float toBeat, List<Step> way, int depth)
        {
            var trial = new Keys(keys);
            var tour = new List<Step>();
            int at = start;
            float spent = 0f;
            while (!trial.Opened.Contains(door))
            {
                var next = new List<int>();
                Outstanding(grid.OpenedBy[door], trial, next, 0);
                HashSet<int> places = Around(next);
                if (places.Count == 0)
                {
                    return -1;
                }

                // The way there may have a door with a key of its own.
                List<Step> part = Find(at, places, trial, toBeat - spent, depth + 1);
                if (part == null)
                {
                    return -1;
                }

                int worked = trial.Worked.Count;
                PassControls(part, 0, trial);
                spent += part[part.Count - 1].Cost;
                if (trial.Worked.Count == worked || spent >= toBeat)
                {
                    return -1;
                }

                Join(tour, part);
                at = part[part.Count - 1].Cell;
            }

            using var onward = new Planner.Search { Opened = trial.Opened, MostCost = toBeat - spent, Forcing = forcing };
            int there = planner.Run(onward, at, goals);
            if (there < 0 || spent + onward.CostTo(there) >= toBeat)
            {
                return -1;
            }

            // Dearer than going straight there only pays when it spares every wall.
            if (spent + onward.CostTo(there) >= direct && (tour.Exists(BreaksWall) || Forced(onward.WayTo(there)) || onward.WayTo(there).Exists(BreaksWall)))
            {
                return -1;
            }

            if (tour.Count > 0)
            {
                Join(way, tour);
            }

            keys.Take(trial);
            return at;
        }

        // The controls that work now and bring these needs closer.
        private void Outstanding(List<int[]> needs, Keys keys, List<int> found, int depth)
        {
            foreach (int[] need in needs)
            {
                if (Array.Exists(need, keys.Worked.Contains))
                {
                    continue;
                }

                foreach (int control in need)
                {
                    if (Powered(control, keys))
                    {
                        found.Add(control);
                    }
                    else if (depth < 4)
                    {
                        Outstanding(grid.PoweredBy[control], keys, found, depth + 1);
                    }
                }
            }
        }

        // Where the way goes through a locked door without smashing it, it passes all that opens the door before that.
        private void MarkControls(List<Step> way)
        {
            var marked = new HashSet<int>();
            var seen = new HashSet<int>();
            for (int i = 1; i < way.Count; i++)
            {
                for (int up = 0; up <= 1; up++)
                {
                    int door = LockedDoor(way[i].Cell + (up * grid.Layer));
                    if (door >= 0 && seen.Add(door) && Array.IndexOf(way[i].Smash ?? Array.Empty<int>(), door) < 0)
                    {
                        Mark(way, grid.OpenedBy[door], i, marked, 0);
                    }
                }
            }
        }

        private void Mark(List<Step> way, List<int[]> needs, int before, HashSet<int> marked, int depth)
        {
            foreach (int[] need in needs)
            {
                if (Array.Exists(need, marked.Contains))
                {
                    continue;
                }

                int at = -1, control = -1;
                float nearest = float.MaxValue;
                for (int i = 0; i < before; i++)
                {
                    foreach (int candidate in need)
                    {
                        float apart = Length(way[i].Cell, candidate);
                        if (apart < nearest && Reaches(way[i].Cell, candidate))
                        {
                            nearest = apart;
                            at = i;
                            control = candidate;
                        }
                    }
                }

                if (at < 0)
                {
                    continue;
                }

                marked.Add(control);
                Step step = way[at];
                step.Use = Add(step.Use, control);
                way[at] = step;
                if (depth < 4 && grid.PoweredBy.TryGetValue(control, out List<int[]> power))
                {
                    Mark(way, power, before, marked, depth + 1);
                }
            }
        }

        private static int[] Add(int[] blocks, int block)
        {
            var more = new List<int>(blocks ?? Array.Empty<int>()) { block };
            return more.ToArray();
        }

        private static void Join(List<Step> way, List<Step> more)
        {
            if (way.Count == 0)
            {
                way.AddRange(more);
            }
            else
            {
                Append(way, more);
            }
        }

        // If every door with a key or switch stood open, less the hopeless ones, the first one the cheapest way would go through.
        private int DoorWorthOpening(int start, HashSet<int> goals, Keys keys, HashSet<int> hopeless, float mostCost)
        {
            if (grid.OpenedBy.Count == 0)
            {
                return -1;
            }

            var hoped = new HashSet<int>(grid.OpenedBy.Keys);
            hoped.ExceptWith(hopeless);
            using var search = new Planner.Search { Opened = hoped, MostCost = mostCost, Forcing = forcing };
            int end = planner.Run(search, start, goals);
            if (end >= 0)
            {
                foreach (Step step in search.WayTo(end))
                {
                    for (int up = 0; up <= 1; up++)
                    {
                        int door = LockedDoor(step.Cell + (up * grid.Layer));
                        if (door >= 0 && !keys.Opened.Contains(door) && !hopeless.Contains(door))
                        {
                            return door;
                        }
                    }
                }
            }

            return -1;
        }

        // The locked door in this cell that something opens, or -1.
        private int LockedDoor(int cell)
        {
            int door = grid.Owner(cell);
            return door >= 0 && grid.Locked.Contains(door) && grid.OpenedBy.ContainsKey(door) ? door : -1;
        }

        /// <summary>The nearest cell to stand in, for feet in the air, on a stair or against something.</summary>
        internal int Ground(int cell)
        {
            if (cell < 0)
            {
                return -1;
            }

            for (int down = 0; down <= 12 && cell - (down * grid.Layer) >= 0; down++)
            {
                int at = cell - (down * grid.Layer);
                if (planner.Stand(at) >= 0)
                {
                    return at;
                }

                if (down == 0 && planner.Stand(at + grid.Layer) >= 0)
                {
                    return at + grid.Layer;
                }

                if (grid.Bits(at, CellShape.Middle) != 0)
                {
                    break;
                }
            }

            int best = -1, bestApart = int.MaxValue, x = grid.X(cell), y = grid.Y(cell), z = grid.Z(cell);
            for (int dy = 1; dy >= -2; dy--)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int apart = (Math.Abs(dx) + Math.Abs(dz)) * 2 + (Math.Abs(dy) * 3);
                        if (apart < bestApart && grid.Contains(x + dx, y + dy, z + dz) && planner.Stand(grid.Index(x + dx, y + dy, z + dz)) >= 0)
                        {
                            bestApart = apart;
                            best = grid.Index(x + dx, y + dy, z + dz);
                        }
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// Where a player can stand and reach any of these blocks: within two cells, going out from the block
        /// through open space, so never on the far side of its wall.
        /// </summary>
        internal HashSet<int> Around(List<int> blocks)
        {
            var found = new HashSet<int>();
            for (int far = 2; far <= 3 && found.Count == 0; far++)
            {
                foreach (int block in blocks)
                {
                    if (!grid.Loaded(block))
                    {
                        continue;
                    }

                    var near = new Dictionary<int, int> { [block] = 0 };
                    var queue = new Queue<int>();
                    queue.Enqueue(block);
                    int owner = grid.Owner(block);
                    while (queue.Count > 0)
                    {
                        int cell = queue.Dequeue();
                        if (planner.Stand(cell) >= 0)
                        {
                            found.Add(cell);
                        }

                        if (near[cell] == far)
                        {
                            continue;
                        }

                        int x = grid.X(cell), y = grid.Y(cell), z = grid.Z(cell);
                        Open(cell, x + 1, y, z, CellShape.East, CellShape.West);
                        Open(cell, x - 1, y, z, CellShape.West, CellShape.East);
                        Open(cell, x, y, z + 1, CellShape.North, CellShape.South);
                        Open(cell, x, y, z - 1, CellShape.South, CellShape.North);
                        Open(cell, x, y + 1, z, -1, -1);
                        Open(cell, x, y - 1, z, -1, -1);
                    }

                    void Open(int from, int x, int y, int z, int side, int facing)
                    {
                        if (!grid.Contains(x, y, z))
                        {
                            return;
                        }

                        int to = grid.Index(x, y, z);
                        bool mine = grid.Owner(from) == owner, its = grid.Owner(to) == owner;
                        int between = side < 0
                            ? ((!mine && (grid.Bits(from, CellShape.Middle) & (to > from ? 0x80 : 1)) != 0) || (!its && (grid.Bits(to, CellShape.Middle) & (to > from ? 1 : 0x80)) != 0) ? 0xFF : 0)
                            : (mine ? 0 : grid.Bits(from, side) | grid.Bits(from, CellShape.Middle)) | (its ? 0 : grid.Bits(to, facing) | grid.Bits(to, CellShape.Middle));
                        if (between != 0xFF && !near.ContainsKey(to))
                        {
                            near[to] = near[from] + 1;
                            queue.Enqueue(to);
                        }
                    }
                }
            }

            return found;
        }
    }
}
