using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace PoiGps
{
    /// <summary>
    /// Copies the blocks in and around a POI into a <see cref="PoiGrid"/>, a little each frame. Main thread only.
    /// </summary>
    internal sealed class WorldReader
    {
        // How far round the POI's box to look, for a way round the outside and for a player who stands next to it.
        private const int Around = 8, Under = 2, Over = 4;
        private const double MillisecondsPerFrame = 2.5;

        private static readonly BlockShapeInfo Solid = Full("terrain", BlockTraits.Unbreakable);
        private static readonly BlockShapeInfo NotLoaded = Full("not loaded", BlockTraits.Unbreakable | BlockTraits.NotLoaded);

        private static readonly Stopwatch Clock = new Stopwatch();

        private readonly World world;
        private int chunkX, chunkZ, layer, column;

        /// <summary>The world block at the grid's corner.</summary>
        internal readonly Vector3i Corner;

        internal readonly PoiGrid Grid;

        /// <summary>The key racks, switches and buttons that are there, and how they stand.</summary>
        internal readonly Dictionary<int, ControlState> Controls = new Dictionary<int, ControlState>();

        /// <summary>Milliseconds this took on the main thread so far, and the most in one frame.</summary>
        internal double Spent { get; private set; }

        internal double Worst { get; private set; }

        internal WorldReader(World world, Vector3i min, Vector3i size, Vector3i player)
        {
            this.world = world;
            Vector3i low = min - new Vector3i(Around, Under, Around), high = min + size + new Vector3i(Around, Over, Around);
            low = Vector3i.Min(low, player - new Vector3i(3, 3, 3));
            high = Vector3i.Max(high, player + new Vector3i(4, 5, 4));
            low.y = Mathf.Max(low.y, 0);
            high.y = Mathf.Min(high.y, 256);
            Corner = low;
            Grid = new PoiGrid(high.x - low.x, high.y - low.y, high.z - low.z);
            chunkX = World.toChunkXZ(low.x);
            chunkZ = World.toChunkXZ(low.z);
        }

        private static BlockShapeInfo Full(string name, BlockTraits traits) => new BlockShapeInfo
        {
            Name = name,
            Traits = traits,
            Health = float.MaxValue,
            Cells = new[] { new CellShape { MiddleBits = 0xFF, EastBits = 0xFF, WestBits = 0xFF, NorthBits = 0xFF, SouthBits = 0xFF } },
        };

        internal int CellAt(Vector3i block)
        {
            block -= Corner;
            return Grid.Contains(block.x, block.y, block.z) ? Grid.Index(block.x, block.y, block.z) : -1;
        }

        /// <summary>Reads on for this frame. True once everything is in.</summary>
        internal bool Read()
        {
            Clock.Restart();
            bool done = false;
            while (!done && Clock.Elapsed.TotalMilliseconds < MillisecondsPerFrame)
            {
                done = Next();
            }

            double spent = Clock.Elapsed.TotalMilliseconds;
            Spent += spent;
            Worst = System.Math.Max(Worst, spent);
            return done;
        }

        private bool Next()
        {
            var chunk = (Chunk)world.GetChunkSync(chunkX, chunkZ);
            int bottom = Corner.y >> 2, top = (Corner.y + Grid.SizeY - 1) >> 2;
            if (chunk == null)
            {
                Missing();
            }
            else if (bottom + layer <= top)
            {
                if (ReadLayer(chunk, bottom + layer))
                {
                    layer++;
                    column = 0;
                }

                return false;
            }
            else
            {
                ReadDoors(chunk);
            }

            layer = column = 0;
            chunkX++;
            if (chunkX > World.toChunkXZ(Corner.x + Grid.SizeX - 1))
            {
                chunkX = World.toChunkXZ(Corner.x);
                chunkZ++;
                if (chunkZ > World.toChunkXZ(Corner.z + Grid.SizeZ - 1))
                {
                    return true;
                }
            }

            return false;
        }

        // The part of the grid this chunk covers, as x and z in the chunk.
        private void Overlap(out int x0, out int x1, out int z0, out int z1)
        {
            x0 = Mathf.Max(0, Corner.x - (chunkX * 16));
            x1 = Mathf.Min(16, Corner.x + Grid.SizeX - (chunkX * 16));
            z0 = Mathf.Max(0, Corner.z - (chunkZ * 16));
            z1 = Mathf.Min(16, Corner.z + Grid.SizeZ - (chunkZ * 16));
        }

        // Nobody can tell what's in a part of the world this client hasn't got, so no way leads through it.
        private void Missing()
        {
            Overlap(out int x0, out int x1, out int z0, out int z1);
            for (int y = 0; y < Grid.SizeY; y++)
            {
                for (int z = z0; z < z1; z++)
                {
                    for (int x = x0; x < x1; x++)
                    {
                        Grid.Put((chunkX * 16) + x - Corner.x, y, (chunkZ * 16) + z - Corner.z, NotLoaded);
                    }
                }
            }
        }

        // Four cells of height in one chunk, column by column. False when the frame's time ran out before the end,
        // which happens when there are blocks whose shape hasn't been read before.
        private bool ReadLayer(Chunk chunk, int index)
        {
            Overlap(out int x0, out int x1, out int z0, out int z1);
            ChunkBlockLayer blocks = chunk.m_BlockLayers[index];
            bool empty = blocks == null || (blocks.m_Lower8Bits == null && blocks.m_Upper24Bits == null && blocks.lower8BitSameValue == 0);
            // Not IsDefaultLayer: that one tidies the world's own water data as it looks.
            bool dry = chunk.chnWater.HasSameValue(index * 4) && chunk.chnWater.GetSameValue(index * 4) == 0;
            if (empty && dry)
            {
                return true;
            }

            int bottom = Mathf.Max(index * 4, Corner.y), top = Mathf.Min((index * 4) + 4, Corner.y + Grid.SizeY), wide = x1 - x0;
            for (; column < wide * (z1 - z0); column++)
            {
                if (Clock.Elapsed.TotalMilliseconds > MillisecondsPerFrame)
                {
                    return false;
                }

                int x = x0 + (column % wide), z = z0 + (column / wide);
                int gx = (chunkX * 16) + x - Corner.x, gz = (chunkZ * 16) + z - Corner.z;
                for (int y = bottom; y < top; y++)
                {
                    if (!dry && chunk.GetWater(x, y, z).HasMass())
                    {
                        Grid.PutWater(gx, y - Corner.y, gz);
                    }

                    BlockValue value = empty ? BlockValue.Air : blocks.GetAt(x, y, z);
                    if (!value.isair && !value.ischild)
                    {
                        ReadBlock(chunk, value, x, y, z, gx, y - Corner.y, gz);
                    }
                }
            }

            return true;
        }

        private void ReadBlock(Chunk chunk, BlockValue value, int x, int y, int z, int gx, int gy, int gz)
        {
            if (!value.isTerrain && StateOf(value, new Vector3i((chunkX * 16) + x, y, (chunkZ * 16) + z)) is ControlState state)
            {
                Controls[Grid.Index(gx, gy, gz)] = state;
            }

            BlockShapeInfo info = value.isTerrain ? Solid : BlockReader.Get(value);
            if (info == null)
            {
                return;
            }

            Grid.Put(gx, gy, gz, info);
            int damage = info == Solid ? 0 : chunk.GetDamage(x, y, z);
            if (damage > 0)
            {
                Grid.Damage[Grid.Index(gx, gy, gz)] = damage;
            }
        }

        // By the same bits the blocks themselves go by when a player presses E on them. Null for any other block,
        // and for a generator nobody has a quest for.
        private static ControlState? StateOf(BlockValue value, Vector3i at)
        {
            switch (value.Block)
            {
                case BlockActivate _:
                    return ControlState.Ready;
                case BlockActivateSingle _:
                    return (value.meta & BlockActivateSingle.cMetaOn) != 0 ? ControlState.On : ControlState.Ready;
                case BlockActivateSwitch _:
                    return (value.meta & BlockActivateSwitch.cMetaOn) != 0 ? ControlState.On
                        : (value.meta & BlockActivateSwitch.cMetaPowered) != 0 ? ControlState.Ready : ControlState.Unpowered;
                case BlockQuestActivate _ when value.meta2 == 4:
                    return ControlState.On;
                case BlockQuestActivate _ when value.meta2 == 1 && QuestEventManager.Current.ActiveQuestBlocks.Contains(at):
                    return ControlState.Ready;
                default:
                    return null;
            }
        }

        private void ReadDoors(Chunk chunk)
        {
            foreach (TileEntity entity in chunk.GetTileEntities().list)
            {
                int cell = CellAt(entity.ToWorldPos());
                if (cell >= 0 && Grid.Info(cell).Has(BlockTraits.Door) && entity.TryGetSelfOrFeature(out ILockable door) && door.IsLocked())
                {
                    Grid.Locked.Add(cell);
                }
            }
        }
    }
}
