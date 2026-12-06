using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>NPC roles. Each faction has one entity class per role (Config/entityclasses.xml).</summary>
    internal enum NpcRole
    {
        Melee,
        Ranged,
        // A tougher target for assassination contracts.
        Officer,
        // A prisoner for rescue contracts. Doesn't fight.
        Captive,
        // A rifleman on a fort's corner pillar. Shoots from there and never walks off.
        Sentry,
    }

    /// <summary>Who's who among the NPCs, and spawning them. Server only unless noted.</summary>
    internal static class Npcs
    {
        private const string Prefix = "cgNpc_";
        internal const string NeutralId = "neutral";

        internal static string ClassName(Faction faction, NpcRole role) => Prefix + (faction?.Id ?? NeutralId) + "_" + role.ToString().ToLowerInvariant();

        /// <summary>Faction from a class name like cgNpc_whiteriver_ranged. Null for neutral or non-NPCs.</summary>
        internal static Faction FactionFromClassName(string className)
        {
            if (className == null || !className.StartsWith(Prefix))
            {
                return null;
            }

            int end = className.IndexOf('_', Prefix.Length);
            return Factions.Find(end > 0 ? className.Substring(Prefix.Length, end - Prefix.Length) : null);
        }

        /// <summary>Role from a class name like cgNpc_whiteriver_ranged. Melee if it doesn't say.</summary>
        internal static NpcRole RoleFromClassName(string className)
        {
            int end = className?.LastIndexOf('_') ?? -1;
            return end >= 0 && System.Enum.TryParse(className.Substring(end + 1), true, out NpcRole role) ? role : NpcRole.Melee;
        }

        /// <summary>The faction of one of our NPCs, or null for neutral NPCs and anything else.</summary>
        internal static Faction FactionOf(Entity entity) => (entity as EntityCgNpc)?.Faction;

        internal static bool IsCaptive(Entity entity) => entity is EntityCgNpc npc && npc.Role == NpcRole.Captive;

        /// <summary>
        /// Whether an NPC of faction <paramref name="own"/> (null for neutral) should attack
        /// <paramref name="other"/>. Runs where the AI runs: the server.
        /// </summary>
        internal static bool IsEnemy(Faction own, EntityAlive other)
        {
            switch (other)
            {
                case EntityZombie _:
                case EntityEnemyAnimal _:
                    return true;
                case EntityCgNpc npc:
                    return own != null && !IsCaptive(npc) && own.IsRivalOf(npc.Faction);
                case EntityPlayer player:
                    if (own == null || player.IsIgnoredByAI())
                    {
                        return false;
                    }

                    return Standing.RankWith(player, own) == Rank.Hostile || own.IsRivalOf(Standing.MemberOf(player));
                default:
                    return false;
            }
        }

        /// <summary>Spawns an NPC at a position. Returns null if the class doesn't exist.</summary>
        internal static EntityCgNpc Spawn(Faction faction, NpcRole role, Vector3 position)
        {
            int classId = EntityClass.FromString(ClassName(faction, role));
            if (!EntityClass.list.ContainsKey(classId))
            {
                Debug.LogWarning($"[ContestedGround] Missing NPC class {ClassName(faction, role)}");
                return null;
            }

            EntityCgNpc npc = EntityFactory.CreateEntity(classId, position, new Vector3(0f, Random.Range(0f, 360f), 0f)) as EntityCgNpc;
            if (npc == null)
            {
                return null;
            }

            // Dynamic: never saved with the chunk. NpcSpawner despawns them when no player is near.
            npc.SetSpawnerSource(EnumSpawnerSource.Dynamic);
            GameManager.Instance.World.SpawnEntityInWorld(npc);
            return npc;
        }

        /// <summary>
        /// Feet height of the lowest spot at x, z with room to stand: two free blocks over a
        /// solid one, searching up from the terrain. Plain terrain height is under any floor
        /// built over it, so NPCs put there ended up sunk into it. Starting low keeps them off
        /// roofs. 0 if there's nowhere to stand within a few blocks.
        /// </summary>
        internal static int StandingHeight(World world, int x, int z)
        {
            int terrain = world.GetTerrainHeight(x, z);
            if (terrain <= 0)
            {
                return 0;
            }

            for (int y = terrain + 1; y < terrain + 8; y++)
            {
                if (!Blocked(world, x, y, z) && !Blocked(world, x, y + 1, z) && Blocked(world, x, y - 1, z))
                {
                    return y;
                }
            }

            return 0;
        }

        private static bool Blocked(World world, int x, int y, int z)
        {
            Vector3i pos = new Vector3i(x, y, z);
            BlockValue block = world.GetBlock(pos);
            return block.Block.IsMovementBlocked(world, pos, block, BlockFace.None);
        }

        /// <summary>
        /// A spot on the ground between <paramref name="minRange"/> and <paramref name="maxRange"/>
        /// meters from <paramref name="center"/>, in a loaded chunk. Tries the game's mob spawn
        /// check first, then <see cref="StandingHeight"/> (trader compound floors refuse mob spawns).
        /// </summary>
        internal static bool FindGround(Vector3 center, float minRange, float maxRange, out Vector3 position)
        {
            World world = GameManager.Instance.World;
            if (world.GetRandomSpawnPositionMinMaxToPosition(center, (int)minRange, (int)maxRange, 0, false, out position))
            {
                return true;
            }

            for (int i = 0; i < 20; i++)
            {
                Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(minRange, maxRange);
                int x = Mathf.FloorToInt(center.x + offset.x);
                int z = Mathf.FloorToInt(center.z + offset.y);
                if (!world.IsChunkAreaLoaded(x, 0, z))
                {
                    continue;
                }

                int y = StandingHeight(world, x, z);
                if (y > 0)
                {
                    position = new Vector3(x + 0.5f, y, z + 0.5f);
                    return true;
                }
            }

            position = Vector3.zero;
            return false;
        }

        /// <summary>
        /// "Talk to the trader" quest steps take the first NPC within 50 m as the trader and read
        /// its trader info. Our NPCs have none, so one standing nearer than the trader threw and
        /// broke the starter quest. Same search, skipping NPCs without trader info, and traders
        /// who won't talk to this player (their base fell or is Hostile with them). With none
        /// left, the step takes any trader, so a new player near a Bandit base isn't stuck.
        /// </summary>
        [HarmonyPatch(typeof(ObjectiveInteractWithNPC), nameof(ObjectiveInteractWithNPC.AddHooks))]
        private static class TraderOnlyQuestGiver
        {
            private static bool Prefix(ObjectiveInteractWithNPC __instance)
            {
                QuestEventManager.Current.NPCInteract += __instance.Current_NPCInteract;
                if (!__instance.useClosest)
                {
                    return false;
                }

                Quest quest = __instance.OwnerQuest;
                foreach (Entity entity in GameManager.Instance.World.GetEntitiesInBounds(null, new Bounds(quest.Position, new Vector3(50f, 50f, 50f))))
                {
                    if (entity is EntityNPC npc && npc.NPCInfo != null && !Traders.WontDeal(GameManager.Instance.World.GetPrimaryPlayer(), npc))
                    {
                        quest.SetPositionData(Quest.PositionDataTypes.QuestGiver, npc.position);
                        quest.QuestGiverID = npc.entityId;
                        quest.QuestFaction = npc.NPCInfo.QuestFaction;
                        quest.RallyMarkerActivated = true;
                        quest.HandleMapObject(Quest.PositionDataTypes.QuestGiver, __instance.NavObjectName);
                        break;
                    }
                }

                return false;
            }
        }

        /// <summary>
        /// A "talk to the trader" step stays bound to the trader it picked. If that trader's base
        /// has since fallen or gone Hostile to the player, the trader won't talk, so another
        /// trader counts instead.
        /// </summary>
        [HarmonyPatch(typeof(ObjectiveInteractWithNPC), nameof(ObjectiveInteractWithNPC.Current_NPCInteract))]
        private static class RefusedQuestGiver
        {
            private static void Prefix(ObjectiveInteractWithNPC __instance, EntityNPC npc)
            {
                Quest quest = __instance.OwnerQuest;
                if (quest == null || quest.QuestGiverID == -1 || npc?.NPCInfo == null || quest.CheckIsQuestGiver(npc.entityId))
                {
                    return;
                }

                if (quest.GetPositionData(out Vector3 giver, Quest.PositionDataTypes.QuestGiver) && Traders.WontDealAt(GameManager.Instance.World.GetPrimaryPlayer(), giver))
                {
                    quest.QuestGiverID = -1;
                }
            }
        }

        /// <summary>
        /// The game looks up AI task classes it doesn't know with Type.GetType and logs a warning
        /// each time an NPC spawns. Answer for ours directly.
        /// </summary>
        [HarmonyPatch(typeof(EAIManager), nameof(EAIManager.GetType), typeof(string))]
        private static class FastTaskLookup
        {
            private static bool Prefix(string _className, ref System.Type __result)
            {
                switch (_className)
                {
                    case "CgFactionTarget, ContestedGround":
                        __result = typeof(EAICgFactionTarget);
                        return false;
                    case "CgShoot, ContestedGround":
                        __result = typeof(EAICgShoot);
                        return false;
                    case "CgPatrol, ContestedGround":
                        __result = typeof(EAICgPatrol);
                        return false;
                    case "CgChase, ContestedGround":
                        __result = typeof(EAICgChase);
                        return false;
                    default:
                        return true;
                }
            }
        }

        /// <summary>
        /// Vanilla zombies and animals list EntityBandit among the classes they hunt. Wherever
        /// one of their AI tasks does, add our NPCs with the same settings, so they fight our
        /// NPCs the way they would fight bandits. This works for every zombie, including other
        /// mods' variants, without rewriting their AI lists.
        /// </summary>
        [HarmonyPatch]
        private static class HuntNpcsLikeBandits
        {
            [HarmonyPostfix]
            [HarmonyPatch(typeof(EAISetNearestEntityAsTarget), nameof(EAISetNearestEntityAsTarget.SetData))]
            private static void Nearest(EAISetNearestEntityAsTarget __instance) => AddNpcs(__instance.targetClasses, c => c.type, (c, t) => { c.type = t; return c; });

            [HarmonyPostfix]
            [HarmonyPatch(typeof(EAIApproachAndAttackTarget), nameof(EAIApproachAndAttackTarget.SetData))]
            private static void Approach(EAIApproachAndAttackTarget __instance) => AddNpcs(__instance.targetClasses, c => c.type, (c, t) => { c.type = t; return c; });

            [HarmonyPostfix]
            [HarmonyPatch(typeof(EAISetAsTargetIfHurt), nameof(EAISetAsTargetIfHurt.SetData))]
            private static void Hurt(EAISetAsTargetIfHurt __instance) => AddNpcs(__instance.targetClasses, c => c.type, (c, t) => { c.type = t; return c; });

            private static void AddNpcs<T>(List<T> classes, System.Func<T, System.Type> typeOf, System.Func<T, System.Type, T> withType)
            {
                if (classes == null)
                {
                    return;
                }

                for (int i = classes.Count - 1; i >= 0; i--)
                {
                    if (typeOf(classes[i]) == typeof(EntityBandit))
                    {
                        classes.Insert(i + 1, withType(classes[i], typeof(EntityCgNpc)));
                    }
                }
            }
        }
    }
}
