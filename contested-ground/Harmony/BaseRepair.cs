using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// The blocks a base POI is built from, turned the way world generation placed it, read from
    /// the prefab file once per prefab and turn. Server only.
    /// </summary>
    internal sealed class BaseLayout
    {
        /// <summary>A block repairs look after, at its offset from the base's corner.</summary>
        internal readonly struct Cell
        {
            internal readonly Vector3i Offset;
            internal readonly BlockValue Block;
            internal readonly TextureFullArray Paint;
            // How full the cell is, for terrain: damage dents it, so a heal fills it back in.
            internal readonly sbyte Density;
            // Only healed, never put back: storage that comes with loot (a new one would hold fresh
            // loot), blocks wired to others by the prefab's triggers, such as a light switch (the
            // wiring would be lost), and beds (the game would make a new one the host's respawn point).
            internal readonly bool Restorable;
            // For a random block, the block types world generation picks from; null otherwise. Only
            // healed, whichever was picked.
            internal readonly HashSet<int> Picks;

            internal Cell(Vector3i offset, BlockValue block, TextureFullArray paint, sbyte density, bool restorable, HashSet<int> picks)
            {
                Picks = picks;
                Offset = offset;
                Block = block;
                Paint = paint;
                Density = density;
                Restorable = restorable;
            }
        }

        internal readonly List<Cell> Cells = new List<Cell>();
        private readonly Prefab prefab;

        private static readonly Dictionary<string, BaseLayout> cache = new Dictionary<string, BaseLayout>();

        private BaseLayout(Prefab prefab)
        {
            this.prefab = prefab;
            int filler = Block.GetBlockValue(Constants.cTerrainFillerBlockName).type;
            int filler2 = Block.GetBlockValue(Constants.cTerrainFiller2BlockName).type;
            for (int x = 0; x < prefab.size.x; x++)
            {
                for (int y = 0; y < prefab.size.y; y++)
                {
                    for (int z = 0; z < prefab.size.z; z++)
                    {
                        BlockValue bv = prefab.GetBlock(x, y, z);
                        Block block = bv.Block;
                        // Left out: the cells world generation fills with whatever ground is there,
                        // sleeper spawns, and blocks the game has no repair cost for, such as most
                        // terrain. A random block's cost is the picked block's.
                        HashSet<int> picks = BlockPlaceholderMap.Instance.placeholders.TryGetValue(bv, out var targets)
                            ? new HashSet<int>(targets.Select(t => t.blockValue.type))
                            : null;
                        if (bv.isair || bv.ischild || block == null || bv.type == filler || bv.type == filler2 || block.IsSleeperBlock
                            || (picks == null && (block.RepairItems == null || block.RepairItems.Count == 0)) || block is BlockCgSupplyChest)
                        {
                            continue;
                        }

                        // A prefab leaves density 0 for world generation to fill in (Prefab.CopyBlocksIntoChunkNoEntities).
                        sbyte density = prefab.GetDensity(x, y, z);
                        Cells.Add(new Cell(new Vector3i(x, y, z), bv, prefab.GetTexture(x, y, z), density != 0 ? density : MarchingCubes.DensityTerrain,
                            picks == null && !HoldsLoot(block) && !(block is BlockSleepingBag) && prefab.GetBlockTrigger(new Vector3i(x, y, z)) == null, picks));
                    }
                }
            }
        }

        // Storage the game fills with loot, unlike a player's crate.
        private static bool HoldsLoot(Block block)
        {
            if (!(block is BlockCompositeTileEntity composite) || !composite.CompositeData.TryGetFeatureData<TEFeatureStorage>(out TileEntityFeatureData storage))
            {
                return false;
            }

            return !storage.Props.Values.TryGetValue(TEFeatureStorage.PropLootList, out string list) || LootContainer.GetLootContainer(list) is not LootContainer loot || loot.maxCount > 0;
        }

        /// <summary>The prefab's block at an offset from the base's corner, air outside it.</summary>
        internal BlockValue At(Vector3i offset) => prefab.GetBlock(offset.x, offset.y, offset.z);

        /// <summary>The settings the prefab saves for the block at an offset (a light's, a sign's), or null.</summary>
        internal TileEntity Settings(Vector3i offset) => prefab.GetTileEntity(offset);

        /// <summary>The base's layout, or null if its prefab can't be read or doesn't fit the placed copy.</summary>
        internal static BaseLayout For(FactionBase b)
        {
            string key = b.Prefab + "@" + b.Rotation;
            if (cache.TryGetValue(key, out BaseLayout layout))
            {
                return layout;
            }

            // A failure is cached too, so it's logged once rather than every pass.
            cache[key] = null;
            PathAbstractions.AbstractedLocation location = PathAbstractions.PrefabsSearchPaths.GetLocation(b.Prefab);
            Prefab prefab = new Prefab();
            if (location.Type == PathAbstractions.EAbstractedLocationType.None || !prefab.Load(location, _allowMissingBlocks: true))
            {
                Debug.LogWarning($"[ContestedGround] Couldn't load prefab {b.Prefab}, so base #{b.Id} can't be repaired from its supply chest.");
                return null;
            }

            // The same turn world generation gives it (PrefabCache.GetPrefabRotated).
            prefab.RotateY(true, b.Rotation);
            if (prefab.size != b.Size)
            {
                Debug.LogWarning($"[ContestedGround] Prefab {b.Prefab} turned {b.Rotation} is {prefab.size}, but base #{b.Id} is {b.Size}; no repairs there.");
                return null;
            }

            layout = new BaseLayout(prefab);
            cache[key] = layout;
            return layout;
        }

        internal static void Clear() => cache.Clear();
    }

    /// <summary>
    /// Puts an owned base back the way it was built, using the materials in its supply chest:
    /// heals damaged blocks, swaps blocks worn down to a lesser one back, and puts destroyed ones
    /// back, with the prefab's rotation and paint. Costs what a repair hammer would. Never touches
    /// a cell holding anything else, so players' own blocks stay. Server only.
    /// </summary>
    internal static class BaseRepair
    {
        internal const int BlocksPerPass = 5;

        internal enum Fix
        {
            // Same block, more damage than the prefab has.
            Heal,
            // A block the prefab's block breaks down into (DowngradeBlock).
            Replace,
            // Air where the prefab has a block.
            Restore,
        }

        /// <summary>A block that needs work, and how badly (1 = gone).</summary>
        internal struct Job
        {
            internal BaseLayout.Cell Cell;
            internal Vector3i Pos;
            internal BlockValue Current;
            internal Fix Fix;
            // The damage the block is left with: the prefab's (its weathering), or none for a random pick.
            internal int Target;
            internal float Damage;
            internal float DistanceSq;
        }

        /// <summary>What a look over a base found, for the status command.</summary>
        internal struct Survey
        {
            internal int Intact;
            // Cells holding something else: players' blocks, or a different random pick.
            internal int Other;
            internal int Unloaded;
            // Intact blocks whose paint isn't the prefab's, when asked for.
            internal int Repainted;
            internal List<Job> Jobs;
        }

        /// <summary>
        /// Compares the world with the base's layout: what needs work, worst first, then lowest (so
        /// walls go back up from the ground), then nearest the chest. With <paramref name="paint"/>,
        /// also counts intact blocks painted differently.
        /// </summary>
        internal static Survey Look(FactionBase b, BaseLayout layout, Vector3i chest, bool paint = false)
        {
            World world = GameManager.Instance.World;
            Survey survey = new Survey { Jobs = new List<Job>() };
            Dictionary<long, bool> loaded = new Dictionary<long, bool>();
            foreach (BaseLayout.Cell cell in layout.Cells)
            {
                Vector3i pos = b.Position + cell.Offset;
                long chunk = WorldChunkCache.MakeChunkKey(World.toChunkXZ(pos.x), World.toChunkXZ(pos.z));
                if (!loaded.TryGetValue(chunk, out bool isLoaded))
                {
                    isLoaded = loaded[chunk] = Loaded(world, pos);
                }

                if (!isLoaded)
                {
                    survey.Unloaded++;
                    continue;
                }

                BlockValue current = world.GetBlock(pos);
                Block block = cell.Block.Block;
                Job job = new Job { Cell = cell, Pos = pos, Current = current, DistanceSq = (pos - chest).ToVector3().sqrMagnitude,
                    Target = cell.Picks != null ? 0 : cell.Block.damage };
                bool same = cell.Picks != null ? cell.Picks.Contains(current.type) : current.type == cell.Block.type;
                if (same && !current.ischild)
                {
                    if (current.damage <= job.Target)
                    {
                        survey.Intact++;
                        if (paint && !world.GetTextureFullArray(pos.x, pos.y, pos.z).Equals(cell.Paint))
                        {
                            survey.Repainted++;
                        }

                        continue;
                    }

                    job.Fix = Fix.Heal;
                    job.Damage = (current.damage - job.Target) / (float)current.Block.MaxDamage;
                }
                else if (current.isair && cell.Restorable)
                {
                    job.Fix = Fix.Restore;
                    job.Damage = 1f;
                }
                else if (!current.isair && !current.ischild && cell.Restorable && WornFrom(current, block))
                {
                    job.Fix = Fix.Replace;
                    job.Damage = 1f;
                }
                else
                {
                    survey.Other++;
                    continue;
                }

                survey.Jobs.Add(job);
            }

            survey.Jobs.Sort((a, c) => a.Damage != c.Damage ? c.Damage.CompareTo(a.Damage) : a.Pos.y != c.Pos.y ? a.Pos.y.CompareTo(c.Pos.y) : a.DistanceSq.CompareTo(c.DistanceSq));
            return survey;
        }

        /// <summary>
        /// Fixes up to <paramref name="max"/> blocks the chest can pay for, taking the materials
        /// from it. Returns how many it fixed.
        /// </summary>
        internal static int Run(FactionBase b, BaseLayout layout, Vector3i chest, TEFeatureStorage storage, int max)
        {
            World world = GameManager.Instance.World;
            List<BlockChangeInfo> changes = new List<BlockChangeInfo>();
            List<Entity> entities = new List<Entity>();
            List<Job> restored = new List<Job>();
            // Cells this pass puts a load-bearing block back in, so a wall can rise more than a block a pass.
            HashSet<Vector3i> filled = new HashSet<Vector3i>();
            List<(Job job, List<Vector3i> cells, int stability)> hanging = new List<(Job, List<Vector3i>, int)>();
            bool settled = Settled(world, b);

            // Whether this pass puts any block in, rather than only healing.
            bool built = false;

            bool Affordable(List<(ItemClass item, int count)> cost) => cost != null && cost.All(c => storage.CountItem(c.item) >= c.count);

            void Apply(Job job, List<(ItemClass item, int count)> cost)
            {
                foreach ((ItemClass item, int count) in cost)
                {
                    storage.RemoveItems(new ItemValue(item.Id), count);
                    Donations.Used(b, chest, storage, item, count);
                }

                if (job.Fix == Fix.Heal)
                {
                    BlockValue healed = job.Current;
                    healed.damage = job.Target;
                    changes.Add(healed.Block.shape.IsTerrain() ? new BlockChangeInfo(job.Pos, healed, job.Cell.Density) : new BlockChangeInfo(job.Pos, healed, false));
                    return;
                }

                // As a player places it: terrain takes the prefab's density, other blocks air density,
                // and decorations keep the cell's.
                built = true;
                Block block = job.Cell.Block.Block;
                BlockChangeInfo change = new BlockChangeInfo(job.Pos, job.Cell.Block, block.shape.IsTerrain() ? job.Cell.Density : MarchingCubes.DensityAir, job.Cell.Paint);
                if (job.Fix == Fix.Restore)
                {
                    restored.Add(job);
                }

                change.bChangeDensity = !block.IsTerrainDecoration;
                changes.Add(change);
            }

            foreach (Job job in Look(b, layout, chest).Jobs)
            {
                if (changes.Count >= max)
                {
                    break;
                }

                if ((job.Fix != Fix.Heal && !settled) || !SafeToPlace(world, job, entities, out List<Vector3i> cells))
                {
                    continue;
                }

                // Not a worn-down container someone has open: their window would write back to the old one.
                if (job.Fix == Fix.Replace && world.GetTileEntity(job.Pos) is TileEntityComposite te
                    && te.GetFeature<TEFeatureStorage>() is TEFeatureStorage open && LockManager.Instance.IsLockedServer(open))
                {
                    continue;
                }

                List<(ItemClass item, int count)> cost = Cost(job);
                if (!Affordable(cost))
                {
                    continue;
                }

                // A heal keeps the block, so the game doesn't check it. A block put in, though, may be
                // too heavy for what holds it, and then it falls and can take others with it. One standing
                // on blocks all the way down to the ground can't fall itself; the rest wait for the check below.
                if (job.Fix != Fix.Heal)
                {
                    // Only a block of one cell, put in for air or another one-cell block. For a bigger
                    // one the game's placement check takes every cell as held, though placing can leave
                    // some at 0, which the fall check then can't lean on; it leaves out the cells a
                    // swapped-out big block takes with it; and an oversized block has a support check
                    // of its own (MultiBlockManager).
                    Block block = job.Cell.Block.Block, current = job.Current.Block;
                    bool single = cells.Count == 1 && !block.isOversized && (job.Current.isair || (!current.isMultiBlock && !current.isOversized));
                    bool grounded = cells.All(cell => cells.Contains(cell + Vector3i.down) || filled.Contains(cell + Vector3i.down) || Grounded(world, cell + Vector3i.down));

                    // Even on the ground, the game's fall check for a block beside one that hangs (the
                    // free end of a span) walks into the span, and past the first step counts the new
                    // block's weight against it. A big one keeps going straight back, as it always has.
                    if (!grounded || (single && TouchesHanging(world, job.Pos)))
                    {
                        // Not over a block the game holds at full stability without it standing on the
                        // ground (one on a flotation block), nor one the game always gives full stability
                        // (a flotation block): the game then takes this block and those above it as on the
                        // ground, and its fall check stops at them, missing support further on that the
                        // placement check counted.
                        int stability = single && (grounded || (!block.StabilityFull && world.GetStability(job.Pos + Vector3i.down) != 15))
                            ? StabilityIfPlaced(world, job.Pos, block) : 0;
                        if (stability > 0)
                        {
                            hanging.Add((job, cells, stability));
                        }

                        continue;
                    }

                    if (job.Cell.Block.Block.StabilitySupport)
                    {
                        filled.UnionWith(cells);
                    }
                }

                Apply(job, cost);
            }

            // Then one block that hangs off others (a roof, a ledge) or stands beside one, if it and
            // everything it hangs from will hold. The game checks each new block once the whole pass is in, so it goes in a pass
            // of its own: two that hold alone could overload a span together, and a block put under
            // what it hangs from changes how the game's check counts the load. The best held first, so
            // a span is rebuilt outward from what holds it.
            if (changes.Count < max && !built)
            {
                foreach ((Job job, List<Vector3i> cells, int stability) in hanging.OrderByDescending(h => h.stability))
                {
                    List<(ItemClass item, int count)> cost = Cost(job);
                    if (Affordable(cost) && Holds(world, job, cells, stability))
                    {
                        Apply(job, cost);
                        break;
                    }
                }
            }

            if (changes.Count > 0)
            {
                // RemoveItems changes the stacks in place, which doesn't mark the chest for saving.
                storage.SetModified();
                GameManager.Instance.SetBlocksRPC(changes);
                foreach (Job job in restored)
                {
                    // As world generation does (Prefab.CopyBlocksIntoChunkNoEntities). Only for a
                    // block put back from nothing: a swapped one keeps its own, and its contents.
                    // Lights only have one when the prefab gave them settings.
                    if (!job.Cell.Block.Block.IsTileEntitySavedInPrefab() || !(layout.Settings(job.Cell.Offset) is TileEntity saved)
                        || !(world.GetChunkSync(World.toChunkXZ(job.Pos.x), World.toChunkXZ(job.Pos.z)) is Chunk chunk))
                    {
                        continue;
                    }

                    TileEntity te = world.GetTileEntity(job.Pos);
                    if (te == null)
                    {
                        te = saved.Clone();
                        te.localChunkPos = World.toBlock(job.Pos);
                        te.SetChunk(chunk);
                        chunk.AddTileEntity(te);
                    }

                    te.CopyFrom(saved);
                    te.localChunkPos = World.toBlock(job.Pos);
                    te.SetModified();
                }
            }

            return changes.Count;
        }

        /// <summary>
        /// What the repair costs: what the claw hammer would charge. A heal is the hammer's swings
        /// (see <see cref="Swings"/>). A worn-down block is mended and then upgraded step by step at
        /// each step's upgrade cost, as the hammer does, when its upgrades lead back to the prefab's
        /// block; otherwise, and for a block put back, it's the swings to repair the prefab's block
        /// from nothing. Null if the block has no repair cost or an item is unknown.
        /// </summary>
        internal static List<(ItemClass item, int count)> Cost(Job job)
        {
            List<(ItemClass, int)> cost = new List<(ItemClass, int)>();
            if (job.Fix == Fix.Heal)
            {
                return Swings(job.Current, job.Target, true, cost) ? cost : null;
            }

            if (job.Fix == Fix.Replace && Upgrades(job.Current, job.Cell.Block.type, cost))
            {
                return Swings(job.Current, 0, true, cost) ? cost : null;
            }

            cost.Clear();
            BlockValue whole = job.Cell.Block;
            whole.damage = Mathf.Max(whole.Block.MaxDamage, job.Target + 1);
            return Swings(whole, job.Target, false, cost) ? cost : null;
        }

        // Adds the claw hammer's swings to repair a block down to the target damage, as
        // ItemActionRepair.ExecuteAction charges them. A swing restores the hammer's repair amount
        // and charges each repair item its share of that health, at least 1, carrying any
        // overpayment to the next swing. While the block shows mesh damage, a swing restores 1 point
        // for the mesh repair items instead.
        private static bool Swings(BlockValue state, int target, bool mesh, List<(ItemClass, int)> cost)
        {
            Block block = state.Block;
            if (state.damage <= target)
            {
                return true;
            }

            if (block.RepairItems == null || block.RepairItems.Count == 0)
            {
                return false;
            }

            List<Block.SItemNameCount> last = null;
            float[] carried = null;
            while (state.damage > target)
            {
                bool meshSwing = mesh && block.RepairItemsMeshDamage != null && block.shape.UseRepairDamageState(state);
                List<Block.SItemNameCount> items = meshSwing ? block.RepairItemsMeshDamage : block.RepairItems;
                int hit = meshSwing ? 1 : Mathf.Min(Swing(), state.damage - target);
                float share = meshSwing ? 1f : hit / (float)block.MaxDamage;
                if (items != last)
                {
                    last = items;
                    carried = new float[items.Count];
                }

                for (int i = 0; i < items.Count; i++)
                {
                    float due = items[i].Count * share * block.ResourceScale;
                    if (carried[i] <= 0f)
                    {
                        int paid = Mathf.Max((int)due, 1);
                        carried[i] += paid;
                        if (!Add(cost, items[i].ItemName, paid))
                        {
                            return false;
                        }
                    }

                    carried[i] -= due;
                }

                state.damage -= hit;
            }

            return true;
        }

        // Adds the upgrade costs from a block up its UpgradeBlock chain to a block type, as the
        // hammer charges them (ItemActionRepair.RemoveRequiredResource). False if the chain doesn't
        // get there.
        private static bool Upgrades(BlockValue from, int to, List<(ItemClass, int)> cost)
        {
            List<(string item, int count)> steps = new List<(string, int)>();
            Block block = from.Block;
            for (int i = 0; i < 10; i++)
            {
                BlockValue up = block.UpgradeBlock;
                if (up.isair || !int.TryParse(block.Properties.GetString(Block.PropUpgradeBlockClass, "UpgradeHitCount"), out _))
                {
                    return false;
                }

                string item = block.Properties.GetString(Block.PropUpgradeBlockClass, "Item");
                if (item == "r")
                {
                    item = block.RepairItems?.FirstOrDefault().ItemName;
                }

                if (!string.IsNullOrEmpty(item))
                {
                    if (!int.TryParse(block.Properties.GetString(Block.PropUpgradeBlockClass, Block.PropUpgradeBlockItemCount), out int count))
                    {
                        return false;
                    }

                    steps.Add((item, count));
                }

                if (up.type == to)
                {
                    return steps.All(step => Add(cost, step.item, step.count));
                }

                block = up.Block;
            }

            return false;
        }

        private static bool Add(List<(ItemClass, int)> cost, string itemName, int count)
        {
            ItemClass itemClass = ItemClass.GetItemClass(itemName);
            if (itemClass == null)
            {
                return false;
            }

            int at = cost.FindIndex(c => c.Item1 == itemClass);
            if (at >= 0)
            {
                cost[at] = (itemClass, cost[at].Item2 + count);
            }
            else
            {
                cost.Add((itemClass, count));
            }

            return true;
        }

        // The claw hammer's repair per swing (items.xml Repair_amount).
        private static int swing;

        private static int Swing()
        {
            if (swing <= 0)
            {
                ItemActionRepair repair = ItemClass.GetItemClass("meleeToolRepairT1ClawHammer")?.Actions?.OfType<ItemActionRepair>().FirstOrDefault();
                swing = Mathf.Max(1, (int)(repair?.repairAmount ?? 400f));
            }

            return swing;
        }

        internal static bool Loaded(World world, Vector3i pos) => world.GetChunkSync(World.toChunkXZ(pos.x), World.toChunkXZ(pos.z)) != null;

        // Somewhere down the block's chain of DowngradeBlocks, as damage leaves it.
        private static bool WornFrom(BlockValue current, Block block)
        {
            BlockValue down = block.DowngradeBlock;
            for (int i = 0; i < 10 && !down.isair; i++)
            {
                if (down.type == current.type)
                {
                    return true;
                }

                down = down.Block.DowngradeBlock;
            }

            return false;
        }

        // No repair may trap anyone: a heal can fill a dent in terrain or a breached door's opening.
        // A block put back must also fit: a big block needs all its cells empty. Gives the cells the
        // block takes up.
        private static bool SafeToPlace(World world, Job job, List<Entity> entities, out List<Vector3i> cells)
        {
            BlockValue bv = job.Fix == Fix.Heal ? job.Current : job.Cell.Block;
            Block block = bv.Block;
            // The whole cell but its top face, so feet resting on top of it don't count.
            Vector3 size = new Vector3(1f, 0.98f, 1f);
            Vector3 middle = new Vector3(0.5f, 0.49f, 0.5f);
            Bounds bounds = new Bounds(job.Pos.ToVector3() + middle, size);
            cells = new List<Vector3i> { job.Pos };
            if (block.isMultiBlock)
            {
                for (int i = 0; i < block.multiBlockPos.Length; i++)
                {
                    // Empty, or part of the block being healed or swapped back.
                    Vector3i cell = job.Pos + block.multiBlockPos.Get(i, bv.type, bv.rotation);
                    BlockValue there = Loaded(world, cell) ? world.GetBlock(cell) : BlockValue.Air;
                    bool ours = job.Fix != Fix.Restore && (cell == job.Pos || (there.ischild && there.Block.multiBlockPos.GetParentPos(cell, there) == job.Pos));
                    if (!Loaded(world, cell) || !(there.isair || ours))
                    {
                        return false;
                    }

                    bounds.Encapsulate(new Bounds(cell.ToVector3() + middle, size));
                    if (!cells.Contains(cell))
                    {
                        cells.Add(cell);
                    }
                }
            }

            entities.Clear();
            world.GetEntitiesInBounds(typeof(Entity), bounds, entities);
            return entities.Count == 0;
        }

        // Load-bearing blocks all the way down from here to the bottom of the world: what the game
        // gives full stability (Chunk.ResetStability), so a block put on top can't fall. Terrain
        // counts only on such a column too: asphalt hanging off a ledge is part of a span.
        private static bool Grounded(World world, Vector3i pos)
        {
            for (; pos.y >= 0; pos.y--)
            {
                if (!LoadBearing(RealBlock(world, pos)))
                {
                    return false;
                }
            }

            return true;
        }

        // How far the game's fall checks reach from where they start: they walk at most 25 blocks out.
        private static readonly Vector3i Reach = new Vector3i(32, 32, 32);

        // Whether the game is done settling around the base: nothing within reach of it waits for a
        // fall check (StabilityCalculator's queues, worked through a few milliseconds a frame) or to
        // fall (World.LetBlocksFall, a couple a frame). Until then a block put in could be caught up
        // in what falls, or lean on blocks about to go; even one put back where a block was just
        // destroyed is checked as if it were still that one. Up to the top of the world: a block put in
        // on the ground lifts the blocks stacked on it to full stability, however high they go.
        private static bool Settled(World world, FactionBase b)
        {
            Vector3i min = b.Position - Reach, max = b.Position + b.Size + Reach;
            bool Near(Vector3i p) => p.x >= min.x && p.x <= max.x && p.y >= min.y && p.z >= min.z && p.z <= max.z;
            StabilityCalculator checks = world.ChunkCache?.stabilityCalcMainThread;
            return !world.fallingBlockSet.Any(Near)
                && (checks == null || !GameStats.GetBool(EnumGameStats.ChunkStabilityEnabled)
                    || (!checks.queueStabilityEmpty.Any(Near) && !checks.queueStabilityAvail.Any(Near)));
        }

        // A block the game counts as holding others up (ChannelCalculator).
        private static bool LoadBearing(BlockValue bv) => !bv.isair && bv.Block.StabilitySupport && !bv.Block.StabilityIgnore && !bv.Block.blockMaterial.IsLiquid;

        // Whether a block that hangs off others holds once put in, with everything it hangs from: what
        // the game's fall check (StabilityCalculator.CalcPhysicsStabilityToFall) will find. The game's
        // placement check walks the same way, but over the stabilities as they are before placing, and
        // reads them even in air, so this first walks what it will (blocks below 15 that hold others
        // or are above 1, 25 rings out) and gives up on what it would get wrong: air left with a
        // stability (a big block swapped for a smaller one leaves its old value), which the fall check
        // reads as 0, or a load-bearing block at 0 that placing lifts (ChangeStability) so that it
        // then counts as weight.
        private static bool Holds(World world, Job job, List<Vector3i> cells, int placed)
        {
            // One on the ground: the placement check takes it as a hanging block, not the full stability
            // it and the blocks above it get.
            if (Grounded(world, job.Pos + Vector3i.down))
            {
                return HoldsOnGround(world, job.Pos, job.Cell.Block);
            }

            HashSet<Vector3i> seen = new HashSet<Vector3i>(cells);
            List<Vector3i> ring = new List<Vector3i>(cells);
            for (int step = 0; step < 25 && ring.Count > 0; step++)
            {
                List<Vector3i> next = new List<Vector3i>();
                foreach (Vector3i pos in ring)
                {
                    foreach (Vector3i dir in Vector3i.AllDirections)
                    {
                        Vector3i at = pos + dir;
                        if (at.y < 0 || at.y > 255 || !seen.Add(at) || !Loaded(world, at))
                        {
                            continue;
                        }

                        BlockValue there = world.GetBlock(at);
                        int stability = world.GetStability(at);
                        if (there.isair && stability != 0)
                        {
                            return false;
                        }

                        if (!there.isair && stability > 0 && stability < 15 && (stability > 1 || there.Block.StabilitySupport))
                        {
                            next.Add(at);
                        }
                    }
                }

                ring = next;
            }

            Dictionary<Vector3i, int> after = new Dictionary<Vector3i, int> { [job.Pos] = placed };
            Lift(world, after, job.Pos, job.Cell.Block);
            if (after.Keys.Any(p => p != job.Pos && world.GetStability(p) == 0 && LoadBearing(RealBlock(world, p))))
            {
                return false;
            }

            try
            {
                return StabilityCalculator.GetBlockStabilityIfPlaced(job.Pos, job.Cell.Block) > 0f;
            }
            catch (System.Exception e)
            {
                // It reads past the top of the world for blocks near it. What it had marked as placed
                // would stay and skew its next answer.
                StabilityCalculator.posPlaced.Clear();
                Debug.LogWarning($"[ContestedGround] Couldn't check whether a block at {job.Pos} would hold, so it isn't put back: {e.Message}");
                return false;
            }
        }

        // The game's fall check (StabilityCalculator.CalcPhysicsStabilityToFall) from a block put in on
        // the ground, run over what placing leaves (ChannelCalculator.BlockPlacedAt): the block, if it
        // bears load, and the load-bearing blocks stacked on it at full stability, so the check stops
        // at them, and the first block that bears no load at 1; from those at full stability, each
        // block out is lifted to at least one less (ChangeStability), so one at 0 nearby may count as
        // weight. Ring by ring out to 20, the weight of the blocks it walks must not outgrow the hold
        // of those at full stability plus this ring's hold on the next (a block resting on one below
        // makes it 100000 plus what follows). Its "shuffled" directions are in a fixed order, the
        // same as AllDirections, and the block that reaches a neighbour first sets that hold.
        private static bool HoldsOnGround(World world, Vector3i pos, BlockValue placed)
        {
            Dictionary<Vector3i, int> after = new Dictionary<Vector3i, int>();
            for (Vector3i up = pos; up.y < 256; up.y++)
            {
                BlockValue bv = up == pos ? placed : world.GetBlock(up);
                if (bv.isair || bv.Block.blockMaterial.IsLiquid || bv.Block.StabilityIgnore)
                {
                    break;
                }

                after[up] = bv.Block.StabilitySupport ? 15 : 1;
                if (!bv.Block.StabilitySupport)
                {
                    break;
                }
            }

            Lift(world, after, pos, placed);
            BlockValue At(Vector3i p) => p == pos ? placed : RealBlock(world, p);
            int Stability(Vector3i p) => At(p).isair ? 0 : after.TryGetValue(p, out int s) ? s : world.GetStability(p);

            int Glue(BlockValue a, BlockValue b) => Mathf.Min(a.Block.blockMaterial.StabilityGlue, b.Block.blockMaterial.StabilityGlue);
            HashSet<Vector3i> seen = new HashSet<Vector3i> { pos };
            List<Vector3i> ring = new List<Vector3i> { pos };
            int weight = 0, held = 0;
            for (int step = 0; step < 20 && ring.Count > 0; step++)
            {
                List<Vector3i> next = new List<Vector3i>();
                int ringHeld = held;
                foreach (Vector3i p in ring)
                {
                    BlockValue bv = At(p);
                    weight += bv.Block.blockMaterial.Mass.Value;
                    foreach (Vector3i dir in Vector3i.AllDirections)
                    {
                        Vector3i at = p + dir;
                        if (at.y < 0 || at.y > 255)
                        {
                            continue;
                        }

                        BlockValue other = At(at);
                        int stability = Stability(at);
                        bool full = stability == 15;
                        if (full || (((stability > 0 && other.Block.StabilitySupport) || stability > 1) && seen.Add(at)))
                        {
                            if (full)
                            {
                                held += Glue(bv, other);
                            }
                            else
                            {
                                next.Add(at);
                            }

                            // Resting on a block below sets the ring's hold to 100000, as if holding everything.
                            ringHeld = dir.y == -1 ? 100000 : ringHeld + Glue(bv, other);
                        }
                    }
                }

                if (weight > ringHeld)
                {
                    return false;
                }

                ring = next;
            }

            return true;
        }

        // The block the game's stability code reads (Chunk.GetBlockNoDamage): World.GetBlock gives a
        // filler block for a POI's culled insides.
        private static BlockValue RealBlock(World world, Vector3i p) => p.y >= 0 && p.y < 256 && world.GetChunkFromWorldPos(p) is Chunk c
            ? c.GetBlockNoDamage(World.toBlockXZ(p.x), p.y, World.toBlockXZ(p.z)) : BlockValue.Air;

        // The stabilities placing leaves (ChannelCalculator.ChangeStability): from each block in
        // after, every block out is raised to at least one less, one that bears no load to at most 1.
        // Adds the raised blocks to after.
        private static void Lift(World world, Dictionary<Vector3i, int> after, Vector3i pos, BlockValue placed)
        {
            Queue<Vector3i> lift = new Queue<Vector3i>(after.Keys);
            while (lift.Count > 0)
            {
                Vector3i p = lift.Dequeue();
                int stab = after[p] - 1;
                foreach (Vector3i dir in Vector3i.AllDirections)
                {
                    Vector3i at = p + dir;
                    BlockValue other = at == pos ? placed : RealBlock(world, at);
                    if (stab > 0 && !other.isair && !other.Block.blockMaterial.IsLiquid && !other.Block.StabilityIgnore
                        && (after.TryGetValue(at, out int s) ? s : world.GetStability(at)) < stab)
                    {
                        after[at] = other.Block.StabilitySupport ? stab : 1;
                        lift.Enqueue(at);
                    }
                }
            }
        }

        // A block the game's fall check walks through, or one at 0 that placing would lift so that it
        // then does, next to this cell: one hanging off others (StabilityCalculator.CalcPhysicsStabilityToFall).
        private static bool TouchesHanging(World world, Vector3i pos)
        {
            foreach (Vector3i dir in Vector3i.AllDirections)
            {
                Vector3i at = pos + dir;
                BlockValue there = Loaded(world, at) ? world.GetBlock(at) : BlockValue.Air;
                int stability = there.isair ? 15 : world.GetStability(at);
                if (stability < 15 && (stability > 1 || LoadBearing(there)))
                {
                    return true;
                }
            }

            return false;
        }

        // The stability (0-15) the game gives a block put in this cell (ChannelCalculator.BlockPlacedAt,
        // getMaxStabilityAround): its best neighbour's that bears load, one less unless that equals the
        // stability below, whatever is there; at most 1 for a block that bears no load. 15 is standing
        // on the ground; each block out along a span is one less, and a block left at 0 falls the next
        // time a neighbour changes.
        private static int StabilityIfPlaced(World world, Vector3i pos, Block block)
        {
            int best = 0;
            foreach (Vector3i dir in Vector3i.AllDirections)
            {
                Vector3i at = pos + dir;
                if (Loaded(world, at) && world.GetBlock(at).Block.StabilitySupport)
                {
                    best = Mathf.Max(best, world.GetStability(at));
                }
            }

            int stab = best == world.GetStability(pos + Vector3i.down) ? best : best - 1;
            return block.StabilitySupport ? stab : Mathf.Min(stab, 1);
        }
    }
}
