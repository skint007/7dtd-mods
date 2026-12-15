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
        /// <summary>The objective block as the prefab has it (rotation included), to put back if it's broken.</summary>
        internal BlockValue ObjectiveValue;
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
        // many blocks as the prefab has terrain layers under its floor, since those fill a slope's low side (twice
        // that on the last pass: the floor sits mid-range, so neither side is cut or filled by more than the layers).
        // A world explored so far that no lot is left untouched still gets none; each start tries again.
        private static readonly (int poi, int trader, int spawn, int spawnGz, int rise)[] passes =
        {
            (60, 300, 300, 800, 1), (25, 150, 200, 400, 1), (10, 60, 100, 150, 2),
        };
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
        /// Puts the kind's item (<see cref="DataItem"/>) back in the POI's objective container when it has none, so a
        /// story contract always has something to recover even after players looted it and loot doesn't respawn. Needs
        /// the chunk loaded and nobody with the container open; returns whether the item is there now. Server only.
        /// </summary>
        internal static bool Restock(StoryPoi poi)
        {
            World world = GameManager.Instance.World;
            if (poi?.Objective is not Vector3i pos || world.GetChunkFromWorldPos(pos) == null)
            {
                return false;
            }

            // Broken, downgraded or picked apart: put the objective back as the prefab has it. A new container rolls
            // its loot, the item included, when it's first opened.
            if (world.GetBlock(pos).Block?.GetBlockName() != ObjectiveBlock(poi.Kind))
            {
                BlockValue bv = poi.ObjectiveValue;
                bv.meta = 0;
                if (!FreeFor(world, pos, bv))
                {
                    return false;
                }

                // One change, not air and then the block: the game can drop a block put back in the frame it went.
                GameManager.Instance.SetBlocksRPC(new List<BlockChangeInfo> { new BlockChangeInfo(pos, bv, MarchingCubes.DensityAir) });
                if (world.GetBlock(pos).Block?.GetBlockName() != ObjectiveBlock(poi.Kind))
                {
                    return false;
                }

                // The new container can come up marked as already looted (the game carries those flags over from a
                // container that stood there), so it's checked like any other below.
            }

            if (!(world.GetTileEntity(pos) is TileEntityComposite te) || !(te.GetFeature<TEFeatureStorage>() is TEFeatureStorage storage))
            {
                return false;
            }

            ItemValue item = ItemClass.GetItem(DataItem(poi.Kind));
            if (item.IsEmpty())
            {
                return false;
            }

            if (storage.HasItem(item))
            {
                return true;
            }

            if (LockManager.Instance.IsLockedServer(storage))
            {
                return false;
            }

            // An unopened container rolls its loot when first opened, and EnsureItemOnFirstOpen adds the item if the
            // roll left it out (loot abundance below 100% can round a single item away).
            if (!storage.ItemGrid.Touched)
            {
                return true;
            }

            return storage.AddItem(new ItemStack(item, 1));
        }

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
            // Never in the World Editor: saving there writes the decorator into the map's own prefabs.xml.
            if (deco == null || GameManager.Instance.IsEditMode())
            {
                return;
            }

            // RestoreSaved normally ran as the world's chunk provider started, before any chunk could be made; this
            // catches a provider started some other way.
            World world = GameManager.Instance.World;
            RestoreSaved(deco);
            List<PrefabInstance> all = new List<PrefabInstance>();
            deco.GetAllPrefabs(all);
            foreach ((string name, Vector3i pos, int rot) in manifest)
            {
                PrefabInstance pi = all.FirstOrDefault(p => p.boundingBoxPosition == pos && Name(p) == name);
                if (pi != null)
                {
                    // Again each start: a crash between saving the manifest and saving the cleared trees would grow
                    // them back through the lab.
                    if (world.ChunkCache.ChunkProvider is ChunkProviderGenerateWorld provider)
                    {
                        lock (provider.diagnosticLock)
                        {
                            ClearDecorations(world, provider, pos, pi.boundingBoxSize);
                        }
                    }

                    Register(pi, placed: true);
                }
            }

            foreach (PrefabInstance pi in all)
            {
                if (KindOf(Name(pi)) != null && !pois.Any(p => p.Position == pi.boundingBoxPosition))
                {
                    Register(pi, placed: false);
                }
            }

            // A map built with more than one lab keeps them all: each is a full ground zero (specials, thick air, a
            // strain), and Nearest sends a contract to the closest.
            // Ground zero first: it needs the biggest clearing, and a smaller POI mustn't take the only one.
            foreach (var k in kinds.OrderBy(k => k.kind == StoryPoiKind.GroundZero ? 0 : 1))
            {
                if (pois.Any(p => p.Kind == k.kind) || unreadable)
                {
                    continue;
                }

                if (PlaceNew(deco, k.prefab, k.kind == StoryPoiKind.GroundZero) is PrefabInstance pi)
                {
                    Register(pi, placed: true);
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

        // What earlier starts placed, as read from the save (kept whole, even entries whose prefab is missing now).
        private static List<(string name, Vector3i pos, int rot)> manifest = new List<(string, Vector3i, int)>();
        // The save has a manifest that couldn't be read.
        private static bool unreadable;

        /// <summary>
        /// Adds what earlier starts placed back to the world's decorator. Runs as soon as the world's chunk provider
        /// has started (<see cref="RestoreOnLoad"/>), before the first chunk is made, so chunks of a lot nobody reached
        /// yet still get the prefab. Safe to call again. Server only.
        /// </summary>
        internal static void RestoreSaved(DynamicPrefabDecorator deco)
        {
            manifest = Load();
            List<PrefabInstance> all = new List<PrefabInstance>();
            deco.GetAllPrefabs(all);
            int added = 0;
            foreach ((string name, Vector3i pos, int rot) in manifest)
            {
                if (!all.Any(p => p.boundingBoxPosition == pos && Name(p) == name) && AddToDecorator(deco, name, pos, rot) != null)
                {
                    added++;
                }
            }

            if (added > 0)
            {
                Debug.Log($"[ContestedGround] Restored {added} server-placed story POIs to the world's prefabs.");
            }
        }

        /// <summary>
        /// A story container (an objective, a team member's case) always holds what its loot list always gives (the
        /// data or strain, the notes and the log) when its loot is first rolled: the game scales loot by the Loot
        /// Abundance setting when a player opens a container, which can round a single item down to none.
        /// </summary>
        [HarmonyLib.HarmonyPatch(typeof(LootManager), nameof(LootManager.LootContainerOpened))]
        private static class EnsureItemsOnFirstOpen
        {
            private static void Prefix(TEFeatureStorage _tileEntity, out bool __state)
            {
                __state = _tileEntity != null && !_tileEntity.ItemGrid.Touched && _tileEntity.IsEmpty();
            }

            private static void Postfix(TEFeatureStorage _tileEntity, bool __state)
            {
                if (!__state || _tileEntity.lootListName == null || !_tileEntity.lootListName.StartsWith("cgStory"))
                {
                    return;
                }

                foreach (ItemValue value in RequiredItems(_tileEntity.lootListName))
                {
                    if (!_tileEntity.HasItem(value))
                    {
                        _tileEntity.AddItem(new ItemStack(value, 1));
                    }
                }
            }
        }

        /// <summary>
        /// The items a story loot list always gives: single items at full chance, in the list itself or in its own
        /// count="all" groups (named cgStory*), not the random extras.
        /// </summary>
        internal static List<ItemValue> RequiredItems(string lootList)
        {
            List<ItemValue> items = new List<ItemValue>();
            LootContainer container = LootContainer.GetLootContainer(lootList, false);
            if (container != null)
            {
                Collect(container.itemsToSpawn, items);
            }

            return items;
        }

        private static void Collect(List<LootContainer.LootEntry> entries, List<ItemValue> items)
        {
            foreach (LootContainer.LootEntry e in entries)
            {
                if (e.group != null)
                {
                    if (e.group.name != null && e.group.name.StartsWith("cgStory"))
                    {
                        Collect(e.group.items, items);
                    }
                }
                else if (e.item?.itemValue is ItemValue value && !value.IsEmpty() && !e.forceProb && e.prob >= 1f)
                {
                    items.Add(value);
                }
            }
        }

        // After the world's chunk provider has finished starting up: by then it has rebuilt any terrain cache it needed
        // from the world's own prefabs (CopyWorldPrefabHeightsIntoHeightMap writes them into the map's shared
        // dtm_processed.raw, so a save's lab must not be among them), and no chunk has been asked for yet.
        [HarmonyLib.HarmonyPatch]
        private static class RestoreOnLoad
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return HarmonyLib.AccessTools.Method(typeof(ChunkProviderGenerateWorldFromRaw), nameof(ChunkProviderGenerateWorldFromRaw.Init));
                yield return HarmonyLib.AccessTools.Method(typeof(ChunkProviderGenerateWorldFromImage), nameof(ChunkProviderGenerateWorldFromImage.Init));
            }

            private static void Postfix(ChunkProviderAbstract __instance, ref System.Collections.IEnumerator __result)
            {
                __result = Then(__result, __instance);
            }

            private static System.Collections.IEnumerator Then(System.Collections.IEnumerator init, ChunkProviderAbstract provider)
            {
                while (init.MoveNext())
                {
                    yield return init.Current;
                }

                if (SingletonMonoBehaviour<ConnectionManager>.Instance?.IsServer == true && !GameManager.Instance.IsEditMode()
                    && provider.GetDynamicPrefabDecorator() is DynamicPrefabDecorator deco)
                {
                    try
                    {
                        RestoreSaved(deco);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[ContestedGround] Could not restore the story POIs: {e}");
                    }
                }
            }
        }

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
                                poi.ObjectiveValue = bv;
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
            // A chunk reset treats a POI's chunks as one group (RebuildChunkGroupsFromPOIs ran before this was added),
            // so the lab never comes back half new.
            if (GameManager.Instance.World?.ChunkCache?.ChunkProvider is ChunkProviderGenerateWorld provider && provider.m_RegionFileManager != null)
            {
                HashSetLong chunks = pi.GetOccupiedChunks();
                if (chunks.Count > 1)
                {
                    provider.m_RegionFileManager.AddGroupedChunks(chunks);
                }
            }

            return pi;
        }

        // Whether an objective can go back at pos without wrecking what players put there: its own cell empty or
        // holding what's left of it (a container no player placed, with nothing in it), and the rest of its footprint
        // empty or part of that same leftover.
        private static bool FreeFor(World world, Vector3i pos, BlockValue bv)
        {
            BlockValue here = world.GetBlock(pos);
            // What the objective breaks down into when damaged (a decorative shell with no storage) is its own leftover.
            bool shell = false;
            BlockValue down = bv.Block.DowngradeBlock;
            for (int i = 0; i < 8 && !down.isair && !shell; i++, down = down.Block.DowngradeBlock)
            {
                shell = here.type == down.type && !here.ischild;
            }

            if (!here.isair && !shell)
            {
                if (here.ischild || !(world.GetTileEntity(pos) is TileEntityComposite te) || te.PlayerPlaced
                    || (te.GetFeature<TEFeatureStorage>() is TEFeatureStorage storage && !storage.IsEmpty()))
                {
                    return false;
                }
            }

            Block block = bv.Block;
            if (block == null || !block.isMultiBlock)
            {
                return true;
            }

            for (int i = 0; i < block.multiBlockPos.Length; i++)
            {
                Vector3i cell = pos + block.multiBlockPos.Get(i, bv.type, bv.rotation);
                if (cell == pos)
                {
                    continue;
                }

                // An unloaded cell reads as air, and the game would leave that part of the block out.
                if (world.GetChunkFromWorldPos(cell) == null)
                {
                    return false;
                }

                BlockValue other = world.GetBlock(cell);
                // A child of the leftover standing at pos is fine: it goes with it.
                if (!other.isair && !(other.ischild && !here.isair && here.Block.isMultiBlock
                    && here.Block.multiBlockPos.GetParentPos(cell, other) == pos))
                {
                    return false;
                }
            }

            return true;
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
            // Each pass's passing lots, best first: if a chunk of one starts generating meanwhile, the next one goes in
            // instead, and when every one of them was reached the next pass looks further.
            bool anyFound = false;
            for (int p = 0; p < passes.Length; p++)
            {
                var pass = passes[p];
                List<(int x, int z, int rot, int ground, float score)> found = new List<(int, int, int, int, float)>();
                // The same world, save and day pick the same spot, so a test can be repeated; each pass, and each
                // in-game day a start tries again, looks at other spots.
                int day = GameUtils.WorldTimeToDays(world.worldTime);
                System.Random rng = new System.Random(GamePrefs.GetString(EnumGamePrefs.GameWorld).GetHashCode()
                    ^ GamePrefs.GetString(EnumGamePrefs.GameName).GetHashCode() ^ name.GetHashCode() ^ (p * 7919) ^ (day * 104729));
                // The last pass walks a chunk-aligned grid over the whole map rather than sampling, so a single
                // clearing left on an explored map isn't missed (a coarser grid on maps over 6k keeps it quick).
                bool last = p == passes.Length - 1;
                int step = Math.Max(16, (max.x - min.x) / 384 / 16 * 16);
                int across = (max.x - min.x - 2 * EdgeMargin) / step + 1;
                int tries = last ? across * ((max.z - min.z - 2 * EdgeMargin) / step + 1) : Candidates;
                for (int i = 0; i < tries; i++)
                {
                    int rot = rng.Next(4);
                    Vector3i size = rot % 2 == 0 ? prefab.size : new Vector3i(prefab.size.z, prefab.size.y, prefab.size.x);
                    int x = last ? World.toChunkXZ(min.x + EdgeMargin + i % across * step) * 16 : rng.Next(min.x + EdgeMargin, max.x - EdgeMargin - size.x);
                    int z = last ? World.toChunkXZ(min.z + EdgeMargin + i / across * step) * 16 : rng.Next(min.z + EdgeMargin, max.z - EdgeMargin - size.z);
                    if (x + size.x > max.x - EdgeMargin || z + size.z > max.z - EdgeMargin)
                    {
                        continue;
                    }
                    if (Spot(world, provider, others, spawns, x, z, size, groundZero ? pass.spawnGz : pass.spawn, pass.poi, pass.trader, maxRise * pass.rise)
                        is (int ground, float score))
                    {
                        found.Add((x, z, rot, ground, score));
                    }
                }

                anyFound |= found.Count > 0;
                foreach (var b in found.OrderByDescending(f => f.score))
                {
                    Prefab turned = LoadRotated(name, b.rot);
                    Vector3i pos = new Vector3i(b.x, b.ground + turned.yOffset, b.z);
                    PrefabInstance pi;
                    // GenerateChunksThread holds this lock while it makes a chunk: the decorator must know about the
                    // prefab before any chunk of its lot starts. A chunk made or under way there since the search
                    // makes the lot unusable.
                    lock (provider.diagnosticLock)
                    {
                        if (!LotUntouched(world, provider, b.x, b.z, turned.size))
                        {
                            continue;
                        }

                        // In the save first: a lab the world gets but the save forgot would be placed again
                        // elsewhere once its chunks exist.
                        manifest.Add((name, pos, b.rot));
                        if (!Save())
                        {
                            manifest.RemoveAt(manifest.Count - 1);
                            return null;
                        }

                        ClearDecorations(world, provider, pos, turned.size);
                        pi = AddToDecorator(deco, name, pos, b.rot);
                    }

                    if (pi != null)
                    {
                        Debug.Log($"[ContestedGround] Placed {name} at {pos} (rotation {b.rot}, ground {b.ground}, score {b.score:0.00}).");
                    }

                    return pi;
                }
            }

            if (!anyFound)
            {
                Debug.LogWarning($"[ContestedGround] Found no open ground for {name}, sampled and scanned.");
                return null;
            }

            Debug.LogWarning($"[ContestedGround] Every open lot for {name} was reached by players during the search; trying again on the next start.");
            return null;
        }

        // The world's trees and rocks are put back into each chunk as it's made, over whatever a prefab put there:
        // clear them from the lot's chunks that haven't been made yet. Chunks that exist keep their records, which by
        // then can include trees players planted. Call with the generation lock held.
        private static void ClearDecorations(World world, ChunkProviderGenerateWorld provider, Vector3i pos, Vector3i size)
        {
            RegionFileManager saved = provider.m_RegionFileManager;
            for (int cx = World.toChunkXZ(pos.x); cx <= World.toChunkXZ(pos.x + size.x - 1); cx++)
            {
                for (int cz = World.toChunkXZ(pos.z); cz <= World.toChunkXZ(pos.z + size.z - 1); cz++)
                {
                    if (world.GetChunkSync(cx, cz) != null || (saved != null && saved.ContainsChunkSync(WorldChunkCache.MakeChunkKey(cx, cz))))
                    {
                        continue;
                    }

                    int x0 = Math.Max(pos.x, cx * 16), x1 = Math.Min(pos.x + size.x, cx * 16 + 16);
                    int z0 = Math.Max(pos.z, cz * 16), z1 = Math.Min(pos.z + size.z, cz * 16 + 16);
                    DecoManager.Instance?.ClearDecoObjectsInArea(new Vector3i(x0, 0, z0), new Vector3i(x1 - x0, 256, z1 - z0));
                }
            }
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

            // Cheapest first: a lot someone has already seen is out.
            if (!LotUntouched(world, provider, x, z, size))
            {
                return null;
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
            unreadable = false;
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
                // Placing now could put a second lab beside one the save already has: wait for the file to be fixed.
                unreadable = true;
                Debug.LogWarning($"[ContestedGround] Could not read {Path}: {ex.Message}. No story POIs are placed until it can be read.");
            }

            return list;
        }

        private static bool Save()
        {
            try
            {
                XmlDocument doc = new XmlDocument();
                XmlElement root = doc.CreateElement("storypois");
                root.SetAttribute("version", "1");
                doc.AppendChild(root);
                foreach ((string name, Vector3i pos, int rot) in manifest)
                {
                    XmlElement e = doc.CreateElement("placed");
                    e.SetAttribute("prefab", name);
                    e.SetAttribute("x", pos.x.ToString(CultureInfo.InvariantCulture));
                    e.SetAttribute("y", pos.y.ToString(CultureInfo.InvariantCulture));
                    e.SetAttribute("z", pos.z.ToString(CultureInfo.InvariantCulture));
                    e.SetAttribute("rotation", rot.ToString(CultureInfo.InvariantCulture));
                    root.AppendChild(e);
                }

                // Written beside it and moved over it, so a crash mid-write never leaves half a manifest (which
                // would place a second lab while the first one's chunks are still on disk).
                string temp = Path + ".tmp";
                doc.Save(temp);
                if (File.Exists(Path))
                {
                    File.Replace(temp, Path, null);
                }
                else
                {
                    File.Move(temp, Path);
                }

                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ContestedGround] Could not write {Path}: {ex.Message}");
                return false;
            }
        }

        private static int Int(XmlElement e, string name) => int.Parse(e.GetAttribute(name), CultureInfo.InvariantCulture);

        // ---- the console ---------------------------------------------------------------------------------------------

        /// <summary>"cg storypois [restock]": every story POI, how far away, and its objective; restock puts each loaded objective's item back.</summary>
        internal static void Command(EntityPlayer caller, string sub)
        {
            if (sub == "restock")
            {
                foreach (StoryPoi p in pois)
                {
                    CommandUtil.Out($"  {p.Prefab} at {p.Position}: {(Restock(p) ? "has its " + DataItem(p.Kind) : "not loaded, busy or missing its objective")}");
                }

                return;
            }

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

        // Per lab (normally one; a custom map can ship several): its specials alive, when the next is due, who's inside.
        private sealed class Lab
        {
            internal readonly HashSet<int> Alive = new HashSet<int>();
            internal float NextSpawn;
            internal int Inside;
        }

        private static readonly Dictionary<Vector3i, Lab> labs = new Dictionary<Vector3i, Lab>();
        private static float nextUpdate;

        internal static void Clear()
        {
            labs.Clear();
        }

        internal static string Status(StoryPoi gz)
        {
            Lab lab = labs.TryGetValue(gz.Position, out Lab l) ? l : new Lab();
            return $"{lab.Inside} players inside, {lab.Alive.Count} specials alive, next in {Mathf.Max(0f, lab.NextSpawn - Time.time):0} s (setting {Settings.GroundZeroSpecials:0.##}x)";
        }

        internal static void Update()
        {
            float now = Time.time;
            if (now < nextUpdate)
            {
                return;
            }

            nextUpdate = now + UpdateSeconds;
            World world = GameManager.Instance.World;
            foreach (StoryPoi gz in StoryPois.All.Where(p => p.Kind == StoryPoiKind.GroundZero))
            {
                if (!labs.TryGetValue(gz.Position, out Lab lab))
                {
                    labs[gz.Position] = lab = new Lab();
                }

                Update(world, gz, lab, now);
            }
        }

        private static void Update(World world, StoryPoi gz, Lab lab, float now)
        {
            lab.Alive.RemoveWhere(id => !(world.GetEntity(id) is EntityAlive e) || e.IsDead() || Npcs.Gone(e));
            List<EntityPlayer> players = world.Players.list.Where(p => p.IsAlive() && gz.Contains(p.position, Margin)).ToList();
            lab.Inside = players.Count;
            foreach (EntityPlayer p in players)
            {
                p.Buffs.AddBuff(StoryPois.ThickAirBuff);
            }

            if (players.Count == 0)
            {
                // The first special comes a little after someone walks in, not the moment they do.
                lab.NextSpawn = 0f;
                return;
            }

            if (lab.NextSpawn == 0f)
            {
                lab.NextSpawn = now + UnityEngine.Random.Range(10f, 20f);
            }

            // The cure is out: the agent no longer changes the dead (Ending.cs).
            float setting = Settings.GroundZeroSpecials * Ending.OffNightSpecials();
            int cap = Mathf.RoundToInt((BaseAlive + players.Count - 1) * setting);
            // Within the server's own zombie budget, like any spawn.
            bool full = GameStats.GetInt(EnumGameStats.EnemyCount) >= GamePrefs.GetInt(EnumGamePrefs.MaxSpawnedZombies);
            if (setting <= 0f || now < lab.NextSpawn || lab.Alive.Count >= cap || full || !GameStats.GetBool(EnumGameStats.IsSpawnEnemies))
            {
                return;
            }

            lab.NextSpawn = now + UnityEngine.Random.Range(MinDelay, MaxDelay) / Mathf.Max(0.1f, setting);
            if (Spawn(world, gz, players) is EntityAlive special)
            {
                lab.Alive.Add(special.entityId);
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
