using HarmonyLib;

namespace ContestedGround
{
    /// <summary>
    /// Watches the vanilla blood moon on the server and runs the faction side of it: special
    /// zombies head for live bases while it lasts, and when it ends bases nobody defended lose
    /// strength and every faction's cure research jumps (Research.cs).
    /// </summary>
    internal static class BloodMoon
    {
        internal static bool Active { get; private set; }

        // The red sky itself, enemy spawning or not: the cure research jumps when it clears.
        private static bool sky;

        internal static void Update()
        {
            bool red = GameManager.Instance.World.aiDirector?.BloodMoonComponent?.BloodMoonActive == true;
            // With enemy spawning off, vanilla still runs blood moon nights but sends nothing, so
            // neither does the faction side: no specials, no losses for undefended bases.
            bool now = red && GameStats.GetBool(EnumGameStats.IsSpawnEnemies);
            if (now != Active)
            {
                Night(now);
            }

            // After the night's losses, so a faction whose last base fell at dawn is frozen
            // before its jump.
            if (red != sky)
            {
                sky = red;
                if (red)
                {
                    Ending.SkyRed();
                    Cure.SkyRed();
                }
                else
                {
                    // The cure first: holding out tonight wins the race before any meter jumps.
                    Cure.Dawn();
                    Research.BloodMoonEnded();
                }
            }

            Cure.Update();
            Ending.Update();
        }

        private static void Night(bool now)
        {
            Active = now;
            if (now)
            {
                // The cure's night, and the cloud after the race, have their own announcements.
                if (Cure.Faction == null && Ending.Kind == EndingKind.None)
                {
                    Standing.Announce("Blood moon. Every faction base needs defenders tonight.");
                }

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
            sky = false;
        }
    }
}
