using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ContestedGround
{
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
            return Factions.ById(end > 0 ? className.Substring(Prefix.Length, end - Prefix.Length) : null);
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
        /// Whether an entity has left the world: despawned (a sleeper volume puts its sleepers
        /// away and brings them back later), unloaded, or already destroyed. It didn't die, so
        /// IsAlive() still says true, and once destroyed, reading its transform throws.
        /// </summary>
        internal static bool Gone(Entity entity) => entity == null || entity.IsDespawned || entity.markedForUnload || entity.world?.GetEntity(entity.entityId) != entity;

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
                case EntityCgTurned _:
                    return true;
                case EntityCgNpc npc:
                    return own != null && !IsCaptive(npc) && (own.IsRivalOf(npc.Faction) || Cure.AtWar(own, npc.Faction));
                case EntityPlayer player:
                    return own != null && !player.IsIgnoredByAI() && !SpawnGrace.Has(player)
                        && (Standing.ShotOnSight(player, own) || Cure.AtWar(own, Standing.MemberOf(player)) || Ending.Dodging(player, own));
                default:
                    return false;
            }
        }

        /// <summary>
        /// Whether <paramref name="self"/> should attack <paramref name="other"/>: by faction
        /// (<see cref="IsEnemy"/>), or for the turned, every living player and NPC but their own.
        /// </summary>
        internal static bool IsEnemyOf(EntityAlive self, EntityAlive other)
        {
            if (self is EntityCgTurned)
            {
                return other is EntityPlayer player ? !player.IsIgnoredByAI() : other is EntityCgNpc && !(other is EntityCgTurned) && !other.IsIgnoredByAI();
            }

            return IsEnemy((self as EntityCgNpc)?.Faction, other);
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
            return terrain <= 0 ? 0 : StandingHeight(world, x, z, terrain + 1, terrain + 7);
        }

        /// <summary>The same, for feet heights from <paramref name="fromY"/> to <paramref name="toY"/>.</summary>
        internal static int StandingHeight(World world, int x, int z, int fromY, int toY)
        {
            for (int y = Mathf.Max(1, fromY); y <= toY; y++)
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
        /// Whether a cell is empty to walk into: air, or a block nobody bumps into (grass, a rug, a
        /// trash pile). Counters, cabinets and stoves don't block movement by the game's face test,
        /// since they aren't whole cubes, so <see cref="StandingHeight"/> passes their cells; an NPC
        /// sent into one climbs on top.
        /// </summary>
        internal static bool Clear(World world, Vector3i pos)
        {
            BlockValue block = world.GetBlock(pos);
            return block.isair || !block.Block.IsCollideMovement;
        }

        /// <summary>Whether there's room to stand with feet at this position.</summary>
        internal static bool CanStand(Vector3 feet)
        {
            World world = GameManager.Instance.World;
            int x = Mathf.FloorToInt(feet.x), y = Mathf.FloorToInt(feet.y), z = Mathf.FloorToInt(feet.z);
            return StandingHeight(world, x, z, y, y) == y;
        }

        /// <summary>
        /// A spot next to <paramref name="spot"/>, moved by <paramref name="offset"/> onto
        /// whatever floor is there within a block, or the spot itself if there's none
        /// (the offset might be over a pit or inside a wall).
        /// </summary>
        internal static Vector3 Beside(Vector3 spot, Vector3 offset)
        {
            Vector3 p = spot + offset;
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z), y = Mathf.FloorToInt(spot.y);
            int height = StandingHeight(GameManager.Instance.World, x, z, y - 1, y + 1);
            return height > 0 ? new Vector3(p.x, height, p.z) : spot;
        }

        /// <summary>
        /// A spot on a base's ground floor between <paramref name="minRange"/> and
        /// <paramref name="maxRange"/> meters from its middle, in a loaded chunk. Keeps NPCs off
        /// roofs and out of pits, which the plain terrain search can't tell apart from the yard.
        /// </summary>
        internal static bool FindFloor(FactionBase b, float minRange, float maxRange, out Vector3 position)
        {
            World world = GameManager.Instance.World;
            Vector3 center = b.Center;
            for (int i = 0; i < 30; i++)
            {
                Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(minRange, maxRange);
                int x = Mathf.FloorToInt(center.x + offset.x);
                int z = Mathf.FloorToInt(center.z + offset.y);
                // Inside the fort itself: a long, narrow one doesn't fill the circle.
                int y = b.InCompound(new Vector3(x + 0.5f, 0f, z + 0.5f)) && world.IsChunkAreaLoaded(x, 0, z) ? StandingHeight(world, x, z, b.GroundY - 2, b.GroundY + 2) : 0;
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
        /// A spot on the ground between <paramref name="minRange"/> and <paramref name="maxRange"/>
        /// meters from <paramref name="center"/>, in a loaded chunk. Tries the game's mob spawn
        /// check first, then <see cref="StandingHeight"/> (some floors refuse mob spawns).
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
        /// A spot in the open in front of a base's gate, <paramref name="minRange"/> to
        /// <paramref name="maxRange"/> meters out and up to <paramref name="spread"/> degrees to either
        /// side, in a loaded chunk and at least <paramref name="playerRange"/> meters from any player.
        /// The game's mob spawn check isn't used: it refuses any spot with grass on it. With
        /// <paramref name="maxRise"/>, no further than that above or below the fort's ground floor.
        /// </summary>
        internal static bool FindBeforeGate(FactionBase b, float minRange, float maxRange, float spread, int playerRange, out Vector3 position, float maxRise = float.MaxValue)
        {
            World world = GameManager.Instance.World;
            if (b.TryGetGate(out Vector3 gate, out Vector3 outward))
            {
                for (int i = 0; i < 40; i++)
                {
                    Vector3 spot = gate + Quaternion.Euler(0f, Random.Range(-spread, spread), 0f) * outward * Random.Range(minRange, maxRange);
                    int x = Mathf.FloorToInt(spot.x);
                    int z = Mathf.FloorToInt(spot.z);
                    int y = world.IsChunkAreaLoaded(x, 0, z) ? StandingHeight(world, x, z) : 0;
                    // Nothing overhead but a plant's top: not in the house across the road, nor under water.
                    if (y > 0 && Mathf.Abs(y - b.GroundY) <= maxRise && world.GetHeight(x, z) <= y + 1 && !world.IsWater(x, y, z))
                    {
                        position = new Vector3(x + 0.5f, y, z + 0.5f);
                        if (world.isPositionFarFromPlayers(position, playerRange))
                        {
                            return true;
                        }
                    }
                }
            }

            position = Vector3.zero;
            return false;
        }

        /// <summary>
        /// "Talk to the trader" quest steps take the first NPC with NPC info within 50 m as the
        /// trader. Our NPCs standing nearer than the trader broke the starter quest, so the same
        /// search only takes traders.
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
                    if (entity is EntityTrader npc && npc.NPCInfo != null)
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
                    case "CgWatch, ContestedGround":
                        __result = typeof(EAICgWatch);
                        return false;
                    case "CgFollow, ContestedGround":
                        __result = typeof(EAICgFollow);
                        return false;
                    case "CgBandage, ContestedGround":
                        __result = typeof(EAICgBandage);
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
