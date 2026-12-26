using System;
using System.Collections.Generic;

namespace PoiGps
{
    [Flags]
    internal enum BlockTraits
    {
        None = 0,
        /// <summary>Opens for a player: a door, gate, hatch or shutter.</summary>
        Door = 1,
        /// <summary>A false floor, which gives way under whoever steps on it.</summary>
        FalseFloor = 2,
        Ladder = 4,
        /// <summary>Never dug or smashed: terrain, bedrock, trader walls.</summary>
        Unbreakable = 8,
        /// <summary>No block at all: a part of the world the game hasn't got at hand.</summary>
        NotLoaded = 16,
    }

    /// <summary>
    /// Which parts of one cell a block fills, as five side views. A body half a block wide passes
    /// through the middle of cells and faces, so per view one bit for each eighth of the cell's
    /// height is enough: the middle, and the strips from the middle to each side.
    /// </summary>
    internal struct CellShape
    {
        internal const int Middle = 0, East = 1, West = 2, North = 3, South = 4, Views = 5;

        // The cell of the block's own footprint this is, from its parent cell.
        internal int X, Y, Z;
        internal byte MiddleBits, EastBits, WestBits, NorthBits, SouthBits;

        internal byte this[int view] => view switch
        {
            Middle => MiddleBits,
            East => EastBits,
            West => WestBits,
            North => NorthBits,
            _ => SouthBits,
        };
    }

    /// <summary>A block at one rotation, as the planner sees it.</summary>
    internal sealed class BlockShapeInfo
    {
        internal string Name;
        internal BlockTraits Traits;
        /// <summary>Damage it takes to get through, every block it downgrades to on the way included.</summary>
        internal float Health;
        /// <summary>One entry per cell of the footprint, the parent cell first.</summary>
        internal CellShape[] Cells = Array.Empty<CellShape>();

        internal bool Has(BlockTraits trait) => (Traits & trait) != 0;
    }

    /// <summary>
    /// Turns collision geometry into <see cref="CellShape"/>s: points on the surface mark voxels
    /// (a quarter block wide, an eighth high), and closed hollows are filled.
    /// </summary>
    internal sealed class Voxels
    {
        private const int Wide = 4, High = 8;
        private const float Step = 0.11f, Inset = 0.015f;

        private readonly int minX, minY, minZ, sizeX, sizeY, sizeZ;
        private readonly bool[] filled;
        private readonly List<int[]> cells;

        /// <param name="cells">The block's footprint as x, y, z offsets from the parent cell.</param>
        internal Voxels(List<int[]> cells)
        {
            this.cells = cells;
            int maxX = 0, maxY = 0, maxZ = 0;
            foreach (int[] c in cells)
            {
                minX = Math.Min(minX, c[0]);
                minY = Math.Min(minY, c[1]);
                minZ = Math.Min(minZ, c[2]);
                maxX = Math.Max(maxX, c[0]);
                maxY = Math.Max(maxY, c[1]);
                maxZ = Math.Max(maxZ, c[2]);
            }

            // One empty voxel all round, so that Fill can start outside.
            sizeX = ((maxX - minX + 1) * Wide) + 2;
            sizeY = ((maxY - minY + 1) * High) + 2;
            sizeZ = ((maxZ - minZ + 1) * Wide) + 2;
            filled = new bool[sizeX * sizeY * sizeZ];
        }

        private void Mark(float x, float y, float z)
        {
            int i = (int)Math.Floor((x - minX) * Wide) + 1;
            int j = (int)Math.Floor((y - minY) * High) + 1;
            int k = (int)Math.Floor((z - minZ) * Wide) + 1;
            if (i > 0 && j > 0 && k > 0 && i < sizeX - 1 && j < sizeY - 1 && k < sizeZ - 1)
            {
                filled[i + (sizeX * (k + (sizeZ * j)))] = true;
            }
        }

        /// <summary>A triangle, moved in a little from its front so a face on a cell's edge stays in that cell.</summary>
        internal void Triangle(float ax, float ay, float az, float bx, float by, float bz, float cx, float cy, float cz)
        {
            float ux = bx - ax, uy = by - ay, uz = bz - az, vx = cx - ax, vy = cy - ay, vz = cz - az;
            float nx = (uy * vz) - (uz * vy), ny = (uz * vx) - (ux * vz), nz = (ux * vy) - (uy * vx);
            float n = (float)Math.Sqrt((nx * nx) + (ny * ny) + (nz * nz));
            if (n < 1e-6f)
            {
                return;
            }

            float s = -Inset / n;
            ax += nx * s;
            ay += ny * s;
            az += nz * s;
            float longest = Math.Max(Length(ux, uy, uz), Math.Max(Length(vx, vy, vz), Length(vx - ux, vy - uy, vz - uz)));
            int steps = Math.Max(1, (int)Math.Ceiling(longest / Step));
            for (int i = 0; i <= steps; i++)
            {
                for (int j = 0; j <= steps - i; j++)
                {
                    // Points sit just inside the edges, so a face ending on a cell's edge doesn't mark the next cell.
                    float p = 0.01f + (0.97f * i / steps), q = 0.01f + (0.97f * j / steps);
                    Mark(ax + (ux * p) + (vx * q), ay + (uy * p) + (vy * q), az + (uz * p) + (vz * q));
                }
            }
        }

        /// <summary>A solid box given by its centre and three half axes. Only its faces are marked: closed hollows get filled.</summary>
        internal void Box(float[] centre, float[] a, float[] b, float[] c)
        {
            int na = Count(a), nb = Count(b), nc = Count(c);
            for (int i = 0; i <= na; i++)
            {
                float u = Along(i, na, a);
                for (int j = 0; j <= nb; j++)
                {
                    float v = Along(j, nb, b);
                    bool face = i == 0 || i == na || j == 0 || j == nb;
                    for (int k = 0; k <= nc; k += face ? 1 : nc)
                    {
                        float w = Along(k, nc, c);
                        Mark(centre[0] + (a[0] * u) + (b[0] * v) + (c[0] * w),
                            centre[1] + (a[1] * u) + (b[1] * v) + (c[1] * w),
                            centre[2] + (a[2] * u) + (b[2] * v) + (c[2] * w));
                    }
                }
            }
        }

        private static int Count(float[] half) => Math.Min(120, Math.Max(1, (int)Math.Ceiling(2f * Length(half[0], half[1], half[2]) / Step)));

        private static float Along(int i, int n, float[] half)
        {
            float length = Length(half[0], half[1], half[2]);
            float inside = length > 2f * Inset ? 1f - (Inset / length) : 0f;
            return inside * ((2f * i / n) - 1f);
        }

        private static float Length(float x, float y, float z) => (float)Math.Sqrt((x * x) + (y * y) + (z * z));

        private void Fill()
        {
            var outside = new bool[filled.Length];
            var queue = new Queue<int>();
            outside[0] = true;
            queue.Enqueue(0);
            int layer = sizeX * sizeZ;
            while (queue.Count > 0)
            {
                int at = queue.Dequeue();
                int x = at % sizeX, z = at / sizeX % sizeZ, y = at / layer;
                Reach(x > 0, at - 1);
                Reach(x < sizeX - 1, at + 1);
                Reach(z > 0, at - sizeX);
                Reach(z < sizeZ - 1, at + sizeX);
                Reach(y > 0, at - layer);
                Reach(y < sizeY - 1, at + layer);
            }

            for (int i = 0; i < filled.Length; i++)
            {
                filled[i] |= !outside[i];
            }

            void Reach(bool inside, int next)
            {
                if (inside && !outside[next] && !filled[next])
                {
                    outside[next] = true;
                    queue.Enqueue(next);
                }
            }
        }

        internal CellShape[] ToCells()
        {
            Fill();
            var result = new CellShape[cells.Count];
            for (int c = 0; c < cells.Count; c++)
            {
                int[] cell = cells[c];
                var shape = new CellShape { X = cell[0], Y = cell[1], Z = cell[2] };
                int x0 = ((cell[0] - minX) * Wide) + 1, y0 = ((cell[1] - minY) * High) + 1, z0 = ((cell[2] - minZ) * Wide) + 1;
                for (int y = 0; y < High; y++)
                {
                    bool At(int x, int z) => filled[x0 + x + (sizeX * (z0 + z + (sizeZ * (y0 + y))))];
                    int bit = 1 << y;
                    if (At(1, 1) || At(2, 1) || At(1, 2) || At(2, 2))
                    {
                        shape.MiddleBits |= (byte)bit;
                    }

                    if (At(3, 1) || At(3, 2))
                    {
                        shape.EastBits |= (byte)bit;
                    }

                    if (At(0, 1) || At(0, 2))
                    {
                        shape.WestBits |= (byte)bit;
                    }

                    if (At(1, 3) || At(2, 3))
                    {
                        shape.NorthBits |= (byte)bit;
                    }

                    if (At(1, 0) || At(2, 0))
                    {
                        shape.SouthBits |= (byte)bit;
                    }
                }

                result[c] = shape;
            }

            return result;
        }
    }
}
