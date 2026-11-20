using GearsAPI.Settings;
using GearsAPI.Settings.Global;
using GearsAPI.Settings.World;

namespace Lean
{
    /// <summary>
    /// Gears finds this class by scanning the mod's DLL and calls it once the player's settings
    /// load. ModSettings.xml in the mod folder describes the settings page. With Gears installed,
    /// its values replace settings.xml and changes apply as soon as the player hits Apply. Without
    /// Gears nothing calls this, and the copy of GearsAPI.dll in the mod folder only lets the DLL load.
    /// </summary>
    public sealed class LeanGears : IGearsModApi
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

            if (category.GetSetting("ToggleMode") is IGlobalValueSetting<string> toggle)
            {
                SetToggleMode(toggle.SettingValue);
                toggle.OnValueChanged += (_, value) => SetToggleMode(value);
            }

            // A dedicated server has no keys to bind.
            LeanActions actions = LeanMod.Actions;
            if (actions == null)
            {
                return;
            }

            // Load before handing the actions to Gears, which remembers their bindings for Cancel.
            actions.LoadSavedBindings();
            if (category.GetSetting("LeanLeftKey") is IControlBindingSetting left)
            {
                left.PlayerAction = actions.Left;
                left.OnSettingApplied += _ => actions.SaveBindings();
            }

            if (category.GetSetting("LeanRightKey") is IControlBindingSetting right)
            {
                right.PlayerAction = actions.Right;
                right.OnSettingApplied += _ => actions.SaveBindings();
            }
        }

        public void OnWorldSettingsLoaded(IModWorldSettings worldSettings)
        {
        }

        private static void SetToggleMode(string value)
        {
            LeanMod.ToggleMode = value == "On";
        }
    }
}
