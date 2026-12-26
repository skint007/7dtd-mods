using System;
using System.Collections.Generic;

namespace PoiGps
{
    internal enum StepKind : byte
    {
        Walk,
        /// <summary>Straight up or down a ladder, or in water.</summary>
        Climb,
        Drop,
        /// <summary>A jump over a gap of a block or two.</summary>
        Leap,
    }

    /// <summary>One cell of a way: where the feet are, how you get there from the step before, and what's in the way.</summary>
    internal struct Step
    {
        internal int Cell;
        /// <summary>How high in the cell the feet are, in eighths of a block.</summary>
        internal int Feet;
        internal StepKind Kind;
        /// <summary>Parent cells of the blocks to smash or unlock on the way here, or null.</summary>
        internal int[] Smash;
        /// <summary>Parent cells of the key racks, switches and buttons to use here, which open a locked door further on, or null.</summary>
        internal int[] Use;
        /// <summary>What it cost to get here from the start.</summary>
        internal float Cost;
    }

    /// <summary>What to prefer, in the price of one block of plain walking.</summary>
    internal sealed class PlannerCosts
    {
        internal float Door = 1.5f;
        /// <summary>Smashing any one block: this, and more by how much it takes.</summary>
        internal float Smash = 10f;
        internal float SmashPerHealth = 0.06f;
        /// <summary>On top, for smashing in through an outside wall or window, or down through a floor.</summary>
        internal float BreakIn = 150f;
        internal float DigDown = 120f;
        /// <summary>On top, for a sound structural block. The ones a builder means you to smash are flimsy or cracked.</summary>
        internal float SoundWall = 100f;
        internal float SoundHealth = 400f;
        /// <summary>Nothing tougher gets smashed: a wall nobody means you to go through.</summary>
        internal float ToughestBlock = 1500f;
        /// <summary>A locked door with no more than this share of its health left comes cracked: the builder means you to smash it.</summary>
        internal float CrackedDoor = 0.1f;
        /// <summary>And one this weak, such as a cupboard's, gives in to a touch.</summary>
        internal float FlimsyDoor = 10f;
        /// <summary>However tough a locked door is, picking the lock costs no more than this.</summary>
        internal float PickLock = 110f;
        /// <summary>On top, for any locked door: most are ways out of the loot room, or never meant to open.</summary>
        internal float Locked = 150f;
        /// <summary>And on top of that, for one that a key or switch opens.</summary>
        internal float Keyed = 300f;
        internal int DeepestDrop = 8;
    }

    /// <summary>
    /// Finds the cheapest way on foot through a <see cref="PoiGrid"/>: walking, stepping and jumping up a
    /// block, crouching, ladders, water, drops, short leaps, and, where asked, through doors and blocks
    /// that have to be smashed. A place to stand is a cell, with the feet anywhere in its height.
    /// </summary>
    internal sealed class Planner
    {
        // Heights are in eighths of a block. A player is 1.8 blocks tall, 1.26 crouched, and jumps 1.35
        // (measured in V3.5), which gets them up one and over a rail a quarter above their feet.
        private const int Tall = 14, Crouched = 10, JumpUp = 10, StepUp = 4;
        // Up onto something a block high. Enough that the way goes round a couch, not over it.
        private const float Jump = 4f;
        private const sbyte Unknown = -2, Never = -1;
        private const int NoOwner = -2;

        private static readonly int[] StepX = { 1, -1, 0, 0 }, StepZ = { 0, 0, 1, -1 };
        private static readonly int[] Side = { CellShape.East, CellShape.West, CellShape.North, CellShape.South };
        private static readonly int[] Facing = { CellShape.West, CellShape.East, CellShape.South, CellShape.North };

        private readonly PoiGrid grid;
        private readonly PlannerCosts costs;
        private readonly sbyte[] stand;
        private bool[] outside;

        internal Planner(PoiGrid grid, PlannerCosts costs = null)
        {
            this.grid = grid;
            this.costs = costs ?? new PlannerCosts();
            stand = new sbyte[grid.Count];
            for (int i = 0; i < stand.Length; i++)
            {
                stand[i] = Unknown;
            }
        }

        internal PoiGrid Grid => grid;

        /// <summary>How high in this cell a player's feet can be as things are, or -1.</summary>
        internal int Stand(int cell)
        {
            if (cell < 0 || cell >= stand.Length)
            {
                return Never;
            }

            if (stand[cell] == Unknown)
            {
                stand[cell] = (sbyte)StandWithout(cell, NoOwner, NoOwner);
            }

            return stand[cell];
        }

        /// <summary>The same with one or two blocks gone.</summary>
        private int StandWithout(int cell, int gone, int alsoGone)
        {
            ulong middle = Column(cell - grid.Layer, CellShape.Middle, gone, alsoGone);
            for (int feet = 0; feet < 8; feet++)
            {
                if (((middle >> (7 + feet)) & 1) != 0 && Clear(middle, 8 + feet, Crouched))
                {
                    return feet;
                }
            }

            bool held = Ladder(cell) || Ladder(cell - grid.Layer) || (cell >= 0 && grid.Water(cell));
            return held && Clear(middle, 8, Crouched) ? 0 : Never;
        }

        private bool Ladder(int cell) => cell >= 0 && cell < grid.Count && grid.Info(cell).Has(BlockTraits.Ladder);

        private static bool Clear(ulong column, int from, int length) => ((column >> from) & ((1UL << length) - 1)) == 0;

        // Six cells from this one up, less the ones that belong to blocks already out of the way.
        private ulong Column(int cell, int view, int gone, int alsoGone)
        {
            ulong bits = 0;
            for (int i = 0; i < 6; i++, cell += grid.Layer)
            {
                int b = grid.Bits(cell, view);
                if (b != 0 && (gone != NoOwner || alsoGone != NoOwner) && cell >= 0)
                {
                    int owner = grid.Owner(cell);
                    if (owner == gone || owner == alsoGone)
                    {
                        b = 0;
                    }
                }

                bits |= (ulong)b << (8 * i);
            }

            return bits;
        }

        /// <summary>Whether a cell is in the open: air reaches it from the sides or top without passing a door or window.</summary>
        internal bool Outside(int cell)
        {
            outside ??= FindOutside();
            return outside[cell];
        }

        private bool[] FindOutside()
        {
            var found = new bool[grid.Count];
            var queue = new Queue<int>();
            for (int y = 0; y < grid.SizeY; y++)
            {
                for (int z = 0; z < grid.SizeZ; z++)
                {
                    bool edge = y == grid.SizeY - 1 || z == 0 || z == grid.SizeZ - 1;
                    for (int x = 0; x < grid.SizeX; x += edge ? 1 : Math.Max(1, grid.SizeX - 1))
                    {
                        int cell = grid.Index(x, y, z);
                        if (grid.Bits(cell, CellShape.Middle) == 0)
                        {
                            found[cell] = true;
                            queue.Enqueue(cell);
                        }
                    }
                }
            }

            while (queue.Count > 0)
            {
                int cell = queue.Dequeue();
                int x = grid.X(cell), y = grid.Y(cell), z = grid.Z(cell);
                for (int d = 0; d < 4; d++)
                {
                    if (grid.Contains(x + StepX[d], y, z + StepZ[d]))
                    {
                        int next = cell + StepX[d] + (StepZ[d] * grid.SizeX);
                        if (!found[next] && (grid.Bits(cell, CellShape.Middle) | grid.Bits(cell, Side[d]) | grid.Bits(next, Facing[d]) | grid.Bits(next, CellShape.Middle)) != 0xFF)
                        {
                            found[next] = true;
                            queue.Enqueue(next);
                        }
                    }
                }

                for (int d = -1; d <= 1; d += 2)
                {
                    int next = cell + (d * grid.Layer);
                    if (next >= 0 && next < found.Length && !found[next])
                    {
                        int low = d < 0 ? next : cell, high = d < 0 ? cell : next;
                        if ((grid.Bits(low, CellShape.Middle) & 0x80) == 0 && (grid.Bits(high, CellShape.Middle) & 1) == 0)
                        {
                            found[next] = true;
                            queue.Enqueue(next);
                        }
                    }
                }
            }

            return found;
        }

        /// <summary>
        /// What a search may do, and once it has run, the cheapest way to every cell it reached. Dispose of it
        /// to hand its memory to the next one: a big POI has two million cells, and that much garbage at
        /// every press would make the game stutter.
        /// </summary>
        internal sealed class Search : IDisposable
        {
            internal bool Smashing = true;
            /// <summary>Whether locked doors and sound walls may be forced too, and not only what a builder left cracked or flimsy.</summary>
            internal bool Forcing = true;
            /// <summary>Locked doors taken as open, because the way passes what opens them first.</summary>
            internal HashSet<int> Opened;
            internal float MostCost = float.MaxValue;

            internal Memory At;
            internal readonly Dictionary<int, int[]> Smashed = new Dictionary<int, int[]>();
            internal int Visited;

            internal bool Reached(int cell) => cell >= 0 && At != null && At.IsDone(cell);

            internal float CostTo(int cell) => At.Cost[cell];

            internal List<Step> WayTo(int cell)
            {
                var way = new List<Step>();
                for (int at = cell; at >= 0; at = At.From[at])
                {
                    Smashed.TryGetValue(at, out int[] smash);
                    way.Add(new Step { Cell = at, Feet = At.Feet[at], Kind = (StepKind)At.Kind[at], Smash = smash, Cost = At.Cost[at] });
                }

                way.Reverse();
                return way;
            }

            public void Dispose()
            {
                Memory.Return(At);
                At = null;
            }
        }

        /// <summary>What a search knows about each cell. The mark tells which search wrote it, so nothing has to be cleared.</summary>
        internal sealed class Memory
        {
            private static readonly Stack<Memory> Free = new Stack<Memory>();

            internal float[] Cost;
            internal int[] From;
            internal sbyte[] Feet;
            internal byte[] Kind;
            // Cells a player only fits in once the blocks there are gone.
            internal bool[] Through;
            private int[] mark;
            private int run;

            internal static Memory Rent(int cells)
            {
                Memory memory = null;
                lock (Free)
                {
                    if (Free.Count > 0)
                    {
                        memory = Free.Pop();
                    }
                }

                if (memory == null || memory.mark.Length < cells)
                {
                    memory = new Memory
                    {
                        Cost = new float[cells], From = new int[cells], Feet = new sbyte[cells], Kind = new byte[cells], Through = new bool[cells], mark = new int[cells],
                    };
                }

                memory.run += 2;
                return memory;
            }

            internal static void Return(Memory memory)
            {
                lock (Free)
                {
                    if (memory != null && Free.Count < 3)
                    {
                        Free.Push(memory);
                    }
                }
            }

            /// <summary>Lets go of all of it, for when the player leaves the world.</summary>
            internal static void Clear()
            {
                lock (Free)
                {
                    Free.Clear();
                }
            }

            internal bool IsKnown(int cell) => mark[cell] >= run;

            internal bool IsDone(int cell) => mark[cell] == run + 1;

            internal void SetKnown(int cell) => mark[cell] = run;

            internal void SetDone(int cell) => mark[cell] = run + 1;
        }

        private Search s;
        private Memory at;
        private readonly Heap open = new Heap();
        private HashSet<int> goals;
        private int goalMinX, goalMaxX, goalMinZ, goalMaxZ;
        private readonly List<int> blockers = new List<int>();
        private bool smashes;

        /// <summary>
        /// Runs a search from one cell. With goals it stops at the cheapest and returns it, or -1 when none
        /// can be reached; without goals it goes everywhere within the cost limit.
        /// </summary>
        internal int Run(Search search, int start, HashSet<int> goalCells)
        {
            int feet = Stand(start);
            if (feet < 0)
            {
                return -1;
            }

            s = search;
            s.Dispose();
            s.At = at = Memory.Rent(grid.Count);
            goals = goalCells;
            if (goals != null)
            {
                goalMinX = goalMinZ = int.MaxValue;
                goalMaxX = goalMaxZ = int.MinValue;
                foreach (int goal in goals)
                {
                    goalMinX = Math.Min(goalMinX, grid.X(goal));
                    goalMaxX = Math.Max(goalMaxX, grid.X(goal));
                    goalMinZ = Math.Min(goalMinZ, grid.Z(goal));
                    goalMaxZ = Math.Max(goalMaxZ, grid.Z(goal));
                }
            }

            open.Clear();
            at.SetKnown(start);
            at.Cost[start] = 0f;
            at.From[start] = -1;
            at.Feet[start] = (sbyte)feet;
            at.Kind[start] = (byte)StepKind.Walk;
            at.Through[start] = false;
            open.Push(Left(start), start);
            while (open.Pop(out int cell))
            {
                if (at.IsDone(cell))
                {
                    continue;
                }

                at.SetDone(cell);
                s.Visited++;
                if (goals != null && goals.Contains(cell))
                {
                    return cell;
                }

                if (at.Cost[cell] <= s.MostCost)
                {
                    Expand(cell);
                }
            }

            return -1;
        }

        private float Left(int cell)
        {
            if (goals == null)
            {
                return 0f;
            }

            int x = grid.X(cell), z = grid.Z(cell);
            return Math.Max(0, Math.Max(goalMinX - x, x - goalMaxX)) + Math.Max(0, Math.Max(goalMinZ - z, z - goalMaxZ));
        }

        private void Offer(int from, int to, int feet, StepKind kind, float cost, bool through)
        {
            if (to < 0 || to >= grid.Count || at.IsDone(to))
            {
                return;
            }

            cost += at.Cost[from];
            if (at.IsKnown(to) && cost >= at.Cost[to])
            {
                return;
            }

            at.SetKnown(to);
            at.Cost[to] = cost;
            at.From[to] = from;
            at.Feet[to] = (sbyte)feet;
            at.Kind[to] = (byte)kind;
            at.Through[to] = through;
            if (smashes)
            {
                s.Smashed[to] = blockers.FindAll(NeedsSmashing).ToArray();
            }
            else
            {
                s.Smashed.Remove(to);
            }

            open.Push(cost + Left(to), to);
        }

        private void Expand(int a)
        {
            int up = grid.Layer;
            int x = grid.X(a), z = grid.Z(a);
            int gone = NoOwner, alsoGone = NoOwner;
            if (at.Through[a])
            {
                gone = Owner(a);
                alsoGone = Owner(a + up);
            }

            int feet = 8 + at.Feet[a];
            ulong middle = Column(a - up, CellShape.Middle, gone, alsoGone);
            bool wet = grid.Water(a);
            if (!at.Through[a] && ((middle >> (feet - 1)) & 1) != 0 && grid.Info(feet > 8 ? a : a - up).Has(BlockTraits.FalseFloor))
            {
                FallThrough(a, middle, feet);
                return;
            }

            for (int d = 0; d < 4; d++)
            {
                if (!grid.Contains(x + StepX[d], 0, z + StepZ[d]))
                {
                    continue;
                }

                int step = StepX[d] + (StepZ[d] * grid.SizeX);
                int b = a + step;
                ulong near = Column(a - up, Side[d], gone, alsoGone), far = Column(b - up, Facing[d], gone, alsoGone);
                ulong there = Column(b - up, CellShape.Middle, gone, alsoGone);
                bool level = false, higher = false, lower = false;

                // Up a step or a jump, or level.
                for (int rise = 1; rise >= 0; rise--)
                {
                    int to = b + (rise * up);
                    int stands = Stand(to);
                    if (stands >= 0 && Cross(middle, near, far, there, feet, 8 + (rise * 8) + stands, out float cost, out _))
                    {
                        smashes = false;
                        Offer(a, to, stands, StepKind.Walk, cost + (wet ? 0.5f : 0f), false);
                        higher |= rise == 1;
                        level |= rise == 0;
                    }
                }

                if (!level && Stand(b) < 0 && Clear(there, 8, 8))
                {
                    lower = Fall(a, b, middle, near, far, there, feet);
                    if (!lower || !NearFloor(b))
                    {
                        Leap(a, b, step, d, x, z, middle, near | far, there, feet);
                    }
                }

                if (!level)
                {
                    BreakTo(a, b, 0, middle, near, far, there, feet, d, gone, alsoGone);
                }

                if (!higher && !level)
                {
                    BreakTo(a, b, 1, middle, near, far, there, feet, d, gone, alsoGone);
                }

                if (!lower && !level)
                {
                    BreakTo(a, b, -1, middle, near, far, there, feet, d, gone, alsoGone);
                }
            }

            Vertical(a, middle, feet, gone, alsoGone);
        }

        private int Owner(int cell) => cell < grid.Count && grid.Owner(cell) >= 0 ? grid.Owner(cell) : NoOwner;

        private bool NearFloor(int cell) => Stand(cell - grid.Layer) >= 0;

        /// <summary>How high the floor is, in eighths from the first cell's bottom, on either side of the edge between two cells.</summary>
        internal void Threshold(int a, int b, int from, int to, out int near, out int far)
        {
            near = from;
            far = to;
            for (int d = 0; d < 4; d++)
            {
                int beside = a + StepX[d] + (StepZ[d] * grid.SizeX);
                if ((b - beside) % grid.Layer == 0 && Math.Abs(b - beside) <= grid.Layer * costs.DeepestDrop)
                {
                    near = Lip(Column(a - grid.Layer, Side[d], NoOwner, NoOwner), 8 + Math.Min(from, Math.Max(to, 0)), 8 + Math.Max(from, to)) - 8;
                    far = Lip(Column(beside - grid.Layer, Facing[d], NoOwner, NoOwner), 8 + Math.Min(near, Math.Max(to, 0)), 8 + Math.Max(near, to)) - 8;
                    return;
                }
            }
        }

        /// <summary>Whether someone can walk straight from one cell to another on much the same level, with room on both sides.</summary>
        internal bool Straight(int a, int b)
        {
            float ax = grid.X(a) + 0.5f, az = grid.Z(a) + 0.5f, dx = grid.X(b) + 0.5f - ax, dz = grid.Z(b) + 0.5f - az;
            float length = (float)Math.Sqrt((dx * dx) + (dz * dz));
            int layer = grid.Y(a) * grid.Layer, height = Stand(a);
            for (float t = 0f; t <= length; t += 0.2f)
            {
                for (int side = -1; side <= 1; side++)
                {
                    float x = ax + (((dx * t) - (dz * side * 0.35f)) / length), z = az + (((dz * t) + (dx * side * 0.35f)) / length);
                    int cell = (int)x + ((int)z * grid.SizeX) + layer;
                    int stands = Stand(cell);
                    if (stands < 0 || Math.Abs(stands - height) > 1)
                    {
                        return false;
                    }

                    for (int view = CellShape.East; view < CellShape.Views; view++)
                    {
                        if (!Clear(Column(cell - grid.Layer, view, NoOwner, NoOwner), 8 + stands, Tall))
                        {
                            return false;
                        }
                    }
                }
            }

            return true;
        }

        // Whether a body gets from the middle of one cell over the two strips between them to the middle of
        // the next, and what that costs. Each of the four has its own height, so stairs and ramps under a
        // low ceiling, thresholds and rails come out right. `top` is the highest the feet get.
        private static bool Cross(ulong middle, ulong near, ulong far, ulong there, int from, int to, out float cost, out int top)
        {
            cost = 0f;
            top = 0;
            int highest = from + JumpUp;
            if (to > highest)
            {
                return false;
            }

            for (int tall = Tall; tall >= Crouched; tall -= Tall - Crouched)
            {
                if (!Clear(middle, from, tall) || !Clear(there, to, tall))
                {
                    continue;
                }

                int a = Math.Min(from, to), b = a;
                while (a <= highest && !Clear(near, a, tall))
                {
                    a++;
                }

                while (b <= highest && !Clear(far, b, tall))
                {
                    b++;
                }

                if (a > highest || b > highest || !Shift(middle, near, from, a, tall) || !Shift(near, far, a, b, tall) || !Shift(far, there, b, to, tall))
                {
                    continue;
                }

                top = Math.Max(Math.Max(a, b), Math.Max(from, to));
                bool jump = Math.Max(a - from, Math.Max(b - a, to - b)) > StepUp;
                cost = 1f + (jump ? Jump : 0f) + (top - Math.Max(from, to) > StepUp ? 2f * Jump : 0f) + (tall == Crouched ? 1.5f : 0f);
                return true;
            }

            return false;
        }

        // A jump needs the room over where it starts, a step down more than a stair's the room over where it ends.
        private static bool Shift(ulong here, ulong next, int from, int to, int tall) =>
            to - from > StepUp ? Clear(here, from, to + tall - from) : from - to <= StepUp || Clear(next, to, from + tall - to);

        private bool Fall(int a, int b, ulong middle, ulong near, ulong far, ulong there, int feet)
        {
            if (!Cross(middle, near, far, there, feet, 8, out float cost, out int over))
            {
                return false;
            }

            int to = b - grid.Layer;
            for (int depth = 1; depth <= costs.DeepestDrop && to >= 0; depth++, to -= grid.Layer)
            {
                int stands = Stand(to);
                if (stands >= 0)
                {
                    float height = depth + ((feet - 8 - stands) / 8f);
                    smashes = false;
                    // Over a rail and down is no way anyone means you to go.
                    Offer(a, to, stands, height > 1.2f ? StepKind.Drop : StepKind.Walk, cost + DropCost(height) + (over - feet > StepUp && height > 1.2f ? 25f : 0f), false);
                    return true;
                }

                if (grid.Bits(to, CellShape.Middle) != 0)
                {
                    return false;
                }
            }

            return false;
        }

        // Seven blocks is where a fall starts to hurt (measured in V3.5).
        private static float DropCost(float height) =>
            height <= 1.2f ? 0f : height <= 2.2f ? 2f : height <= 4.3f ? 2f * height : height <= 6.3f ? 20f : 120f;

        private void Leap(int a, int b, int step, int d, int x, int z, ulong middle, ulong edge, ulong there, int feet)
        {
            const int Room = Tall + 4;
            if (at.Through[a] || !Clear(middle, feet, Room) || !Clear(edge, feet, Room) || !Clear(there, feet, Room))
            {
                return;
            }

            int last = b;
            for (int far = 2; far <= 3 && grid.Contains(x + (far * StepX[d]), 0, z + (far * StepZ[d])); far++)
            {
                int c = last + step;
                ulong gap = Column(last - grid.Layer, Side[d], NoOwner, NoOwner) | Column(c - grid.Layer, Facing[d], NoOwner, NoOwner);
                ulong land = Column(c - grid.Layer, CellShape.Middle, NoOwner, NoOwner);
                if (!Clear(gap, feet, Room))
                {
                    return;
                }

                for (int down = far == 2 ? -1 : 0; down <= 1; down++)
                {
                    int to = c - (down * grid.Layer), stands = Stand(to);
                    int height = 8 - (8 * down) + stands;
                    // Across a gap of one a player gets up a block as well, across two hardly at all.
                    if (stands >= 0 && height <= feet + (far == 2 ? 8 : 2) && Clear(land, Math.Max(8, height), feet + Room - Math.Max(8, height)))
                    {
                        smashes = false;
                        Offer(a, to, stands, StepKind.Leap, (far == 2 ? 8f : 16f) + (height > feet + StepUp ? 6f : 0f), false);
                        return;
                    }
                }

                if (!Clear(land, feet, Room))
                {
                    return;
                }

                last = c;
            }
        }

        private void BreakTo(int a, int b, int rise, ulong middle, ulong near, ulong far, ulong there, int feet, int d, int gone, int alsoGone)
        {
            int to = b + (rise * grid.Layer);
            if (to < 0 || to >= grid.Count || at.IsDone(to))
            {
                return;
            }

            int stands = Stand(to);
            bool through = stands < 0;
            if (through)
            {
                // Something is in the way of the body here. The feet go on the floor under it, or on a low thing in the cell.
                int own = grid.Bits(to, CellShape.Middle);
                int below = grid.Bits(to - grid.Layer, CellShape.Middle);
                if (own != 0xFF && (own & 1) != 0)
                {
                    stands = 0;
                    while (((own >> stands) & 1) != 0)
                    {
                        stands++;
                    }

                    if (stands > StepUp)
                    {
                        stands = 0;
                    }
                }
                else
                {
                    stands = 0;
                }

                if (stands == 0 && (below & 0x80) == 0 && !Ladder(to) && !Ladder(to - grid.Layer))
                {
                    return;
                }
            }

            int target = 8 + (rise * 8) + stands;
            if (target < 0 || target - feet > JumpUp || feet - target > JumpUp)
            {
                return;
            }

            // A low edge, such as a door's threshold or a walkway's lip, is stepped over, not smashed.
            int up = grid.Layer, low = Math.Min(feet, target), high = Math.Max(feet, target);
            int overNear = Lip(near, low, high), overFar = Lip(far, low, high);
            float best = float.MaxValue;
            for (int tall = Tall; tall >= Crouched && best > costs.Door * 2f; tall -= Tall - Crouched)
            {
                blockers.Clear();
                Collect(a - up, middle, feet, (target - feet > StepUp ? target : feet) + tall, CellShape.Middle, gone, alsoGone);
                Collect(a - up, near, overNear, overNear + tall, Side[d], gone, alsoGone);
                Collect(b - up, far, overFar, overFar + tall, Facing[d], gone, alsoGone);
                Collect(b - up, there, target, (feet - target > StepUp ? feet : target) + tall, CellShape.Middle, gone, alsoGone);
                if (Price(a, to, false, out float cost) && cost < best)
                {
                    best = cost;
                    Offer(a, to, stands, StepKind.Walk, 1f + cost + (target - feet > StepUp ? Jump : 0f) + (tall == Crouched ? 1.5f : 0f), through);
                }
            }
        }

        private static int Lip(ulong strip, int low, int high)
        {
            int over = low;
            while (over <= high + StepUp && ((strip >> over) & 1) != 0)
            {
                over++;
            }

            return over <= high + StepUp ? over : high;
        }

        private void Collect(int cell, ulong column, int from, int to, int view, int gone, int alsoGone)
        {
            ulong wanted = column & (((1UL << (to - from)) - 1) << from);
            for (int i = from / 8; i * 8 < to && wanted != 0; i++)
            {
                int here = cell + (i * grid.Layer);
                int bits = (int)((wanted >> (8 * i)) & 0xFF);
                if (bits != 0 && here >= 0 && here < grid.Count && (grid.Bits(here, view) & bits) != 0)
                {
                    int owner = grid.Owner(here);
                    if (owner != gone && owner != alsoGone && !blockers.Contains(owner))
                    {
                        blockers.Add(owner);
                    }
                }
                else if (bits != 0 && here < 0)
                {
                    blockers.Add(-1);
                }
            }
        }

        private void Vertical(int a, ulong middle, int feet, int gone, int alsoGone)
        {
            int up = grid.Layer;
            bool ladder = Ladder(a), wet = grid.Water(a);
            if (ladder || Ladder(a - up) || Ladder(a + up) || wet)
            {
                int to = a + up;
                bool held = Ladder(to) || ladder || (to < grid.Count && grid.Water(to));
                if (held && to < grid.Count && !at.IsDone(to))
                {
                    blockers.Clear();
                    int natural = Stand(to);
                    Collect(a - up, middle, feet, 16 + Math.Max(0, natural) + Crouched, CellShape.Middle, gone, alsoGone);
                    // A shelf or floor right over the ladder is one the player climbs up beside, not through.
                    if (Price(a, to, true, out float cost))
                    {
                        Offer(a, to, Math.Max(0, natural), StepKind.Climb, 1.2f + cost, natural < 0);
                    }
                }
            }

            int under = a - up;
            if (under < 0)
            {
                return;
            }

            if ((Ladder(under) || ladder || wet || grid.Water(under)) && !at.IsDone(under))
            {
                blockers.Clear();
                int natural = Stand(under);
                Collect(a - up, middle, Math.Max(0, natural), feet, CellShape.Middle, gone, alsoGone);
                if (natural >= 0 ? blockers.Count == 0 : Ladder(under) || Ladder(under - up))
                {
                    if (Price(a, under, true, out float cost))
                    {
                        Offer(a, under, Math.Max(0, natural), StepKind.Climb, 1.2f + cost, natural < 0);
                    }
                }
            }

            if (((middle >> (feet - 1)) & 1) == 0 && !wet && Clear(middle, 0, feet))
            {
                LetGo(a, feet);
            }

            FallThrough(a, middle, feet);
        }

        // Off the lower end of a ladder.
        private void LetGo(int a, int feet)
        {
            for (int depth = 1, to = a - grid.Layer; depth <= costs.DeepestDrop && to >= 0; depth++, to -= grid.Layer)
            {
                int stands = Stand(to);
                if (stands >= 0)
                {
                    float height = depth + ((feet - 8 - stands) / 8f);
                    smashes = false;
                    Offer(a, to, stands, StepKind.Drop, 1f + DropCost(height), false);
                    return;
                }

                if (grid.Bits(to, CellShape.Middle) != 0)
                {
                    return;
                }
            }
        }

        // Down through what holds you up: a false floor, a hatch, or a floor that has to be smashed.
        private void FallThrough(int a, ulong middle, int feet)
        {
            if (((middle >> (feet - 1)) & 1) == 0 || at.Through[a])
            {
                return;
            }

            int support = feet - 1 >= 8 ? a : a - grid.Layer;
            int floor = Owner(support);
            if (floor == NoOwner)
            {
                return;
            }

            BlockShapeInfo info = grid.Info(support);
            float cost = 2f;
            smashes = false;
            if (!info.Has(BlockTraits.FalseFloor))
            {
                blockers.Clear();
                blockers.Add(floor);
                if (!Price(a, a, true, out cost))
                {
                    return;
                }

                cost += info.Has(BlockTraits.Door) ? 0f : costs.DigDown;
            }

            for (int depth = 1, to = a - grid.Layer; depth <= costs.DeepestDrop && to >= 0; depth++, to -= grid.Layer)
            {
                int stands = StandWithout(to, floor, NoOwner);
                if (stands >= 0)
                {
                    float height = depth + ((feet - 8 - stands) / 8f);
                    Offer(a, to, stands, Ladder(to) ? StepKind.Climb : StepKind.Drop, 1f + cost + DropCost(height), Stand(to) < 0);
                    return;
                }

                if (grid.Bits(to, CellShape.Middle) != 0 && Owner(to) != floor)
                {
                    return;
                }
            }
        }

        /// <summary>Whether this is a whole piece of building, not something flimsy or cracked, and no door.</summary>
        internal bool Sound(int block) =>
            !grid.Info(block).Has(BlockTraits.Door) && grid.HealthLeft(block) >= costs.SoundHealth && grid.Info(block).Name.IndexOf("Boarded", StringComparison.Ordinal) < 0;

        /// <summary>Whether this door, once locked, is one to find the key or a way round for, not one that's there to be smashed.</summary>
        internal bool Firm(int door) =>
            grid.HealthLeft(door) > Math.Max(costs.FlimsyDoor, costs.CrackedDoor * grid.Info(door).Health);

        private bool NeedsSmashing(int owner)
        {
            BlockShapeInfo info = grid.Info(owner);
            return !info.Has(BlockTraits.Door) || StillLocked(owner);
        }

        private bool StillLocked(int owner) => grid.Locked.Contains(owner) && (s.Opened == null || !s.Opened.Contains(owner));

        // What it costs to get every block in the list out of the way, if that can be done.
        private bool Price(int from, int to, bool vertical, out float cost)
        {
            cost = 0f;
            smashes = false;
            foreach (int owner in blockers)
            {
                if (owner < 0)
                {
                    return false;
                }

                BlockShapeInfo info = grid.Info(owner);
                bool door = info.Has(BlockTraits.Door);
                if (door && !StillLocked(owner))
                {
                    cost += costs.Door;
                    continue;
                }

                float health = grid.HealthLeft(owner);
                if (!s.Smashing || info.Has(BlockTraits.Unbreakable) || (!door && health > costs.ToughestBlock))
                {
                    return false;
                }

                bool firm = door ? Firm(owner) : Sound(owner);
                if (firm && !s.Forcing)
                {
                    return false;
                }

                smashes = true;
                cost += costs.Smash + (door ? (firm ? costs.Locked : 0f) + Math.Min(costs.PickLock, costs.SmashPerHealth * health) : costs.SmashPerHealth * health);
                if (door && grid.OpenedBy.ContainsKey(owner))
                {
                    cost += costs.Keyed;
                }

                if (!door && firm)
                {
                    cost += costs.SoundWall;
                }

                if (!door && !vertical && Outside(from) && !Outside(to))
                {
                    cost += costs.BreakIn;
                }
            }

            return true;
        }

        private sealed class Heap
        {
            private float[] keys = new float[1024];
            private int[] cells = new int[1024];
            private int count;

            internal void Clear() => count = 0;

            internal void Push(float key, int cell)
            {
                if (count == keys.Length)
                {
                    Array.Resize(ref keys, count * 2);
                    Array.Resize(ref cells, count * 2);
                }

                int i = count++;
                while (i > 0)
                {
                    int parent = (i - 1) / 2;
                    if (keys[parent] <= key)
                    {
                        break;
                    }

                    keys[i] = keys[parent];
                    cells[i] = cells[parent];
                    i = parent;
                }

                keys[i] = key;
                cells[i] = cell;
            }

            internal bool Pop(out int cell)
            {
                if (count == 0)
                {
                    cell = -1;
                    return false;
                }

                cell = cells[0];
                float key = keys[--count];
                int last = cells[count], i = 0;
                while (true)
                {
                    int child = (2 * i) + 1;
                    if (child >= count)
                    {
                        break;
                    }

                    if (child + 1 < count && keys[child + 1] < keys[child])
                    {
                        child++;
                    }

                    if (keys[child] >= key)
                    {
                        break;
                    }

                    keys[i] = keys[child];
                    cells[i] = cells[child];
                    i = child;
                }

                keys[i] = key;
                cells[i] = last;
                return true;
            }
        }
    }
}
