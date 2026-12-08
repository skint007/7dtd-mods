using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// What players and zombies can do inside a base's compound. Nobody places blocks or land
    /// claims, picks up blocks, or upgrades blocks there. Members of the owning faction and players
    /// Friendly or better with it can repair damaged blocks; nobody repairs a fallen base. Anyone
    /// can still damage and destroy blocks, so raids work. Biome and wandering horde zombies don't
    /// spawn there, though they can walk in.
    ///
    /// The acting player's own game checks first, so they get a message. The server checks again
    /// what remote clients send, so a modified client can't get around it.
    /// </summary>
    internal static class BaseRules
    {
        // Spawn points this close to a compound count as inside it.
        private const float SpawnMargin = 4f;

        private const string NoBuilding = "You can't build, upgrade or pick up blocks in a faction base.";

        /// <summary>Whether a spot is inside a base's compound, allowing a margin, and who owns that base.</summary>
        internal static bool InBase(Vector3 pos, float margin, out Faction owner)
        {
            owner = null;
            if (FactionServer.Running)
            {
                FactionBase b = FactionServer.Territory.Bases.Find(x => x.InCompound(pos, margin));
                owner = b?.Owner;
                return b != null;
            }

            foreach (BaseView v in ClientTerritory.Bases)
            {
                if (v.InCompound(pos, margin))
                {
                    owner = v.Owner;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether any cell of a block at a spot is in a compound: big blocks cover several.</summary>
        private static bool Covers(Vector3i pos, BlockValue value, float margin, out Faction owner)
        {
            Block block = value.Block;
            if (InBase(pos.ToVector3CenterXZ(), margin, out owner))
            {
                return true;
            }

            if (!block.isMultiBlock)
            {
                return false;
            }

            for (int i = 0; i < block.multiBlockPos.Length; i++)
            {
                if (InBase((pos + block.multiBlockPos.Get(i, value.type, value.rotation)).ToVector3CenterXZ(), margin, out owner))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Whether the block at a spot, or the big block it's part of, touches a compound.</summary>
        private static bool Touches(WorldBase world, Vector3i pos)
        {
            BlockValue value = world.GetBlock(pos);
            if (value.ischild)
            {
                pos = value.Block.multiBlockPos.GetParentPos(pos, value);
                value = world.GetBlock(pos);
            }

            return Covers(pos, value, 0f, out _);
        }

        /// <summary>
        /// Why a player may not change the block at a spot from one value to another, or null when
        /// they may. Building is placing into air, turning grass or other ground cover into anything
        /// but its own downgrade, turning a block into one up its upgrade chain, a land claim or a
        /// bedroll, or turning a big block so it covers new cells. Repairing is a drop in damage. No
        /// vanilla downgrade does any of these.
        /// </summary>
        internal static string Refusal(EntityPlayer player, Vector3i pos, BlockValue current, BlockValue next)
        {
            Block block = next.Block;
            if (next.isair || block == null)
            {
                return null;
            }

            bool newType = next.type != current.type;
            bool claim = block.IndexName == "lpblock";
            // A land claim protects the blocks around it, so its area may not reach a compound either.
            // Vanilla's area reaches (size - 1) / 2 cells each side.
            float margin = newType && claim ? (GameStats.GetInt(EnumGameStats.LandClaimSize) - 1) / 2 : 0f;
            if (!Covers(pos, next, margin, out Faction owner) && !Covers(pos, current, 0f, out owner))
            {
                return null;
            }

            bool building = current.isair
                || (newType && (claim || block is BlockSleepingBag || Upgrades(current, next)
                    || (current.Block.CanBlocksReplaceOrGroundCover() && !(block.CanBlocksReplaceOrGroundCover() && Downgrades(current, next)))))
                || (!newType && block.isMultiBlock && next.rotation != current.rotation);
            if (building)
            {
                return NoBuilding;
            }

            if (!newType && next.damage < current.damage && !Trusted(player, owner))
            {
                return owner == null
                    ? "Nobody can repair a fallen base until a faction claims it."
                    : $"Only {owner.Name} members and players Friendly with them can repair this base.";
            }

            return null;
        }

        /// <summary>
        /// Whether a player may repair a base held by <paramref name="owner"/> and use its supply
        /// chest: a member, or Friendly or better with them. Nobody, for a fallen base.
        /// </summary>
        internal static bool Trusted(EntityPlayer player, Faction owner) =>
            owner != null && player != null && (Standing.MemberOf(player) == owner || Standing.RankWith(player, owner) >= Rank.Friendly);

        // Whether a block is somewhere up another's upgrade chain, so skipping a tier counts too.
        private static bool Upgrades(BlockValue from, BlockValue to)
        {
            BlockValue up = from.Block.UpgradeBlock;
            for (int i = 0; i < 10 && !up.isair; i++)
            {
                if (up.type == to.type)
                {
                    return true;
                }

                up = up.Block.UpgradeBlock;
            }

            return false;
        }

        /// <summary>
        /// Whether a block is somewhere down another's downgrade chain, or is its lock pick
        /// downgrade: what damage or a lock pick leaves. Vanilla swaps a placeholder in the chain for
        /// one of its blocks.
        /// </summary>
        internal static bool Downgrades(BlockValue from, BlockValue to)
        {
            var step = new List<BlockValue> { from.Block.DowngradeBlock, from.Block.LockpickDowngradeBlock };
            for (int i = 0; i < 10 && step.Count > 0; i++)
            {
                var after = new List<BlockValue>();
                foreach (BlockValue down in step)
                {
                    if (down.isair)
                    {
                        continue;
                    }

                    if (down.type == to.type)
                    {
                        return true;
                    }

                    after.Add(down.Block.DowngradeBlock);
                    if (BlockPlaceholderMap.Instance != null && BlockPlaceholderMap.Instance.placeholders.TryGetValue(down, out var targets))
                    {
                        foreach (var target in targets)
                        {
                            if (target.blockValue.type == to.type)
                            {
                                return true;
                            }

                            after.Add(target.blockValue.Block.DowngradeBlock);
                        }
                    }
                }

                step = after;
            }

            return false;
        }

        // Placing a building block or land claim, where it will actually go. Every placement counts
        // as placing into air, so grass seed over forest grass is building too. Refusing here returns
        // before the item is used up.
        [HarmonyPatch(typeof(BlockToolSelection), nameof(BlockToolSelection.PlaceBlock))]
        private static class PlaceBlock
        {
            private static bool Prefix(ItemInventoryData data, BlockPlacement.Result result, ref bool __result)
            {
                if (!(data.holdingEntity is EntityPlayerLocal player))
                {
                    return true;
                }

                string refusal = Refusal(player, result.blockPos, BlockValue.Air, result.blockValue);
                if (refusal == null)
                {
                    return true;
                }

                GameManager.ShowTooltip(player, refusal, string.Empty, "ui_denied");
                __result = false;
                return false;
            }
        }

        // Placing items that turn into blocks, such as seeds. The aimed-at spot can differ by a
        // block from where a big block ends up; the server check catches that.
        [HarmonyPatch(typeof(ItemActionPlaceAsBlock), nameof(ItemActionPlaceAsBlock.ExecuteAction))]
        private static class Place
        {
            private static bool Prefix(ItemActionPlaceAsBlock __instance, ItemActionData _actionData, bool _bReleased)
            {
                ItemInventoryData data = _actionData.invData;
                if (!_bReleased || !(data.holdingEntity is EntityPlayerLocal player) || !player.HitInfo.bHitValid)
                {
                    return true;
                }

                BlockValue block = data.item.OnConvertToBlockValue(data.itemValue, __instance.blockToPlace);
                string refusal = Refusal(player, player.HitInfo.lastBlockPos, BlockValue.Air, block);
                if (refusal == null)
                {
                    return true;
                }

                _actionData.lastUseTime = Time.time;
                GameManager.ShowTooltip(player, refusal, string.Empty, "ui_denied");
                return false;
            }
        }

        // Repairing or upgrading with a hammer or nailgun.
        [HarmonyPatch(typeof(ItemActionRepair), nameof(ItemActionRepair.ExecuteAction))]
        private static class Repair
        {
            private static bool Prefix(ItemActionData _actionData, bool _bReleased)
            {
                ItemInventoryData data = _actionData.invData;
                if (_bReleased || !(data.holdingEntity is EntityPlayerLocal player) || !player.HitInfo.bHitValid)
                {
                    return true;
                }

                Vector3i pos = player.HitInfo.hit.blockPos;
                BlockValue block = data.world.GetBlock(pos);
                if (block.ischild)
                {
                    pos = block.Block.multiBlockPos.GetParentPos(pos, block);
                    block = data.world.GetBlock(pos);
                }

                BlockValue next = block;
                if (block.Block.CanRepair(block))
                {
                    next.damage = 0;
                }
                else
                {
                    next = block.Block.UpgradeBlock;
                }

                string refusal = Refusal(player, pos, block, next);
                if (refusal == null)
                {
                    return true;
                }

                // This runs every frame the button is held, so the message shows once a second.
                if (Time.time - _actionData.lastUseTime >= 1f)
                {
                    _actionData.lastUseTime = Time.time;
                    GameManager.ShowTooltip(player, refusal, string.Empty, "ui_denied");
                }

                return false;
            }
        }

        // Hides the pick-up prompt and stops the pickup on the player's machine.
        [HarmonyPatch(typeof(World), nameof(World.CanPickupBlockAt))]
        private static class CanPickup
        {
            private static void Postfix(World __instance, Vector3i blockPos, ref bool __result) =>
                __result = __result && !Touches(__instance, blockPos);
        }

        // The pick-up command, which vanilla refuses there with only a sound.
        [HarmonyPatch(typeof(Block), nameof(Block.OnBlockActivated), typeof(WorldBase), typeof(Vector3i), typeof(BlockValue), typeof(EntityPlayerLocal))]
        private static class PickupCommand
        {
            private static bool Prefix(Block __instance, WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, EntityPlayerLocal _player, ref bool __result)
            {
                bool canPickup = __instance.CanPickup || EffectManager.GetValue(PassiveEffects.BlockPickup, null, 0f, _player, null, _blockValue.Block.Tags) > 0f;
                if (!canPickup || !Touches(_world, _blockPos))
                {
                    return true;
                }

                GameManager.ShowTooltip(_player, NoBuilding, string.Empty, "ui_denied");
                __result = false;
                return false;
            }
        }

        // Taking a placed workstation or similar with a timer, which skips the pickup checks.
        [HarmonyPatch(typeof(Block), nameof(Block.TakeItemWithTimer))]
        private static class TakeWithTimer
        {
            private static bool Prefix(Vector3i _blockPos, EntityPlayerLocal _player)
            {
                if (!Touches(_player.world, _blockPos))
                {
                    return true;
                }

                GameManager.ShowTooltip(_player, NoBuilding, string.Empty, "ui_denied");
                return false;
            }
        }

        // A player vending machine's take command, which gives the item and clears the block without
        // the pickup checks. The server can't tell that from breaking the block, so this is client only.
        [HarmonyPatch(typeof(BlockVendingMachine), nameof(BlockVendingMachine.OnBlockActivated), typeof(string), typeof(WorldBase), typeof(Vector3i), typeof(BlockValue), typeof(EntityPlayerLocal))]
        private static class VendingTake
        {
            private static bool Prefix(string _commandName, WorldBase _world, Vector3i _blockPos, EntityPlayerLocal _player, ref bool __result)
            {
                if (_commandName != "take" || !Touches(_world, _blockPos))
                {
                    return true;
                }

                GameManager.ShowTooltip(_player, NoBuilding, string.Empty, "ui_denied");
                __result = false;
                return false;
            }
        }

        // A land claim's repair-all reaches farther than the claim, so it skips base blocks,
        // including big blocks that only reach into a compound.
        [HarmonyPatch(typeof(TEFeatureAreaRepair), nameof(TEFeatureAreaRepair.repairBlock))]
        private static class ClaimRepair
        {
            private static bool Prefix(World _world, Vector3i worldPos) => !Touches(_world, worldPos);
        }

        // Land claims don't harden base blocks, so a claim from before these rules can't stop a raid.
        [HarmonyPatch(typeof(World), nameof(World.GetLandProtectionHardnessModifier), typeof(Vector3i), typeof(EntityAlive), typeof(PersistentPlayerData))]
        private static class ClaimHardness
        {
            private static void Postfix(Vector3i blockPos, ref float __result)
            {
                if (__result != 1f && InBase(blockPos.ToVector3CenterXZ(), 0f, out _))
                {
                    __result = 1f;
                }
            }
        }

        // The server side of a pickup, whoever asked for it.
        [HarmonyPatch(typeof(GameManager), nameof(GameManager.PickupBlockServer))]
        private static class Pickup
        {
            private static bool Prefix(GameManager __instance, Vector3i _blockPos, int _playerId)
            {
                if (!FactionServer.Running || !Touches(__instance.World, _blockPos))
                {
                    return true;
                }

                if (__instance.World.GetEntity(_playerId) is EntityPlayer player)
                {
                    Standing.Notify(player, NoBuilding);
                }

                return false;
            }
        }

        // Block changes a remote client sends. Vanilla applies a batch in order, and a change can
        // clear or fill other cells (the rest of a big block), so this forwards and applies the
        // changes one at a time, each checked against the world as the ones before it left it, and
        // puts the client's copy of the others back.
        [HarmonyPatch(typeof(NetPackageSetBlock), nameof(NetPackageSetBlock.ProcessPackage))]
        private static class FromClient
        {
            private static bool Prefix(NetPackageSetBlock __instance, World _world, GameManager _callbacks)
            {
                ClientInfo sender = __instance.Sender;
                if (_world?.ChunkCache == null || sender == null || __instance.blockChanges == null || !FactionServer.Running)
                {
                    return true;
                }

                if (!__instance.ValidUserIdForSender(__instance.persistentPlayerId) || !__instance.ValidEntityIdForSender(__instance.localPlayerThatChanged))
                {
                    return false;
                }

                EntityPlayer player = _world.GetEntity(sender.entityId) as EntityPlayer;
                // Cells whose copy on the sender's machine differs from the server's after this.
                var resync = new HashSet<Vector3i>();
                string refusal = null;
                try
                {
                    foreach (BlockChangeInfo change in __instance.blockChanges)
                    {
                        string why = null;
                        if (change.blockValueRef.TryGetBlockPos(out Vector3i pos))
                        {
                            BlockValue current = _world.GetBlock(pos);
                            if ((change.bChangeBlockValue && change.blockValue.Block == null) || (change.bChangeDamage && current.type != change.blockValue.type))
                            {
                                // Vanilla skips (or throws on) these anyway.
                                continue;
                            }

                            sbyte density = _world.GetDensity(pos);
                            if (change.bChangeBlockValue && change.blockValue.type == current.type && change.blockValue.damage > current.damage
                                && change.blockValue.Block.shape.IsTerrain() && DensityAfter(change, density) < density && InBase(pos.ToVector3CenterXZ(), 0f, out _))
                            {
                                // A hit on terrain whose cell has air density fills it in vanilla, and so can a
                                // hit the client made before the server reset that. Keep the cell's density,
                                // so hits can't fill a compound back in.
                                change.bChangeDensity = true;
                                change.density = density;
                                resync.Add(pos);
                            }

                            why = change.bChangeBlockValue ? Refusal(player, pos, current, change.blockValue) : null;
                            if (why == null && Solidifies(change, pos, current, density))
                            {
                                // No message: placing a block next to a compound can snap terrain in it.
                                why = string.Empty;
                            }
                        }

                        if (why == null)
                        {
                            // Other clients get each change before what applying it sends, such as a
                            // new block's tile entity, as in vanilla.
                            var one = new List<BlockChangeInfo> { change };
                            NetPackageSetBlock forward = NetPackageManager.GetPackage<NetPackageSetBlock>().Setup(null, one, __instance.localPlayerThatChanged);
                            forward.persistentPlayerId = __instance.persistentPlayerId;
                            _callbacks.SetBlocksOnClients(__instance.localPlayerThatChanged, forward);
                            _callbacks.ChangeBlocks(__instance.persistentPlayerId, one);
                            continue;
                        }

                        // A repair refusal can also be a stale damage update racing another hit, so
                        // only building refusals get a message.
                        refusal = why == NoBuilding ? why : refusal;
                        resync.Add(pos);
                    }
                }
                finally
                {
                    if (resync.Count > 0)
                    {
                        var undo = new List<BlockChangeInfo>();
                        foreach (Vector3i pos in resync)
                        {
                            undo.Add(new BlockChangeInfo(pos, _world.GetBlock(pos), _world.GetDensity(pos)));
                        }

                        sender.SendPackage(NetPackageManager.GetPackage<NetPackageSetBlock>().Setup(null, undo, -1));
                    }

                    if (player != null && refusal != null)
                    {
                        Standing.Notify(player, refusal);
                    }
                }

                return false;
            }
        }

        // The density vanilla leaves in a cell after a change (GameManager.ChangeBlocks).
        private static sbyte DensityAfter(BlockChangeInfo change, sbyte density)
        {
            if (change.bChangeDensity)
            {
                return change.density;
            }

            if (density < 0 && change.blockValue.isair)
            {
                return MarchingCubes.DensityAir;
            }

            return density >= 0 && change.blockValue.Block?.shape.IsTerrain() == true ? MarchingCubes.DensityTerrain : density;
        }

        /// <summary>
        /// Whether a change makes the terrain in a compound cell more solid, such as filling in mined
        /// ground. That's the density the change carries, or full terrain when a terrain block lands
        /// in a cell with air density, as vanilla applies it. A downgrade may carry the density of the
        /// block it leaves, and a repair on terrain the density vanilla's hammer gives it.
        /// </summary>
        private static bool Solidifies(BlockChangeInfo change, Vector3i pos, BlockValue current, sbyte density)
        {
            if (DensityAfter(change, density) >= density || !InBase(pos.ToVector3CenterXZ(), 0f, out _))
            {
                return false;
            }

            BlockValue next = change.bChangeBlockValue ? change.blockValue : current;
            if (next.type != current.type)
            {
                // Vanilla sends a downgrade with no density, or the new block's own.
                return !Downgrades(current, next) || (change.bChangeDensity && change.density < next.Block.Density);
            }

            // Refusal decides who may repair.
            Block block = next.Block;
            bool repair = change.bChangeBlockValue && change.bChangeDensity && next.damage < current.damage && block != null && block.shape.IsTerrain();
            return !repair || change.density < Mathf.Min(-1f, MarchingCubes.DensityTerrain * (1f - (float)next.damage / block.MaxDamage));
        }

        // Biome and wandering horde spawns skip spots near bedrolls, so a spot in a base counts as
        // near one. Blood moon hordes, our specials and NPCs don't check bedrolls.
        [HarmonyPatch(typeof(World), nameof(World.isPositionInRangeOfBedrolls))]
        private static class NoSpawns
        {
            private static void Postfix(Vector3 _position, ref bool __result) =>
                __result = __result || (FactionServer.Running && InBase(_position, SpawnMargin, out _));
        }
    }
}
