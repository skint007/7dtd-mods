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
    public class BlockCgSupplyChest : BlockCgBaseChest
    {
        internal override string Refusal(EntityPlayer player, Vector3i pos) => SupplyChest.Refusal(player, pos);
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
        // Player entity id -> the supply chest they have open, or let go of last, and what it held
        // after their last change.
        private static readonly Dictionary<int, (TEFeatureStorage chest, Dictionary<string, int> held)> measured = new Dictionary<int, (TEFeatureStorage, Dictionary<string, int>)>();
        // Player entity id -> what the chest they have open held when they opened it or, later,
        // when their robbery of it began, so a robbery counts what they took out, not something
        // they put in and took back.
        private static readonly Dictionary<int, Dictionary<string, int>> heldAtOpen = new Dictionary<int, Dictionary<string, int>>();
        private static float nextPass;
        // The bases still to do in this pass. One an update: comparing a big fort with its layout
        // takes a while, and all of them at once would be one long frame.
        private static readonly Queue<FactionBase> toTend = new Queue<FactionBase>();
        private static bool passing;
        private static readonly Perf.Section tending = new Perf.Section("Base repair, one base");

        internal static void Clear()
        {
            measured.Clear();
            heldAtOpen.Clear();
            toTend.Clear();
            passing = false;
            BaseLayout.Clear();
            Donations.Clear();
        }

        internal static void Update()
        {
            if (toTend.Count > 0)
            {
                FactionBase b = toTend.Dequeue();
                // It can have fallen, gone quiet or been rebuilt away since the pass started.
                if (b.Owner != null && b.Live && FactionServer.Territory.Bases.Contains(b))
                {
                    using (tending.Measure())
                    {
                        Tend(b);
                    }
                }

                return;
            }

            if (passing)
            {
                passing = false;
                Donations.PayOwed();
            }

            if (Time.time < nextPass)
            {
                return;
            }

            nextPass = Time.time + PassSeconds;
            passing = true;
            foreach (FactionBase b in FactionServer.Territory.Bases)
            {
                if (b.Owner != null && b.Live)
                {
                    toTend.Enqueue(b);
                }
            }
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

            // With nothing to pay with, there's no need to look for what's broken.
            int fixedCount = Donations.Count(storage).Count == 0 ? 0 : BaseRepair.Run(b, layout, pos, storage, BaseRepair.BlocksPerPass);
            Donations.Pay(b, pos);
            if (fixedCount > 0)
            {
                Debug.Log($"[ContestedGround] Base #{b.Id} fixed {fixedCount} blocks from its supply chest.");
            }

            return $"Fixed {fixedCount} blocks.";
        }

        // Beside the quartermaster. Destroyed, what was in it spilled, so nobody is owed for it any
        // more, nor can they give it again for double.
        private static readonly BaseChestKind Kind = new BaseChestKind
        {
            BlockName = BlockName,
            Label = "supply chest",
            Get = b => b.Chest,
            Set = (b, pos) => b.Chest = pos,
            Anchor = NpcSpawner.QuartermasterSpot,
            Lost = Donations.Forget,
        };

        /// <summary>
        /// The base's chest, where it was saved, else looked for beside the quartermaster's spot.
        /// With <paramref name="place"/>, one is put on the nearest free floor there if there isn't
        /// one. False until the chest's or the middle of the base's chunks are loaded.
        /// </summary>
        internal static bool Find(FactionBase b, bool place, out Vector3i pos, out TEFeatureStorage storage) => BaseChests.Find(Kind, b, place, out pos, out storage);

        /// <summary>
        /// Whether something can go on a cell of a base (<see cref="BaseChests.FreeFloor(World, FactionBase, BaseLayout, Vector3i)"/>).
        /// </summary>
        internal static bool FreeFloor(World world, FactionBase b, BaseLayout layout, Vector3i spot) => BaseChests.FreeFloor(world, b, layout, spot);

        /// <summary>Whether a player has the chest open, or let go of it too recently for the server to touch it.</summary>
        internal static bool Busy(TEFeatureStorage chest) => BaseChests.Busy(chest);

        /// <summary>
        /// Counts a player's open chest from what it holds now: their contract just changed, so
        /// nothing taken out before counts for a robbery. A chest they already let go of doesn't
        /// count at all until they open it again, so changes still arriving from it can't. Server
        /// only.
        /// </summary>
        internal static void Rebase(int playerId)
        {
            if (BaseChests.OpenBy(playerId, out TEFeatureStorage chest, out float closed) && float.IsPositiveInfinity(closed) && chest.Parent?.TeData?.Block is BlockCgSupplyChest)
            {
                heldAtOpen[playerId] = Donations.Count(chest);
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

        /// <summary>
        /// Notes what the player who has a chest open put in or took out since the last look,
        /// for donation standing (<see cref="Donations"/>). Only they can change it meanwhile.
        /// </summary>
        internal static void Measure(int playerId)
        {
            if (!measured.TryGetValue(playerId, out var open) || !(GameManager.Instance.World.GetEntity(playerId) is EntityPlayer player))
            {
                return;
            }

            Dictionary<string, int> held = Donations.Count(open.chest);
            Vector3i pos = open.chest.ToWorldPos();
            Donations.Moved(player, pos, FactionServer.Territory.Bases.FirstOrDefault(b => b.Chest == pos)?.Owner, open.held, held);
            measured[playerId] = (open.chest, held);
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

        /// <summary>A player opened a supply chest: remember what it held (<see cref="BaseChests"/> saw it open).</summary>
        internal static void OnOpened(int playerId, TEFeatureStorage chest)
        {
            measured[playerId] = (chest, Donations.Count(chest));
            heldAtOpen[playerId] = measured[playerId].held;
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

                    int added = BaseChests.Add(storage, item, count);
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
