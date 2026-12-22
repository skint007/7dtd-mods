using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// A chest the server puts in a base: the supply chest (SupplyChest.cs) and the cook's pantry
    /// (Kitchen.cs). Turns away players who may not use it on their own machine, so they get a
    /// message; the server checks again (<see cref="BaseChests"/>).
    /// </summary>
    [Preserve]
    public abstract class BlockCgBaseChest : BlockCompositeTileEntity
    {
        /// <summary>Why a player can't use this chest at a spot, or null when they can. Runs on both sides.</summary>
        internal abstract string Refusal(EntityPlayer player, Vector3i pos);

        public override bool OnBlockActivated(string _commandName, WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, EntityPlayerLocal _player)
        {
            string refusal = Refusal(_player, _blockPos);
            if (refusal != null)
            {
                GameManager.ShowTooltip(_player, refusal, string.Empty, "ui_denied");
                return false;
            }

            return base.OnBlockActivated(_commandName, _world, _blockPos, _blockValue, _player);
        }
    }

    /// <summary>
    /// Which chest, where a base keeps its spot, and what it goes beside: the quartermaster for the
    /// supply chest, the cook for the pantry.
    /// </summary>
    internal sealed class BaseChestKind
    {
        internal delegate bool SpotFinder(FactionBase b, out Vector3 spot);

        internal string BlockName;
        internal string Label;
        internal System.Func<FactionBase, Vector3i?> Get;
        internal System.Action<FactionBase, Vector3i?> Set;
        // The feet spot it goes beside.
        internal SpotFinder Anchor;
        // The fort's own cell for it, when the fort names one; the nearest free floor otherwise.
        internal System.Func<FactionBase, Vector3i?> Preferred;
        // On the nearest free floor, also only where it doesn't cut a way through.
        internal bool OutOfTheWay;
        // It was destroyed (it spilled what it held).
        internal System.Action<Vector3i> Lost;
    }

    /// <summary>
    /// What base chests share: placing one beside its spot and finding it again, and the
    /// multiplayer rule that the server owns it and only the player holding it open may change it
    /// (vanilla takes any client's word for a chest's contents). Server only, apart from the block.
    /// </summary>
    internal static class BaseChests
    {
        // How far from its spot to look for the chest.
        private const int Reach = 3;

        // Player entity id -> the base chest they have open and when they let go of it (infinity
        // while they hold it). Their changes still count for a short while after: vanilla lets go
        // of a lock whose player's connection stalled, and their last changes may still arrive.
        private static readonly Dictionary<int, (TEFeatureStorage chest, float closed)> opened = new Dictionary<int, (TEFeatureStorage, float)>();
        private const float LateSeconds = 30f;
        // Chest position -> when someone last opened it. By position, since the game makes a new
        // storage object each time the chunk loads.
        private static readonly Dictionary<Vector3i, float> lastOpened = new Dictionary<Vector3i, float>();

        internal static void Clear()
        {
            opened.Clear();
            lastOpened.Clear();
        }

        /// <summary>The chest a player has open, or let go of last, and when they let go (infinity while they hold it).</summary>
        internal static bool OpenBy(int playerId, out TEFeatureStorage chest, out float closed)
        {
            bool found = opened.TryGetValue(playerId, out var open);
            chest = open.chest;
            closed = found ? open.closed : 0f;
            return found;
        }

        /// <summary>
        /// Whether a player has the chest open, or let go of it so recently that their last changes
        /// may still arrive. Either would write their copy back over anything the server changed meanwhile.
        /// </summary>
        internal static bool Busy(TEFeatureStorage chest) =>
            LockManager.Instance.IsLockedServer(chest) || opened.Values.Any(o => o.chest == chest && Time.time - o.closed < LateSeconds);

        /// <summary>
        /// A base's chest of this kind, where it was saved, else looked for beside its spot. With
        /// <paramref name="place"/>, one is put on the fort's own cell for it or the nearest free floor
        /// there if there isn't one. False until the chest's or the spot's chunks are loaded.
        /// </summary>
        internal static bool Find(BaseChestKind kind, FactionBase b, bool place, out Vector3i pos, out TEFeatureStorage storage)
        {
            World world = GameManager.Instance.World;
            storage = null;
            Vector3i? saved = kind.Get(b);
            pos = saved ?? default;
            if (saved.HasValue)
            {
                if (!BaseRepair.Loaded(world, pos))
                {
                    return false;
                }

                if (IsChest(world, pos, kind.BlockName, out storage))
                {
                    return true;
                }

                // Destroyed: a new one goes beside its spot.
                kind.Lost?.Invoke(pos);
                kind.Set(b, null);
                FactionServer.Changed();
            }

            if (!kind.Anchor(b, out Vector3 at))
            {
                return false;
            }

            Vector3i anchor = new Vector3i(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y), Mathf.FloorToInt(at.z));
            List<Vector3i> spots = new List<Vector3i>();
            for (int dx = -Reach; dx <= Reach; dx++)
            {
                for (int dz = -Reach; dz <= Reach; dz++)
                {
                    spots.Add(anchor + new Vector3i(dx, 0, dz));
                }
            }

            // Nearest first, so the chest sits right beside its spot when it can; ties in a fixed
            // order, so a base always gets the same cell.
            spots = spots.OrderBy(p => (p - anchor).ToVector3().sqrMagnitude).ThenBy(p => p.x).ThenBy(p => p.z).ToList();
            foreach (Vector3i spot in spots)
            {
                for (int dy = -2; dy <= 2; dy++)
                {
                    // One left from before the bases were rebuilt.
                    if (IsChest(world, spot + new Vector3i(0, dy, 0), kind.BlockName, out storage))
                    {
                        pos = spot + new Vector3i(0, dy, 0);
                        kind.Set(b, pos);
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

            // The fort's own cell for it, picked by hand: waits while someone stands on it (the cook
            // strolls about there), and is only given up when something else is in the way.
            Vector3i? own = kind.Preferred?.Invoke(b);
            if (own is Vector3i mine)
            {
                if (FreeFloor(world, b, layout, mine, out bool occupied))
                {
                    spots.Insert(0, mine);
                }
                else if (occupied)
                {
                    return false;
                }
            }

            foreach (Vector3i spot in spots)
            {
                bool fortsOwn = spot == own;
                if (!FreeFloor(world, b, layout, spot) || (kind.OutOfTheWay && !fortsOwn && !OutOfTheWay(world, spot)))
                {
                    continue;
                }

                GameManager.Instance.SetBlocksRPC(new List<BlockChangeInfo> { new BlockChangeInfo(spot, Block.GetBlockValue(kind.BlockName), MarchingCubes.DensityAir) });
                if (!IsChest(world, spot, kind.BlockName, out storage))
                {
                    return false;
                }

                // Player storage: the game never fills it with loot or empties it on a respawn timer.
                storage.ItemGrid.PlayerOwned = true;
                storage.ItemGrid.Touch();
                storage.SetModified();
                pos = spot;
                kind.Set(b, pos);
                FactionServer.Changed();
                Debug.Log($"[ContestedGround] Placed the {kind.Label} for base #{b.Id} at {spot}{(fortsOwn ? " (the fort's own spot for it)" : "")}.");
                return true;
            }

            return false;
        }

        /// <summary>
        /// Whether something can go on a cell of a base: empty with room above, on solid floor,
        /// not in front of a door, not where the quartermaster or the cook stands, nobody standing
        /// there, and only where the prefab has nothing, so repairs never want the cell back.
        /// </summary>
        internal static bool FreeFloor(World world, FactionBase b, BaseLayout layout, Vector3i spot) => FreeFloor(world, b, layout, spot, out _);

        /// <summary>The same, saying whether the cell is free but for someone standing there.</summary>
        internal static bool FreeFloor(World world, FactionBase b, BaseLayout layout, Vector3i spot, out bool occupied)
        {
            occupied = false;
            BlockValue floor = world.GetBlock(spot + Vector3i.down);
            if (!world.GetBlock(spot).isair || !world.GetBlock(spot + Vector3i.up).isair
                || !floor.Block.IsMovementBlocked(world, spot + Vector3i.down, floor, BlockFace.Top)
                || !layout.At(spot - b.Position).isair || BesideDoor(world, spot) || StaffSpot(b, spot))
            {
                return false;
            }

            List<Entity> entities = new List<Entity>();
            world.GetEntitiesInBounds(typeof(Entity), new Bounds(spot.ToVector3() + Vector3.one * 0.5f, Vector3.one), entities);
            occupied = entities.Count > 0;
            return !occupied;
        }

        // The quartermaster's or the cook's own cell: they'd be shut out of it.
        private static bool StaffSpot(FactionBase b, Vector3i spot)
        {
            static Vector3i Cell(Vector3 p) => new Vector3i(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z));
            return (NpcSpawner.QuartermasterSpot(b, out Vector3 desk) && Cell(desk) == spot) || (Kitchen.CookSpot(b, out Vector3 stove) && Cell(stove) == spot);
        }

        // A door on any side: a chest there can shut the way through (the mill's booth door opened
        // straight onto it, and a quartermaster who stepped into the doorway couldn't get back).
        internal static bool BesideDoor(World world, Vector3i spot)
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

        /// <summary>
        /// Whether blocking a cell leaves the floor round it in one piece: the cells round it a
        /// person can stand in (on its own level) run unbroken, so it cuts no way through (a corner
        /// or a spot along a wall passes; the middle of an aisle doesn't), and it isn't out in the
        /// open. With <paramref name="ignoreChests"/>, base chests count as floor.
        /// </summary>
        internal static bool OutOfTheWay(World world, Vector3i spot, bool ignoreChests = false)
        {
            Vector3i[] ring =
            {
                new Vector3i(0, 0, 1), new Vector3i(1, 0, 1), new Vector3i(1, 0, 0), new Vector3i(1, 0, -1),
                new Vector3i(0, 0, -1), new Vector3i(-1, 0, -1), new Vector3i(-1, 0, 0), new Vector3i(-1, 0, 1),
            };
            bool[] free = ring.Select(d => Standable(world, spot + d, ignoreChests)).ToArray();
            int runs = Enumerable.Range(0, ring.Length).Count(i => free[i] && !free[(i + ring.Length - 1) % ring.Length]);
            int open = free.Count(f => f);
            return open >= 1 && open < ring.Length && runs <= 1;
        }

        /// <summary>Room to stand with feet in this cell: two free cells over a solid one. With <paramref name="ignoreChests"/>, base chests count as air.</summary>
        internal static bool Standable(World world, Vector3i feet, bool ignoreChests = false) =>
            !Blocked(world, feet, ignoreChests) && !Blocked(world, feet + Vector3i.up, ignoreChests) && Blocked(world, feet + Vector3i.down, false, false);

        // Something in the way: a block that blocks movement, or one that isn't a whole cube but
        // still stops people (a counter, a stove: see Npcs.Clear). Under the feet, only the first counts.
        private static bool Blocked(World world, Vector3i pos, bool ignoreChests, bool inTheWay = true)
        {
            BlockValue block = world.GetBlock(pos);
            return !(ignoreChests && block.Block is BlockCgBaseChest)
                && (block.Block.IsMovementBlocked(world, pos, block, BlockFace.None) || (inTheWay && !Npcs.Clear(world, pos)));
        }

        internal static bool IsChest(World world, Vector3i pos, string blockName, out TEFeatureStorage storage)
        {
            storage = world.GetBlock(pos).Block is BlockCgBaseChest chest && chest.GetBlockName() == blockName && world.GetTileEntity(pos) is TileEntityComposite te
                ? te.GetFeature<TEFeatureStorage>() : null;
            return storage != null;
        }

        /// <summary>What a chest holds, by item name.</summary>
        internal static Dictionary<string, int> Count(TEFeatureStorage storage)
        {
            Dictionary<string, int> counts = new Dictionary<string, int>();
            for (int i = 0; i < storage.ItemGrid.Length; i++)
            {
                ItemStack stack = storage.ItemGrid[i];
                if (!stack.IsEmpty() && stack.itemValue.ItemClass is ItemClass item)
                {
                    counts[item.Name] = counts.TryGetValue(item.Name, out int n) ? n + stack.count : stack.count;
                }
            }

            return counts;
        }

        /// <summary>For testing: puts items in a chest. Returns how many went in.</summary>
        internal static int Add(TEFeatureStorage storage, ItemClass item, int count)
        {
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

            return added;
        }

        // The server side of opening a base chest, whoever asked: refuses players who may not use it.
        [HarmonyPatch(typeof(TEFeatureStorage), nameof(TEFeatureStorage.OnLockRequestServer))]
        private static class OpenRequest
        {
            private static bool Prefix(TEFeatureStorage __instance, int _lockingPlayerID, ushort _channel, ref bool __result)
            {
                if (!FactionServer.Running || !(__instance.Parent?.TeData?.Block is BlockCgBaseChest chest))
                {
                    return true;
                }

                // The chest window uses channel 0. Another would let a second lock overlap it.
                EntityPlayer player = GameManager.Instance.World.GetEntity(_lockingPlayerID) as EntityPlayer;
                string refusal = _channel != 0 ? "" : chest.Refusal(player, __instance.ToWorldPos());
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

        // The chest opened: remember who has it.
        [HarmonyPatch(typeof(TEFeatureStorage), nameof(TEFeatureStorage.OnLockResponseServer))]
        private static class Opened
        {
            private static void Postfix(TEFeatureStorage __instance, int _lockingPlayerID)
            {
                if (FactionServer.Running && __instance.Parent?.TeData?.Block is BlockCgBaseChest chest)
                {
                    opened[_lockingPlayerID] = (__instance, float.PositiveInfinity);
                    lastOpened[__instance.ToWorldPos()] = Time.time;
                    if (chest is BlockCgSupplyChest)
                    {
                        SupplyChest.OnOpened(_lockingPlayerID, __instance);
                    }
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
                if (sender == null || _world == null || !FactionServer.Running || !(_world.GetBlock(__instance.teWorldPos).Block is BlockCgBaseChest chest))
                {
                    return true;
                }

                // Late changes only while nobody else has opened it since; the server leaves it alone meanwhile.
                bool taken = opened.TryGetValue(sender.entityId, out var open) && _world.GetTileEntity(__instance.teWorldPos) is TileEntityComposite te
                    && te.GetFeature<TEFeatureStorage>() == open.chest
                    && (float.IsPositiveInfinity(open.closed)
                        || (Time.time - open.closed < LateSeconds && !(lastOpened.TryGetValue(__instance.teWorldPos, out float since) && since >= open.closed)));
                __state = taken && chest is BlockCgSupplyChest;
                return taken;
            }

            private static void Postfix(NetPackageTileEntity __instance, bool __state)
            {
                if (__state)
                {
                    SupplyChest.Measure(__instance.Sender.entityId);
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
                    if (__instance.Parent?.TeData?.Block is BlockCgSupplyChest)
                    {
                        SupplyChest.Measure(_unlockingPlayerId);
                    }

                    opened[_unlockingPlayerId] = (__instance, Time.time);
                }
            }
        }
    }
}
