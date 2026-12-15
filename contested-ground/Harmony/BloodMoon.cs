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

        internal static void Update()
        {
            // With enemy spawning off, vanilla still runs blood moon nights but sends nothing, so
            // neither does the faction side: no specials, no losses for undefended bases.
            bool now = GameManager.Instance.World.aiDirector?.BloodMoonComponent?.BloodMoonActive == true && GameStats.GetBool(EnumGameStats.IsSpawnEnemies);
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
                Research.BloodMoonEnded();
            }
        }

        internal static void Reset()
        {
            Active = false;
        }
    }
}
