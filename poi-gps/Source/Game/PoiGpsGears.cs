using GearsAPI.Settings;
using GearsAPI.Settings.Global;
using GearsAPI.Settings.World;
using UnityEngine;

namespace PoiGps
{
    /// <summary>
    /// Gears finds this class by scanning the mod's DLL and calls it once the player's settings
    /// load. ModSettings.xml in the mod folder describes the settings page. With Gears 8 installed,
    /// its values replace settings.xml and changes apply as soon as the player hits Apply. Without
    /// Gears nothing calls this, and the copy of GearsAPI.dll in the mod folder only lets the DLL load.
    /// </summary>
    public sealed class PoiGpsGears : IGearsModApi
    {
        public void InitMod(IGearsMod modInstance)
        {
        }

        public void OnGlobalSettingsLoaded(IModGlobalSettings modSettings)
        {
            IGlobalModSettingsCategory category = modSettings.GetTab("General")?.GetCategory("General");
            if (category == null)
            {
                return;
            }

            Follow<Color>(category, "Color", value => GpsSettings.Color = value);
            Follow<int>(category, "Seconds", value => GpsSettings.Seconds = value);
            Follow<int>(category, "Distance", value => GpsSettings.Distance = value);
            Follow<bool>(category, "ShowLine", value => GpsSettings.ShowLine = value);
            Follow<bool>(category, "ShowArrows", value => GpsSettings.ShowArrows = value);

            // A dedicated server has no keys to bind.
            GpsActions actions = PoiGpsMod.Actions;
            if (actions != null && category.GetSetting("ShowKey") is IControlBindingSetting key)
            {
                // Load before handing the action to Gears, which remembers its binding for Cancel.
                actions.LoadSavedBinding();
                key.PlayerAction = actions.Show;
                key.OnSettingApplied += _ => actions.SaveBinding();
            }
        }

        private static void Follow<T>(IGlobalModSettingsCategory category, string name, System.Action<T> set)
        {
            if (category.GetSetting(name) is IGlobalValueSetting<T> setting)
            {
                set(setting.SettingValue);
                setting.OnValueChanged += (_, value) => set(value);
            }
        }

        public void OnWorldSettingsLoaded(IModWorldSettings worldSettings)
        {
        }
    }
}
