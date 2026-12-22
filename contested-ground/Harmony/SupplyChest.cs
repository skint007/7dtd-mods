using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// The supply chest block (Config/blocks.xml cgSupplyChest). Turns away players who may not use
    /// it on their own machine, so they get a message; the server checks again.
    /// </summary>
    [Preserve]
    public class BlockCgSupplyChest : BlockCompositeTileEntity
    {
        public override bool OnBlockActivated(string _commandName, WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, EntityPlayerLocal _player)
        {
            string refusal = SupplyChest.Refusal(_player, _blockPos);
            if (refusal != null)
            {
                GameManager.ShowTooltip(_player, refusal, string.Empty, "ui_denied");
                return false;
            }

            return base.OnBlockActivated(_commandName, _world, _blockPos, _blockValue, _player);
        }
    }

    /// <summary>
    /// Each owned base's supply chest, beside its quartermaster. The server places one the first
    /// time the base is live without it, and again if it's destroyed. Members of the owner and
    /// players Friendly or better with them stock it, and every 30 seconds, while the base isn't
    /// fighting, it pays for a few repairs (<see cref="BaseRepair"/>). Server only, apart from the
    /// block.
    /// </summary>
    internal static class SupplyChest
    {
        internal const string BlockName = "cgSupplyChest";
        private const float PassSeconds = 30f;
        // How far from the quartermaster's spot to look for the chest.
        private const int Reach = 3;

        // Player entity id -> the supply chest they have open, when they let go of it (infinity
        // while they hold it), and what it held after their last change. Their changes still
        // count for a short while after: vanilla lets go of a lock whose player's connection
        // stalled, and their last changes may still arrive.
        private static readonly Dictionary<int, (TEFeatureStorage chest, float closed, Dictionary<string, int> held)> opened = new Dictionary<int, (TEFeatureStorage, float, Dictionary<string, int>)>();
        private const float LateSeconds = 30f;
        // Chest position -> when someone last opened it. By position, since the game makes a new
        // storage object each time the chunk loads.
        private static readonly Dictionary<Vector3i, float> lastOpened = new Dictionary<Vector3i, float>();
        // Player entity id -> what the chest they have open held when they opened it or, later,
        // when their robbery of it began, so a robbery counts what they took out, not something
        // they put in and took back.
        private static readonly Dictionary<int, Dictionary<string, int>> heldAtOpen = new Dictionary<int, Dictionary<string, int>>();
        private static float nextPass;

        internal static void Clear()
        {
            opened.Clear();
            lastOpened.Clear();
            heldAtOpen.Clear();
            BaseLayout.Clear();
            Donations.Clear();
        }

        internal static void Update()
        {
            if (Time.time < nextPass)
            {
                return;
            }

            nextPass = Time.time + PassSeconds;
            foreach (FactionBase b in FactionServer.Territory.Bases)
            {
                if (b.Owner != null && b.Live)
                {
                    Tend(b);
                }
            }

            Donations.PayOwed();
        }

        /// <summary>Why a base isn't being repaired right now, or null when it is.</summary>
        internal static string Paused(FactionBase b) =>
            b.Owner == null ? "it has fallen"
            : !b.Live ? "no player is near"
            : b.RaidingFaction != null ? "it's being raided"
            : NpcSpawner.Fighting(b) ? "its guards are fighting"
            : null;

        /// <summary>
        /// Places an owned base's chest if it's missing, then has it pay for a pass of repairs.
        /// Returns how many blocks were fixed, or why none could be.
        /// </summary>
        internal static string Tend(FactionBase b)
        {
            Vector3i pos = default;
            TEFeatureStorage storage = null;
            bool found = b.Owner != null && Find(b, true, out pos, out storage);
            string paused = Paused(b);
            if (paused != null)
            {
                return $"Repairs are paused: {paused}.";
            }

            if (!found)
            {
                return "The chest isn't there yet: the middle of the base isn't loaded, or there's no room beside the quartermaster.";
            }

            BaseLayout layout = BaseLayout.For(b);
            if (layout == null)
            {
                return "The base's prefab couldn't be read; see the log.";
            }

            if (Busy(storage))
            {
                return "Someone has the chest open, or just closed it.";
            }

            int fixedCount = BaseRepair.Run(b, layout, pos, storage, BaseRepair.BlocksPerPass);
            Donations.Pay(b, pos);
            if (fixedCount > 0)
            {
                Debug.Log($"[ContestedGround] Base #{b.Id} fixed {fixedCount} blocks from its supply chest.");
            }

            return $"Fixed {fixedCount} blocks.";
        }

        /// <summary>
        /// The base's chest, where it was saved, else looked for beside the quartermaster's spot.
        /// With <paramref name="place"/>, one is put on the nearest free floor there if there isn't
        /// one. False until the chest's or the middle of the base's chunks are loaded.
        /// </summary>
        internal static bool Find(FactionBase b, bool place, out Vector3i pos, out TEFeatureStorage storage)
        {
            World world = GameManager.Instance.World;
            storage = null;
            pos = b.Chest ?? default;
            if (b.Chest.HasValue)
            {
                if (!BaseRepair.Loaded(world, pos))
                {
                    return false;
                }

                if (IsChest(world, pos, out storage))
                {
                    return true;
                }

                // Destroyed: a new one goes beside the quartermaster. What was in it spilled, so
                // nobody is owed for it any more, nor can they give it again for double.
                Donations.Forget(pos);
                b.Chest = null;
                FactionServer.Changed();
            }

            if (!NpcSpawner.QuartermasterSpot(b, out Vector3 desk))
            {
                return false;
            }

            Vector3i deskPos = new Vector3i(Mathf.FloorToInt(desk.x), Mathf.FloorToInt(desk.y), Mathf.FloorToInt(desk.z));
            List<Vector3i> spots = new List<Vector3i>();
            for (int dx = -Reach; dx <= Reach; dx++)
            {
                for (int dz = -Reach; dz <= Reach; dz++)
                {
                    spots.Add(deskPos + new Vector3i(dx, 0, dz));
                }
            }

            // Nearest first, so the chest sits right beside the quartermaster when it can.
            spots.Sort((p, q) => (p - deskPos).ToVector3().sqrMagnitude.CompareTo((q - deskPos).ToVector3().sqrMagnitude));
            foreach (Vector3i spot in spots)
            {
                for (int dy = -2; dy <= 2; dy++)
                {
                    // One left from before the bases were rebuilt.
                    if (IsChest(world, spot + new Vector3i(0, dy, 0), out storage))
                    {
                        pos = spot + new Vector3i(0, dy, 0);
                        b.Chest = pos;
                        FactionServer.Changed();
                        return true;
                    }
                }
            }

            BaseLayout layout = BaseLayout.For(b);
            if (!place || layout == null)
            {
                return false;
            }

            foreach (Vector3i spot in spots)
            {
                // Not the quartermaster's own spot.
                if (spot == deskPos || !FreeFloor(world, b, layout, spot))
                {
                    continue;
                }

                GameManager.Instance.SetBlocksRPC(new List<BlockChangeInfo> { new BlockChangeInfo(spot, Block.GetBlockValue(BlockName), MarchingCubes.DensityAir) });
                if (!IsChest(world, spot, out storage))
                {
                    return false;
                }

                // Player storage: the game never fills it with loot or empties it on a respawn timer.
                storage.ItemGrid.PlayerOwned = true;
                storage.ItemGrid.Touch();
                storage.SetModified();
                pos = spot;
                b.Chest = pos;
                FactionServer.Changed();
                Debug.Log($"[ContestedGround] Placed the supply chest for base #{b.Id} at {spot}.");
                return true;
            }

            return false;
        }

        /// <summary>
        /// Whether something can go on a cell of a base: empty with room above, on solid floor,
        /// not in front of a door, nobody standing there, and only where the prefab has nothing, so
        /// repairs never want the cell back.
        /// </summary>
        internal static bool FreeFloor(World world, FactionBase b, BaseLayout layout, Vector3i spot)
        {
            BlockValue floor = world.GetBlock(spot + Vector3i.down);
            if (!world.GetBlock(spot).isair || !world.GetBlock(spot + Vector3i.up).isair
                || !floor.Block.IsMovementBlocked(world, spot + Vector3i.down, floor, BlockFace.Top)
                || !layout.At(spot - b.Position).isair || BesideDoor(world, spot))
            {
                return false;
            }

            List<Entity> entities = new List<Entity>();
            world.GetEntitiesInBounds(typeof(Entity), new Bounds(spot.ToVector3() + Vector3.one * 0.5f, Vector3.one), entities);
            return entities.Count == 0;
        }

        // A door on any side: a chest there can shut the way through (the mill's booth door opened
        // straight onto it, and a quartermaster who stepped into the doorway couldn't get back).
        private static bool BesideDoor(World world, Vector3i spot)
        {
            foreach (Vector3i side in new[] { Vector3i.forward, Vector3i.back, Vector3i.left, Vector3i.right })
            {
                if (world.GetBlock(spot + side).Block.HasTag(BlockTags.Door))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsChest(World world, Vector3i pos, out TEFeatureStorage storage)
        {
            storage = world.GetBlock(pos).Block is BlockCgSupplyChest && world.GetTileEntity(pos) is TileEntityComposite te ? te.GetFeature<TEFeatureStorage>() : null;
            return storage != null;
        }

        /// <summary>
        /// Whether a player has the chest open, or let go of it so recently that their last changes
        /// may still arrive. Either would write their copy back over anything taken from it meanwhile.
        /// </summary>
        internal static bool Busy(TEFeatureStorage chest) =>
            LockManager.Instance.IsLockedServer(chest) || opened.Values.Any(o => o.chest == chest && Time.time - o.closed < LateSeconds);

        /// <summary>
        /// Counts a player's open chest from what it holds now: their contract just changed, so
        /// nothing taken out before counts for a robbery. A chest they already let go of doesn't
        /// count at all until they open it again, so changes still arriving from it can't. Server
        /// only.
        /// </summary>
        internal static void Rebase(int playerId)
        {
            if (opened.TryGetValue(playerId, out var open) && float.IsPositiveInfinity(open.closed))
            {
                heldAtOpen[playerId] = Donations.Count(open.chest);
            }
            else
            {
                heldAtOpen.Remove(playerId);
            }
        }

        /// <summary>
        /// Why a player can't use the supply chest at a spot, or null when they can. A player on a
        /// Bandit job to rob this base may.
        /// </summary>
        internal static string Refusal(EntityPlayer player, Vector3i pos)
        {
            if (!BaseRules.InBase(pos.ToVector3CenterXZ(), 0f, out Faction owner) || BaseRules.Trusted(player, owner) || BanditJobs.Robbing(player, pos))
            {
                return null;
            }

            return owner == null
                ? "Nobody can use a fallen base's supply chest until a faction claims it."
                : $"Only {owner.Name} members and players Friendly with them can use this supply chest.";
        }

        // The server side of opening the chest, whoever asked: refuses players who may not use it.
        [HarmonyPatch(typeof(TEFeatureStorage), nameof(TEFeatureStorage.OnLockRequestServer))]
        private static class OpenRequest
        {
            private static bool Prefix(TEFeatureStorage __instance, int _lockingPlayerID, ushort _channel, ref bool __result)
            {
                if (!FactionServer.Running || !(__instance.Parent?.TeData?.Block is BlockCgSupplyChest))
                {
                    return true;
                }

                // The chest window uses channel 0. Another would let a second lock overlap it.
                EntityPlayer player = GameManager.Instance.World.GetEntity(_lockingPlayerID) as EntityPlayer;
                string refusal = _channel != 0 ? "" : Refusal(player, __instance.ToWorldPos());
                if (refusal == null)
                {
                    return true;
                }

                if (player != null && refusal.Length > 0)
                {
                    Standing.Notify(player, refusal);
                }

                __result = false;
                return false;
            }
        }

        /// <summary>
        /// Notes what the player who has a chest open put in or took out since the last look,
        /// for donation standing (<see cref="Donations"/>). Only they can change it meanwhile.
        /// </summary>
        private static void Measure(int playerId)
        {
            if (!opened.TryGetValue(playerId, out var open) || !(GameManager.Instance.World.GetEntity(playerId) is EntityPlayer player))
            {
                return;
            }

            Dictionary<string, int> held = Donations.Count(open.chest);
            Vector3i pos = open.chest.ToWorldPos();
            Donations.Moved(player, pos, FactionServer.Territory.Bases.FirstOrDefault(b => b.Chest == pos)?.Owner, open.held, held);
            opened[playerId] = (open.chest, open.closed, held);
            if (heldAtOpen.TryGetValue(playerId, out Dictionary<string, int> atOpen))
            {
                Contracts.OnChestChanged(player, pos, atOpen, held);
            }

            // Counted from when their robbery of this chest began: a job taken with the chest
            // already open, or the next one after it, can't be paid for what came out before.
            if (!BanditJobs.RobberOf(player, pos))
            {
                heldAtOpen[playerId] = held;
            }
        }

        // The chest opened: remember who has it, and what it held.
        [HarmonyPatch(typeof(TEFeatureStorage), nameof(TEFeatureStorage.OnLockResponseServer))]
        private static class Opened
        {
            private static void Postfix(TEFeatureStorage __instance, int _lockingPlayerID)
            {
                if (FactionServer.Running && __instance.Parent?.TeData?.Block is BlockCgSupplyChest)
                {
                    opened[_lockingPlayerID] = (__instance, float.PositiveInfinity, Donations.Count(__instance));
                    heldAtOpen[_lockingPlayerID] = opened[_lockingPlayerID].held;
                    lastOpened[__instance.ToWorldPos()] = Time.time;
                }
            }
        }

        // Vanilla takes any client's word for a chest's contents. Only the player who has this very
        // chest open may change it, so a refused client can't empty it, nor a stale lock on a
        // broken one fill its replacement. Their last change arrives before they let go of it.
        // Access is checked when they open it; one who loses it meanwhile (the base fell or
        // changed hands) finishes, since the items they move live in their own game and cutting
        // them off midway would lose or double some.
        [HarmonyPatch(typeof(NetPackageTileEntity), nameof(NetPackageTileEntity.ProcessPackage))]
        private static class FromClient
        {
            // __state: whether this was a change to a supply chest the server took.
            private static bool Prefix(NetPackageTileEntity __instance, World _world, out bool __state)
            {
                __state = false;
                ClientInfo sender = __instance.Sender;
                if (sender == null || _world == null || !FactionServer.Running || !(_world.GetBlock(__instance.teWorldPos).Block is BlockCgSupplyChest))
                {
                    return true;
                }

                // Late changes only while nobody else has opened it since; repairs leave it alone meanwhile.
                __state = opened.TryGetValue(sender.entityId, out var open) && _world.GetTileEntity(__instance.teWorldPos) is TileEntityComposite te
                    && te.GetFeature<TEFeatureStorage>() == open.chest
                    && (float.IsPositiveInfinity(open.closed)
                        || (Time.time - open.closed < LateSeconds && !(lastOpened.TryGetValue(__instance.teWorldPos, out float since) && since >= open.closed)));
                return __state;
            }

            private static void Postfix(NetPackageTileEntity __instance, bool __state)
            {
                if (__state)
                {
                    Measure(__instance.Sender.entityId);
                }
            }
        }

        // The chest closed.
        [HarmonyPatch(typeof(TEFeatureStorage), nameof(TEFeatureStorage.OnUnlockedServer))]
        private static class Closed
        {
            private static void Postfix(TEFeatureStorage __instance, int _unlockingPlayerId)
            {
                if (opened.TryGetValue(_unlockingPlayerId, out var open) && open.chest == __instance)
                {
                    // A host's own changes don't come as packages.
                    Measure(_unlockingPlayerId);
                    opened[_unlockingPlayerId] = (__instance, Time.time, opened[_unlockingPlayerId].held);
                }
            }
        }

        /// <summary>
        /// "cg chest": the chest and what the base needs, or for testing: add items to the chest,
        /// wreck some of the base, or run a pass of repairs now.
        /// </summary>
        internal static void Command(FactionBase b, string sub, string arg1, string arg2)
        {
            World world = GameManager.Instance.World;
            BaseLayout layout = BaseLayout.For(b);
            bool found = Find(b, false, out Vector3i pos, out TEFeatureStorage storage);
            switch (sub)
            {
                case "add":
                {
                    ItemClass item = arg1 != null ? ItemClass.GetItemClass(arg1, true) : null;
                    if (!found || item == null || !int.TryParse(arg2, out int count) || count <= 0)
                    {
                        CommandUtil.Out(found ? "Usage: cg chest <base> add <item> <count>" : "The base has no chest yet.");
                        return;
                    }

                    // The player's window would write its own copy back over these.
                    if (Busy(storage))
                    {
                        CommandUtil.Out("Someone has the chest open, or just closed it.");
                        return;
                    }

                    int added = 0;
                    while (added < count)
                    {
                        ItemStack stack = new ItemStack(new ItemValue(item.Id), Mathf.Min(count - added, item.MaxCount));
                        int size = stack.count;
                        if (!storage.TryStackItem(0, stack).allMoved && !storage.AddItem(stack))
                        {
                            added += size - stack.count;
                            break;
                        }

                        added += size;
                    }

                    CommandUtil.Out($"Added {added} {item.Name} to the chest of base #{b.Id}.");
                    return;
                }
                case "wreck":
                {
                    // Damages the intact blocks nearest the chest, alternately half-broken and gone.
                    if (!found || layout == null || !int.TryParse(arg1 ?? "6", out int count))
                    {
                        CommandUtil.Out(found ? "Usage: cg chest <base> wreck [count]" : "The base has no chest yet.");
                        return;
                    }

                    List<BlockChangeInfo> changes = new List<BlockChangeInfo>();
                    foreach (BaseLayout.Cell cell in layout.Cells
                        .Where(c => c.Restorable && !c.Block.Block.isMultiBlock && c.Offset != pos + Vector3i.down - b.Position && BaseRepair.Loaded(world, b.Position + c.Offset))
                        .Where(c => world.GetBlock(b.Position + c.Offset).type == c.Block.type)
                        .OrderBy(c => (b.Position + c.Offset - pos).ToVector3().sqrMagnitude)
                        .Take(count))
                    {
                        Vector3i at = b.Position + cell.Offset;
                        BlockValue current = world.GetBlock(at);
                        current.damage = Mathf.Min(current.Block.MaxDamage - 1, current.damage + current.Block.MaxDamage / 2);
                        changes.Add(changes.Count % 2 == 0 ? new BlockChangeInfo(at, BlockValue.Air, MarchingCubes.DensityAir) : new BlockChangeInfo(at, current, false));
                        CommandUtil.Out($"  {(changes.Count % 2 == 1 ? "removed" : "damaged")} {cell.Block.Block.GetBlockName()} at {at}");
                    }

                    GameManager.Instance.SetBlocksRPC(changes);
                    return;
                }
                case "repair":
                    CommandUtil.Out(Tend(b));
                    return;
            }

            CommandUtil.Out($"Base #{b.Id}: {b.Label}, {b.Prefab} turned {b.Rotation}, corner {b.Position}, size {b.Size}.");
            if (layout == null)
            {
                CommandUtil.Out("  The prefab couldn't be read or doesn't fit the base; see the log.");
                return;
            }

            CommandUtil.Out(found ? $"  Chest at {pos}." : "  No chest yet: it's placed while the base is owned and live, once its middle is loaded.");
            if (found)
            {
                Dictionary<string, int> items = new Dictionary<string, int>();
                for (int i = 0; i < storage.ItemGrid.Length; i++)
                {
                    ItemStack stack = storage.ItemGrid[i];
                    if (!stack.IsEmpty())
                    {
                        items[stack.itemValue.ItemClass.Name] = items.TryGetValue(stack.itemValue.ItemClass.Name, out int n) ? n + stack.count : stack.count;
                    }
                }

                CommandUtil.Out($"  Holds: {(items.Count == 0 ? "nothing" : string.Join(", ", items.Select(kv => $"{kv.Value} {kv.Key}")))}.");
                Dictionary<string, int> waiting = Donations.Waiting(pos);
                CommandUtil.Out($"  Donated, not used yet: {(waiting.Count == 0 ? "nothing" : string.Join(", ", waiting.Select(kv => $"{kv.Value} {kv.Key}")))}.");
            }

            BaseRepair.Survey survey = BaseRepair.Look(b, layout, found ? pos : b.Position, true);
            CommandUtil.Out($"  {layout.Cells.Count} prefab blocks repairs look after: {survey.Intact} intact, "
                + $"{survey.Jobs.Count(j => j.Fix == BaseRepair.Fix.Heal)} damaged, {survey.Jobs.Count(j => j.Fix == BaseRepair.Fix.Replace)} worn down, "
                + $"{survey.Jobs.Count(j => j.Fix == BaseRepair.Fix.Restore)} gone, {survey.Other} holding something else, {survey.Unloaded} not loaded. Intact but painted differently: {survey.Repainted}.");
            foreach (BaseRepair.Job job in survey.Jobs.Take(8))
            {
                List<(ItemClass item, int count)> cost = BaseRepair.Cost(job);
                string price = cost == null ? "unknown cost" : string.Join(" + ", cost.Select(c => $"{c.count} {c.item.Name}"));
                CommandUtil.Out($"  {job.Fix} {job.Cell.Block.Block.GetBlockName()} at {job.Pos} ({job.Current.Block.GetBlockName()}, damage {job.Current.damage}): {price}");
            }

            CommandUtil.Out($"  Repairs: {(Paused(b) is string why ? "paused, " + why : $"up to {BaseRepair.BlocksPerPass} blocks every {PassSeconds:0} s")}.");
        }
    }
}
