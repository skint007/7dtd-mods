using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Special zombies during blood moons. Server only.
    ///
    /// While a blood moon lasts, each live faction base draws specials: they spawn out of
    /// sight and head for the base. A special inside a base drains its strength until it's
    /// killed. Specials are spawned here rather than by the vanilla horde, which would keep
    /// steering them at players. Joggers also join the vanilla horde (Config/entitygroups.xml).
    ///
    /// Snatchers: their hit gives the player the cgBuffSnatched buff. While a player has it,
    /// the snatcher runs away from the player's friends, and <see cref="SnatchDrag"/> on the
    /// player's own machine drags them along.
    /// </summary>
    internal static class SpecialZombies
    {
        internal const string SnatchedBuff = "cgBuffSnatched";
        internal const string SampleItem = "cgMutantSample";

        private static readonly (string cls, string name, float weight, float drain)[] kinds =
        {
            ("cgZombieTank", "Tank", 0.15f, 3f),
            ("cgZombieJogger", "Jogger", 0.35f, 1f),
            ("cgZombieSpitter", "Spitter", 0.25f, 2f),
            ("cgZombieSnatcher", "Snatcher", 0.25f, 1f),
        };

        private const float UpdateSeconds = 4f;
        private const float SnatchSeconds = 0.5f;
        private const float SampleLifetime = 300f;
        private const int MaxPerBase = 3;
        private const float MinWaveSeconds = 40f;
        private const float MaxWaveSeconds = 80f;

        // Base id -> when it gets its next special.
        private static readonly Dictionary<int, float> nextWave = new Dictionary<int, float>();
        // Special entity id -> base id it's heading for.
        private static readonly Dictionary<int, int> targets = new Dictionary<int, int>();
        private static float nextUpdate;
        private static float nextSnatchUpdate;
        // Snatcher entity id -> when it may pick a target again.
        private static readonly Dictionary<int, float> fleeing = new Dictionary<int, float>();
        // Specials that were out on a blood moon, ours and the vanilla horde's. Vanilla clears
        // IsBloodMoon on survivors at dawn, and these still drop their sample.
        private static readonly HashSet<int> bloodMoonBorn = new HashSet<int>();

        internal static bool IsSpecial(Entity entity) => entity is EntityZombie && KindOf(entity) >= 0;

        internal static string NameOf(Entity entity)
        {
            int kind = KindOf(entity);
            return kind >= 0 ? kinds[kind].name : "zombie";
        }

        private static int KindOf(Entity entity)
        {
            string cls = EntityClass.list[entity.entityClass].entityClassName;
            for (int i = 0; i < kinds.Length; i++)
            {
                if (kinds[i].cls == cls)
                {
                    return i;
                }
            }

            return cls == "zombieScreamer" ? -2 : -1;
        }

        internal static void NightStarted()
        {
            nextWave.Clear();
            float now = Time.time;
            foreach (FactionBase b in FactionServer.Territory.Bases)
            {
                nextWave[b.Id] = now + Random.Range(10f, 30f);
            }
        }

        internal static void NightEnded()
        {
            targets.Clear();
            nextWave.Clear();
        }

        internal static void Clear()
        {
            NightEnded();
            fleeing.Clear();
            bloodMoonBorn.Clear();
        }

        internal static void Update()
        {
            float now = Time.time;
            if (now >= nextSnatchUpdate)
            {
                nextSnatchUpdate = now + SnatchSeconds;
                UpdateSnatchers(GameManager.Instance.World, now);
            }

            if (now < nextUpdate)
            {
                return;
            }

            nextUpdate = now + UpdateSeconds;
            World world = GameManager.Instance.World;
            foreach (int id in targets.Keys.ToList())
            {
                if (!(world.GetEntity(id) is EntityAlive alive) || alive.IsDead())
                {
                    targets.Remove(id);
                }
            }

            bloodMoonBorn.RemoveWhere(id => !(world.GetEntity(id) is EntityAlive alive) || alive.IsDead());
            if (BloodMoon.Active)
            {
                SpawnWaves(now);
                DrainBases(world);
            }
        }

        private static void SpawnWaves(float now)
        {
            // Off with enemy spawning, like vanilla's blood moon waves.
            if (!GameStats.GetBool(EnumGameStats.IsSpawnEnemies))
            {
                return;
            }

            foreach (FactionBase b in FactionServer.Territory.Bases)
            {
                if (!b.Live || b.Owner == null || Settings.BloodMoonSpecials <= 0f)
                {
                    continue;
                }

                if (!nextWave.TryGetValue(b.Id, out float due))
                {
                    nextWave[b.Id] = due = now + WaveDelay();
                }

                float scale = Research.Race.SpecialScale(b);
                if (scale <= 0f || now < due || targets.Count(t => t.Value == b.Id) >= Mathf.Max(1, Mathf.RoundToInt(MaxPerBase * scale)))
                {
                    continue;
                }

                nextWave[b.Id] = now + WaveDelay() / scale;
                Spawn(PickKind(), b);
            }
        }

        private static float WaveDelay() => Random.Range(MinWaveSeconds, MaxWaveSeconds) / Mathf.Max(0.1f, Settings.BloodMoonSpecials);

        private static int PickKind()
        {
            float roll = Random.value * kinds.Sum(k => k.weight);
            for (int i = 0; i < kinds.Length; i++)
            {
                roll -= kinds[i].weight;
                if (roll <= 0f)
                {
                    return i;
                }
            }

            return 0;
        }

        /// <summary>Spawns a special heading for a base. Returns it, or null if there was nowhere to put it.</summary>
        internal static EntityAlive Spawn(int kind, FactionBase target)
        {
            World world = GameManager.Instance.World;
            if (!world.GetRandomSpawnPositionMinMaxToPosition(target.Center, 40, 60, 20, false, out Vector3 pos) &&
                !Npcs.FindGround(target.Center, 40f, 60f, out pos))
            {
                return null;
            }

            if (!(EntityFactory.CreateEntity(EntityClass.FromString(kinds[kind].cls), pos) is EntityAlive zombie))
            {
                return null;
            }

            zombie.SetSpawnerSource(EnumSpawnerSource.Dynamic);
            world.SpawnEntityInWorld(zombie);
            zombie.IsBloodMoon = true;
            zombie.bIsChunkObserver = true;
            if (BloodMoon.Active)
            {
                bloodMoonBorn.Add(zombie.entityId);
            }
            zombie.SetInvestigatePosition(target.Center, 6000, isAlert: true);
            targets[zombie.entityId] = target.Id;
            return zombie;
        }

        internal static int KindIndex(string name)
        {
            for (int i = 0; i < kinds.Length; i++)
            {
                if (kinds[i].name.ToLowerInvariant().StartsWith(name.ToLowerInvariant()))
                {
                    return i;
                }
            }

            return -1;
        }

        // Keep specials heading for their base, and drain it while they're inside.
        private static void DrainBases(World world)
        {
            foreach (KeyValuePair<int, int> entry in targets)
            {
                if (!(world.GetEntity(entry.Key) is EntityAlive zombie))
                {
                    continue;
                }

                FactionBase b = FactionServer.Territory.Find(entry.Value);
                if (b?.Owner == null)
                {
                    continue;
                }

                // The game can hand back a lesser zombie for a special (the Max Enemy Type
                // setting), which drains nothing.
                // Inside the compound itself: the fort's walls stand a little outside it.
                int kind = KindOf(zombie);
                if (kind >= 0 && b.InCompound(zombie.position))
                {
                    FactionServer.AddStrength(b, -kinds[kind].drain);
                }
                else if (zombie.GetAttackTarget() == null)
                {
                    zombie.SetInvestigatePosition(b.Center, 6000, isAlert: true);
                }
            }
        }

        // A snatcher holding a player runs away from the player's friends. While it flees it
        // can't pick a target (see NoTargetWhileFleeing), so its own AI doesn't turn it back to
        // keep hitting the player.
        private static void UpdateSnatchers(World world, float now)
        {
            foreach (int id in fleeing.Keys.ToList())
            {
                if (fleeing[id] < now)
                {
                    fleeing.Remove(id);
                }
            }

            foreach (EntityPlayer player in world.Players.list)
            {
                if (!player.Buffs.HasBuff(SnatchedBuff))
                {
                    continue;
                }

                EntityAlive snatcher = NearestSnatcher(world, player.position, 4f);
                if (snatcher == null)
                {
                    continue;
                }

                fleeing[snatcher.entityId] = now + 1f;

                Vector3 away = player.position - FriendsCenter(world, player);
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f)
                {
                    away = -snatcher.GetLookVector();
                }

                snatcher.SetAttackTarget(null, 0);
                snatcher.SetInvestigatePosition(player.position + away.normalized * 30f, 200, isAlert: true);
            }
        }

        /// <summary>The nearest snatcher within range of a position, or null. Used on clients too.</summary>
        internal static EntityAlive NearestSnatcher(World world, Vector3 position, float range)
        {
            EntityAlive best = null;
            float bestDistance = range * range;
            foreach (Entity entity in world.Entities.list)
            {
                if (entity is EntityZombie zombie && zombie.IsAlive() && EntityClass.list[zombie.entityClass].entityClassName == "cgZombieSnatcher")
                {
                    float d = (zombie.position - position).sqrMagnitude;
                    if (d < bestDistance)
                    {
                        best = zombie;
                        bestDistance = d;
                    }
                }
            }

            return best;
        }

        private static Vector3 FriendsCenter(World world, EntityPlayer player)
        {
            List<EntityPlayer> friends = world.Players.list.Where(p => p != player && p.IsAlive() && (p.position - player.position).sqrMagnitude < 60f * 60f).ToList();
            if (friends.Count == 0)
            {
                return player.position - player.GetLookVector();
            }

            Vector3 sum = Vector3.zero;
            foreach (EntityPlayer friend in friends)
            {
                sum += friend.position;
            }

            return sum / friends.Count;
        }

        /// <summary>
        /// Specials drop mutant samples that factions want for standing and their cure research:
        /// always on a blood moon, when the cloud is heavy, and only now and then on other
        /// nights (<see cref="Settings.OffNightSampleChance"/>).
        /// </summary>
        internal static void OnKilled(EntityAlive killed)
        {
            if (killed == null || !IsSpecial(killed) || KindOf(killed) < 0)
            {
                return;
            }

            bool bloodMoon = bloodMoonBorn.Remove(killed.entityId) | BloodMoon.Active | killed.IsBloodMoon;
            if (!bloodMoon && Random.value >= Settings.OffNightSampleChance)
            {
                return;
            }

            ItemValue sample = ItemClass.GetItem(SampleItem);
            if (!sample.IsEmpty())
            {
                int count = KindOf(killed) == 0 ? 3 : 1;
                GameManager.Instance.ItemDropServer(new ItemStack(sample, count), killed.position + Vector3.up, Vector3.zero, _lifetime: SampleLifetime);
            }
        }

        /// <summary>
        /// Vanilla clears IsBloodMoon on every enemy still out when the blood moon ends. Specials
        /// among them are remembered first, so they still drop their sample after dawn.
        /// </summary>
        [HarmonyLib.HarmonyPatch(typeof(AIDirectorBloodMoonComponent), nameof(AIDirectorBloodMoonComponent.EndBloodMoon))]
        private static class RememberBloodMoonSpecials
        {
            private static void Prefix()
            {
                foreach (Entity entity in GameManager.Instance.World?.Entities.list ?? new List<Entity>())
                {
                    if (entity is EntityZombie zombie && zombie.IsBloodMoon && zombie.IsAlive() && KindOf(zombie) >= 0)
                    {
                        bloodMoonBorn.Add(zombie.entityId);
                    }
                }
            }
        }

        [HarmonyLib.HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.SetAttackTarget))]
        private static class NoTargetWhileFleeing
        {
            private static bool Prefix(EntityAlive __instance, EntityAlive _attackTarget)
            {
                return _attackTarget == null || !fleeing.TryGetValue(__instance.entityId, out float until) || until < Time.time;
            }
        }
    }
}
