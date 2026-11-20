using GearsAPI.Settings;
using GearsAPI.Settings.Global;
using GearsAPI.Settings.World;

namespace CommonSense
{
    /// <summary>
    /// Gears finds this class by scanning the mod's DLL and calls it once the player's settings
    /// load. ModSettings.xml in the mod folder describes the settings page. With Gears 8 installed,
    /// its values replace settings.xml and changes apply as soon as the player hits Apply. Without
    /// Gears nothing calls this, and the copy of GearsAPI.dll in the mod folder only lets the DLL load.
    /// </summary>
    public sealed class CommonSenseGears : IGearsModApi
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

            if (category.GetSetting("QuipChance") is IGlobalValueSetting<int> quipChance)
            {
                SetQuipChance(quipChance.SettingValue);
                quipChance.OnValueChanged += (_, value) => SetQuipChance(value);
            }

            // Only the host's value counts. Nobody can open the menu on a dedicated server, so it
            // keeps CarAlarmChance from settings.xml.
            if (!GameManager.IsDedicatedServer && category.GetSetting("CarAlarmChance") is IGlobalValueSetting<int> carAlarmChance)
            {
                SetCarAlarmChance(carAlarmChance.SettingValue);
                carAlarmChance.OnValueChanged += (_, value) => SetCarAlarmChance(value);
            }

            // A dedicated server has no keys to bind.
            ShoutActions actions = CommonSenseMod.Actions;
            if (actions != null && category.GetSetting("ShoutKey") is IControlBindingSetting key)
            {
                // Load before handing the action to Gears, which remembers its binding for Cancel.
                actions.LoadSavedBinding();
                key.PlayerAction = actions.Shout;
                key.OnSettingApplied += _ => actions.SaveBinding();
            }
        }

        public void OnWorldSettingsLoaded(IModWorldSettings worldSettings)
        {
        }

        private static void SetQuipChance(int percent)
        {
            if (TryParsePercent(percent, out float chance))
            {
                CommonSenseMod.QuipChance = chance;
            }
        }

        private static void SetCarAlarmChance(int percent)
        {
            if (TryParsePercent(percent, out float chance))
            {
                CarAlarms.Chance = chance;
            }
        }

        // Gears shows chances as a whole percentage.
        private static bool TryParsePercent(int percent, out float chance)
        {
            bool valid = percent >= 0 && percent <= 100;
            chance = valid ? percent / 100f : 0f;
            return valid;
        }
    }
}
