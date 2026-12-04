using GearsAPI.Settings;
using GearsAPI.Settings.Global;
using GearsAPI.Settings.World;

namespace ContestedGround
{
    /// <summary>
    /// Gears finds this class by scanning the mod's DLL. ModSettings.xml in the mod folder
    /// describes the settings, which are world settings: they're picked on the New Game or
    /// Continue Game screen, saved with the world, and sent from the server to each client
    /// that joins. Gears calls OnWorldSettingsLoaded when a world starts or a client joins.
    /// Without Gears nothing calls this, the defaults apply, and the copy of GearsAPI.dll in
    /// the mod folder only lets the DLL load.
    /// </summary>
    public sealed class ContestedGroundGears : IGearsModApi
    {
        public void InitMod(IGearsMod modInstance)
        {
        }

        public void OnGlobalSettingsLoaded(IModGlobalSettings modSettings)
        {
        }

        public void OnWorldSettingsLoaded(IModWorldSettings worldSettings)
        {
            IWorldModSettingsCategory combat = worldSettings.GetCategory("Combat");
            CombatDamage.Set(
                Read(combat, "HeadshotDamage", CombatDamage.Headshot),
                Read(combat, "BodyDamage", CombatDamage.Body));
        }

        private static float Read(IWorldModSettingsCategory category, string name, float fallback)
        {
            return category?.GetSetting(name) is IValueModSetting<float> setting ? setting.SettingValue : fallback;
        }
    }
}
