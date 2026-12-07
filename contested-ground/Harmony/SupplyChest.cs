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
    /// fighting, it pays for a few repairs (<see cref="BaseRepair"/>). Donating materials the base
    /// can use earns a little standing, capped per game day; the same materials only count once.
    /// Server only, apart from the block.
    /// </summary>
    internal static class SupplyChest
    {
        internal const string BlockName = "cgSupplyChest";
        private const float PassSeconds = 30f;
        // Standing for donations: 1 per this much trader value of usable materials, at most
        // DailyCap a game day with each faction. Taking materials back out counts against it.
        private const float ValuePerStanding = 250f;
        private const int DailyCap = 3;
        // Player cvars, per faction index: the trader value they've given its chests, net of what
        // they took out, and the standing that has earned them so far. A player only earns more
        // once they've given more than ever before.
        private const string DonatedCVar = "cgDonated";
        private const string CreditedCVar = "cgDonationCredit";
        // How far from the quartermaster's spot to look for the chest.
        private const int Reach = 3;

        // Player entity id -> the chest they have open, and the value of its materials then.
        private static readonly Dictionary<int, (Vector3i pos, float value)> opened = new Dictionary<int, (Vector3i, float)>();
        // (player entity id, faction index) -> game day and standing earned from donations that day.
        private static readonly Dictionary<(int player, int faction), (int day, int earned)> today = new Dictionary<(int, int), (int, int)>();
        private static float nextPass;

        internal static void Clear()
        {
            opened.Clear();
            today.Clear();
            BaseLayout.Clear();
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
        }

        /// <summary>Why a base isn't being repaired right now, or null when it is.</summary>
        internal static string Paused(FactionBase b) =>
            b.Owner == null ? "it has fallen"
            : !b.Live ? "no player is near"
            : b.RaidingFaction != null ? "it's being raided"
            : NpcSpawner.Fighting(b) ? "its guards are fighting"
            : BloodMoon.Active ? "it's a blood moon"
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

            // A player's open chest window would write its own copy back over what repairs take.
            if (LockManager.Instance.IsLockedServer(storage))
            {
                return "Someone has the chest open.";
            }

            int fixedCount = BaseRepair.Run(b, layout, pos, storage, BaseRepair.BlocksPerPass);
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

                // Destroyed: a new one goes beside the quartermaster.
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

            List<Entity> entities = new List<Entity>();
            foreach (Vector3i spot in spots)
            {
                BlockValue floor = world.GetBlock(spot + Vector3i.down);
                entities.Clear();
                world.GetEntitiesInBounds(typeof(Entity), new Bounds(spot.ToVector3() + Vector3.one * 0.5f, Vector3.one), entities);
                // Not the quartermaster's own spot, on solid floor, and only where the prefab has
                // nothing, so repairs never want the cell back.
                if (spot == deskPos || !world.GetBlock(spot).isair || !world.GetBlock(spot + Vector3i.up).isair
                    || !floor.Block.IsMovementBlocked(world, spot + Vector3i.down, floor, BlockFace.Top)
                    || !layout.At(spot - b.Position).isair || entities.Count > 0)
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

        private static bool IsChest(World world, Vector3i pos, out TEFeatureStorage storage)
        {
            storage = world.GetBlock(pos).Block is BlockCgSupplyChest && world.GetTileEntity(pos) is TileEntityComposite te ? te.GetFeature<TEFeatureStorage>() : null;
            return storage != null;
        }

        /// <summary>Why a player can't use the supply chest at a spot, or null when they can.</summary>
        internal static string Refusal(EntityPlayer player, Vector3i pos)
        {
            if (!BaseRules.InBase(pos.ToVector3CenterXZ(), 0f, out Faction owner) || BaseRules.Trusted(player, owner))
            {
                return null;
            }

            return owner == null
                ? "Nobody can use a fallen base's supply chest until a faction claims it."
                : $"Only {owner.Name} members and players Friendly with them can use this supply chest.";
        }

        // Trader value of the materials in a chest that its base's repairs can use.
        private static float Value(TEFeatureStorage storage, BaseLayout layout)
        {
            float value = 0f;
            for (int i = 0; i < storage.ItemGrid.Length; i++)
            {
                ItemStack stack = storage.ItemGrid[i];
                if (!stack.IsEmpty() && layout.Materials.Contains(stack.itemValue.ItemClass))
                {
                    ItemClass item = stack.itemValue.ItemClass;
                    value += item.EconomicValue / Mathf.Max(1, item.EconomicBundleSize) * stack.count;
                }
            }

            return value;
        }

        // The base a chest belongs to and its layout, for a storage the server is locking or unlocking.
        private static bool Owned(TEFeatureStorage storage, out FactionBase b, out BaseLayout layout)
        {
            b = null;
            layout = null;
            if (!FactionServer.Running || !(storage.Parent?.TeData?.Block is BlockCgSupplyChest))
            {
                return false;
            }

            Vector3 pos = storage.ToWorldPos().ToVector3CenterXZ();
            b = FactionServer.Territory.Bases.Find(x => x.InCompound(pos));
            layout = b?.Owner != null ? BaseLayout.For(b) : null;
            return layout != null;
        }

        // Counts what a player put in (or took out, as a negative value) toward standing: whatever
        // their total gift has earned beyond what it already paid, within today's cap.
        private static void Donated(EntityPlayer player, Faction faction, float value)
        {
            float donated = player.Buffs.GetCustomVar(DonatedCVar + faction.Index) + value;
            player.Buffs.SetCustomVar(DonatedCVar + faction.Index, donated);
            int credited = Mathf.RoundToInt(player.Buffs.GetCustomVar(CreditedCVar + faction.Index));
            int day = GameUtils.WorldTimeToDays(GameManager.Instance.World.worldTime);
            int earnedToday = today.TryGetValue((player.entityId, faction.Index), out var t) && t.day == day ? t.earned : 0;
            int award = Mathf.Min(Mathf.FloorToInt(donated / ValuePerStanding) - credited, DailyCap - earnedToday);
            if (award > 0)
            {
                player.Buffs.SetCustomVar(CreditedCVar + faction.Index, credited + award);
                today[(player.entityId, faction.Index)] = (day, earnedToday + award);
                Standing.Change(player, faction, award, $"{faction.Name} thanks you for the supplies.");
            }
        }

        // The server side of opening the chest, whoever asked: refuses players who may not use it.
        [HarmonyPatch(typeof(TEFeatureStorage), nameof(TEFeatureStorage.OnLockRequestServer))]
        private static class OpenRequest
        {
            private static bool Prefix(TEFeatureStorage __instance, int _lockingPlayerID, ref bool __result)
            {
                if (!FactionServer.Running || !(__instance.Parent?.TeData?.Block is BlockCgSupplyChest))
                {
                    return true;
                }

                EntityPlayer player = GameManager.Instance.World.GetEntity(_lockingPlayerID) as EntityPlayer;
                string refusal = Refusal(player, __instance.ToWorldPos());
                if (refusal == null)
                {
                    return true;
                }

                if (player != null)
                {
                    Standing.Notify(player, refusal);
                }

                __result = false;
                return false;
            }
        }

        // The chest opened: remember who has it and what was in it.
        [HarmonyPatch(typeof(TEFeatureStorage), nameof(TEFeatureStorage.OnLockResponseServer))]
        private static class Opened
        {
            private static void Postfix(TEFeatureStorage __instance, int _lockingPlayerID)
            {
                if (FactionServer.Running && __instance.Parent?.TeData?.Block is BlockCgSupplyChest)
                {
                    opened[_lockingPlayerID] = (__instance.ToWorldPos(), Owned(__instance, out _, out BaseLayout layout) ? Value(__instance, layout) : float.NaN);
                }
            }
        }

        // Vanilla takes any client's word for a chest's contents. Only the player who has this one
        // open may change it, so a refused client can't empty it. Their last change arrives before
        // they let go of it.
        [HarmonyPatch(typeof(NetPackageTileEntity), nameof(NetPackageTileEntity.ProcessPackage))]
        private static class FromClient
        {
            private static bool Prefix(NetPackageTileEntity __instance, World _world)
            {
                ClientInfo sender = __instance.Sender;
                if (sender == null || _world == null || !FactionServer.Running || !(_world.GetBlock(__instance.teWorldPos).Block is BlockCgSupplyChest))
                {
                    return true;
                }

                return opened.TryGetValue(sender.entityId, out var open) && open.pos == __instance.teWorldPos;
            }
        }

        // The chest closed: the player gets credit for what they added. The client sends its
        // changes to the chest before it lets go of it.
        [HarmonyPatch(typeof(TEFeatureStorage), nameof(TEFeatureStorage.OnUnlockedServer))]
        private static class Closed
        {
            private static void Postfix(TEFeatureStorage __instance, int _unlockingPlayerId)
            {
                if (!opened.TryGetValue(_unlockingPlayerId, out var open))
                {
                    return;
                }

                opened.Remove(_unlockingPlayerId);
                float before = open.value;
                if (!float.IsNaN(before) && Owned(__instance, out FactionBase b, out BaseLayout layout)
                    && GameManager.Instance.World.GetEntity(_unlockingPlayerId) is EntityPlayer player)
                {
                    Donated(player, b.Owner, Value(__instance, layout) - before);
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
