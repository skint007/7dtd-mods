namespace Lean
{
    /// <summary>
    /// Reads the lean keys for the local player each frame and turns them into the direction the
    /// player wants to lean. <see cref="LeanCamera"/> eases the view toward it.
    /// </summary>
    internal static class LeanInput
    {
        /// <summary>-1 to lean left, 1 to lean right, 0 to stand up straight.</summary>
        internal static int Target { get; private set; }

        // Toggle mode: the side the player last switched to. Hold mode: the key pressed last,
        // which wins while both keys are held.
        private static int latched;

        internal static void Update()
        {
            LeanActions actions = LeanMod.Actions;
            EntityPlayerLocal player = GameManager.Instance.World?.GetPrimaryPlayer();
            if (actions == null || player == null)
            {
                Clear();
                return;
            }

            // Vanilla turns the camera off while you're dead or knocked down, which stops
            // LeanCamera. Stand up and tell everyone here instead, so you don't get back up
            // leaning on their screens.
            bool cameraOff = player.IsDead() || player.m_vp_FPCamera == null || !player.m_vp_FPCamera.enabled;
            if (cameraOff)
            {
                LeanCamera.Clear();
                LeanSync.Update(player, 0f);
            }

            bool canLean = !cameraOff && CanLean(player);
            if (LeanMod.ToggleMode)
            {
                if (!canLean)
                {
                    Clear();
                    return;
                }

                if (actions.Left.WasPressed)
                {
                    latched = latched == -1 ? 0 : -1;
                }

                if (actions.Right.WasPressed)
                {
                    latched = latched == 1 ? 0 : 1;
                }

                Target = latched;
                return;
            }

            // Hold mode keeps tracking the last key pressed while leaning is blocked, so holding
            // both keys through a reload resumes toward the right side.
            if (actions.Left.WasPressed)
            {
                latched = -1;
            }

            if (actions.Right.WasPressed)
            {
                latched = 1;
            }

            bool left = canLean && actions.Left.IsPressed;
            bool right = canLean && actions.Right.IsPressed;
            Target = left && right ? latched : left ? -1 : right ? 1 : 0;
        }

        internal static void Clear()
        {
            Target = 0;
            latched = 0;
        }

        // Leaning is an on-foot move. Sprinting stands you back up, as do reloading, ladders,
        // swimming, vehicles, and anything that takes over the mouse. In hold mode you lean again
        // once it ends if the key is still held. In toggle mode you stay upright.
        private static bool CanLean(EntityPlayerLocal player)
        {
            return player.AttachedToEntity == null &&
                   !player.isLadderAttached &&
                   !player.isSwimming &&
                   !player.MovementRunning &&
                   !IsReloading(player) &&
                   !IsUiBlocking(player);
        }

        private static bool IsReloading(EntityPlayerLocal player)
        {
            var actions = player.inventory?.holdingItemData?.actionData;
            if (actions == null)
            {
                return false;
            }

            foreach (ItemActionData action in actions)
            {
                if (action is ItemActionRanged.ItemActionDataRanged ranged && ItemActionRanged.Reloading(ranged))
                {
                    return true;
                }
            }

            return false;
        }

        // Chat, console, inventory, map, and menus all own the keyboard while they are open.
        private static bool IsUiBlocking(EntityPlayerLocal player)
        {
            GUIWindowManager windows = LocalPlayerUI.GetUIForPlayer(player)?.windowManager;
            return windows == null || windows.IsInputActive() || windows.IsCursorWindowOpen() || windows.IsModalWindowOpen();
        }
    }
}
