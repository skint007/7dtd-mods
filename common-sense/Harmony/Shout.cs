using UnityEngine;

namespace CommonSense
{
    /// <summary>
    /// Reads the shout key for the local player and plays the shout on the player. The sound has a
    /// noise entry in Config/sounds.xml, so vanilla's audio relay alerts nearby zombies and animals
    /// on the server, the same way it handles a player's footsteps or gunshots. The server also
    /// raises an <see cref="Alarms"/> alarm for it through <see cref="NoisePatch"/>.
    /// </summary>
    internal static class Shout
    {
        // Sound node names in Config/sounds.xml start with this. NoisePatch matches it too.
        internal const string SoundPrefix = "commonsense_shout";

        // At least this long between shouts, or the line's length plus a margin, so lines don't
        // overlap. Listeners hear each shout after a network delay that can vary, so the margin
        // also absorbs some lag.
        private const float MinCooldown = 1.5f;
        private const float LineMargin = 0.5f;

        private static float nextShoutTime;
        private static int lastLine = -1;

        internal static void Update()
        {
            if (!Input.GetKeyDown(CommonSenseMod.ShoutKey) || Time.time < nextShoutTime)
            {
                return;
            }

            // The editors and the block selection tool use X to rotate a selection.
            GameManager game = GameManager.Instance;
            if (game == null || game.IsEditMode() || (BlockToolSelection.Instance != null && BlockToolSelection.Instance.SelectionActive))
            {
                return;
            }

            // Skip while seated in a vehicle; vanilla uses X there for the horn.
            EntityPlayerLocal player = game.World?.GetPrimaryPlayer();
            if (player == null || player.IsDead() || player.AttachedToEntity != null || IsUiBlocking(player))
            {
                return;
            }

            // Pick the line here so everyone hears the same one, never the same twice in a row.
            int line;
            if (lastLine < 0)
            {
                line = UnityEngine.Random.Range(0, Voices.Lines.Length);
            }
            else
            {
                line = UnityEngine.Random.Range(0, Voices.Lines.Length - 1);
                if (line >= lastLine)
                {
                    line++;
                }
            }

            lastLine = line;
            string lineName = Voices.Lines[line];
            nextShoutTime = Time.time + Mathf.Max(MinCooldown, Voices.Seconds(lineName, player.IsMale) + LineMargin);

            // On a host this reaches the AI in the same call, so vouch for it there. On a client
            // the server vouches for it when the audio package arrives.
            TrustedSound.EntityId = player.entityId;
            try
            {
                // "#" becomes 1 (male) or 2 (female) when vanilla plays a sound on a player.
                player.PlayOneShot(SoundPrefix + "_" + lineName + "#");
            }
            finally
            {
                TrustedSound.EntityId = -1;
            }
        }

        // Chat, console, inventory, map, and menus all take keyboard input while they are open.
        private static bool IsUiBlocking(EntityPlayerLocal player)
        {
            GUIWindowManager windows = LocalPlayerUI.GetUIForPlayer(player)?.windowManager;
            return windows == null || windows.IsInputActive() || windows.IsCursorWindowOpen() || windows.IsModalWindowOpen();
        }
    }
}
