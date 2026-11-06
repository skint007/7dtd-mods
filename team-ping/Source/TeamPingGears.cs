using System.Globalization;
using GearsAPI.Settings;
using GearsAPI.Settings.Global;
using GearsAPI.Settings.World;

namespace TeamPing
{
    /// <summary>
    /// Gears finds this class by scanning the mod's DLL and calls it once the player's settings
    /// load. ModSettings.xml in the mod folder describes the settings page. With Gears installed,
    /// its values replace settings.xml and changes apply as soon as the player hits Apply. Without
    /// Gears nothing calls this, and the copy of GearsAPI.dll in the mod folder only lets the DLL load.
    /// </summary>
    public sealed class TeamPingGears : IGearsModApi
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

            if (category.GetSetting("DurationSeconds") is IGlobalValueSetting duration)
            {
                SetDuration(duration.CurrentValue);
                duration.OnSettingChanged += (_, value) => SetDuration(value);
            }

            // A dedicated server has no keys to bind.
            PingActions actions = TeamPingMod.Actions;
            if (actions != null && category.GetSetting("PingKey") is IControlBindingSetting key)
            {
                // Load before handing the action to Gears, which remembers its binding for Cancel.
                actions.LoadSavedBinding();
                key.PlayerAction = actions.Ping;
                key.OnSettingChanged += (_, _) => actions.SaveBinding();
            }
        }

        public void OnWorldSettingsLoaded(IModWorldSettings worldSettings)
        {
        }

        private static void SetDuration(string value)
        {
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seconds) && seconds > 0)
            {
                TeamPingMod.DurationSeconds = seconds;
            }
        }
    }
}
