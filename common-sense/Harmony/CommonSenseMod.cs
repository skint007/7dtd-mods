using System;
using System.IO;
using System.Reflection;
using System.Xml;
using HarmonyLib;
using UnityEngine;

namespace CommonSense
{
    /// <summary>
    /// Entry point. Applies the Harmony patches, hooks the per-frame update for the shout key, and
    /// loads the client-side settings from settings.xml in the mod folder.
    /// </summary>
    public sealed class CommonSenseMod : IModApi
    {
        internal static KeyCode ShoutKey = KeyCode.X;

        public void InitMod(Mod mod)
        {
            Debug.Log("[Common Sense] Loading 0.1.0");
            LoadSettings(Path.Combine(mod.Path, "settings.xml"));

            new Harmony("com.skint007.commonsense").PatchAll(Assembly.GetExecutingAssembly());
            ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
        }

        private static void OnGameUpdate(ref ModEvents.SGameUpdateData _)
        {
            Shout.Update();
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

                string key = document.SelectSingleNode("/CommonSense/ShoutKey/@value")?.Value;
                if (key != null && !Enum.TryParse(key, true, out ShoutKey))
                {
                    Debug.LogWarning($"[Common Sense] Unknown ShoutKey '{key}', using {KeyCode.X}.");
                    ShoutKey = KeyCode.X;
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
