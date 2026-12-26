using System.IO;
using System.Linq;

namespace PoiGps
{
    /// <summary>
    /// Entry point. Creates the key, loads the settings and hooks the game's per-frame update. Everything
    /// happens on the player's own game: nothing is sent, and no block or entity is changed.
    /// </summary>
    public sealed class PoiGpsMod : IModApi
    {
        // Null on a dedicated server, which has no player input.
        internal static GpsActions Actions;

        public void InitMod(Mod mod)
        {
            Log.Out("[POI GPS] Loading 1.0.0");
            if (GameManager.IsDedicatedServer)
            {
                return;
            }

            Actions = new GpsActions();
            GpsSettings.Load(Path.Combine(mod.Path, "settings.xml"));
            Log.Out($"[POI GPS] Key {Actions.Show.Bindings.FirstOrDefault()?.Name ?? "none"}");
            ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
            ModEvents.WorldShuttingDown.RegisterHandler(OnWorldShuttingDown);
        }

        private static void OnGameUpdate(ref ModEvents.SGameUpdateData _) => Gps.Update();

        private static void OnWorldShuttingDown(ref ModEvents.SWorldShuttingDownData _) => Gps.Clear();
    }
}
