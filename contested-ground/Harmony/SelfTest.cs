using System;
using System.Collections.Generic;
using System.Linq;

namespace ContestedGround
{
    /// <summary>
    /// "cg selftest": checks that every entity class, item, buff, map marker, and XML-named C#
    /// type the mod relies on actually loaded. A typo in XML otherwise only shows up as a
    /// missing NPC in the middle of a game.
    /// </summary>
    internal static class SelfTest
    {
        internal static void Run()
        {
            List<string> failures = new List<string>();
            int checks = 0;

            void Check(bool ok, string what)
            {
                checks++;
                if (!ok)
                {
                    failures.Add(what);
                }
            }

            List<string> classes = new List<string> { "cgZombieTank", "cgZombieJogger", "cgZombieSpitter", "cgZombieSnatcher" };
            foreach (Faction faction in Factions.All)
            {
                foreach (NpcRole role in Enum.GetValues(typeof(NpcRole)))
                {
                    classes.Add(Npcs.ClassName(faction, role));
                }
            }

            classes.Add(Npcs.ClassName(null, NpcRole.Melee));
            classes.Add(Npcs.ClassName(null, NpcRole.Ranged));
            foreach (string name in classes)
            {
                bool found = EntityClass.list.TryGetValue(EntityClass.FromString(name), out EntityClass ec);
                Check(found, $"entity class {name}");
                if (found)
                {
                    Check(ec.classname != null, $"entity class {name} has no C# class");
                    if (name.StartsWith("cgNpc_"))
                    {
                        Check(ec.classname == typeof(EntityCgNpc), $"entity class {name} isn't EntityCgNpc ({ec.classname?.Name})");
                    }
                }
            }

            foreach (string item in new[] { SpecialZombies.SampleItem, "cgNpcClub", "cgMeleeHandTank", "cgMeleeHandSpitter", "cgMeleeHandSnatcher", "cgProjectileAcid" })
            {
                Check(!ItemClass.GetItem(item).IsEmpty(), $"item {item}");
            }

            foreach (string piece in StarterKit.Armor)
            {
                Check(ItemClass.GetItemClass(piece) is ItemClassArmor, $"starter kit armor {piece}");
            }

            Check(ItemClass.GetItemClass(StarterKit.Gun)?.Actions[0] is ItemActionRanged, $"starter kit gun {StarterKit.Gun}");
            Check(!ItemClass.GetItem(StarterKit.Ammo).IsEmpty(), $"starter kit ammo {StarterKit.Ammo}");

            // A new character's other starting items (Config/entityclasses.xml) and no Duke opening
            // (Config/gameevents.xml).
            bool startingItems = EntityClass.list.TryGetValue(EntityClass.FromString("playerMale"), out EntityClass playerClass)
                && playerClass.Properties.Classes.ContainsKey(EntityClass.PropItemsOnEnterGame);
            Check(startingItems, "playerMale starting items");
            if (startingItems)
            {
                DynamicProperties start = playerClass.Properties.Classes[EntityClass.PropItemsOnEnterGame];
                foreach (string mode in new[] { "GameModeSurvival", "GameModeSurvivalSP", "GameModeSurvivalMP" })
                {
                    string items = start.GetString(mode);
                    Check(items.Contains("medicalBandage=3") && items.Contains("drinkJarBoiledWater=2"), $"starting items in {mode} have 3 bandages and 2 water");
                    Check(!items.Contains("noteDuke01"), $"starting items in {mode} have no Duke note");
                }
            }

            Check(GameEventManager.GameEventSequences.TryGetValue("challenge_group_reward_basics", out GameEventActionSequence basics)
                && !basics.Actions.Any(a => a is GameEvent.SequenceActions.ActionAddQuest), "the Basics challenge reward gives no starter quest");

            foreach (NpcGun gun in NpcGun.All)
            {
                ItemClass gunClass = ItemClass.GetItemClass(gun.Item);
                Check(gunClass?.Actions[0] is ItemActionRanged, $"NPC gun {gun.Item} is a ranged item");
            }

            Check(TurnedBody.Works(), "the player body takes the zombies' animations (TurnedBody)");
            Check(DownedPose.Works(), "the player animator has the clip the downed pose is made from (DownedPose)");

            foreach (BasePrefab prefab in BasePrefab.All)
            {
                Check(PathAbstractions.PrefabsSearchPaths.GetLocation(prefab.Name).Type != PathAbstractions.EAbstractedLocationType.None, $"base prefab {prefab.Name}");
                Check(prefab.Tier >= 1 && prefab.Tier <= 5, $"base prefab {prefab.Name} has tier {prefab.Tier}");
                Check(prefab.Posts.Length > 0 && prefab.Posts.All(p => prefab.Route.Any(w => w.Tower && w.At == p)), $"base prefab {prefab.Name}: every post is a stop on its round");
            }

            Check(Block.GetBlockByName(SupplyChest.BlockName) is BlockCgSupplyChest chest && chest.CompositeData.HasFeature<TEFeatureStorage>(), $"block {SupplyChest.BlockName} is a BlockCgSupplyChest with storage");
            Check(LootContainer.GetLootContainer(SupplyChest.BlockName) != null, $"loot container {SupplyChest.BlockName}");
            Check(Block.GetBlockByName(Kitchen.BlockName) is BlockCgPantry pantry && pantry.CompositeData.HasFeature<TEFeatureStorage>(), $"block {Kitchen.BlockName} is a BlockCgPantry with storage");
            Check(LootContainer.GetLootContainer(Kitchen.BlockName) != null, $"loot container {Kitchen.BlockName}");
            Check(Kitchen.Dishes.Count > 20, $"the cook knows the game's food and drink recipes ({Kitchen.Dishes.Count})");

            // Bandit jobs: the dead drop, the sabotage target, the job note and the strongbox.
            Check(Block.GetBlockByName(DeadDrops.BlockName) is BlockCgDeadDrop, $"block {DeadDrops.BlockName} is a BlockCgDeadDrop");
            Check(Block.GetBlockByName(BanditJobs.GeneratorBlock) != null, $"block {BanditJobs.GeneratorBlock}");
            Check(ItemClass.GetItemClass(BanditJobs.NoteItem)?.Actions[0] is ItemActionCgBanditNote, $"item {BanditJobs.NoteItem} reads as a Bandit job note");
            Check(!ItemClass.GetItem(BanditJobs.StrongboxItem).IsEmpty(), $"item {BanditJobs.StrongboxItem}");
            Check(BanditJobs.Bandits != null, "faction bandits");

            Check(Dialog.DialogList.ContainsKey("cgQuartermaster"), "dialog cgQuartermaster");
            foreach (Faction faction in Factions.All)
            {
                Check(NPCInfo.npcInfoList.ContainsKey("cgQuartermaster_" + faction.Id), $"npc.xml cgQuartermaster_{faction.Id}");
            }

            // The story: scientists' dialogs, the broadcast note and the scientist marker.
            foreach (Faction faction in Factions.All)
            {
                string scientist = "cgScientist_" + faction.Id;
                Check(NPCInfo.npcInfoList.TryGetValue(scientist, out NPCInfo info) && Dialog.DialogList.ContainsKey(info.DialogID ?? ""), $"npc.xml {scientist} with its dialog");
            }

            Check(!ItemClass.GetItem(Story.NoteItem).IsEmpty(), $"item {Story.NoteItem}");
            Check(NavObjectClass.GetNavObjectClass("cg_scientist") != null, "map marker cg_scientist");

            Check(BuffManager.GetBuff(SpecialZombies.SnatchedBuff) != null, $"buff {SpecialZombies.SnatchedBuff}");
            Check(BuffManager.GetBuff("cgBuffSnatchCooldown") != null, "buff cgBuffSnatchCooldown");

            foreach (Faction faction in Factions.All)
            {
                Check(NavObjectClass.GetNavObjectClass("cg_base_" + faction.Id) != null, $"map marker cg_base_{faction.Id}");
            }

            Check(NavObjectClass.GetNavObjectClass("cg_base_fallen") != null, "map marker cg_base_fallen");
            Check(NavObjectClass.GetNavObjectClass("cg_contract") != null, "map marker cg_contract");
            Check(NavObjectClass.GetNavObjectClass(ContractMarkers.AreaClass) != null, $"map marker {ContractMarkers.AreaClass}");
            foreach (TargetMark mark in new[] { TargetMark.Kill, TargetMark.Rescue, TargetMark.Escort })
            {
                Check(NavObjectClass.GetNavObjectClass(ContractMarkers.ClassOf(mark)) != null, $"target marker {ContractMarkers.ClassOf(mark)}");
            }

            // Every contract type has its journal quest, which can't be shared or pay anything itself.
            foreach (ContractType type in System.Enum.GetValues(typeof(ContractType)))
            {
                string id = type == ContractType.None ? ContractJournal.GenericQuest : ContractView.QuestIdOf(type);
                QuestClass quest = QuestClass.GetQuest(id);
                Check(quest != null && !quest.Shareable && quest.Rewards.Count == 0 && quest.Objectives.Count == 0, $"contract quest {id}");
            }
            Check(NavObjectClass.GetNavObjectClass("cg_quartermaster") != null, "map marker cg_quartermaster");

            Check(EAIManager.GetType("CgFactionTarget, ContestedGround") == typeof(EAICgFactionTarget), "AI task CgFactionTarget");
            Check(EAIManager.GetType("CgShoot, ContestedGround") == typeof(EAICgShoot), "AI task CgShoot");
            Check(EAIManager.GetType("CgPatrol, ContestedGround") == typeof(EAICgPatrol), "AI task CgPatrol");
            Check(EAIManager.GetType("CgWatch, ContestedGround") == typeof(EAICgWatch), "AI task CgWatch");
            Check(EAIManager.GetType("CgFollow, ContestedGround") == typeof(EAICgFollow), "AI task CgFollow");
            // Captives walk with CgFollow once a contract lets them go (Escorts.cs).
            foreach (Faction faction in Factions.All)
            {
                string captive = Npcs.ClassName(faction, NpcRole.Captive);
                EntityClass ec = EntityClass.list.TryGetValue(EntityClass.FromString(captive), out EntityClass found) ? found : null;
                Check(ec != null && ec.Properties.GetString("AITask-1") == "CgFollow, ContestedGround", $"{captive} follows with CgFollow");
            }

            // Story contracts: the research data to take and the lab equipment to wreck.
            Check(Block.GetBlockByName(Contracts.DataBlock) is BlockCgResearchData, $"block {Contracts.DataBlock} is a BlockCgResearchData");
            Check(Block.GetBlockByName(Contracts.LabBlock) != null, $"block {Contracts.LabBlock}");
            Check(ReflectionHelpers.GetTypeWithPrefix("EModel", "CgNpc, ContestedGround") == typeof(EModelCgNpc), "model EModelCgNpc");
            Check(ReflectionHelpers.GetTypeWithPrefix("XUiC_", "ContestedGround.CgFactionsWindow, ContestedGround") == typeof(XUiC_CgFactionsWindow), "UI controller CgFactionsWindow");
            Check(ReflectionHelpers.GetTypeWithPrefix("XUiC_", "ContestedGround.CgHud, ContestedGround") == typeof(XUiC_CgHud), "UI controller CgHud");
            Check(ReflectionHelpers.GetTypeWithPrefix("XUiC_", "ContestedGround.CgContractsWindow, ContestedGround") == typeof(XUiC_CgContractsWindow), "UI controller CgContractsWindow");
            Check(ReflectionHelpers.GetTypeWithPrefix("DialogAction", "ContestedGround.Cg, ContestedGround") == typeof(DialogActionCg), "dialog action ContestedGround.Cg");

            // Every armor piece NPCs wear, and every look's face, exists.
            foreach (string piece in NpcLooks.AllPieces())
            {
                Check(ItemClass.GetItemClass(piece) is ItemClassArmor, $"NPC armor {piece}");
            }

            foreach (Faction faction in new List<Faction>(Factions.All) { null })
            {
                for (int id = 0; id < 40; id++)
                {
                    NpcLook look = NpcLooks.For(id, faction, id % 10 == 0 ? NpcRole.Captive : NpcRole.Ranged);
                    Check(Archetype.GetArchetype(look.Body) != null, $"archetype {look.Body}");
                }
            }

            foreach (string faction in new[] { "whiteriver", "duke", "trader", "bandits" })
            {
                Check(FactionManager.Instance.GetFactionByName(faction) != null, $"npc.xml faction {faction}");
            }

            // Config/traders.xml took every trader's hours away, and TraderHours.cs keeps them talking
            // except on the blood moon night.
            foreach (TraderInfo trader in TraderInfo.traderInfoList)
            {
                if (trader == null || trader.IsVendingMachine || trader.PlayerOwned || trader.Rentable)
                {
                    continue;
                }

                Check(!trader.UseOpenHours, $"trader {trader.Id} has no opening hours");
                if (GameManager.Instance.World != null && TraderInfo.TraderHoursPreset != TraderInfo.TraderHourPresets.OnlyClosedOnBM
                    && !TraderHours.ClosedForBloodMoon(GameManager.Instance.World.worldTime))
                {
                    Check(trader.IsOpen && trader.IsTraderActivitiesOpen, $"trader {trader.Id} is open now");
                }
            }

            // The preset code turns on health bars and damage numbers (index 1 is Yes).
            global::SandboxOptions.SandboxOptionPreset preset = global::SandboxOptions.SandboxOptionManager.Current?.GetPreset("Contested Ground");
            Check(preset != null, "sandbox preset Contested Ground");
            if (preset != null)
            {
                Check(preset.PresetValues.TryGetValue(global::SandboxOptions.SandboxOptions.ShowHealthBars, out int bars) && bars == 1, "preset turns health bars on");
                Check(preset.PresetValues.TryGetValue(global::SandboxOptions.SandboxOptions.ShowEnemyDamage, out int damage) && damage == 1, "preset turns damage numbers on");
            }

            // NPC voices: every clip has its sound node, and once any are recorded, every node its
            // clip (generate_voices.py writes both). Clients also need the clip in the game's cache.
            int voiceNodes = 0;
            foreach (string node in Audio.Manager.audioData.Keys)
            {
                if (node.StartsWith(NpcVoices.NodePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    voiceNodes++;
                    Check(NpcVoices.Clips.Count == 0 || NpcVoices.Clips.ContainsKey(node.Substring(NpcVoices.NodePrefix.Length)), $"voice clip for sound {node}");
                }
            }

            Check(voiceNodes > 0, "NPC voice sound nodes");
            foreach (string clip in NpcVoices.Clips.Keys)
            {
                Check(Audio.Manager.audioData.ContainsKey(NpcVoices.NodePrefix + clip), $"sound node {NpcVoices.NodePrefix}{clip}");
                Check(GameManager.IsDedicatedServer || Audio.Manager.audioClipAssetCache.ContainsKey(NpcVoices.ClipPrefix + clip), $"audio clip {NpcVoices.ClipPrefix}{clip}");
            }

            CommandUtil.Out($"NPC voices: {NpcVoices.Clips.Count} clips, {voiceNodes} sound nodes.");
            CommandUtil.Out($"Self test: {checks - failures.Count}/{checks} passed.");
            foreach (string failure in failures)
            {
                CommandUtil.Out("  FAILED: " + failure);
            }
        }
    }
}
