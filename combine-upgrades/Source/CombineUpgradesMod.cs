using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CombineUpgrades
{
    public sealed class CombineUpgradesMod : IModApi
    {
        public void InitMod(Mod mod)
        {
            Debug.Log("[Combine Upgrades] Loading 1.0.0");
            new Harmony("com.skint007.combineupgrades").PatchAll(Assembly.GetExecutingAssembly());
        }
    }

    // Runs whenever either combine slot changes. Leveled non-gear pairs get a level-up result;
    // every other pair falls through to the vanilla best-stats merge.
    [HarmonyPatch(typeof(XUiC_CombineGrid), nameof(XUiC_CombineGrid.Merge_SlotChangedEvent))]
    internal static class CombineSlotChangedPatch
    {
        [HarmonyPrefix]
        private static bool UpgradeLeveledPair(XUiC_CombineGrid __instance)
        {
            ItemStack first = __instance.merge1.ItemStack;
            ItemStack second = __instance.merge2.ItemStack;
            if (first.IsEmpty() || second.IsEmpty()
                || first.itemValue.type != second.itemValue.type
                || !LevelUpgrade.Applies(first.itemValue)
                || !LevelUpgrade.Applies(second.itemValue))
            {
                return true;
            }

            ItemStack result = LevelUpgrade.Combine(first.itemValue, second.itemValue, out string deniedKey);
            if (deniedKey != null)
            {
                GameManager.ShowTooltip(__instance.xui.playerUI.entityPlayer, Localization.Get(deniedKey), string.Empty, "ui_denied");
            }

            // SetResult also enables the Combine button only when the result is not empty.
            __instance.SetResult(result);
            return false;
        }
    }
}
