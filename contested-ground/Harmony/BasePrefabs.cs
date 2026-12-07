using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// The hand-built base POIs (Prefabs/POIs/cg_base_*). Every placed copy becomes a faction
    /// base. Posts are where sentries stand on the watch towers, as feet positions in the
    /// prefab's own coordinates (as the prefab editor shows them, before world generation turns
    /// the POI).
    /// </summary>
    internal sealed class BasePrefab
    {
        internal static readonly BasePrefab[] All =
        {
            new BasePrefab("cg_base_prison", new Vector3(1.5f, 38f, 97.5f), new Vector3(97.5f, 38f, 98.5f), new Vector3(98.5f, 38f, 16.5f), new Vector3(2.5f, 38f, 15.5f)),
            new BasePrefab("cg_base_school", new Vector3(12.5f, 16f, 72.5f), new Vector3(53.5f, 16f, 73.5f), new Vector3(54.5f, 16f, 27.5f), new Vector3(13.5f, 16f, 26.5f)),
            new BasePrefab("cg_base_pillbox", new Vector3(2.5f, 10f, 22.5f), new Vector3(22.5f, 10f, 22.5f), new Vector3(22.5f, 10f, 2.5f), new Vector3(2.5f, 10f, 2.5f)),
            new BasePrefab("cg_base_outpost", new Vector3(25.5f, 13f, 85.5f), new Vector3(25.5f, 13f, 36.5f), new Vector3(108.5f, 13f, 53.5f), new Vector3(108.5f, 13f, 87.5f)),
            new BasePrefab("cg_base_crackabook", new Vector3(12.5f, 47f, 19.5f), new Vector3(44.5f, 47f, 46.5f), new Vector3(13.5f, 47f, 52.5f), new Vector3(45.5f, 46f, 23.5f)),
        };

        internal readonly string Name;
        internal readonly Vector3[] Posts;

        private BasePrefab(string name, params Vector3[] posts)
        {
            Name = name;
            Posts = posts;
        }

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
