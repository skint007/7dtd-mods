using System;
using System.Globalization;
using System.IO;
using System.Xml;
using InControl;
using UnityEngine;

namespace PoiGps
{
    /// <summary>The player's settings, from settings.xml in the mod folder, or from Gears when it is installed.</summary>
    internal static class GpsSettings
    {
        private static float seconds = 12f, distance = 28f;

        internal static Color Color = new Color32(60, 210, 255, 255);
        internal static bool ShowLine = true;
        internal static bool ShowArrows = true;

        internal static float Seconds
        {
            get => seconds;
            set => seconds = Mathf.Clamp(value, 2f, 120f);
        }

        internal static float Distance
        {
            get => distance;
            set => distance = Mathf.Clamp(value, 6f, 100f);
        }

        // Missing or invalid values keep their defaults so a broken file never blocks the key.
        internal static void Load(string path)
        {
            if (!File.Exists(path))
            {
                return;
            }

            try
            {
                var document = new XmlDocument();
                document.Load(path);
                string Value(string name) => document.SelectSingleNode($"/PoiGps/{name}/@value")?.Value?.Trim();

                string key = Value("ShowKey");
                if (key != null && PoiGpsMod.Actions != null)
                {
                    BindingSource binding = GpsActions.ParseKey(key);
                    if (binding != null)
                    {
                        PoiGpsMod.Actions.Show.ClearBindings();
                        PoiGpsMod.Actions.Show.AddBinding(binding);
                    }
                    else
                    {
                        Log.Warning($"[POI GPS] Unknown ShowKey '{key}', using Period.");
                    }
                }

                string[] parts = (Value("Color") ?? string.Empty).Split(',');
                if (parts.Length == 3 && byte.TryParse(parts[0], out byte r) && byte.TryParse(parts[1], out byte g) && byte.TryParse(parts[2], out byte b))
                {
                    Color = new Color32(r, g, b, 255);
                }

                if (Number(Value("Seconds"), out float value))
                {
                    Seconds = value;
                }

                if (Number(Value("Distance"), out value))
                {
                    Distance = value;
                }

                ShowLine = !bool.TryParse(Value("ShowLine"), out bool on) || on;
                ShowArrows = !bool.TryParse(Value("ShowArrows"), out on) || on;
            }
            catch (Exception e)
            {
                Log.Warning($"[POI GPS] Could not read {path}: {e.Message}");
            }
        }

        private static bool Number(string text, out float value) => float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
