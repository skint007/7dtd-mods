using System.Collections.Generic;
using UnityEngine;

namespace PoiGps
{
    /// <summary>
    /// Reads what the planner needs to know about a block at a rotation from the game: the space it really
    /// takes, from the same collision geometry the player bumps into, and what it takes to get past it.
    /// Main thread only. Each block and rotation is read once per session.
    /// </summary>
    internal static class BlockReader
    {
        private static readonly Dictionary<int, BlockShapeInfo> Known = new Dictionary<int, BlockShapeInfo>();
        private static readonly List<Collider> Colliders = new List<Collider>();

        /// <summary>Block numbers belong to one world.</summary>
        internal static void Clear() => Known.Clear();

        internal static bool TryGetKnown(BlockValue value, out BlockShapeInfo info) => Known.TryGetValue(Key(value), out info);

        private static int Key(BlockValue value) => value.type | (value.rotation << 16);

        /// <summary>The block as the planner sees it, or null for one a player walks straight through.</summary>
        internal static BlockShapeInfo Get(BlockValue value)
        {
            int key = Key(value);
            if (!Known.TryGetValue(key, out BlockShapeInfo info))
            {
                try
                {
                    info = Read(value);
                }
                catch (System.Exception e)
                {
                    // An odd block from some mod: a full cube is the safe guess.
                    Log.Warning($"[POI GPS] Could not read the shape of {value.Block?.GetBlockName()}: {e.Message}");
                    var voxels = new Voxels(Single);
                    Fill(voxels, new Vector3(0.5f, 0.5f, 0.5f), new Vector3(0.5f, 0f, 0f), new Vector3(0f, 0.5f, 0f), new Vector3(0f, 0f, 0.5f));
                    info = new BlockShapeInfo { Name = value.Block?.GetBlockName(), Health = 1000f, Cells = voxels.ToCells() };
                }

                Known[key] = info;
            }

            return info;
        }

        private static readonly List<int[]> Single = new List<int[]> { new[] { 0, 0, 0 } };

        private static BlockShapeInfo Read(BlockValue value)
        {
            Block block = value.Block;
            bool ladder = block.IsElevator(value.rotation);
            if ((!block.IsCollideMovement && !ladder) || block is BlockSleeper)
            {
                return null;
            }

            var info = new BlockShapeInfo { Name = block.GetBlockName(), Health = Health(block) };
            if (ladder)
            {
                info.Traits |= BlockTraits.Ladder;
            }

            if (IsDoor(block))
            {
                info.Traits |= BlockTraits.Door;
            }

            if (block is BlockTrapDoor)
            {
                info.Traits |= BlockTraits.FalseFloor;
            }

            if (block.shape.IsTerrain() || value.isTerrain)
            {
                info.Traits |= BlockTraits.Unbreakable;
            }

            List<int[]> cells = Footprint(block, value);
            var voxels = new Voxels(cells);
            if (block.IsCollideMovement)
            {
                if (block.shape is BlockShapeNew shape)
                {
                    ReadShape(voxels, shape, value.rotation);
                }
                else if (block.shape is BlockShapeModelEntity model)
                {
                    ReadModel(voxels, block, model, value);
                }
                else
                {
                    Fill(voxels, new Vector3(0.5f, 0.5f, 0.5f), new Vector3(0.5f, 0f, 0f), new Vector3(0f, 0.5f, 0f), new Vector3(0f, 0f, 0.5f));
                }
            }

            info.Cells = voxels.ToCells();
            if (block.isOversized)
            {
                info.Cells = System.Array.FindAll(info.Cells, c => (c.X == 0 && c.Y == 0 && c.Z == 0) || (c.MiddleBits | c.EastBits | c.WestBits | c.NorthBits | c.SouthBits) != 0);
            }

            return info;
        }

        private static bool IsDoor(Block block) =>
            block is BlockPoweredDoor || block.HasTag(BlockTags.Door) || block.HasTag(BlockTags.ClosetDoor)
            || (block is BlockCompositeTileEntity composite && composite.CompositeData != null && composite.CompositeData.HasFeature<TEFeatureDoor>());

        // Everything that has to be knocked down before you can walk through.
        private static float Health(Block block)
        {
            float health = 0f;
            for (int i = 0; i < 6 && block != null && block.IsCollideMovement; i++)
            {
                health += block.MaxDamage;
                block = block.DowngradeBlock.isair ? null : block.DowngradeBlock.Block;
            }

            return health;
        }

        private static List<int[]> Footprint(Block block, BlockValue value)
        {
            var cells = new List<int[]> { new[] { 0, 0, 0 } };
            if (block.isOversized)
            {
                // Car wrecks and the like: one cell to the game, but the model sticks out over those around it.
                OversizedBlockUtils.GetWorldAlignedBoundsExtents(Vector3i.zero, block.shape.GetRotation(value), block.oversizedBounds, out Vector3i min, out Vector3i max);
                for (int y = min.y; y <= max.y; y++)
                {
                    for (int z = min.z; z <= max.z; z++)
                    {
                        for (int x = min.x; x <= max.x; x++)
                        {
                            if (x != 0 || y != 0 || z != 0)
                            {
                                cells.Add(new[] { x, y, z });
                            }
                        }
                    }
                }

                return cells;
            }

            if (!block.isMultiBlock)
            {
                return Single;
            }

            for (int i = 0; i < block.multiBlockPos.Length; i++)
            {
                Vector3i at = block.multiBlockPos.Get(i, value.type, value.rotation);
                if (at != Vector3i.zero)
                {
                    cells.Add(new[] { at.x, at.y, at.z });
                }
            }

            return cells;
        }

        // The same meshes and turn the game builds its collision mesh from (BlockShapeNew.renderFace).
        private static void ReadShape(Voxels voxels, BlockShapeNew shape, int rotation)
        {
            Quaternion turn = BlockShapeNew.GetRotationStatic(rotation);
            Vector3 centre = BlockShapeNew.centerOffsetV;
            for (int face = 0; face < shape.colliderMeshes.Length; face++)
            {
                BlockShapeNew.MySimpleMesh mesh = shape.colliderMeshes[face] ?? shape.visualMeshes[face];
                if (mesh == null)
                {
                    continue;
                }

                for (int i = 0; i + 2 < mesh.Indices.Count; i += 3)
                {
                    Triangle(voxels,
                        (turn * (mesh.Vertices[mesh.Indices[i]] + centre)) - centre,
                        (turn * (mesh.Vertices[mesh.Indices[i + 1]] + centre)) - centre,
                        (turn * (mesh.Vertices[mesh.Indices[i + 2]] + centre)) - centre);
                }
            }
        }

        private static void ReadModel(Voxels voxels, Block block, BlockShapeModelEntity model, BlockValue value)
        {
            Transform prefab = model.getPrefab();
            if (prefab == null)
            {
                return;
            }

            Quaternion turn = model.GetRotation(value);
            Vector3 at = model.GetRotatedOffset(block, turn) + new Vector3(0.5f, 0f, 0.5f);
            // From the model's own root, whose place, turn and scale the game replaces when it puts one down.
            Matrix4x4 place = Matrix4x4.TRS(at, turn, Vector3.one) * prefab.worldToLocalMatrix;
            prefab.GetComponentsInChildren(true, Colliders);
            foreach (Collider collider in Colliders)
            {
                if (collider.isTrigger || !collider.enabled || !Active(collider.transform, prefab))
                {
                    continue;
                }

                Matrix4x4 to = place * collider.transform.localToWorldMatrix;
                switch (collider)
                {
                    case BoxCollider box:
                        Oriented(voxels, to, box.center, box.size * 0.5f);
                        break;
                    case CapsuleCollider capsule:
                        Vector3 half = Vector3.one * (capsule.radius * 0.8f);
                        half[capsule.direction] = Mathf.Max(capsule.height * 0.5f, capsule.radius);
                        Oriented(voxels, to, capsule.center, half);
                        break;
                    case SphereCollider sphere:
                        Oriented(voxels, to, sphere.center, Vector3.one * (sphere.radius * 0.7f));
                        break;
                    case MeshCollider mesh when mesh.sharedMesh != null:
                        ReadMesh(voxels, to, mesh.sharedMesh);
                        break;
                }
            }

            Colliders.Clear();
        }

        // A model that isn't in the scene counts as inactive as a whole, so this goes by each part's own switch.
        private static bool Active(Transform part, Transform root)
        {
            for (; part != null && part != root; part = part.parent)
            {
                if (!part.gameObject.activeSelf)
                {
                    return false;
                }
            }

            return true;
        }

        private static void ReadMesh(Voxels voxels, Matrix4x4 to, Mesh mesh)
        {
            if (!mesh.isReadable || mesh.vertexCount > 1500)
            {
                Oriented(voxels, to, mesh.bounds.center, mesh.bounds.extents);
                return;
            }

            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i] = to.MultiplyPoint3x4(vertices[i]);
            }

            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                Triangle(voxels, vertices[triangles[i]], vertices[triangles[i + 1]], vertices[triangles[i + 2]]);
            }
        }

        private static void Oriented(Voxels voxels, Matrix4x4 to, Vector3 centre, Vector3 half) =>
            Fill(voxels, to.MultiplyPoint3x4(centre), to.MultiplyVector(new Vector3(half.x, 0f, 0f)), to.MultiplyVector(new Vector3(0f, half.y, 0f)), to.MultiplyVector(new Vector3(0f, 0f, half.z)));

        private static void Fill(Voxels voxels, Vector3 centre, Vector3 a, Vector3 b, Vector3 c) =>
            voxels.Box(new[] { centre.x, centre.y, centre.z }, new[] { a.x, a.y, a.z }, new[] { b.x, b.y, b.z }, new[] { c.x, c.y, c.z });

        private static void Triangle(Voxels voxels, Vector3 a, Vector3 b, Vector3 c) => voxels.Triangle(a.x, a.y, a.z, b.x, b.y, b.z, c.x, c.y, c.z);
    }
}
