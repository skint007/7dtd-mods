using System;
using System.Collections.Generic;
using System.Threading;

namespace PoiGps
{
    /// <summary>
    /// The blocks in and just around a POI at one moment, in the planner's own terms. Filled on the
    /// game's main thread, then only read, so the search can run on another one.
    /// </summary>
    internal sealed class PoiGrid
    {
        internal readonly int SizeX, SizeY, SizeZ;
        internal readonly int Layer;

        /// <summary>Cells that hold a locked door's own (parent) block.</summary>
        internal readonly HashSet<int> Locked = new HashSet<int>();
        /// <summary>
        /// Doors that key racks, switches or buttons can still open, by the door's parent cell. Every entry of the
        /// list has to be seen to, by any one of the controls in it.
        /// </summary>
        internal readonly Dictionary<int, List<int[]>> OpenedBy = new Dictionary<int, List<int[]>>();
        /// <summary>The same for a switch that needs others used before it works itself.</summary>
        internal readonly Dictionary<int, List<int[]>> PoweredBy = new Dictionary<int, List<int[]>>();

        /// <summary>Damage blocks have already taken, by parent cell. POI builders crack the blocks they mean you to smash.</summary>
        internal readonly Dictionary<int, int> Damage = new Dictionary<int, int>();

        private ushort[] shape;
        private int[] owner;
        private bool[] water;
        private readonly List<CellShape> shapes = new List<CellShape> { default };
        private readonly List<BlockShapeInfo> infos = new List<BlockShapeInfo> { new BlockShapeInfo { Name = "air" } };
        private readonly Dictionary<BlockShapeInfo, int> firstShape = new Dictionary<BlockShapeInfo, int>();

        internal PoiGrid(int sizeX, int sizeY, int sizeZ)
        {
            SizeX = sizeX;
            SizeY = sizeY;
            SizeZ = sizeZ;
            Layer = sizeX * sizeZ;
            Count = Layer * sizeY;
            Arrays spare = Interlocked.Exchange(ref free, null);
            if (spare == null || spare.Shape.Length < Count)
            {
                spare = new Arrays { Shape = new ushort[Count], Owner = new int[Count], Water = new bool[Count] };
            }
            else
            {
                Array.Clear(spare.Shape, 0, Count);
                Array.Clear(spare.Water, 0, Count);
            }

            shape = spare.Shape;
            owner = spare.Owner;
            water = spare.Water;
        }

        private sealed class Arrays
        {
            internal ushort[] Shape;
            internal int[] Owner;
            internal bool[] Water;
        }

        // The last grid's memory, for the next one. Big enough that making it anew each time would show.
        private static Arrays free;

        /// <summary>Hands the grid's memory on. Nothing may use the grid after this.</summary>
        internal void Release()
        {
            Interlocked.Exchange(ref free, new Arrays { Shape = shape, Owner = owner, Water = water });
            shape = null;
            owner = null;
            water = null;
        }

        internal static void Forget() => Interlocked.Exchange(ref free, null);

        internal readonly int Count;

        internal int Index(int x, int y, int z) => x + (SizeX * z) + (Layer * y);

        internal bool Contains(int x, int y, int z) => (uint)x < (uint)SizeX && (uint)y < (uint)SizeY && (uint)z < (uint)SizeZ;

        internal int X(int cell) => cell % SizeX;

        internal int Y(int cell) => cell / Layer;

        internal int Z(int cell) => cell / SizeX % SizeZ;

        /// <summary>Puts a block down by its parent cell, with every other cell it takes.</summary>
        internal void Put(int x, int y, int z, BlockShapeInfo info)
        {
            if (info.Cells.Length == 0)
            {
                return;
            }

            if (!firstShape.TryGetValue(info, out int first))
            {
                first = shapes.Count;
                if (first + info.Cells.Length > ushort.MaxValue)
                {
                    return;
                }

                firstShape[info] = first;
                foreach (CellShape cell in info.Cells)
                {
                    shapes.Add(cell);
                    infos.Add(info);
                }
            }

            int parent = Contains(x, y, z) ? Index(x, y, z) : -1;
            for (int i = 0; i < info.Cells.Length; i++)
            {
                CellShape cell = info.Cells[i];
                int cx = x + cell.X, cy = y + cell.Y, cz = z + cell.Z;
                if (!Contains(cx, cy, cz))
                {
                    continue;
                }

                // Where two blocks claim a cell, the one whose own cell it is wins.
                int at = Index(cx, cy, cz);
                if (i == 0 || shape[at] == 0)
                {
                    shape[at] = (ushort)(first + i);
                    owner[at] = parent < 0 ? at : parent;
                }
            }
        }

        internal void PutWater(int x, int y, int z) => water[Index(x, y, z)] = true;

        /// <summary>Whether this cell is in a part of the world the game has at hand.</summary>
        internal bool Loaded(int cell) => (uint)cell < (uint)Count && !Info(cell).Has(BlockTraits.NotLoaded);

        internal bool Water(int cell) => (uint)cell < (uint)Count && water[cell];

        internal BlockShapeInfo Info(int cell) => (uint)cell < (uint)Count ? infos[shape[cell]] : infos[0];

        /// <summary>What it still takes to get through the block with this parent cell.</summary>
        internal float HealthLeft(int block) => Math.Max(1f, Info(block).Health - (Damage.TryGetValue(block, out int damage) ? damage : 0));

        internal int Owner(int cell) => (uint)cell >= (uint)Count || shape[cell] == 0 ? -1 : owner[cell];

        /// <summary>One side view of a cell. Below the grid counts as solid, above it as air.</summary>
        internal int Bits(int cell, int view)
        {
            if (cell < 0)
            {
                return 0xFF;
            }

            if (cell >= Count)
            {
                return 0;
            }

            int s = shape[cell];
            return s == 0 ? 0 : shapes[s][view];
        }

        /// <summary>The same view of four cells from this one up, the lowest in the lowest byte.</summary>
        internal uint Column(int cell, int view) =>
            (uint)(Bits(cell, view) | (Bits(cell + Layer, view) << 8) | (Bits(cell + (2 * Layer), view) << 16) | (Bits(cell + (3 * Layer), view) << 24));
    }
}
