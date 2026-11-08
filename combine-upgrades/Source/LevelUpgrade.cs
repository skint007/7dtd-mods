using UnityEngine;

namespace CombineUpgrades
{
    // Two of the same leveled item at the same level make one item a level higher.
    internal static class LevelUpgrade
    {
        public const string LevelMismatchKey = "ttCombineUpgradeLevelMismatch";
        public const string MaxLevelKey = "ttCombineUpgradeMaxLevel";

        // True for leveled mods, workstation tools, batteries and solar cells. ShowQualityBar
        // (XML ShowQuality) is the shown level; HasQuality alone is also true for unleveled mods.
        // Gear (armor, clothing, and anything with an attack or tool action) keeps the vanilla combine,
        // as do items with mod or cosmetic slots, whose installed mods only vanilla merges.
        public static bool Applies(ItemValue item)
        {
            ItemClass itemClass = item.ItemClass;
            if (itemClass == null || !itemClass.HasQuality || !itemClass.ShowQualityBar || itemClass is ItemClassArmor
                || item.HasModSlots || (item.CosmeticMods?.Length ?? 0) != 0)
            {
                return false;
            }

            return itemClass.Actions == null || System.Array.TrueForAll(itemClass.Actions, action => action == null);
        }

        // Returns the upgraded stack, or an empty stack with deniedKey set to the tooltip to show.
        // The result's remaining durability is the sum of both inputs (or the larger one when the
        // server disallows combine repair), capped at the new level's max.
        public static ItemStack Combine(ItemValue first, ItemValue second, out string deniedKey)
        {
            if (first.Quality != second.Quality)
            {
                deniedKey = LevelMismatchKey;
                return ItemStack.Empty;
            }

            if (first.Quality >= ItemClass.MaxQualityTier)
            {
                deniedKey = MaxLevelKey;
                return ItemStack.Empty;
            }

            float remaining = CombineAddsDurability
                ? RemainingUses(first) + RemainingUses(second)
                : Mathf.Max(RemainingUses(first), RemainingUses(second));
            // Remaining uses are summed, so the durability modifier only sets the new max. Keep the
            // higher one so slot order doesn't matter and a worn-down max never wins.
            ItemValue upgraded = (second.MaxDurabilityModifier > first.MaxDurabilityModifier ? second : first).Clone();
            upgraded.Quality++;
            // MaxUseTimes is read from the item's tiered DegradationMax, so read it after the bump.
            upgraded.UseTimes = Mathf.Max(0f, upgraded.MaxUseTimes - remaining);

            deniedKey = null;
            return new ItemStack(upgraded, 1);
        }

        // Mirrors vanilla's MergeBest: the "Item Repair Types" sandbox option (default Both) decides
        // whether combining adds durability or just keeps the better input's.
        private static bool CombineAddsDurability =>
            ItemAction.RepairType == ItemAction.RepairTypes.Both || ItemAction.RepairType == ItemAction.RepairTypes.CombineOnly;

        private static float RemainingUses(ItemValue item) => Mathf.Max(0f, item.MaxUseTimes - item.UseTimes);
    }
}
