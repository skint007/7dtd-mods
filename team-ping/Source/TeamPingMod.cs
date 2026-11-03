using System;
using System.IO;
using System.Xml;
using UnityEngine;

namespace TeamPing
{
    /// <summary>
    /// Entry point. Hooks the game's per-frame update for ping input and expiry, and loads the
    /// client-side settings from settings.xml in the mod folder.
    /// </summary>
    public sealed class TeamPingMod : IModApi
    {
        internal static KeyCode PingKey = KeyCode.Mouse2;
        internal static float DurationSeconds = 10f;

        public void InitMod(Mod mod)
        {
            Debug.Log("[Team Ping] Loading 0.1.0");
            LoadSettings(Path.Combine(mod.Path, "settings.xml"));

            ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
            ModEvents.WorldShuttingDown.RegisterHandler(OnWorldShuttingDown);
        }

        private static void OnGameUpdate(ref ModEvents.SGameUpdateData _)
        {
            PingInput.Update();
            Pings.Update();
        }

        private static void OnWorldShuttingDown(ref ModEvents.SWorldShuttingDownData _)
        {
            Pings.Clear();
            PingRelay.Clear();
        }

        // Missing or invalid values keep their defaults so a broken file never blocks pinging.
        private static void LoadSettings(string path)
        {
            if (!File.Exists(path))
            {
                return;
            }

            try
            {
                var document = new XmlDocument();
                document.Load(path);

                string key = document.SelectSingleNode("/TeamPing/PingKey/@value")?.Value;
                if (key != null && !Enum.TryParse(key, true, out PingKey))
                {
                    Debug.LogWarning($"[Team Ping] Unknown PingKey '{key}', using {KeyCode.Mouse2}.");
                    PingKey = KeyCode.Mouse2;
                }

                string duration = document.SelectSingleNode("/TeamPing/DurationSeconds/@value")?.Value;
                if (float.TryParse(duration, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out float seconds) && seconds > 0f)
                {
                    DurationSeconds = seconds;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Team Ping] Could not read {path}: {e.Message}");
            }

            Debug.Log($"[Team Ping] Ping key {PingKey}, duration {DurationSeconds}s");
        }
    }
}
