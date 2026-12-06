using HarmonyLib;

namespace ContestedGround
{
    /// <summary>
    /// Vanilla's move helper takes two cues from the animator that suit zombies but not the
    /// player animator on our NPCs. While "ForcedRootMotion" is set, it walks straight ahead and
    /// skips turning, jumping and noticing it's blocked, so NPCs slid off in whatever direction
    /// they faced. While the current state isn't tagged as movement, it doesn't move at all, so
    /// NPCs stood still on a path. Our NPCs move by code rather than by animation, so neither
    /// cue applies to them.
    /// </summary>
    [HarmonyPatch]
    internal static class NpcMotion
    {
        [HarmonyPatch(typeof(AvatarController), nameof(AvatarController.IsRootMotionForced))]
        [HarmonyPrefix]
        private static bool NotForced(AvatarController __instance, ref bool __result)
        {
            if (__instance.entity is EntityCgNpc)
            {
                __result = false;
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(LegacyAvatarController), nameof(LegacyAvatarController.IsAnimationWithMotionRunning))]
        [HarmonyPrefix]
        private static bool AlwaysMoving(LegacyAvatarController __instance, ref bool __result)
        {
            if (__instance.entity is EntityCgNpc)
            {
                __result = true;
                return false;
            }

            return true;
        }
    }
}
