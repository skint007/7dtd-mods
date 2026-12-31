using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// What tending a wound looks like: a bandage in hand and the player body's bandaging
    /// animation, over and over until it's done. <see cref="NpcHands"/> is for NPCs, on the server,
    /// bandaging themselves (NpcBandage.cs) or picking someone up (Downed.cs); <see cref="PlayerHands"/>
    /// for the local player picking someone up. Everyone else sees either through vanilla's own
    /// sync of what's in hand, the animator's triggers and sounds.
    /// </summary>
    internal static class HealingHands
    {
        internal const string Bandage = "medicalBandage";
        private const string Sound = "player_bandage";
        /// <summary>The animation's length: one use of the bandage.</summary>
        internal const float UseSeconds = 2f;

        // What a player's body does for a held item's primary action. The NPC controller's own
        // StartAnimationUse sets an ItemUse bool the player animator doesn't have; the animators
        // pick the bandage's animation from the hold type of what's in hand.
        internal static void Use(EntityAlive entity)
        {
            AvatarController avatar = entity.emodel?.avatarController;
            if (avatar != null)
            {
                avatar.SetMeleeAttackSpeed(1f);
                avatar.UpdateInt(AvatarController.itemActionIndexHash, 0);
                avatar.TriggerEvent(AvatarController.useItemHash);
            }

            entity.PlayOneShot(Sound);
        }
    }

    /// <summary>Server: an NPC's hands while it bandages itself or someone else.</summary>
    internal sealed class NpcHands
    {
        // The use starts after a moment in hand, so clients get the hand change before the animation.
        internal const float UseAt = 0.5f;

        private readonly EntityAlive entity;
        // The hand slot the bandage went into, or -1 without one in hand.
        private int slot = -1;
        private float nextUse;

        internal NpcHands(EntityAlive entity)
        {
            this.entity = entity;
        }

        internal bool HasBandage => slot >= 0;

        // The bandage goes in the selected hand slot, which NPCs leave empty (their weapon is the bare
        // hand item), and the server sends the change to every client, as it would for a player.
        internal void Take()
        {
            nextUse = Time.time + UseAt;
            ItemValue bandage = ItemClass.GetItem(HealingHands.Bandage);
            int idx = entity.inventory.holdingItemIdx;
            if (slot >= 0 || bandage == null || bandage.IsEmpty() || !entity.inventory.GetItem(idx).IsEmpty())
            {
                return;
            }

            entity.inventory.SetItem(idx, new ItemStack(bandage, 1));
            entity.ForceHoldingWeaponUpdate();
            slot = idx;
        }

        /// <summary>Every AI tick while at it.</summary>
        internal void Update()
        {
            if (Time.time >= nextUse)
            {
                nextUse = Time.time + HealingHands.UseSeconds;
                HealingHands.Use(entity);
            }
        }

        // Back to the weapon: emptying the slot leaves the bare hand item in hand again.
        internal void PutAway()
        {
            if (slot < 0)
            {
                return;
            }

            ItemStack held = entity.inventory.GetItem(slot);
            if (!held.IsEmpty() && held.itemValue.ItemClass?.Name == HealingHands.Bandage)
            {
                entity.inventory.SetItem(slot, ItemStack.Empty);
                entity.ForceHoldingWeaponUpdate();
            }

            slot = -1;
        }
    }

    /// <summary>
    /// The local player's hands while picking someone up. The bandage is held the way vanilla holds an
    /// item used straight from the backpack (<see cref="Hand.HoldingMode.Transient"/>), so it's never in
    /// the toolbelt, isn't used up, and what they held comes back afterwards.
    /// </summary>
    internal static class PlayerHands
    {
        private static bool holding;
        private static float nextUse;

        /// <summary>The bandage is in hand: nothing they press uses it on themselves.</summary>
        internal static bool Busy => holding;

        internal static void Update(EntityPlayerLocal player, bool healing)
        {
            Hand hand = player.Hand;
            if (hand == null)
            {
                return;
            }

            if (holding && hand.mode != Hand.HoldingMode.Transient)
            {
                // They switched to something else, or died: theirs again.
                holding = false;
                nextUse = Time.time + 1f;
            }

            if (!healing || player.AttachedToEntity != null || !player.IsAlive())
            {
                PutAway(player);
                return;
            }

            if (!holding)
            {
                ItemValue bandage = ItemClass.GetItem(HealingHands.Bandage);
                if (Time.time < nextUse || hand.IsBusy || bandage == null || bandage.IsEmpty())
                {
                    return;
                }

                hand.transientData.SetStack(new ItemStack(bandage, 1));
                hand.SelectHoldingMode(Hand.HoldingMode.Transient, 0.2f);
                holding = true;
                nextUse = 0f;
                return;
            }

            if (!hand.IsSwitching && Time.time >= nextUse)
            {
                nextUse = Time.time + HealingHands.UseSeconds;
                HealingHands.Use(player);
            }
        }

        internal static void PutAway(EntityPlayerLocal player)
        {
            if (!holding)
            {
                return;
            }

            holding = false;
            nextUse = 0f;
            if (player != null && player.Hand?.mode == Hand.HoldingMode.Transient)
            {
                player.Hand.SelectHoldingMode(Hand.HoldingMode.Current, 0.2f);
            }
        }

        internal static void Clear()
        {
            holding = false;
            nextUse = 0f;
        }
    }
}
