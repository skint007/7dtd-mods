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

        // The story (Research.cs, Story.cs, Samples.cs).
        // Game days an NPC faction takes to finish its cure research on its own, blood moon jumps included.
        internal static float RivalResearchDays = 60f;
        // Research every NPC faction gets when a blood moon ends.
        internal static float BloodMoonResearch = 6f;
        // Share of what players brought a faction since the last blood moon that it gets again when one ends.
        internal static float BloodMoonPlayerBonus = 0.5f;
        // Research each mutant sample handed to a quartermaster adds.
        internal static float SampleResearch = 1f;
        // Chance a special killed outside a blood moon drops its sample.
        internal static float OffNightSampleChance = 0.1f;
        // Real minutes after a player first spawns before the lab's broadcast reaches them.
        internal static float BroadcastMinutes = 3f;
        // Story contracts (StoryContracts.cs). Research a rescued scientist adds (a player
        // faction's first rescue brings it its scientist instead),
        internal static float ScientistRescueResearch = 5f;
        // a researcher brought to their faction's scientist adds,
        internal static float ResearcherResearch = 8f;
        // a theft takes from the rival and gives the faction that asked,
        internal static float StealResearch = 5f;
        // and a wrecked lab takes from the rival.
        internal static float LabSabotageResearch = 5f;
        // Research data or equipment from a story POI adds.
        internal static float RecoverDataResearch = 6f;
        // Multiplies how often specials breed at ground zero while players are inside (StoryPois.cs). 0 stops them.
        internal static float GroundZeroSpecials = 1f;
        // Making the cure (Cure.cs): the night's blood moon horde as a multiple of vanilla's,
        internal static float CureHorde = 2f;
        // specials at the scientist's base as a multiple of a blood moon's,
        internal static float CureSpecials = 3f;
        // and how many raiders rival factions send at it, as a multiple. 0 sends none.
        internal static float CureRaids = 1f;
        // After the cure (Ending.cs): how much smaller each blood moon's horde and specials get
        // as the cloud thins,
        internal static float CloudThinning = 0.2f;
        // and how small they get at most: the horde,
        internal static float ThinnedHordeFloor = 0.4f;
        // and the specials (0: none in the end).
        internal static float ThinnedSpecialsFloor = 0f;
        // The Bandits' ending: how much bigger each blood moon gets, up to BanditHardMax.
        internal static float BanditHardening = 0.15f;
        internal static float BanditHardMax = 2f;
        // Whiteriver's ending: the share of wandering hordes that don't come, and how many
        // road patrols there are as a multiple. 0 stops them.
        internal static float FewerHordes = 0.5f;
        internal static float RoadPatrols = 1f;
        // The Duke's ending: dukes its checkpoints ask as a toll.
        internal static int Toll = 50;
        // and how many guards stand at each checkpoint.
        internal static int CheckpointGuards = 3;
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

            IWorldModSettingsCategory story = worldSettings.GetCategory("Story");
            Settings.RivalResearchDays = Mathf.Clamp(Read(story, "RivalResearchDays", Settings.RivalResearchDays), 10f, 200f);
            Settings.BloodMoonResearch = Mathf.Clamp(Read(story, "BloodMoonResearch", Settings.BloodMoonResearch), 0f, 20f);
            Settings.BloodMoonPlayerBonus = Mathf.Clamp(Read(story, "BloodMoonPlayerBonus", Settings.BloodMoonPlayerBonus), 0f, 2f);
            Settings.SampleResearch = Mathf.Clamp(Read(story, "SampleResearch", Settings.SampleResearch), 0f, 5f);
            Settings.OffNightSampleChance = Mathf.Clamp(Read(story, "OffNightSampleChance", Settings.OffNightSampleChance), 0f, 1f);
            Settings.BroadcastMinutes = Mathf.Clamp(Read(story, "BroadcastMinutes", Settings.BroadcastMinutes), 0f, 30f);
            Settings.ScientistRescueResearch = Mathf.Clamp(Read(story, "ScientistRescueResearch", Settings.ScientistRescueResearch), 0f, 20f);
            Settings.ResearcherResearch = Mathf.Clamp(Read(story, "ResearcherResearch", Settings.ResearcherResearch), 0f, 20f);
            Settings.StealResearch = Mathf.Clamp(Read(story, "StealResearch", Settings.StealResearch), 0f, 20f);
            Settings.LabSabotageResearch = Mathf.Clamp(Read(story, "LabSabotageResearch", Settings.LabSabotageResearch), 0f, 20f);
            Settings.RecoverDataResearch = Mathf.Clamp(Read(story, "RecoverDataResearch", Settings.RecoverDataResearch), 0f, 20f);
            Settings.GroundZeroSpecials = Mathf.Clamp(Read(story, "GroundZeroSpecials", Settings.GroundZeroSpecials), 0f, 2f);
            Settings.CureHorde = Mathf.Clamp(Read(story, "CureHorde", Settings.CureHorde), 1f, 4f);
            Settings.CureSpecials = Mathf.Clamp(Read(story, "CureSpecials", Settings.CureSpecials), 1f, 5f);
            Settings.CureRaids = Mathf.Clamp(Read(story, "CureRaids", Settings.CureRaids), 0f, 3f);
            Settings.CloudThinning = Mathf.Clamp(Read(story, "CloudThinning", Settings.CloudThinning), 0f, 1f);
            Settings.ThinnedHordeFloor = Mathf.Clamp(Read(story, "ThinnedHordeFloor", Settings.ThinnedHordeFloor), 0f, 1f);
            Settings.ThinnedSpecialsFloor = Mathf.Clamp(Read(story, "ThinnedSpecialsFloor", Settings.ThinnedSpecialsFloor), 0f, 1f);
            Settings.BanditHardening = Mathf.Clamp(Read(story, "BanditHardening", Settings.BanditHardening), 0f, 1f);
            Settings.BanditHardMax = Mathf.Clamp(Read(story, "BanditHardMax", Settings.BanditHardMax), 1f, 4f);
            Settings.FewerHordes = Mathf.Clamp(Read(story, "FewerHordes", Settings.FewerHordes), 0f, 1f);
            Settings.RoadPatrols = Mathf.Clamp(Read(story, "RoadPatrols", Settings.RoadPatrols), 0f, 2f);
            Settings.Toll = Mathf.Clamp(Mathf.RoundToInt(Read(story, "Toll", Settings.Toll)), 0, 1000);
            Settings.CheckpointGuards = Mathf.Clamp(Mathf.RoundToInt(Read(story, "CheckpointGuards", Settings.CheckpointGuards)), 1, 6);
        }

        private static float Read(IWorldModSettingsCategory category, string name, float fallback)
        {
            return category?.GetSetting(name) is IValueModSetting<float> setting ? setting.SettingValue : fallback;
        }
    }
}
