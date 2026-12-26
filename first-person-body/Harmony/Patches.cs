using HarmonyLib;
using UnityEngine;

namespace FirstPersonBody
{
    /// <summary>Vanilla redresses the player here when the view, looks or inventory gear change. Redress the visible body too.</summary>
    [HarmonyPatch(typeof(EModelSDCS), nameof(EModelSDCS.GenerateMeshes))]
    internal static class RedressPatch
    {
        private static void Postfix(EModelSDCS __instance)
        {
            if (__instance.playerEntity is EntityPlayerLocal)
            {
                BodyView.Dirty = true;
            }
        }
    }

    /// <summary>
    /// Armor that breaks or that a script takes away changes the equipment without a redress, so
    /// vanilla's own model keeps showing it. The visible body shouldn't.
    /// </summary>
    [HarmonyPatch(typeof(Equipment), nameof(Equipment.OnEquipmentChanged))]
    internal static class EquipmentPatch
    {
        private static void Postfix(Equipment __instance)
        {
            if (__instance.m_entity is EntityPlayerLocal)
            {
                BodyView.Dirty = true;
            }
        }
    }

    /// <summary>
    /// Vanilla drops triggers (jump, land, hit) for the third-person animator while it is off in
    /// first person, so they can't be copied from it like the other parameters.
    /// </summary>
    [HarmonyPatch(typeof(AvatarLocalPlayerController), nameof(AvatarLocalPlayerController._setTrigger))]
    internal static class SetTriggerPatch
    {
        private static void Postfix(int _pid)
        {
            BodyView.SetTrigger(_pid);
        }
    }

    [HarmonyPatch(typeof(AvatarLocalPlayerController), nameof(AvatarLocalPlayerController._resetTrigger))]
    internal static class ResetTriggerPatch
    {
        private static void Postfix(int _pid)
        {
            BodyView.ResetTrigger(_pid);
        }
    }

    /// <summary>
    /// Vanilla's swing script raycasts the hit for the animator it runs on and needs the
    /// AnimationEventBridge this body doesn't have. The first-person arms already do the hit.
    /// </summary>
    [HarmonyPatch(typeof(AnimatorMeleeAttackState), nameof(AnimatorMeleeAttackState.OnStateEnter))]
    internal static class MeleeAttackPatch
    {
        private static bool Prefix(Animator animator)
        {
            return !BodyView.Owns(animator);
        }
    }

    /// <summary>Runs after the animator has posed the body and every other mod has moved the camera.</summary>
    [HarmonyPatch(typeof(vp_FPCamera), nameof(vp_FPCamera.LateUpdate))]
    internal static class PlacePatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix()
        {
            BodyView.Place();
        }
    }
}
