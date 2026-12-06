using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// Vanilla traders as faction quartermasters.
    ///
    /// - The server refuses players who are Hostile with the base's faction, and the trader of
    ///   a fallen base won't deal with anyone until it's claimed.
    /// - Prices depend on standing with the base's faction (client side, where vanilla works
    ///   prices out).
    /// - Finishing a trader's quest earns standing with that base's faction.
    /// </summary>
    internal static class Traders
    {
        /// <summary>
        /// Price multiplier for buying from a faction's trader by standing. Selling uses the
        /// inverse, so a good rank means cheaper goods and better offers.
        /// </summary>
        internal static float BuyMultiplier(EntityPlayer player, Faction faction)
        {
            float multiplier = Factions.RankOf(Standing.Get(player, faction)) switch
            {
                Rank.Unfriendly => 1.25f,
                Rank.Friendly => 0.9f,
                Rank.Honored => 0.8f,
                _ => 1f,
            };
            return Standing.MemberOf(player) == faction ? multiplier - 0.1f : multiplier;
        }

        private static BaseView? BaseOf(Entity trader) => trader != null ? ClientTerritory.At(trader.position, 10f) : null;

        /// <summary>
        /// Client: whether this trader will turn the player away, as the server decides in
        /// GatePatch: the base has fallen or its faction is Hostile with them.
        /// </summary>
        internal static bool WontDeal(EntityPlayer player, Entity trader) => trader != null && WontDealAt(player, trader.position);

        /// <summary>Client: the same, for the trader standing at this spot.</summary>
        internal static bool WontDealAt(EntityPlayer player, Vector3 pos)
        {
            BaseView? b = ClientTerritory.At(pos, 10f);
            return b != null && player != null && (b.Value.Owner == null || Standing.RankWith(player, b.Value.Owner) == Rank.Hostile);
        }

        // Server: decide whether a player may talk to or trade with this trader.
        [HarmonyPatch(typeof(EntityTrader), nameof(EntityTrader.OnLockRequestServer))]
        private static class GatePatch
        {
            private static void Postfix(EntityTrader __instance, int _lockingPlayerID, ref bool __result)
            {
                if (!__result || !FactionServer.Running || !(__instance.world.GetEntity(_lockingPlayerID) is EntityPlayer player))
                {
                    return;
                }

                FactionBase b = FactionServer.Territory.At(__instance.position, 10f);
                if (b == null)
                {
                    return;
                }

                if (b.Owner == null)
                {
                    __result = false;
                    Standing.Notify(player, "This base has fallen. A faction member has to claim it before anyone trades here.");
                }
                else if (Standing.RankWith(player, b.Owner) == Rank.Hostile)
                {
                    __result = false;
                    Standing.Notify(player, $"{b.Owner.Name} won't deal with you. Your standing is {Standing.Get(player, b.Owner)}.");
                }
            }
        }

        // Client: scale prices at a faction trader by the player's standing with it.
        [HarmonyPatch(typeof(XUiM_Trader), nameof(XUiM_Trader.GetBuyPrice))]
        private static class BuyPricePatch
        {
            private static void Postfix(XUi _xui, ref int __result)
            {
                if (_xui.Trader.Trader is EntityTrader trader && BaseOf(trader)?.Owner is Faction faction)
                {
                    __result = Mathf.Max(1, Mathf.RoundToInt(__result * BuyMultiplier(_xui.playerUI.entityPlayer, faction)));
                }
            }
        }

        [HarmonyPatch(typeof(XUiM_Trader), nameof(XUiM_Trader.GetSellPrice))]
        private static class SellPricePatch
        {
            private static void Postfix(XUi _xui, ref int __result)
            {
                if (_xui.Trader.Trader is EntityTrader trader && BaseOf(trader)?.Owner is Faction faction)
                {
                    __result = Mathf.Max(0, Mathf.RoundToInt(__result / BuyMultiplier(_xui.playerUI.entityPlayer, faction)));
                }
            }
        }

        // Server: while a "go to a trader" quest step picks a trader for a player, the search
        // skips traders who won't deal with them, so it sends them to one who will. Not when
        // that would rule out every trader. The host picks in ObjectiveGoto.GetPosition; a
        // dedicated server picks for remote players in NetPackageQuestGotoPoint.
        [System.ThreadStatic]
        private static EntityPlayer questPlayer;

        [HarmonyPatch(typeof(ObjectiveGoto), nameof(ObjectiveGoto.GetPosition))]
        private static class QuestTraderPick
        {
            private static void Prefix(EntityPlayer entityPlayer, out EntityPlayer __state)
            {
                __state = questPlayer;
                questPlayer = entityPlayer;
            }

            private static void Finalizer(EntityPlayer __state) => questPlayer = __state;
        }

        [HarmonyPatch(typeof(NetPackageQuestGotoPoint), nameof(NetPackageQuestGotoPoint.ProcessPackage))]
        private static class RemoteQuestTraderPick
        {
            private static void Prefix(NetPackageQuestGotoPoint __instance, World _world, out EntityPlayer __state)
            {
                __state = questPlayer;
                if (_world != null && __instance.GotoType == NetPackageQuestGotoPoint.QuestGotoTypes.Trader)
                {
                    questPlayer = _world.GetEntity(__instance.playerId) as EntityPlayer;
                }
            }

            private static void Finalizer(EntityPlayer __state) => questPlayer = __state;
        }

        // When skipping them leaves nothing that fits the search (a biome-limited one, say), it
        // looks for a willing trader in any biome, then for any trader in any biome: vanilla
        // doesn't cope with finding none.
        [HarmonyPatch(typeof(DynamicPrefabDecorator), nameof(DynamicPrefabDecorator.GetClosestPOIToWorldPos))]
        private static class SkipRefusingTraders
        {
            private static void Postfix(DynamicPrefabDecorator __instance, ref PrefabInstance __result, FastTags<TagGroup.Global> questTag, Vector2 worldPos, List<Vector2> excludeList,
                int maxSearchDistanceSquared, bool ignoreCurrentPOI, BiomeFilterTypes biomeFilterType, string biomeFilter, string questKey, List<Vector2> __state)
            {
                if (__result != null || __state == null)
                {
                    return;
                }

                EntityPlayer player = questPlayer;
                questPlayer = null;
                try
                {
                    __result = __instance.GetClosestPOIToWorldPos(questTag, worldPos, excludeList, maxSearchDistanceSquared, ignoreCurrentPOI, BiomeFilterTypes.AnyBiome, "", questKey)
                        ?? __instance.GetClosestPOIToWorldPos(questTag, worldPos, __state.Count > 0 ? __state : null, maxSearchDistanceSquared, ignoreCurrentPOI, BiomeFilterTypes.AnyBiome, "", questKey);
                }
                finally
                {
                    questPlayer = player;
                }
            }

            // __state: the caller's own skip list when this added to it, otherwise null.
            private static void Prefix(ref List<Vector2> excludeList, out List<Vector2> __state)
            {
                __state = null;
                EntityPlayer player = questPlayer;
                if (player == null || !FactionServer.Running)
                {
                    return;
                }

                List<FactionBase> bases = FactionServer.Territory.Bases;
                List<Vector2> refusing = bases.Where(b => b.Owner == null || Standing.RankWith(player, b.Owner) == Rank.Hostile)
                    .Select(b => new Vector2(b.Position.x, b.Position.z)).ToList();
                if (refusing.Count == 0 || refusing.Count >= bases.Count)
                {
                    return;
                }

                // A copy: the caller's list may be the player's saved quest journal.
                __state = excludeList ?? new List<Vector2>();
                List<Vector2> skip = new List<Vector2>(__state);
                skip.AddRange(refusing);
                excludeList = skip;
            }
        }

        // Client: a finished trader quest earns standing with the faction of the base that gave it.
        [HarmonyPatch(typeof(Quest), nameof(Quest.CloseQuest))]
        private static class QuestDonePatch
        {
            private static void Postfix(Quest __instance, Quest.QuestState finalState)
            {
                if (finalState == Quest.QuestState.Completed && __instance.GetPositionData(out Vector3 traderPos, Quest.PositionDataTypes.TraderPosition))
                {
                    Requests.Send(RequestType.QuestDone, __instance.QuestClass.DifficultyTier, traderPos);
                }
            }
        }
    }

    /// <summary>
    /// The quartermaster's faction options in the trader dialog (Config/dialogs.xml), as
    /// type="ContestedGround.Cg, ContestedGround" with id = standing, join, leave, contract,
    /// abandon or turnin. Runs on the client: standing opens the faction screen, the rest ask
    /// the server.
    /// </summary>
    [Preserve]
    public class DialogActionCg : BaseDialogAction
    {
        public override ActionTypes ActionType => ActionTypes.AddBuff;

        public override void PerformAction(EntityPlayer player)
        {
            switch (ID)
            {
                case "standing":
                    // The dialog closes on this option; the faction screen opens after it.
                    FactionInfo.OpenSoon();
                    break;
                case "join":
                    Requests.Send(RequestType.Join);
                    break;
                case "leave":
                    Requests.Send(RequestType.Leave);
                    break;
                case "contract":
                    Requests.Send(RequestType.Contract);
                    break;
                case "abandon":
                    Requests.Send(RequestType.AbandonContract);
                    break;
                case "turnin":
                    TurnIn();
                    break;
            }
        }

        // Takes the mutant samples out of the local player's inventory and reports how many.
        private static void TurnIn()
        {
            EntityPlayerLocal local = GameManager.Instance.World.GetPrimaryPlayer();
            ItemValue sample = ItemClass.GetItem(SpecialZombies.SampleItem);
            if (local == null || sample.IsEmpty())
            {
                return;
            }

            if (ClientTerritory.At(local.position, 30f)?.Owner == null)
            {
                return;
            }

            // The server credits up to 10 at a time, so only hand over that many.
            int count = Mathf.Min(Requests.MaxTurnIn, local.bag.GetItemCount(sample) + local.inventory.GetItemCount(sample));
            if (count == 0)
            {
                GameManager.ShowTooltip(local, "You don't have any mutant samples.");
                return;
            }

            int fromBag = local.bag.DecItem(sample, count);
            local.inventory.DecItem(sample, count - fromBag);
            Requests.Send(RequestType.TurnIn, count);
        }

        public override BaseDialogAction Clone()
        {
            DialogActionCg copy = new DialogActionCg();
            CopyValues(copy);
            return copy;
        }
    }
}
