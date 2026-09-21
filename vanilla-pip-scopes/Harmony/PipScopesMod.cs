using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace VanillaPipScopes
{
    public sealed class PipScopesMod : IModApi
    {
        public void InitMod(Mod mod)
        {
            Debug.Log("[Vanilla PiP Scopes] Loading 0.1.1");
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
