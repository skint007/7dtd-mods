using System;
using System.IO;
using System.Reflection;
using System.Xml;
using HarmonyLib;
using UnityEngine;

namespace CommonSense
{
    /// <summary>
    /// Entry point. Applies the Harmony patches, hooks the per-frame update for the shout key and
    /// alarms, loads the client-side settings from settings.xml, and loads the shout voice lines.
    /// </summary>
    public sealed class CommonSenseMod : IModApi
    {
        internal static KeyCode ShoutKey = KeyCode.X;

        public void InitMod(Mod mod)
        {
            Debug.Log("[Common Sense] Loading 0.1.0");
            LoadSettings(Path.Combine(mod.Path, "settings.xml"));
            Voices.Load(mod.Path);

            new Harmony("com.skint007.commonsense").PatchAll(Assembly.GetExecutingAssembly());
            ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
            ModEvents.WorldShuttingDown.RegisterHandler(OnWorldShuttingDown);
        }

        private static void OnGameUpdate(ref ModEvents.SGameUpdateData _)
        {
            Shout.Update();
            Alarms.Update();
        }

        private static void OnWorldShuttingDown(ref ModEvents.SWorldShuttingDownData _)
        {
            Alarms.Clear();
        }

        // A missing or invalid key keeps the default so a broken file never blocks shouting.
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
                if (key != null)
                {
                    // Match names only. Enum.TryParse also takes numbers and comma lists, which can
                    // turn a typo into some unrelated key.
                    string name = Array.Find(Enum.GetNames(typeof(KeyCode)), n => n.Equals(key, StringComparison.OrdinalIgnoreCase));
                    if (name != null)
                    {
                        ShoutKey = (KeyCode)Enum.Parse(typeof(KeyCode), name);
                    }
                    else
                    {
                        Debug.LogWarning($"[Common Sense] Unknown ShoutKey '{key}', using {ShoutKey}.");
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Common Sense] Could not read {path}: {e.Message}");
            }

            Debug.Log($"[Common Sense] Shout key {ShoutKey}");
        }
    }
}
