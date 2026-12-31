using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace FirstPersonBody
{
    /// <summary>Entry point. The mod only changes what the local player sees, so a dedicated server does nothing.</summary>
    public sealed class FirstPersonBodyMod : IModApi
    {
        public void InitMod(Mod mod)
        {
            Debug.Log("[FirstPersonBody] Loading 0.1.1");
            if (GameManager.IsDedicatedServer)
            {
                return;
            }

            new Harmony("com.skint007.firstpersonbody").PatchAll(Assembly.GetExecutingAssembly());
            ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
            ModEvents.WorldShuttingDown.RegisterHandler(OnWorldShuttingDown);
        }

        private static void OnGameUpdate(ref ModEvents.SGameUpdateData _)
        {
            BodyView.Update();
        }

        private static void OnWorldShuttingDown(ref ModEvents.SWorldShuttingDownData _)
        {
            BodyView.Clear();
        }
    }
}
