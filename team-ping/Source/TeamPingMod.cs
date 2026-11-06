using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using InControl;
using UnityEngine;

namespace TeamPing
{
    /// <summary>
    /// Entry point. Hooks the game's per-frame update for ping input and expiry, creates the ping
    /// key, and loads the client-side settings from settings.xml in the mod folder. When Gears is
    /// installed, <see cref="TeamPingGears"/> replaces those settings with the player's Gears ones.
    /// </summary>
    public sealed class TeamPingMod : IModApi
    {
        // Null on a dedicated server, which has no player input.
        internal static PingActions Actions;
        internal static float DurationSeconds = 10f;

        public void InitMod(Mod mod)
        {
            Debug.Log("[Team Ping] Loading 0.2.0");
            if (!GameManager.IsDedicatedServer)
            {
                Actions = new PingActions();
            }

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

                string key = document.SelectSingleNode("/TeamPing/PingKey/@value")?.Value?.Trim();
                if (key != null && Actions != null)
                {
                    BindingSource binding = PingActions.ParseKey(key);
                    if (binding != null)
                    {
                        Actions.Ping.ClearBindings();
                        Actions.Ping.AddBinding(binding);
                    }
                    else
                    {
                        Debug.LogWarning($"[Team Ping] Unknown PingKey '{key}', using middle mouse.");
                    }
                }

                string duration = document.SelectSingleNode("/TeamPing/DurationSeconds/@value")?.Value;
                if (float.TryParse(duration, NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds) && seconds > 0f)
                {
                    DurationSeconds = seconds;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Team Ping] Could not read {path}: {e.Message}");
            }

            Debug.Log($"[Team Ping] Ping key {Actions?.Ping.Bindings.FirstOrDefault()?.Name ?? "none"}, duration {DurationSeconds}s");
        }
    }
}
