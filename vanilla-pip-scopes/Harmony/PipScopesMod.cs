using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace VanillaPipScopes
{
    public sealed class PipScopesMod : IModApi
    {
        public void InitMod(Mod mod)
        {
            Debug.Log("[Vanilla PiP Scopes] Loading 0.1.2");
            new Harmony("com.skint007.vanillapipscopes").PatchAll(Assembly.GetExecutingAssembly());
        }
    }

    [HarmonyPatch(typeof(EntityPlayerLocal), nameof(EntityPlayerLocal.Awake))]
    internal static class LocalPlayerAwakePatch
    {
        [HarmonyPostfix]
        private static void AddPipScopeController(EntityPlayerLocal __instance)
        {
            if (__instance.GetComponent<PipScopeController>() == null)
            {
                __instance.gameObject.AddComponent<PipScopeController>();
            }
        }
    }

    // Keeps vanilla scoped aim sensitivity, which vanilla derives from the camera FOV during this update.
    [HarmonyPatch(typeof(PlayerMoveController), nameof(PlayerMoveController.Update))]
    internal static class AimSensitivityPatch
    {
        [HarmonyPrefix]
        private static void UseZoomFov(PlayerMoveController __instance, out PipScopeController __state)
        {
            __state = null;
            EntityPlayerLocal player = __instance.entityPlayerLocal;
            if (player == null)
            {
                return;
            }

            PipScopeController controller = player.GetComponent<PipScopeController>();
            if (controller != null && controller.UseZoomFovForInput())
            {
                __state = controller;
            }
        }

        [HarmonyPostfix]
        private static void RestoreWideFov(PipScopeController __state)
        {
            if (__state != null)
            {
                __state.RestoreWideFov();
            }
        }
    }

    [HarmonyPatch(typeof(ItemActionZoom), nameof(ItemActionZoom.OnScreenOverlay))]
    internal static class ZoomOverlayPatch
    {
        [HarmonyPrefix]
        private static bool ShowVanillaOverlay(ItemActionData _actionData)
        {
            if (!(_actionData is ItemActionZoom.ItemActionDataZoom zoomData) ||
                !(zoomData.invData.holdingEntity is EntityPlayerLocal player) ||
                !player.bFirstPersonView)
            {
                return true;
            }

            return !PipScopeController.TryGetScopeSettings(
                zoomData.invData.itemValue,
                out _,
                out _,
                out _);
        }
    }
}
