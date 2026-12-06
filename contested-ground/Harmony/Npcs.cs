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
        /// A spot on the ground between <paramref name="minRange"/> and <paramref name="maxRange"/>
        /// meters from <paramref name="center"/>, in a loaded chunk. Tries the game's mob spawn
        /// check first, then plain terrain height (trader compound floors refuse mob spawns).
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

                // Terrain height, so the fallback never puts NPCs on roofs.
                int y = world.GetTerrainHeight(x, z);
                if (y > 0)
                {
                    position = new Vector3(x + 0.5f, y + 1, z + 0.5f);
                    return true;
                }
            }

            position = Vector3.zero;
            return false;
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
