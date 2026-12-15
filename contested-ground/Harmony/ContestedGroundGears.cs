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
        // Bandages each NPC carries (NpcBandage.cs). 0 stops them bandaging.
        internal static int NpcBandages = 3;
        // NPCs bandage below this share of their health,
        internal static float NpcBandageBelow = 0.7f;
        // once they've had no target and taken no damage for this many seconds,
        internal static float NpcBandageQuiet = 20f;
        // and each bandage gives back this share of their health.
        internal static float NpcBandageHeal = 0.3f;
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
            Settings.NpcBandages = Mathf.Clamp(Mathf.RoundToInt(Read(combat, "NpcBandages", Settings.NpcBandages)), 0, 10);
            Settings.NpcBandageBelow = Mathf.Clamp(Read(combat, "NpcBandageBelow", Settings.NpcBandageBelow), 0.1f, 1f);
            Settings.NpcBandageQuiet = Mathf.Clamp(Read(combat, "NpcBandageQuiet", Settings.NpcBandageQuiet), 5f, 120f);
            Settings.NpcBandageHeal = Mathf.Clamp(Read(combat, "NpcBandageHeal", Settings.NpcBandageHeal), 0.05f, 1f);
            Downed.Set(
                Read(combat, "PlayerBleedOut", Downed.PlayerBleedOut),
                Read(combat, "NpcBleedOut", Downed.NpcBleedOut),
                Read(combat, "PickUpTime", Downed.PickUpSeconds),
                Read(combat, "SelfReviveTime", Downed.SelfReviveSeconds));

            IWorldModSettingsCategory factions = worldSettings.GetCategory("Factions");
            Settings.WarPace = Mathf.Clamp(Read(factions, "WarPace", Settings.WarPace), 0f, 2f);
            Settings.Patrols = Mathf.Clamp(Read(factions, "Patrols", Settings.Patrols), 0f, 2f);
            Settings.BloodMoonSpecials = Mathf.Clamp(Read(factions, "BloodMoonSpecials", Settings.BloodMoonSpecials), 0f, 2f);
            Settings.Hunts = Mathf.Clamp(Read(factions, "Hunts", Settings.Hunts), 0f, 2f);
        }

        private static float Read(IWorldModSettingsCategory category, string name, float fallback)
        {
            return category?.GetSetting(name) is IValueModSetting<float> setting ? setting.SettingValue : fallback;
        }
    }
}
