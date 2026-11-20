using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using HarmonyLib;
using InControl;
using UnityEngine;

namespace Lean
{
    /// <summary>
    /// Entry point. Applies the Harmony patches, hooks the per-frame update for the lean keys,
    /// creates the lean keys, and loads the client-side settings from settings.xml in the mod
    /// folder. When Gears is installed, <see cref="LeanGears"/> replaces those settings with the
    /// player's Gears ones.
    /// </summary>
    public sealed class LeanMod : IModApi
    {
        // Null on a dedicated server, which has no player input.
        internal static LeanActions Actions;

        // False: hold a key to lean. True: press it to lean, press it again to stand up.
        internal static bool ToggleMode;

        public void InitMod(Mod mod)
        {
            Debug.Log("[Lean] Loading 0.1.0");
            if (!GameManager.IsDedicatedServer)
            {
                Actions = new LeanActions();
            }

            LoadSettings(Path.Combine(mod.Path, "settings.xml"));

            new Harmony("com.skint007.lean").PatchAll(Assembly.GetExecutingAssembly());
            ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
            ModEvents.GameStartDone.RegisterHandler(OnGameStartDone);
            ModEvents.WorldShuttingDown.RegisterHandler(OnWorldShuttingDown);
        }

        private static void OnGameUpdate(ref ModEvents.SGameUpdateData _)
        {
            LeanInput.Update();
        }

        private static void OnGameStartDone(ref ModEvents.SGameStartDoneData _)
        {
            World world = GameManager.Instance.World;
            if (world != null)
            {
                world.EntityUnloadedDelegates += OnEntityUnloaded;
            }
        }

        // A player who leaves while leaning keeps the same entity ID when they rejoin, so forget
        // their lean instead of showing it again before their first update.
        private static void OnEntityUnloaded(Entity entity, EnumRemoveEntityReason _)
        {
            Leans.Remove(entity.entityId);
        }

        private static void OnWorldShuttingDown(ref ModEvents.SWorldShuttingDownData _)
        {
            Leans.Clear();
            LeanInput.Clear();
            LeanCamera.Clear();
            LeanSync.Clear();
        }

        // Missing or invalid values keep their defaults so a broken file never blocks leaning.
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

                if (Actions != null)
                {
                    LoadKey(document, "LeanLeftKey", Actions.Left, "Q");
                    LoadKey(document, "LeanRightKey", Actions.Right, "Z");
                }

                string toggle = document.SelectSingleNode("/Lean/ToggleMode/@value")?.Value?.Trim();
                if (toggle != null)
                {
                    if (bool.TryParse(toggle, out bool value))
                    {
                        ToggleMode = value;
                    }
                    else
                    {
                        Debug.LogWarning($"[Lean] ToggleMode '{toggle}' isn't true or false, using {ToggleMode}.");
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Lean] Could not read {path}: {e.Message}");
            }

            Debug.Log($"[Lean] Keys {Actions?.Left.Bindings.FirstOrDefault()?.Name ?? "none"}/{Actions?.Right.Bindings.FirstOrDefault()?.Name ?? "none"}, toggle mode {ToggleMode}");
        }

        private static void LoadKey(XmlDocument document, string setting, PlayerAction action, string fallback)
        {
            string key = document.SelectSingleNode($"/Lean/{setting}/@value")?.Value?.Trim();
            if (key == null)
            {
                return;
            }

            BindingSource binding = LeanActions.ParseKey(key);
            if (binding == null)
            {
                Debug.LogWarning($"[Lean] Unknown {setting} '{key}', using {fallback}.");
                return;
            }

            action.ClearBindings();
            action.AddBinding(binding);
        }
    }
}
