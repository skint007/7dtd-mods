using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using PrefabVolumes;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>The kinds of story POI (Prefabs/POIs/cg_story_*, cg_groundzero).</summary>
    internal enum StoryPoiKind
    {
        Clinic,
        AirStation,
        Evac,
        GroundZero,
    }

    /// <summary>One story POI in the world. World coordinates.</summary>
    internal sealed class StoryPoi
    {
        internal StoryPoiKind Kind;
        internal string Prefab;
        /// <summary>The prefab's low corner, as the decorator has it (boundingBoxPosition).</summary>
        internal Vector3i Position;
        internal Vector3i Size;
        internal int Rotation;
        /// <summary>The objective block (StoryPois.ObjectiveBlock), or null if the prefab has none.</summary>
        internal Vector3i? Objective;
        /// <summary>True when the server stamped it (the world's generator didn't place one).</summary>
        internal bool Placed;
        /// <summary>The prefab's sleeper volumes, world coordinates (min, max inclusive): where specials breed at ground zero.</summary>
        internal readonly List<(Vector3i min, Vector3i max)> Volumes = new List<(Vector3i, Vector3i)>();

        internal Vector3 Center => Position.ToVector3() + Size.ToVector3() / 2f;

        internal bool Contains(Vector3 pos, float margin = 0f) =>
            pos.x >= Position.x - margin && pos.x < Position.x + Size.x + margin &&
            pos.z >= Position.z - margin && pos.z < Position.z + Size.z + margin &&
            pos.y >= Position.y - margin && pos.y < Position.y + Size.y + margin;

        public override string ToString() =>
            $"{Kind} {Prefab} at {Position} size {Size} rot {Rotation}" + (Objective is Vector3i o ? $", objective at {o}" : ", no objective") + (Placed ? " (placed by the server)" : "");
    }

    /// <summary>
    /// The story POIs: where they are, what each one's objective is, and making sure a world has them. Server only,
    /// apart from <see cref="KindOf"/>.
    ///
    /// Ground zero has to exist on every world, generated, pregenerated or Navezgane, and world generation can't
    /// promise one (rwgmixer min_count only makes the generator prefer a prefab). So when a world starts without
    /// one, the server picks flat open ground far from towns, traders, roads and water, in chunks nobody has
    /// generated yet, and adds the prefab to the world's decorator the way world generation does; the game stamps it
    /// as those chunks are made. It does the same for any of the smaller kinds the world has none of. What it placed
    /// is kept in the save (<see cref="FileName"/>) and added to the decorator again on every start, so chunks still
    /// to be made get it too.
    ///
    /// For story contracts: <see cref="Nearest"/>, <see cref="All"/>, <see cref="At"/>, <see cref="Objective"/> and
    /// the items each kind holds (<see cref="DataItem"/>, <see cref="StrainItem"/>).
    /// </summary>
    internal static class StoryPois
    {
        internal const string FileName = "ContestedGroundStoryPois.xml";
        internal const string StrainItem = "cgStoryOriginalStrain";
        internal const string ThickAirBuff = "cgBuffThickAir";

        private static readonly (StoryPoiKind kind, string prefab, string objective, string item)[] kinds =
        {
            (StoryPoiKind.Clinic, "cg_story_clinic", "cgStoryClinicRecords", "cgStoryPatientFiles"),
            (StoryPoiKind.AirStation, "cg_story_airstation", "cgStoryAirSampler", "cgStoryAirFilters"),
            (StoryPoiKind.Evac, "cg_story_evac", "cgStoryEvacCase", "cgStoryLabDrives"),
            (StoryPoiKind.GroundZero, "cg_groundzero", "cgStoryStrainFreezer", StrainItem),
        };

        // Placement: keep this far (blocks) from any other POI's lot, any trader's, and the world's spawn points,
        // first strictly, then (when nothing fits) closer. The flattest spot wins; its ground may rise by at most as
        // many blocks as the prefab has terrain layers under its floor, since those fill a slope's low side.
        private static readonly (int poi, int trader, int spawn, int spawnGz)[] passes = { (60, 300, 300, 800), (25, 150, 200, 400) };
        private const int EdgeMargin = 160;
        private const int Candidates = 4000;

        private static readonly List<StoryPoi> pois = new List<StoryPoi>();
        private static bool started;

        internal static IReadOnlyList<StoryPoi> All => pois;

        internal static StoryPoi GroundZero => pois.FirstOrDefault(p => p.Kind == StoryPoiKind.GroundZero);

        /// <summary>The kind a prefab name belongs to, or null.</summary>
        internal static StoryPoiKind? KindOf(string prefab)
        {
            foreach (var k in kinds)
            {
                if (string.Equals(prefab, k.prefab, StringComparison.OrdinalIgnoreCase))
                {
                    return k.kind;
                }
            }

            return null;
        }

        /// <summary>The block a kind's objective is (the thing a "recover data" contract sends players to).</summary>
        internal static string ObjectiveBlock(StoryPoiKind kind) => kinds.First(k => k.kind == kind).objective;

        /// <summary>The item a kind's objective block holds: the data, equipment or strain the research needs.</summary>
        internal static string DataItem(StoryPoiKind kind) => kinds.First(k => k.kind == kind).item;

        /// <summary>The nearest story POI of a kind to a position (on the ground plane), or null when the world has none.</summary>
        internal static StoryPoi Nearest(StoryPoiKind kind, Vector3 pos) => pois
            .Where(p => p.Kind == kind)
            .OrderBy(p => new Vector2(p.Center.x - pos.x, p.Center.z - pos.z).sqrMagnitude)
            .FirstOrDefault();

        /// <summary>The story POI whose lot holds a position, or null.</summary>
        internal static StoryPoi At(Vector3 pos, float margin = 0f) => pois.FirstOrDefault(p => p.Contains(pos, margin));

        /// <summary>A POI's objective block position, or null when it has none.</summary>
        internal static Vector3i? Objective(StoryPoi poi) => poi?.Objective;

        /// <summary>
        /// Called when the faction server starts (the world is loaded): reads what earlier starts placed, finds the
        /// story POIs world generation placed, and places ground zero and any missing kind.
        /// </summary>
        internal static void Start()
        {
            pois.Clear();
            started = true;
            GroundZeroSpawner.Clear();
            DynamicPrefabDecorator deco = GameManager.Instance.GetDynamicPrefabDecorator();
            if (deco == null)
            {
                return;
            }

            List<(string name, Vector3i pos, int rot)> saved = Load();
            List<PrefabInstance> all = new List<PrefabInstance>();
            deco.GetAllPrefabs(all);
            foreach ((string name, Vector3i pos, int rot) in saved)
            {
                // Already known (a save from before the world got these in its own prefabs.xml)? Then just note it.
                PrefabInstance pi = all.FirstOrDefault(p => p.boundingBoxPosition == pos && Name(p) == name);
                if (pi == null && (pi = AddToDecorator(deco, name, pos, rot)) == null)
                {
                    continue;
                }

                Register(pi, placed: true);
            }

            foreach (PrefabInstance pi in all)
            {
                if (KindOf(Name(pi)) != null && !pois.Any(p => p.Position == pi.boundingBoxPosition))
                {
                    Register(pi, placed: false);
                }
            }

            foreach (var k in kinds)
            {
                if (pois.Any(p => p.Kind == k.kind))
                {
                    continue;
                }

                if (PlaceNew(deco, k.prefab, k.kind == StoryPoiKind.GroundZero) is PrefabInstance pi)
                {
                    Register(pi, placed: true);
                    Save();
                }
                else
                {
                    Debug.LogWarning($"[ContestedGround] No {k.prefab} placed; trying again on the next start.");
                }
            }

            Debug.Log($"[ContestedGround] Story POIs: " + string.Join("; ", pois.Select(p => p.ToString())));
        }

        internal static void Stop()
        {
            if (started)
            {
                Save();
            }

            started = false;
            pois.Clear();
            GroundZeroSpawner.Clear();
        }

        internal static void Update()
        {
            if (started)
            {
                GroundZeroSpawner.Update();
            }
        }

        private static string Name(PrefabInstance pi) => pi.prefab?.PrefabName ?? pi.location.Name;

        // Notes a POI, with its objective and sleeper volumes in world coordinates.
        private static void Register(PrefabInstance pi, bool placed)
        {
            string name = Name(pi);
            StoryPoiKind kind = KindOf(name).Value;
            StoryPoi poi = new StoryPoi { Kind = kind, Prefab = name, Position = pi.boundingBoxPosition, Size = pi.boundingBoxSize, Rotation = pi.rotation & 3, Placed = placed };
            Prefab prefab = LoadRotated(name, pi.rotation);
            if (prefab != null)
            {
                int objective = Block.GetBlockValue(ObjectiveBlock(kind)).type;
                for (int x = 0; x < prefab.size.x && poi.Objective == null; x++)
                {
                    for (int y = 0; y < prefab.size.y && poi.Objective == null; y++)
                    {
                        for (int z = 0; z < prefab.size.z; z++)
                        {
                            BlockValue bv = prefab.GetBlock(x, y, z);
                            if (bv.type == objective && !bv.ischild)
                            {
                                poi.Objective = poi.Position + new Vector3i(x, y, z);
                                break;
                            }
                        }
                    }
                }

                foreach (PrefabSleeperVolume v in prefab.SleeperVolumeList.List)
                {
                    if (v.Used)
                    {
                        poi.Volumes.Add((poi.Position + v.startPos, poi.Position + v.startPos + v.size - Vector3i.one));
                    }
                }
            }

            pois.Add(poi);
        }

        private static Prefab LoadRotated(string name, int rotation)
        {
            PathAbstractions.AbstractedLocation loc = PathAbstractions.PrefabsSearchPaths.GetLocation(name);
            if (loc.Type == PathAbstractions.EAbstractedLocationType.None)
            {
                return null;
            }

            Prefab prefab = new Prefab();
            if (!prefab.Load(loc, true, true, false, false))
            {
                return null;
            }

            if ((rotation & 3) != 0)
            {
                prefab.RotateY(true, rotation & 3);
            }

            return prefab;
        }

        // Adds a prefab to the decorator at a position worked out before (bounding box corner). The decorator
        // stamps it into each chunk of its lot as the chunk is made; chunks that exist keep what they have.
        private static PrefabInstance AddToDecorator(DynamicPrefabDecorator deco, string name, Vector3i pos, int rotation)
        {
            Prefab prefab = LoadRotated(name, rotation);
            if (prefab == null)
            {
                Debug.LogWarning($"[ContestedGround] Story POI prefab {name} is missing; skipping it.");
                return null;
            }

            PrefabInstance pi = new PrefabInstance(deco.GetNextId(), prefab.location, pos, (byte)(rotation & 3), prefab, 0);
            if (!prefab.bAllowDecorations)
            {
                deco.AddDecoSuppressArea(pos, prefab.size);
            }

            deco.AddWorldPrefab(pi, prefab.HasQuestTag());
            return pi;
        }

        // ---- choosing a spot ---------------------------------------------------------------------------------------

        // Finds flat open ground for a new story POI and adds it to the decorator. Ground zero keeps further from the
        // places players start.
        private static PrefabInstance PlaceNew(DynamicPrefabDecorator deco, string name, bool groundZero)
        {
            World world = GameManager.Instance.World;
            if (!(world.ChunkCache.ChunkProvider is ChunkProviderGenerateWorld provider) || !world.GetWorldExtent(out Vector3i min, out Vector3i max))
            {
                return null;
            }

            Prefab prefab = LoadRotated(name, 0);
            if (prefab == null)
            {
                Debug.LogWarning($"[ContestedGround] Story POI prefab {name} is missing; can't place one.");
                return null;
            }

            List<PrefabInstance> others = new List<PrefabInstance>();
            deco.GetAllPrefabs(others);
            List<Vector3> spawns = (provider.GetSpawnPointList() ?? new SpawnPointList()).Select(s => s.spawnPosition.position).ToList();
            // Terrain layers under the floor (YOffset): a slope's low side fills up to them.
            int maxRise = Mathf.Max(2, -prefab.yOffset);
            (int x, int z, int rot, int ground, float score)? best = null;
            foreach (var pass in passes)
            {
                // The same world and save pick the same spot, so a test can be repeated.
                System.Random rng = new System.Random(GamePrefs.GetString(EnumGamePrefs.GameWorld).GetHashCode() ^ GamePrefs.GetString(EnumGamePrefs.GameName).GetHashCode() ^ name.GetHashCode());
                for (int i = 0; i < Candidates; i++)
                {
                    int rot = rng.Next(4);
                    Vector3i size = rot % 2 == 0 ? prefab.size : new Vector3i(prefab.size.z, prefab.size.y, prefab.size.x);
                    int x = rng.Next(min.x + EdgeMargin, max.x - EdgeMargin - size.x);
                    int z = rng.Next(min.z + EdgeMargin, max.z - EdgeMargin - size.z);
                    if (Spot(world, provider, others, spawns, x, z, size, groundZero ? pass.spawnGz : pass.spawn, pass.poi, pass.trader, maxRise)
                        is (int ground, float score) && (best == null || score > best.Value.score))
                    {
                        best = (x, z, rot, ground, score);
                    }
                }

                if (best != null)
                {
                    break;
                }
            }

            if (best == null)
            {
                Debug.LogWarning($"[ContestedGround] Found no open ground for {name} in {Candidates * passes.Length} tries.");
                return null;
            }

            var b = best.Value;
            Prefab turned = LoadRotated(name, b.rot);
            Vector3i pos = new Vector3i(b.x, b.ground + turned.yOffset, b.z);
            PrefabInstance pi;
            // GenerateChunksThread holds this lock while it makes a chunk: the decorator must know about the
            // prefab before any chunk of its lot starts. A chunk already under way there makes the lot unusable.
            lock (provider.diagnosticLock)
            {
                if (!LotUntouched(world, provider, b.x, b.z, turned.size))
                {
                    return null;
                }

                for (int cx = World.toChunkXZ(b.x); cx <= World.toChunkXZ(b.x + turned.size.x - 1); cx++)
                {
                    for (int cz = World.toChunkXZ(b.z); cz <= World.toChunkXZ(b.z + turned.size.z - 1); cz++)
                    {
                        // The world's trees and rocks are put back into each chunk as it's made, over whatever a
                        // prefab put there: clear them from the lot first.
                        int x0 = Math.Max(b.x, cx * 16), x1 = Math.Min(b.x + turned.size.x, cx * 16 + 16);
                        int z0 = Math.Max(b.z, cz * 16), z1 = Math.Min(b.z + turned.size.z, cz * 16 + 16);
                        DecoManager.Instance?.ClearDecoObjectsInArea(new Vector3i(x0, 0, z0), new Vector3i(x1 - x0, 256, z1 - z0));
                    }
                }

                pi = AddToDecorator(deco, name, pos, b.rot);
            }

            if (pi != null)
            {
                Debug.Log($"[ContestedGround] Placed {name} at {pos} (rotation {b.rot}, ground {b.ground}, score {b.score:0.00}).");
            }

            return pi;
        }

        // Whether a lot is open, flat ground nobody has seen; returns its ground height and how good it is (0..1).
        private static (int ground, float score)? Spot(World world, ChunkProviderGenerateWorld provider, List<PrefabInstance> others, List<Vector3> spawns, int x, int z, Vector3i size,
            int spawnClearance, int poiClearance, int traderClearance, int maxRise)
        {
            Vector2 center = new Vector2(x + size.x / 2f, z + size.z / 2f);
            if (spawns.Any(s => Vector2.Distance(new Vector2(s.x, s.z), center) < spawnClearance))
            {
                return null;
            }

            float nearestPoi = float.MaxValue;
            foreach (PrefabInstance o in others)
            {
                float gap = Gap(x, z, size, o.boundingBoxPosition, o.boundingBoxSize);
                nearestPoi = Mathf.Min(nearestPoi, gap);
                if (gap < poiClearance)
                {
                    return null;
                }
            }

            foreach (TraderArea t in world.TraderAreas ?? new List<TraderArea>())
            {
                if (Gap(x, z, size, t.Position, t.PrefabSize) < traderClearance)
                {
                    return null;
                }
            }

            // Ground: every fourth block of the lot and a 4-block border, from the world's height map (no chunk
            // needed). No water, roads or other painted ground, and little rise.
            int lo = int.MaxValue, hi = int.MinValue;
            for (int dx = -4; dx <= size.x + 4; dx += 4)
            {
                for (int dz = -4; dz <= size.z + 4; dz += 4)
                {
                    int wx = x + dx, wz = z + dz;
                    if (world.GetWaterAt(wx, wz) || provider.GetPOIBlockIdOverride(wx, wz) != 0)
                    {
                        return null;
                    }

                    int h = Mathf.RoundToInt(world.GetHeightAt(wx, wz));
                    lo = Math.Min(lo, h);
                    hi = Math.Max(hi, h);
                    if (hi - lo > maxRise)
                    {
                        return null;
                    }
                }
            }

            if (!LotUntouched(world, provider, x, z, size))
            {
                return null;
            }

            // The floor goes at the middle of the range, so neither side is cut or filled by more than half of it.
            int ground = (lo + hi + 1) / 2;
            // Flatter is better, and further from other POIs up to 300 blocks.
            float score = 0.7f * (1f - (hi - lo) / (float)(maxRise + 1)) + 0.3f * Mathf.Clamp01(nearestPoi / 300f);
            return (ground, score);
        }

        // Distance on the ground plane between a lot and a box (0 when they overlap).
        private static float Gap(int x, int z, Vector3i size, Vector3i pos, Vector3i otherSize)
        {
            float gx = Mathf.Max(0, Mathf.Max(pos.x - (x + size.x), x - (pos.x + otherSize.x)));
            float gz = Mathf.Max(0, Mathf.Max(pos.z - (z + size.z), z - (pos.z + otherSize.z)));
            return Mathf.Sqrt(gx * gx + gz * gz);
        }

        // No chunk of the lot (and one around it) is in memory or saved: the decorator will stamp all of it.
        private static bool LotUntouched(World world, ChunkProviderGenerateWorld provider, int x, int z, Vector3i size)
        {
            RegionFileManager saved = provider.m_RegionFileManager;
            for (int cx = World.toChunkXZ(x) - 1; cx <= World.toChunkXZ(x + size.x - 1) + 1; cx++)
            {
                for (int cz = World.toChunkXZ(z) - 1; cz <= World.toChunkXZ(z + size.z - 1) + 1; cz++)
                {
                    if (world.GetChunkSync(cx, cz) != null || (saved != null && saved.ContainsChunkSync(WorldChunkCache.MakeChunkKey(cx, cz))))
                    {
                        return false;
                    }
                }
            }

            if (provider.lastGenerationStartTimestamp > provider.lastGenerationEndTimestamp || provider.lastGenerationStartChunk != provider.lastGenerationEndChunk)
            {
                Vector2i active = WorldChunkCache.extractXZ(provider.lastGenerationStartChunk);
                if (active.x >= World.toChunkXZ(x) - 1 && active.x <= World.toChunkXZ(x + size.x - 1) + 1 &&
                    active.y >= World.toChunkXZ(z) - 1 && active.y <= World.toChunkXZ(z + size.z - 1) + 1)
                {
                    return false;
                }
            }

            return true;
        }

        // ---- the save ----------------------------------------------------------------------------------------------

        private static string Path => System.IO.Path.Combine(GameIO.GetSaveGameDir(), FileName);

        private static List<(string, Vector3i, int)> Load()
        {
            List<(string, Vector3i, int)> list = new List<(string, Vector3i, int)>();
            try
            {
                if (!File.Exists(Path))
                {
                    return list;
                }

                XmlDocument doc = new XmlDocument();
                doc.Load(Path);
                foreach (XmlElement e in doc.DocumentElement.GetElementsByTagName("placed"))
                {
                    list.Add((e.GetAttribute("prefab"), new Vector3i(Int(e, "x"), Int(e, "y"), Int(e, "z")), Int(e, "rotation")));
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ContestedGround] Could not read {Path}: {ex.Message}");
            }

            return list;
        }

        private static void Save()
        {
            try
            {
                XmlDocument doc = new XmlDocument();
                XmlElement root = doc.CreateElement("storypois");
                root.SetAttribute("version", "1");
                doc.AppendChild(root);
                foreach (StoryPoi p in pois.Where(p => p.Placed))
                {
                    XmlElement e = doc.CreateElement("placed");
                    e.SetAttribute("prefab", p.Prefab);
                    e.SetAttribute("x", p.Position.x.ToString(CultureInfo.InvariantCulture));
                    e.SetAttribute("y", p.Position.y.ToString(CultureInfo.InvariantCulture));
                    e.SetAttribute("z", p.Position.z.ToString(CultureInfo.InvariantCulture));
                    e.SetAttribute("rotation", p.Rotation.ToString(CultureInfo.InvariantCulture));
                    root.AppendChild(e);
                }

                doc.Save(Path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ContestedGround] Could not write {Path}: {ex.Message}");
            }
        }

        private static int Int(XmlElement e, string name) => int.Parse(e.GetAttribute(name), CultureInfo.InvariantCulture);

        // ---- the console ---------------------------------------------------------------------------------------------

        /// <summary>"cg story": every story POI, how far away, and its objective.</summary>
        internal static void Command(EntityPlayer caller)
        {
            CommandUtil.Out($"{pois.Count} story POIs.");
            foreach (StoryPoi p in pois.OrderBy(p => p.Kind))
            {
                string distance = caller != null ? $", {new Vector2(caller.position.x - p.Center.x, caller.position.z - p.Center.z).magnitude:0} m away" : "";
                CommandUtil.Out($"  {p}{distance}");
            }

            if (GroundZero is StoryPoi gz)
            {
                CommandUtil.Out($"  Ground zero: {GroundZeroSpawner.Status(gz)}");
            }
        }
    }

    /// <summary>
    /// Ground zero breeds specials: the air is thickest there and the agent changes the dead that breathe it. While
    /// any player is inside its lot, specials keep turning up in its rooms (its sleeper volumes), out of the players'
    /// way, and go looking for them; players inside get the thick-air buff (a haze and a note on the HUD). Server only.
    /// </summary>
    internal static class GroundZeroSpawner
    {
        private static readonly string[] specials = { "cgZombieTank", "cgZombieJogger", "cgZombieSpitter", "cgZombieSnatcher" };
        private static readonly float[] weights = { 0.15f, 0.35f, 0.3f, 0.2f };
        private const float UpdateSeconds = 4f;
        private const float MinDelay = 30f, MaxDelay = 60f;
        // Alive at once: this many, plus one per extra player inside, times the setting.
        private const int BaseAlive = 3;
        private const float MinSpawnDistance = 12f;
        private const float Margin = 4f;

        private static readonly HashSet<int> alive = new HashSet<int>();
        private static float nextUpdate;
        private static float nextSpawn;
        private static int inside;

        internal static void Clear()
        {
            alive.Clear();
            nextSpawn = 0f;
            inside = 0;
        }

        internal static string Status(StoryPoi gz) =>
            $"{inside} players inside, {alive.Count} specials alive, next in {Mathf.Max(0f, nextSpawn - Time.time):0} s (setting {Settings.GroundZeroSpecials:0.##}x)";

        internal static void Update()
        {
            float now = Time.time;
            if (now < nextUpdate || !(StoryPois.GroundZero is StoryPoi gz))
            {
                return;
            }

            nextUpdate = now + UpdateSeconds;
            World world = GameManager.Instance.World;
            alive.RemoveWhere(id => !(world.GetEntity(id) is EntityAlive e) || e.IsDead() || Npcs.Gone(e));
            List<EntityPlayer> players = world.Players.list.Where(p => p.IsAlive() && gz.Contains(p.position, Margin)).ToList();
            inside = players.Count;
            foreach (EntityPlayer p in players)
            {
                p.Buffs.AddBuff(StoryPois.ThickAirBuff);
            }

            if (players.Count == 0)
            {
                // The first special comes a little after someone walks in, not the moment they do.
                nextSpawn = 0f;
                return;
            }

            if (nextSpawn == 0f)
            {
                nextSpawn = now + UnityEngine.Random.Range(10f, 20f);
            }

            float setting = Settings.GroundZeroSpecials;
            int cap = Mathf.RoundToInt((BaseAlive + players.Count - 1) * setting);
            if (setting <= 0f || now < nextSpawn || alive.Count >= cap || !GameStats.GetBool(EnumGameStats.IsSpawnEnemies))
            {
                return;
            }

            nextSpawn = now + UnityEngine.Random.Range(MinDelay, MaxDelay) / Mathf.Max(0.1f, setting);
            if (Spawn(world, gz, players) is EntityAlive special)
            {
                alive.Add(special.entityId);
            }
        }

        // A special in one of ground zero's rooms, at least MinSpawnDistance from every player, sent toward the nearest.
        private static EntityAlive Spawn(World world, StoryPoi gz, List<EntityPlayer> players)
        {
            if (gz.Volumes.Count == 0)
            {
                return null;
            }

            for (int attempt = 0; attempt < 24; attempt++)
            {
                (Vector3i min, Vector3i max) v = gz.Volumes[UnityEngine.Random.Range(0, gz.Volumes.Count)];
                int x = UnityEngine.Random.Range(v.min.x, v.max.x + 1);
                int z = UnityEngine.Random.Range(v.min.z, v.max.z + 1);
                for (int y = v.max.y; y >= v.min.y; y--)
                {
                    Vector3i feet = new Vector3i(x, y, z);
                    if (!Standable(world, feet))
                    {
                        continue;
                    }

                    Vector3 pos = feet.ToVector3CenterXZ();
                    if (players.Any(p => (p.position - pos).magnitude < MinSpawnDistance))
                    {
                        break;
                    }

                    float roll = UnityEngine.Random.value * weights.Sum();
                    int kind = 0;
                    while (kind < weights.Length - 1 && (roll -= weights[kind]) > 0f)
                    {
                        kind++;
                    }

                    if (!(EntityFactory.CreateEntity(EntityClass.FromString(specials[kind]), pos) is EntityAlive zombie))
                    {
                        return null;
                    }

                    zombie.SetSpawnerSource(EnumSpawnerSource.Dynamic);
                    world.SpawnEntityInWorld(zombie);
                    EntityPlayer target = players.OrderBy(p => (p.position - pos).sqrMagnitude).First();
                    zombie.SetInvestigatePosition(target.position, 6000, isAlert: true);
                    return zombie;
                }
            }

            return null;
        }

        // Solid floor under, two cells of air (or plants) to stand in.
        private static bool Standable(World world, Vector3i feet)
        {
            BlockValue floor = world.GetBlock(feet + Vector3i.down);
            if (floor.isair || floor.Block.shape.IsTerrain() == false && !floor.Block.shape.IsSolidCube)
            {
                return false;
            }

            for (int dy = 0; dy < 2; dy++)
            {
                BlockValue b = world.GetBlock(feet + new Vector3i(0, dy, 0));
                if (!b.isair && b.Block.IsCollideMovement)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
