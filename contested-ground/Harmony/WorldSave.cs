using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// When the world's ContestedGround.xml is written (<see cref="TerritoryStore"/>). Whoever changes
    /// something saved says how much a crash may lose: <see cref="Later"/> for most things,
    /// <see cref="Soon"/> for what the player's own game already saved its side of (dukes or
    /// items it handed over), <see cref="Now"/> for a win or a loss a crash a moment later
    /// mustn't undo. Server only.
    /// </summary>
    internal static class WorldSave
    {
        private const float Seconds = 300f;
        private const float SoonSeconds = 5f;

        private static bool dirty;
        private static float next;

        /// <summary>Saved with the next save, within five minutes.</summary>
        internal static void Later() => dirty = true;

        /// <summary>
        /// Saved within a few seconds. Several in a row make one save, so a client sending request
        /// after request can't make the server write the file each time.
        /// </summary>
        internal static void Soon()
        {
            dirty = true;
            next = Mathf.Min(next, Time.time + SoonSeconds);
        }

        /// <summary>Saved before this returns. One that fails is tried again at the next save.</summary>
        internal static void Now()
        {
            if (FactionServer.Running)
            {
                dirty = !TerritoryStore.Save();
            }
        }

        internal static void Update()
        {
            float now = Time.time;
            if (now < next)
            {
                return;
            }

            next = now + Seconds;
            if (dirty)
            {
                Now();
            }
        }

        internal static void Clear() => dirty = false;
    }
}
