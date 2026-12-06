using GearsAPI.Settings;
using GearsAPI.Settings.Global;
using GearsAPI.Settings.World;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// World settings, with the defaults that apply without Gears. The server and every
    /// client get the same values from Gears.
    /// </summary>
    internal static class Settings
    {
        // Multiplies how often the distant war raids. 0 stops it.
        internal static float WarPace = 1f;
        // Multiplies how often patrols turn up and how many there can be. 0 stops them.
        internal static float Patrols = 1f;
        // Multiplies how often specials spawn at bases during blood moons. 0 stops them.
        internal static float BloodMoonSpecials = 1f;
        // Multiplies how often factions send hunt squads after players Hostile with them. 0 stops them.
        internal static float Hunts = 1f;
        // Whether bases get a concrete wall the first time a player comes near.
        internal static bool FortifyBases = true;
        // Whether bases are open to their enemies and members (see OutpostProtection).
        internal static bool FactionOutposts = true;
    }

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

            IWorldModSettingsCategory factions = worldSettings.GetCategory("Factions");
            Settings.WarPace = Mathf.Clamp(Read(factions, "WarPace", Settings.WarPace), 0f, 2f);
            Settings.Patrols = Mathf.Clamp(Read(factions, "Patrols", Settings.Patrols), 0f, 2f);
            Settings.BloodMoonSpecials = Mathf.Clamp(Read(factions, "BloodMoonSpecials", Settings.BloodMoonSpecials), 0f, 2f);
            Settings.Hunts = Mathf.Clamp(Read(factions, "Hunts", Settings.Hunts), 0f, 2f);
            if (factions?.GetSetting("FortifyBases") is IValueModSetting<string> fortify)
            {
                Settings.FortifyBases = fortify.SettingValue != "Off";
            }

            if (factions?.GetSetting("FactionOutposts") is IValueModSetting<string> outposts)
            {
                Settings.FactionOutposts = outposts.SettingValue != "Off";
            }
        }

        private static float Read(IWorldModSettingsCategory category, string name, float fallback)
        {
            return category?.GetSetting(name) is IValueModSetting<float> setting ? setting.SettingValue : fallback;
        }
    }
}
