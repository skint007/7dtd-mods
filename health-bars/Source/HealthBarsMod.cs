using UnityEngine;

namespace HealthBars
{
    /// <summary>
    /// Entry point. Adds the overlay that draws the bars. A dedicated server has no screen, so it
    /// gets none; nothing here touches game state, so the mod only needs to be on the client.
    /// </summary>
    public sealed class HealthBarsMod : IModApi
    {
        public void InitMod(Mod mod)
        {
            Debug.Log($"[Health Bars] Loading {mod.VersionString}");
            if (GameManager.IsDedicatedServer)
            {
                return;
            }

            var host = new GameObject("HealthBars");
            Object.DontDestroyOnLoad(host);
            host.AddComponent<HealthBarOverlay>();
        }
    }
}
