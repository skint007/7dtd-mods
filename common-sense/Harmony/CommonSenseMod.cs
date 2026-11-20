using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using HarmonyLib;
using InControl;
using UnityEngine;

namespace CommonSense
{
    /// <summary>
    /// Entry point. Applies the Harmony patches, hooks the per-frame update for the shout key and
    /// alarms, creates the shout key, loads the client-side settings from settings.xml, and loads the
    /// shout and quip voice lines and the car alarm. When Gears is installed, <see cref="CommonSenseGears"/> replaces
    /// those settings with the player's Gears ones.
    /// </summary>
    public sealed class CommonSenseMod : IModApi
    {
        // Null on a dedicated server, which has no player input.
        internal static ShoutActions Actions;

        // Chance from 0 to 1 that a takedown plays a quip. 0 turns quips off.
        internal static float QuipChance = 0.5f;

        public void InitMod(Mod mod)
        {
            Debug.Log("[Common Sense] Loading 0.5.0");
            if (!GameManager.IsDedicatedServer)
            {
                Actions = new ShoutActions();
            }

            LoadSettings(Path.Combine(mod.Path, "settings.xml"));
            Voices.Load(mod.Path);

            new Harmony("com.skint007.commonsense").PatchAll(Assembly.GetExecutingAssembly());
            ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
            ModEvents.WorldShuttingDown.RegisterHandler(OnWorldShuttingDown);
        }

        private static void OnGameUpdate(ref ModEvents.SGameUpdateData _)
        {
            Shout.Update();
            Quips.Update();
            CarAlarms.Update();
            Alarms.Update();
        }

        private static void OnWorldShuttingDown(ref ModEvents.SWorldShuttingDownData _)
        {
            Alarms.Clear();
            Quips.Clear();
            CarAlarms.Clear();
        }

        // A missing or invalid value keeps its default so a broken file never blocks shouting.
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

                string key = document.SelectSingleNode("/CommonSense/ShoutKey/@value")?.Value?.Trim();
                if (key != null && Actions != null)
                {
                    BindingSource binding = ShoutActions.ParseKey(key);
                    if (binding != null)
                    {
                        Actions.Shout.ClearBindings();
                        Actions.Shout.AddBinding(binding);
                    }
                    else
                    {
                        Debug.LogWarning($"[Common Sense] Unknown ShoutKey '{key}', using X.");
                    }
                }

                string chance = document.SelectSingleNode("/CommonSense/QuipChance/@value")?.Value?.Trim();
                if (chance != null)
                {
                    if (float.TryParse(chance, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && value >= 0f && value <= 1f)
                    {
                        QuipChance = value;
                    }
                    else
                    {
                        Debug.LogWarning($"[Common Sense] QuipChance '{chance}' isn't a number from 0 to 1, using {QuipChance}.");
                    }
                }

                string carAlarms = document.SelectSingleNode("/CommonSense/CarAlarmChance/@value")?.Value?.Trim();
                if (carAlarms != null)
                {
                    if (float.TryParse(carAlarms, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && value >= 0f && value <= 1f)
                    {
                        CarAlarms.Chance = value;
                    }
                    else
                    {
                        Debug.LogWarning($"[Common Sense] CarAlarmChance '{carAlarms}' isn't a number from 0 to 1, using {CarAlarms.Chance}.");
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Common Sense] Could not read {path}: {e.Message}");
            }

            Debug.Log($"[Common Sense] Shout key {Actions?.Shout.Bindings.FirstOrDefault()?.Name ?? "none"}, quip chance {QuipChance}, car alarm chance {CarAlarms.Chance}");
        }
    }
}
