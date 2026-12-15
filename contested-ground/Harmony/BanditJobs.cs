using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// The targets of the Bandit jobs (<see cref="Contracts"/>): the strongbox put in the supply
    /// chest a robbery is after, and the generator a sabotage job wants destroyed. Server only,
    /// apart from <see cref="Robbing"/> and <see cref="CanReadNote"/>.
    ///
    /// Bandit jobs are the way back from Hostile with the Bandits: dead drops at traders
    /// (<see cref="DeadDrops"/>) and job notes hand them out at any rank, and each one done is
    /// <see cref="Contracts.BanditJobStanding"/> standing with them.
    /// </summary>
    internal static class BanditJobs
    {
        internal const string NoteItem = "cgBanditNote";
        internal const string StrongboxItem = "cgStrongbox";
        internal const string GeneratorBlock = "cgSabotageGenerator";
        // How close a robber must be to open the target chest: vanilla checks no distance.
        private const float RobReach = 8f;
        // How far from the quartermaster's spot the generator goes, and how close at least.
        private const int GeneratorReach = 6;
        private const float GeneratorMinDistance = 3f;

        internal static Faction Bandits => Factions.ById("bandits");

        // Player entity id and contract slot -> the block their job placed (the generator to
        // destroy, a lab's equipment or research data), while they're near it.
        private static readonly Dictionary<(int, ContractSlot), Vector3i> placed = new Dictionary<(int, ContractSlot), Vector3i>();
        // The block name each of those is.
        private static readonly Dictionary<(int, ContractSlot), string> placedBlock = new Dictionary<(int, ContractSlot), string>();
        // Players told where their robbery's chest is.
        private static readonly HashSet<int> told = new HashSet<int>();
        // Wrecked blocks whose loss has been counted, until a new one is placed there: one wreck
        // costs its base once, however many players were after it.
        private static readonly HashSet<Vector3i> counted = new HashSet<Vector3i>();

        internal static void Clear()
        {
            counted.Clear();
            placed.Clear();
            placedBlock.Clear();
            told.Clear();
        }

        /// <summary>
        /// Whether the player is on a job to rob the supply chest at this spot, and standing at
        /// it, so they may open it. Runs on the server and, for the refusal tooltip, on the client.
        /// </summary>
        internal static bool Robbing(EntityPlayer player, Vector3i chest) =>
            player != null && (player.position - chest.ToVector3Center()).sqrMagnitude <= RobReach * RobReach && RobberOf(player, chest);

        /// <summary>Whether the player's contract is to rob the supply chest at this spot, wherever they are.</summary>
        internal static bool RobberOf(EntityPlayer player, Vector3i chest)
        {
            if (player == null || Contracts.TypeOf(player) != ContractType.Rob)
            {
                return false;
            }

            int id = Contracts.BaseOf(player);
            Vector3 pos = chest.ToVector3CenterXZ();
            if (FactionServer.Running)
            {
                // The base's own chest, not any other one standing in the compound, and only
                // while a rival of the giver holds it.
                FactionBase b = FactionServer.Territory.Find(id);
                return b != null && b.Chest == chest && b.Owner != null && (Contracts.GiverOf(player)?.IsRivalOf(b.Owner) ?? false);
            }

            foreach (BaseView v in ClientTerritory.Bases)
            {
                if (v.InCompound(pos, 0f))
                {
                    return v.Id == id && v.Owner != null;
                }
            }

            return false;
        }

        /// <summary>
        /// A robbery near its target: marks the base's supply chest and, whenever it's empty, puts
        /// a strongbox in it, since nobody may have stocked it or another robber took the last
        /// thing in it. The strongbox is worth nothing, so refilling it can't be farmed. Server
        /// only.
        /// </summary>
        internal static void UpdateRob(EntityPlayer player, FactionBase target, bool near)
        {
            if (!near || !SupplyChest.Find(target, false, out Vector3i pos, out TEFeatureStorage storage))
            {
                return;
            }

            Contracts.SetTarget(player, pos);
            // Not while someone has it open: their copy would be written back over it. Changes
            // arriving late after they let go may still take it out again; the next pass puts
            // it back, and it's worth nothing.
            ItemValue box = ItemClass.GetItem(StrongboxItem);
            if (!box.IsEmpty() && !LockManager.Instance.IsLockedServer(storage) && Donations.Count(storage).Count == 0)
            {
                storage.AddItem(new ItemStack(box, 1));
            }

            if (told.Add(player.entityId))
            {
                Standing.Notify(player, "The supply chest beside the quartermaster is marked on your compass.");
            }
        }

        /// <summary>
        /// A job to wreck something near its target (the Bandits' generator by the quartermaster, a
        /// lab's equipment by the scientist): finds or places the block, and says whether it was
        /// destroyed while the player was near. Away from the base the job lets go of it, so one
        /// destroyed meanwhile is put back rather than counted. Server only.
        /// </summary>
        internal static bool UpdateWreck(EntityPlayer player, ContractSlot slot, FactionBase target, bool near, string block, bool atScientist, string hint) =>
            UpdateWreck(player, slot, target, near, block, atScientist, hint, out _);

        /// <summary>
        /// The same, also saying whether this player is the first to count this block going (several
        /// players can be after the same one), so what its loss costs is only taken once.
        /// </summary>
        internal static bool UpdateWreck(EntityPlayer player, ContractSlot slot, FactionBase target, bool near, string block, bool atScientist, string hint, out bool first)
        {
            first = false;
            (int, ContractSlot) key = (player.entityId, slot);
            World world = GameManager.Instance.World;
            if (!near)
            {
                Forget(key);
                return false;
            }

            if (placed.TryGetValue(key, out Vector3i pos))
            {
                if (!BaseRepair.Loaded(world, pos) || Is(world, pos, block))
                {
                    return false;
                }

                Forget(key);
                // Counted once for each block put there: a new one in the same spot counts again.
                first = !counted.Contains(pos);
                counted.Add(pos);
                return true;
            }

            Ensure(player, slot, target, block, atScientist, hint);
            return false;
        }

        /// <summary>
        /// A job to take something near its target (a lab's research data): finds or places the
        /// block and marks it while the player is near. Returns where it is, or null. Server only.
        /// </summary>
        internal static Vector3i? UpdateTake(EntityPlayer player, ContractSlot slot, FactionBase target, bool near, string block, bool atScientist, string hint)
        {
            (int, ContractSlot) key = (player.entityId, slot);
            World world = GameManager.Instance.World;
            if (!near)
            {
                Forget(key);
                return null;
            }

            // Broken or taken by someone else meanwhile: put another one out.
            if (placed.TryGetValue(key, out Vector3i pos) && BaseRepair.Loaded(world, pos) && !Is(world, pos, block))
            {
                Forget(key);
            }

            return placed.TryGetValue(key, out pos) ? pos : Ensure(player, slot, target, block, atScientist, hint);
        }

        /// <summary>
        /// A job's block was taken (a lab's research data): removes it and lets go of it for every
        /// player after it, so each gets a new one rather than the same one again. Server only.
        /// </summary>
        internal static void Consume(Vector3i pos)
        {
            foreach ((int, ContractSlot) key in placed.Where(e => e.Value == pos).Select(e => e.Key).ToList())
            {
                Forget(key);
            }

            World world = GameManager.Instance.World;
            if (BaseRepair.Loaded(world, pos) && !world.GetBlock(pos).isair)
            {
                GameManager.Instance.SetBlocksRPC(new List<BlockChangeInfo> { new BlockChangeInfo(pos, BlockValue.Air, MarchingCubes.DensityAir) });
            }
        }

        /// <summary>The block a player's job placed or found, while they're near it, or null.</summary>
        internal static Vector3i? PlacedFor(EntityPlayer player, ContractSlot slot) => placed.TryGetValue((player.entityId, slot), out Vector3i pos) ? pos : (Vector3i?)null;

        // Finds or places a job's block and points the player's marker at it.
        private static Vector3i? Ensure(EntityPlayer player, ContractSlot slot, FactionBase target, string block, bool atScientist, string hint)
        {
            if (!PlaceNear(target, block, atScientist, out Vector3i pos))
            {
                return null;
            }

            placed[(player.entityId, slot)] = pos;
            placedBlock[(player.entityId, slot)] = block;
            Contracts.SetTarget(player, pos, slot);
            Standing.Notify(player, hint);
            return pos;
        }

        private static void Forget((int, ContractSlot) key)
        {
            placed.Remove(key);
            placedBlock.Remove(key);
        }

        /// <summary>A player's job in a slot ended: forgets its target, and takes away a placed block nobody else is after.</summary>
        internal static void End(EntityPlayer player, ContractSlot slot)
        {
            if (slot == ContractSlot.Regular)
            {
                told.Remove(player.entityId);
            }

            (int, ContractSlot) key = (player.entityId, slot);
            if (!placed.TryGetValue(key, out Vector3i pos))
            {
                return;
            }

            string block = placedBlock.TryGetValue(key, out string name) ? name : GeneratorBlock;
            Forget(key);
            World world = GameManager.Instance.World;
            if (!placed.ContainsValue(pos) && BaseRepair.Loaded(world, pos) && Is(world, pos, block))
            {
                GameManager.Instance.SetBlocksRPC(new List<BlockChangeInfo> { new BlockChangeInfo(pos, BlockValue.Air, MarchingCubes.DensityAir) });
            }
        }

        /// <summary>
        /// Forgets the targets of players who left or died. A block destroyed while its holder
        /// was away is put back when they return, not counted. Server only.
        /// </summary>
        internal static void ForgetAbsent(World world)
        {
            bool Gone(int id) => !(world.GetEntity(id) is EntityPlayer p && p.IsAlive());
            foreach ((int, ContractSlot) key in placed.Keys.Where(k => Gone(k.Item1)).ToList())
            {
                Forget(key);
            }

            told.RemoveWhere(Gone);
        }

        private static bool Is(World world, Vector3i pos, string block) => world.GetBlock(pos).Block?.GetBlockName() == block;

        // A job's block near the quartermaster or the scientist: one already there (left from an
        // earlier job), else a new one on free floor 3 to 6 blocks from them, clear of the
        // supply chest and of where the other of the two stands.
        private static bool PlaceNear(FactionBase b, string block, bool atScientist, out Vector3i pos)
        {
            pos = default;
            World world = GameManager.Instance.World;
            if (!NpcSpawner.QuartermasterSpot(b, out Vector3 desk))
            {
                return false;
            }

            Vector3 anchor = desk;
            Vector3? other = null;
            if (atScientist)
            {
                if (!NpcSpawner.ScientistAt(b, out anchor))
                {
                    return false;
                }

                other = desk;
            }
            else if (NpcSpawner.ScientistAt(b, out Vector3 scientist))
            {
                other = scientist;
            }

            Vector3i at0 = new Vector3i(Mathf.FloorToInt(anchor.x), Mathf.FloorToInt(anchor.y), Mathf.FloorToInt(anchor.z));
            List<Vector3i> spots = new List<Vector3i>();
            for (int dx = -GeneratorReach; dx <= GeneratorReach; dx++)
            {
                for (int dz = -GeneratorReach; dz <= GeneratorReach; dz++)
                {
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        Vector3i at = at0 + new Vector3i(dx, dy, dz);
                        if (BaseRepair.Loaded(world, at) && Is(world, at, block))
                        {
                            pos = at;
                            return true;
                        }
                    }

                    Vector3i spot = at0 + new Vector3i(dx, 0, dz);
                    if (new Vector2(dx, dz).magnitude >= GeneratorMinDistance
                        && (!other.HasValue || new Vector2(spot.x + 0.5f - other.Value.x, spot.z + 0.5f - other.Value.z).magnitude >= 2f))
                    {
                        spots.Add(spot);
                    }
                }
            }

            BaseLayout layout = BaseLayout.For(b);
            if (layout == null)
            {
                return false;
            }

            spots.Sort((p, q) => (p - at0).ToVector3().sqrMagnitude.CompareTo((q - at0).ToVector3().sqrMagnitude));
            List<Entity> standing = new List<Entity>();
            foreach (Vector3i spot in spots)
            {
                // Not where another player's block just went, so its loss still counts for them,
                // nor on anyone standing there.
                if (spot == b.Chest || placed.ContainsValue(spot) || !BaseRepair.Loaded(world, spot) || !SupplyChest.FreeFloor(world, b, layout, spot))
                {
                    continue;
                }

                standing.Clear();
                world.GetEntitiesInBounds(typeof(EntityAlive), new Bounds(spot.ToVector3() + new Vector3(0.5f, 1f, 0.5f), new Vector3(1.6f, 2f, 1.6f)), standing);
                if (standing.Count > 0)
                {
                    continue;
                }

                GameManager.Instance.SetBlocksRPC(new List<BlockChangeInfo> { new BlockChangeInfo(spot, Block.GetBlockValue(block), MarchingCubes.DensityAir) });
                if (!Is(world, spot, block))
                {
                    return false;
                }

                pos = spot;
                counted.Remove(spot);
                Debug.Log($"[ContestedGround] Placed {block} in base #{b.Id} at {spot}.");
                return true;
            }

            return false;
        }

        /// <summary>
        /// Whether the local player may read a job note now; says why not in a tooltip. The
        /// server checks again. Client side.
        /// </summary>
        internal static bool CanReadNote(EntityPlayerLocal player)
        {
            string why = null;
            // The job from a note just read may not have reached this game yet.
            if (Time.time - lastNoteRead < NoteReplySeconds)
            {
                why = "You're already reading a note.";
            }
            else if (Contracts.TypeOf(player) != ContractType.None)
            {
                why = "You already have a contract. Finish or abandon it before reading this note.";
            }
            else if (!ClientTerritory.Bases.Any(b => b.Owner != null && Bandits.IsRivalOf(b.Owner) && b.Owner != Standing.MemberOf(player)
                && new Vector2(b.Center.x - player.position.x, b.Center.z - player.position.z).magnitude <= Contracts.MaxTargetDistance))
            {
                why = "The note names a base too far from here. Read it somewhere else.";
            }

            if (why != null)
            {
                GameManager.ShowTooltip(player, why, string.Empty, "ui_denied");
                return false;
            }

            lastNoteRead = Time.time;
            return true;
        }

        // When the local player last read a note, and how long to wait for its job.
        private static float lastNoteRead = float.NegativeInfinity;
        private const float NoteReplySeconds = 3f;

        /// <summary>
        /// The server side of reading a job note: starts a Bandit job, or says why not. The client
        /// already took the note, having checked the same things (<see cref="CanReadNote"/>), so a
        /// refusal only comes from a change in the moment between. The note isn't given back:
        /// the server can't tell a real note from a modified client asking over and over.
        /// </summary>
        internal static string ReadNote(EntityPlayer player)
        {
            Contracts.StartFromNote(player, out string reply);
            return reply;
        }
    }

    /// <summary>
    /// A Bandit job note (Config/items.xml cgBanditNote). Reading it, from the inventory's Read
    /// option (<see cref="ItemActionEntryCgReadNote"/>) or by using it in hand, starts a Bandit
    /// job and uses the note up. With a contract already, it says so and the note is kept.
    /// Client side; the server starts the job.
    /// </summary>
    [Preserve]
    public class ItemActionCgBanditNote : ItemAction
    {
        public override void ExecuteAction(ItemActionData _actionData, bool _bReleased)
        {
            if (!_bReleased || Time.time - _actionData.lastUseTime < Delay)
            {
                return;
            }

            _actionData.lastUseTime = Time.time;
            if (_actionData.invData.holdingEntity is EntityPlayerLocal player && BanditJobs.CanReadNote(player))
            {
                player.inventory.DecHoldingItem(1);
                Requests.Send(RequestType.ReadNote);
            }
        }
    }

    /// <summary>The Read option a job note gets in the backpack and toolbelt.</summary>
    [Preserve]
    public class ItemActionEntryCgReadNote : BaseItemActionEntry
    {
        public ItemActionEntryCgReadNote(XUiController _controller)
            : base(_controller, "lblContextActionRead", "ui_game_symbol_book", GamepadShortCut.DPadUp)
        {
        }

        public override void OnActivated()
        {
            if (ItemController is XUiC_ItemStack stack && !stack.ItemStack.IsEmpty()
                && ItemController.xui.playerUI.entityPlayer is EntityPlayerLocal player && BanditJobs.CanReadNote(player))
            {
                ItemStack left = stack.ItemStack.Clone();
                left.count--;
                stack.ItemStack = left.count > 0 ? left : ItemStack.Empty.Clone();
                Requests.Send(RequestType.ReadNote);
            }
        }

        // Vanilla only gives Read to recipe books and quest notes, and a quest note's entry wants
        // a vanilla quest behind it.
        [HarmonyLib.HarmonyPatch(typeof(XUiC_ItemActionList), nameof(XUiC_ItemActionList.AddActionActions))]
        private static class AddToNotes
        {
            private static void Postfix(XUiC_ItemActionList __instance, ItemClass itemClass, IItemStackController stackController)
            {
                if (itemClass?.Actions != null && itemClass.Actions.Any(a => a is ItemActionCgBanditNote) && stackController?.Controller != null
                    && (stackController.StackLocation == XUiC_ItemStack.StackLocationTypes.Backpack || stackController.StackLocation == XUiC_ItemStack.StackLocationTypes.ToolBelt))
                {
                    __instance.AddActionListEntry(new ItemActionEntryCgReadNote(stackController.Controller));
                }
            }
        }
    }

    /// <summary>
    /// The Bandit dead drop (Config/blocks.xml cgDeadDrop) the server puts at each trader
    /// (<see cref="DeadDrops"/>). Checking it asks the server for Bandit jobs, which works at any
    /// Bandit rank. Client side.
    /// </summary>
    [Preserve]
    public class BlockCgDeadDrop : Block
    {
        private readonly BlockActivationCommand[] commands = { new BlockActivationCommand("search", "search", _enabled: true) };

        public override bool HasBlockActivationCommands(WorldBase _world, BlockValue _blockValue, Vector3i _blockPos, EntityAlive _entityFocusing) => true;

        public override BlockActivationCommand[] GetBlockActivationCommands(WorldBase _world, BlockValue _blockValue, Vector3i _blockPos, EntityAlive _entityFocusing) => commands;

        public override string GetActivationText(WorldBase _world, BlockValue _blockValue, Vector3i _blockPos, EntityAlive _entityFocusing)
        {
            PlayerActionsLocal input = (_entityFocusing as EntityPlayerLocal)?.playerInput;
            string key = input != null ? input.Activate.GetBindingXuiMarkupString() + input.PermanentActions.Activate.GetBindingXuiMarkupString() : "";
            return $"{key} Check the Bandit dead drop";
        }

        public override bool OnBlockActivated(string _commandName, WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, EntityPlayerLocal _player)
        {
            // The same request as asking a quartermaster for work: beside a dead drop, the server
            // offers Bandit jobs.
            Requests.Send(RequestType.Contract);
            return true;
        }
    }

    /// <summary>
    /// Puts a Bandit dead drop in every trader compound, on any world: generated, pregenerated
    /// or Navezgane, new or already played. When a player comes near a trader whose compound is
    /// loaded, the server looks for one in it and, if there's none, places one on open ground
    /// inside the walls, clear of doors and stairs, as close to the middle of the compound as
    /// there's room, so it ends up beside the trader's building. The trader's protection keeps
    /// players from breaking it, and the world save keeps it. Server only, apart from the block.
    /// </summary>
    internal static class DeadDrops
    {
        internal const string BlockName = "cgDeadDrop";
        // How close a player must stand to use one (blocks, each way).
        private const int Reach = 3;
        // Stay this far inside the compound's edge, clear of its walls.
        private const int Inset = 3;
        private const float CheckSeconds = 5f;
        // A compound already looked at is looked at again after this long, in case it was broken.
        private const float RecheckSeconds = 600f;
        private const float PlayerRange = 150f;

        // Trader area corner -> when it was last looked at.
        private static readonly Dictionary<Vector3i, float> looked = new Dictionary<Vector3i, float>();
        private static float nextCheck;

        internal static void Clear() => looked.Clear();

        /// <summary>
        /// Whether a dead drop is within reach of a position. Only one in a trader compound, where
        /// the server puts them, counts: a modified client could place the block anywhere else.
        /// Server only.
        /// </summary>
        internal static bool Near(Vector3 pos)
        {
            World world = GameManager.Instance.World;
            Vector3i at = World.worldToBlockPos(pos);
            for (int dx = -Reach; dx <= Reach; dx++)
            {
                for (int dz = -Reach; dz <= Reach; dz++)
                {
                    for (int dy = -2; dy <= Reach; dy++)
                    {
                        Vector3i cell = at + new Vector3i(dx, dy, dz);
                        BlockValue block = world.GetBlock(cell);
                        // Judged by its foot: the mailbox's upper cell is a child right above it.
                        Vector3i foot = block.ischild ? cell + Vector3i.down : cell;
                        if (block.Block is BlockCgDeadDrop && world.GetTraderAreaAt(foot) is TraderArea area && area.IsWithinProtectArea(foot.ToVector3Center()))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        internal static void Update()
        {
            float now = Time.time;
            if (now < nextCheck)
            {
                return;
            }

            nextCheck = now + CheckSeconds;
            World world = GameManager.Instance.World;
            foreach (TraderArea area in world.TraderAreas ?? new List<TraderArea>())
            {
                Vector3 center = Center(area);
                if ((looked.TryGetValue(area.Position, out float at) && now - at < RecheckSeconds)
                    || !world.Players.list.Any(p => new Vector2(p.position.x - center.x, p.position.z - center.z).magnitude <= PlayerRange)
                    || !Loaded(world, area))
                {
                    continue;
                }

                looked[area.Position] = now;
                Ensure(area);
            }
        }

        private static Vector3 Center(TraderArea area) => area.Position.ToVector3() + area.PrefabSize.ToVector3() / 2f;

        private static bool Loaded(World world, TraderArea area)
        {
            for (int cx = World.toChunkXZ(area.Position.x); cx <= World.toChunkXZ(area.Position.x + area.PrefabSize.x - 1); cx++)
            {
                for (int cz = World.toChunkXZ(area.Position.z); cz <= World.toChunkXZ(area.Position.z + area.PrefabSize.z - 1); cz++)
                {
                    if (world.GetChunkSync(cx, cz) == null)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        // Air, or grass and flowers a block can go over.
        private static bool Open(BlockValue block) => block.isair || (block.Block.IsPlant() && !block.Block.IsCollideMovement);

        /// <summary>
        /// Finds the compound's dead drop, or places one. Returns where it is, or null when there's
        /// no open ground for one. Needs the compound loaded.
        /// </summary>
        internal static Vector3i? Ensure(TraderArea area)
        {
            World world = GameManager.Instance.World;
            Vector3 center = Center(area);
            // The top of the protected area: a dead drop above it wouldn't count (Near).
            int top = area.Position.y + area.PrefabSize.y - 1;
            // Open ground: the first thing under the sky in each column, if it's solid floor.
            List<Vector3i> ground = new List<Vector3i>();
            for (int x = area.Position.x + Inset; x < area.Position.x + area.PrefabSize.x - Inset; x++)
            {
                for (int z = area.Position.z + Inset; z < area.Position.z + area.PrefabSize.z - Inset; z++)
                {
                    for (int y = top; y >= area.Position.y; y--)
                    {
                        Vector3i pos = new Vector3i(x, y, z);
                        BlockValue block = world.GetBlock(pos);
                        if (Open(block))
                        {
                            continue;
                        }

                        if (block.Block is BlockCgDeadDrop)
                        {
                            // Only one Near would accept: its foot in the protected area.
                            Vector3i foot = block.ischild ? pos + Vector3i.down : pos;
                            if (area.IsWithinProtectArea(foot.ToVector3Center()))
                            {
                                return foot;
                            }

                            break;
                        }

                        // Real ground or a full block: not a sign, cone or prop it would sit on top of.
                        if (!block.ischild && (block.Block.shape.IsTerrain() || block.Block.shape.IsSolidCube))
                        {
                            ground.Add(pos + Vector3i.up);
                        }

                        break;
                    }
                }
            }

            if (ground.Count == 0)
            {
                Debug.LogWarning($"[ContestedGround] No open ground for a dead drop in the trader compound at {area.Position}.");
                return null;
            }

            // The yard's level, so a roof or a raised platform open to the sky doesn't count.
            int level = ground.GroupBy(p => p.y).OrderByDescending(g => g.Count()).First().Key;
            List<Entity> entities = new List<Entity>();
            foreach (Vector3i spot in ground
                .Where(p => Mathf.Abs(p.y - level) <= 1)
                .OrderBy(p => new Vector2(p.x + 0.5f - center.x, p.z + 0.5f - center.z).sqrMagnitude))
            {
                // Room all round, so it doesn't block a path or sit against something.
                bool clear = true;
                for (int dx = -1; dx <= 1 && clear; dx++)
                {
                    for (int dz = -1; dz <= 1 && clear; dz++)
                    {
                        clear = Open(world.GetBlock(spot + new Vector3i(dx, 0, dz))) && Open(world.GetBlock(spot + new Vector3i(dx, 1, dz)));
                    }
                }

                entities.Clear();
                world.GetEntitiesInBounds(typeof(Entity), new Bounds(spot.ToVector3() + new Vector3(0.5f, 1f, 0.5f), new Vector3(3f, 2f, 3f)), entities);
                if (!clear || entities.Count > 0 || InTheWay(world, spot))
                {
                    continue;
                }

                BlockValue drop = Block.GetBlockValue(BlockName);
                drop.rotation = FacingAway(spot, center);
                GameManager.Instance.SetBlocksRPC(new List<BlockChangeInfo> { new BlockChangeInfo(spot, drop, MarchingCubes.DensityAir) });
                if (!(world.GetBlock(spot).Block is BlockCgDeadDrop))
                {
                    Debug.LogWarning($"[ContestedGround] A dead drop placed in the trader compound at {area.Position} didn't stay at {spot}.");
                    return null;
                }

                Debug.Log($"[ContestedGround] Placed a Bandit dead drop in the trader compound at {area.Position}: {spot}.");
                return spot;
            }

            Debug.LogWarning($"[ContestedGround] No room for a dead drop in the trader compound at {area.Position}.");
            return null;
        }

        // Whether a spot is within 3 blocks of a door or stairs, where it would stand in people's way.
        private static bool InTheWay(World world, Vector3i spot)
        {
            for (int dx = -3; dx <= 3; dx++)
            {
                for (int dz = -3; dz <= 3; dz++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        string name = world.GetBlock(spot + new Vector3i(dx, dy, dz)).Block?.GetBlockName();
                        if (name != null && (name.IndexOf("door", System.StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("stair", System.StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        // The rotation that turns the mailbox's door away from the middle of the compound, toward
        // the yard players walk up from. The model's door faces north at rotation 0, and each
        // step turns it a quarter clockwise seen from above.
        private static byte FacingAway(Vector3i spot, Vector3 center)
        {
            float dx = spot.x + 0.5f - center.x;
            float dz = spot.z + 0.5f - center.z;
            if (Mathf.Abs(dz) >= Mathf.Abs(dx))
            {
                return (byte)(dz >= 0f ? 0 : 2);
            }

            return (byte)(dx >= 0f ? 1 : 3);
        }

        /// <summary>"cg deaddrops": every trader compound, how far away, and its dead drop, placing any missing in loaded ones.</summary>
        internal static void Command(EntityPlayer caller)
        {
            World world = GameManager.Instance.World;
            List<TraderArea> areas = world.TraderAreas ?? new List<TraderArea>();
            CommandUtil.Out($"{areas.Count} trader compounds.");
            foreach (TraderArea area in areas)
            {
                Vector3 center = Center(area);
                string distance = caller != null ? $", {new Vector2(caller.position.x - center.x, caller.position.z - center.z).magnitude:0} m away" : "";
                string drop = "not loaded";
                if (Loaded(world, area))
                {
                    looked[area.Position] = Time.time;
                    drop = Ensure(area) is Vector3i pos ? $"dead drop at {pos}" : "no room for a dead drop";
                }

                CommandUtil.Out($"  compound at {area.Position}, size {area.PrefabSize}{distance}: {drop}");
            }
        }
    }
}
