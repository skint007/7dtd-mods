using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Turns a trader compound's fence into a fort: a ring of concrete wall just outside the
    /// compound's trader protection, three high with crenellations on top, a gate gap in the middle of each
    /// side, and a steel pillar at each corner. Server only.
    ///
    /// Each base is fortified once, the first time a player is near enough for all of its
    /// perimeter to be loaded. Walls follow the terrain, never replace existing blocks, and
    /// sit outside the trader protection, so zombies and attackers can breach them.
    /// </summary>
    internal static class Fortifications
    {
        private const int Offset = 2;
        private const int WallHeight = 3;
        private const int PillarHeight = 5;
        private const int GateHalfWidth = 3;

        private static bool warned;

        internal static void Update()
        {
            if (!Settings.FortifyBases)
            {
                return;
            }

            foreach (FactionBase b in FactionServer.Territory.Bases)
            {
                if (!b.Fortified && b.Live && Fortify(b))
                {
                    b.Fortified = true;
                    FactionServer.Changed();
                }
            }
        }

        /// <summary>Builds the walls. Returns false if part of the perimeter isn't loaded yet.</summary>
        internal static bool Fortify(FactionBase b)
        {
            World world = GameManager.Instance.World;
            BlockValue wall = Block.GetBlockValue("concreteShapes:cube");
            BlockValue pillar = Block.GetBlockValue("steelShapes:cube");
            if (wall.isair || pillar.isair)
            {
                if (!warned)
                {
                    warned = true;
                    Debug.LogWarning("[ContestedGround] Can't fortify bases: concreteShapes:cube or steelShapes:cube is missing.");
                }

                return true;
            }

            Ring(world, b, out int x0, out int z0, out int x1, out int z1);
            List<Vector2i> ring = Perimeter(x0, z0, x1, z1);
            foreach (Vector2i cell in ring)
            {
                if (world.GetChunkFromWorldPos(cell.x, 0, cell.y) == null)
                {
                    return false;
                }
            }

            int midX = (x0 + x1) / 2;
            int midZ = (z0 + z1) / 2;
            List<BlockChangeInfo> changes = new List<BlockChangeInfo>();
            foreach (Vector2i cell in ring)
            {
                bool onXSide = cell.y == z0 || cell.y == z1;
                bool gate = onXSide ? Mathf.Abs(cell.x - midX) <= GateHalfWidth : Mathf.Abs(cell.y - midZ) <= GateHalfWidth;
                bool corner = (cell.x == x0 || cell.x == x1) && (cell.y == z0 || cell.y == z1);
                if (gate && !corner)
                {
                    continue;
                }

                int ground = world.GetTerrainHeight(cell.x, cell.y);
                if (ground <= 0)
                {
                    continue;
                }

                int height = corner ? PillarHeight : WallHeight + ((cell.x + cell.y) % 2 == 0 ? 1 : 0);
                for (int y = ground + 1; y <= ground + height && y < 254; y++)
                {
                    Vector3i pos = new Vector3i(cell.x, y, cell.y);
                    if (world.GetBlock(pos).isair)
                    {
                        changes.Add(new BlockChangeInfo(pos, corner ? pillar : wall, _updateLight: true));
                    }
                }
            }

            if (changes.Count > 0)
            {
                world.SetBlocksRPC(changes);
            }

            Debug.Log($"[ContestedGround] Fortified base #{b.Id} with {changes.Count} blocks.");
            return true;
        }

        /// <summary>
        /// Standing spots on top of the corner pillars, for sentries. Leaves out corners whose
        /// pillar is gone or isn't loaded.
        /// </summary>
        internal static List<Vector3> Lookouts(FactionBase b)
        {
            World world = GameManager.Instance.World;
            int steel = Block.GetBlockValue("steelShapes:cube").type;
            Ring(world, b, out int x0, out int z0, out int x1, out int z1);
            // Forts built before the ring moved out have their pillars one step in.
            int ox0 = b.Position.x - 2, oz0 = b.Position.z - 2, ox1 = b.Position.x + b.Size.x + 1, oz1 = b.Position.z + b.Size.z + 1;
            List<Vector3> spots = new List<Vector3>();
            Vector2i[] corners =
            {
                new Vector2i(x0, z0), new Vector2i(x1, z0), new Vector2i(x0, z1), new Vector2i(x1, z1),
                new Vector2i(ox0, oz0), new Vector2i(ox1, oz0), new Vector2i(ox0, oz1), new Vector2i(ox1, oz1),
            };
            foreach (Vector2i corner in corners.Distinct())
            {
                if (world.GetChunkFromWorldPos(corner.x, 0, corner.y) == null)
                {
                    continue;
                }

                Vector3i top = new Vector3i(corner.x, world.GetTerrainHeight(corner.x, corner.y) + PillarHeight, corner.y);
                if (world.GetBlock(top).type == steel && world.GetBlock(top + Vector3i.up).isair && world.GetBlock(top + 2 * Vector3i.up).isair)
                {
                    spots.Add(new Vector3(corner.x + 0.5f, top.y + 1f, corner.y + 0.5f));
                }
            }

            return spots;
        }

        // The wall's footprint: one block outside vanilla's trader protection (the prefab plus
        // its protect padding, edges included), so zombies and attackers can break every side.
        private static void Ring(World world, FactionBase b, out int x0, out int z0, out int x1, out int z1)
        {
            TraderArea area = world.TraderAreas?.Find(a => a.Position.x == b.Position.x && a.Position.z == b.Position.z);
            if (area != null)
            {
                x0 = area.AreaBounds.xMin - 1;
                z0 = area.AreaBounds.zMin - 1;
                x1 = area.AreaBounds.xMax + 1;
                z1 = area.AreaBounds.zMax + 1;
                return;
            }

            x0 = b.Position.x - Offset;
            z0 = b.Position.z - Offset;
            x1 = b.Position.x + b.Size.x + Offset;
            z1 = b.Position.z + b.Size.z + Offset;
        }

        private static List<Vector2i> Perimeter(int x0, int z0, int x1, int z1)
        {
            List<Vector2i> cells = new List<Vector2i>();
            for (int x = x0; x <= x1; x++)
            {
                cells.Add(new Vector2i(x, z0));
                cells.Add(new Vector2i(x, z1));
            }

            for (int z = z0 + 1; z < z1; z++)
            {
                cells.Add(new Vector2i(x0, z));
                cells.Add(new Vector2i(x1, z));
            }

            return cells;
        }
    }
}
