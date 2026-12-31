using HarmonyLib;

namespace ContestedGround
{
    /// <summary>
    /// A new character starts with primitive armor on, a pipe pistol and ammo, on top of
    /// vanilla's starting items, so a first run-in with faction gunners is survivable. The rest
    /// of the starting items (water, food, bandages, a torch) are set in Config/entityclasses.xml.
    ///
    /// Vanilla gives starting items in EntityPlayerLocal.SetupStartingItems, only when a
    /// character first enters a world, never on respawn or rejoin. The one exception is a
    /// permadeath death, which wipes the character's items and progression and gives the
    /// starting items again; it's a fresh character, so it gets the kit too.
    ///
    /// Vanilla's XML list (ItemsOnEnterGame) can't do this: the items go into toolbelt slots
    /// 1 to 9, vanilla already fills 5, and every item gets a random quality 1 to 6. The kit
    /// is quality 1. Runs on the player's own machine, and equipment syncs as usual.
    /// </summary>
    internal static class StarterKit
    {
        internal static readonly string[] Armor =
        {
            "armorPrimitiveHelmet", "armorPrimitiveOutfit", "armorPrimitiveGloves", "armorPrimitiveBoots",
        };

        internal const string Gun = "gunHandgunT0PipePistol";
        internal const string Ammo = "ammo9mmBulletBall";
        internal const int AmmoCount = 80;

        [HarmonyPatch(typeof(EntityPlayerLocal), nameof(EntityPlayerLocal.SetupStartingItems))]
        private static class SetupStartingItemsPatch
        {
            private static void Postfix(EntityPlayerLocal __instance)
            {
                // Clients load the server's entity classes, so this is false on a server
                // without Contested Ground, where the kit doesn't belong.
                if (!EntityClass.list.ContainsKey(EntityClass.FromString("cgNpcTemplate")))
                {
                    return;
                }

                foreach (string name in Armor)
                {
                    // Only into an empty slot, so it never replaces worn armor.
                    ItemValue piece = ItemClass.CreateItemValue(name, 1);
                    if (piece.ItemClass is ItemClassArmor armor && __instance.equipment.GetSlotItem((int)armor.EquipSlot).IsEmpty())
                    {
                        __instance.equipment.SetSlotItem((int)armor.EquipSlot, piece);
                    }
                }

                ItemValue gun = ItemClass.CreateItemValue(Gun, 1);
                if (!gun.IsEmpty())
                {
                    gun.Meta = gun.ItemClass.GetInitialMetadata(gun);
                    Give(__instance, new ItemStack(gun, 1));
                }

                ItemValue ammo = ItemClass.CreateItemValue(Ammo, 1);
                if (!ammo.IsEmpty())
                {
                    Give(__instance, new ItemStack(ammo, AmmoCount));
                }
            }

            // Toolbelt after vanilla's items (slot 0 stays empty, as vanilla leaves it), else
            // the backpack.
            private static void Give(EntityPlayerLocal player, ItemStack stack)
            {
                if (!player.inventory.AddItem(stack, 1, player.inventory.Length - 1, out _))
                {
                    player.bag.AddItem(stack);
                }
            }
        }
    }
}
