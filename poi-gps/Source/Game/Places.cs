using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PoiGps
{
    /// <summary>What the mod knows about one kind of POI: its maker's route, or else where its stash is, in cells of the prefab.</summary>
    internal sealed class Place
    {
        internal List<int[]> Route;
        internal List<int[]> Stash = new List<int[]>();
        /// <summary>What signals to what: key racks to doors, among others.</summary>
        internal List<PrefabFile.Trigger> Triggers = new List<PrefabFile.Trigger>();
    }

    /// <summary>Finds the POI the player is at, and what is known about it.</summary>
    internal static class Places
    {
        // How far from a POI's box still counts as next to it.
        private const int Near = 12;

        /// <summary>
        /// The places read so far in one world. Another world gets another one: the same name can be another
        /// building there, and a file still being read for the last world mustn't end up in the next.
        /// </summary>
        internal sealed class Cache
        {
            private readonly Dictionary<string, Place> places = new Dictionary<string, Place>();

            internal Place this[string name]
            {
                get
                {
                    lock (places)
                    {
                        return places.TryGetValue(name, out Place place) ? place : null;
                    }
                }

                set
                {
                    lock (places)
                    {
                        places[name] = value;
                    }
                }
            }
        }

        internal static Cache Known { get; private set; } = new Cache();

        /// <summary>For when the world is left.</summary>
        internal static void Clear()
        {
            Known = new Cache();
            Found.Clear();
        }

        private static readonly List<PrefabInstance> Found = new List<PrefabInstance>();
        private static Dictionary<string, string> routes;

        internal static string NameOf(PrefabInstance poi) => poi.location.Name ?? poi.prefab?.PrefabName ?? string.Empty;

        /// <summary>The path of the POI's prefab files, without an extension. Main thread only.</summary>
        internal static string FileOf(PrefabInstance poi)
        {
            // On someone else's server the game leaves the folder out, so look the prefab up by its name.
            PathAbstractions.AbstractedLocation location = string.IsNullOrEmpty(poi.location.Folder)
                ? PathAbstractions.PrefabsSearchPaths.GetLocation(NameOf(poi))
                : poi.location;
            return location.Type == PathAbstractions.EAbstractedLocationType.None ? string.Empty : location.FullPathNoExtension;
        }

        internal static PoiFrame FrameOf(PrefabInstance poi) => new PoiFrame(
            poi.boundingBoxPosition.x, poi.boundingBoxPosition.y, poi.boundingBoxPosition.z,
            poi.boundingBoxSize.x, poi.boundingBoxSize.y, poi.boundingBoxSize.z, poi.rotation);

        /// <summary>The POI the player is in, or the nearest one they stand next to.</summary>
        internal static PrefabInstance At(World world, Vector3 position)
        {
            Found.Clear();
            int x = Utils.Fastfloor(position.x), z = Utils.Fastfloor(position.z);
            world.GetPOIsAtXZ(x - Near, x + Near, z - Near, z + Near, Found);
            PrefabInstance best = null;
            float bestApart = float.MaxValue;
            foreach (PrefabInstance poi in Found)
            {
                // Street tiles hold the POIs, and parts are the odds and ends in and around them.
                if ((poi.prefab != null && poi.prefab.Tags.Test_AnySet(DynamicPrefabDecorator.streetTileTag)) || NameOf(poi).StartsWith("part_", StringComparison.Ordinal))
                {
                    continue;
                }

                float apart = Outside(poi, position);
                if (apart < bestApart && apart <= Near)
                {
                    bestApart = apart;
                    best = poi;
                }
            }

            Found.Clear();
            return best;
        }

        /// <summary>How far outside a POI's box a position is, in blocks. Up and down counts for half.</summary>
        internal static float Outside(PrefabInstance poi, Vector3 position)
        {
            Vector3i min = poi.boundingBoxPosition, max = min + poi.boundingBoxSize;
            float dx = Mathf.Max(0f, min.x - position.x, position.x - max.x), dz = Mathf.Max(0f, min.z - position.z, position.z - max.z);
            float dy = Mathf.Max(0f, min.y - position.y, position.y - max.y);
            return Mathf.Max(dx, dz, dy * 0.5f);
        }

        internal static bool HasRoute(string name) => Routes().ContainsKey(name);

        private static Dictionary<string, string> Routes()
        {
            if (routes != null)
            {
                return routes;
            }

            routes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Mod mod in ModManager.GetLoadedMods())
            {
                string folder = Path.Combine(mod.Path, "PoiRoutes");
                Try(folder, () =>
                {
                    if (Directory.Exists(folder))
                    {
                        foreach (string file in Directory.GetFiles(folder, "*.txt"))
                        {
                            routes[Path.GetFileNameWithoutExtension(file)] = file;
                        }
                    }
                });
            }

            return routes;
        }

        /// <summary>
        /// Reads the POI's files the first time. A file that can't be read is logged once and not tried again.
        /// Runs on any thread, after <see cref="HasRoute"/> has been asked on the main one, and asks the game nothing.
        /// </summary>
        internal static Place Get(Cache known, string name, string prefabPath, PoiFrame frame)
        {
            Place place = known[name];
            if (place != null)
            {
                return place;
            }

            place = new Place();
            if (routes.TryGetValue(name, out string file))
            {
                bool turned = (frame.Rotation & 1) != 0;
                Try(file, () => place.Route = RouteFile.Parse(File.ReadAllLines(file), turned ? frame.SizeZ : frame.SizeX, frame.SizeY, turned ? frame.SizeX : frame.SizeZ));
            }

            if (File.Exists(prefabPath + ".tts"))
            {
                Try(prefabPath, () =>
                {
                    PrefabFile prefab = PrefabFile.Load(prefabPath);
                    place.Stash = GoalFinder.Find(prefab);
                    place.Triggers = prefab.Triggers;
                });
            }

            known[name] = place;
            return place;
        }

        private static void Try(string file, Action read)
        {
            try
            {
                read();
            }
            catch (Exception e)
            {
                Log.Warning($"[POI GPS] Could not use {file}: {e.Message}");
            }
        }
    }
}
