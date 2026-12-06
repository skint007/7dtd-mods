using HarmonyLib;

namespace ContestedGround
{
    /// <summary>
    /// Watches the vanilla blood moon on the server and runs the faction side of it: special
    /// zombies head for live bases while it lasts, and bases nobody defended lose strength
    /// when it ends.
    /// </summary>
    internal static class BloodMoon
    {
        internal static bool Active { get; private set; }

        internal static void Update()
        {
            bool now = GameManager.Instance.World.aiDirector?.BloodMoonComponent?.BloodMoonActive == true;
            if (now == Active)
            {
                return;
            }

            Active = now;
            if (now)
            {
                Standing.Announce("Blood moon. Every faction base needs defenders tonight.");
                SpecialZombies.NightStarted();
            }
            else
            {
                SpecialZombies.NightEnded();
                FactionServer.BloodMoonEnded();
                KillRewards.BloodMoonEnded();
            }
        }

        internal static void Reset()
        {
            Active = false;
        }

        /// <summary>
        /// Vanilla teleports players out of a closed trader compound, and traders close at night.
        /// During a blood moon that would stop anyone defending a base, so players may stay; so
        /// may anyone the open outposts setting lets build there. Runs on the server.
        /// </summary>
        [HarmonyPatch(typeof(EntityAlive), "checkForTeleportOutOfTraderArea")]
        private static class StayInBasePatch
        {
            private static bool Prefix(EntityAlive __instance)
            {
                return !(__instance is EntityPlayer player && (Active || OutpostProtection.OpenFor(player, player.position)));
            }
        }
    }
}
