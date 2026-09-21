using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace VanillaPipScopes
{
    public sealed class PipScopesMod : IModApi
    {
        public void InitMod(Mod mod)
        {
            Debug.Log("[Vanilla PiP Scopes] Loading 0.1.0");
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
}
