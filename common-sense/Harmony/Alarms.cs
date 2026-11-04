using System.Collections.Generic;
using UnityEngine;

namespace CommonSense
{
    /// <summary>
    /// Server side. A horn or a shout wakes sleepers and sends hostiles within range to check out
    /// the noise. Vanilla noise alone falls short. It reaches 24 m for a shout and 36 m for a horn,
    /// wakes sleepers only within about 10 to 14 m, and can't reach a POI's sleepers at all until
    /// a player walks up and they spawn. So an alarm also spawns the sleeper volumes in range.
    /// </summary>
    /// <remarks>
    /// <para>
    /// An alarm tracks the sleeper volumes in range, plus the volumes grouped with them, since
    /// vanilla spawns a group together. It starts spawning the ones that haven't spawned, then
    /// wakes their sleepers within range as they appear, and keeps watching until every sleeper
    /// those volumes asked for exists. Other hostiles in range that are awake or merely asleep, rather
    /// than passive, are woken and sent to the noise too.
    /// </para>
    /// <para>
    /// Some volumes are left alone so POIs still play the way they were built: cleared rooms,
    /// rooms that only spawn from a trigger such as opening a door, and always-passive sleepers,
    /// which vanilla never wakes by noise. Anything already fighting keeps its target. New rooms
    /// don't start during a blood moon or near the enemy cap, because a volume that can't spawn
    /// anyone marks itself cleared for good.
    /// </para>
    /// </remarks>
    internal static class Alarms
    {
        internal const float HornRadius = 40f;
        internal const float ShoutRadius = 25f;

        // Keep alerting for at least this long, so hostiles walking into range still respond.
        private const float AlertSeconds = 6f;

        // Sleepers can still be created a moment after a volume stops spawning.
        private const float SettleSeconds = 2f;

        // Give up on volumes that never settle, for example when their POI unloads mid-spawn.
        private const float MaxSeconds = 30f;

        // A volume the alarm touches only starts spawning on its next tick. Count it as spawning
        // for this long so the budget sees it straight away.
        private const float StartGrace = 1f;

        private const float UpdateInterval = 0.5f;

        // Ignore repeats from the same player sooner than this, so spamming a horn stays cheap.
        private const float MinInterval = 1f;

        // Vanilla stops sleeper spawns at 2.1x MaxSpawnedZombies, and a volume that can't spawn
        // anyone marks itself cleared for good. The enemy count only updates once a second, so
        // reserve room for every volume still spawning, assume a big room's worth of sleepers
        // each, and stay a little under vanilla's limit.
        private const float SpawnLimit = 2f;
        private const int SleepersPerVolume = 12;
        private const int MaxStartedBusy = 4;

        // About a minute, like vanilla's noise investigation.
        private const int InvestigateTicks = 1200;

        private sealed class Alarm
        {
            public EntityPlayer Player;
            public Vector3 Position;
            public float Radius;
            public float StartedAt;
            public float LastBusyAt;
            public readonly HashSet<SleeperVolume> Volumes = new HashSet<SleeperVolume>();
            public readonly HashSet<int> Alerted = new HashSet<int>();
        }

        // Volumes alarms started that may still be spawning, server-wide, with when they started.
        // Kept apart from the alarms so a volume keeps counting against the budget after its alarm
        // ends. Entries expire after MaxSeconds so a volume that never settles can't hold a slot.
        private static readonly Dictionary<SleeperVolume, float> started = new Dictionary<SleeperVolume, float>();
        private static readonly List<SleeperVolume> finished = new List<SleeperVolume>();

        private static readonly List<Alarm> active = new List<Alarm>();
        private static readonly Dictionary<int, float> lastRaised = new Dictionary<int, float>();
        private static readonly List<Entity> nearby = new List<Entity>();
        private static readonly HashSet<int> volumeIds = new HashSet<int>();
        private static float nextUpdateAt;

        /// <summary>
        /// Raises an alarm centred on <paramref name="source"/>, credited to <paramref name="player"/>.
        /// Uses the source's own position rather than a position from the network. Does nothing
        /// where the AI doesn't run.
        /// </summary>
        internal static void Raise(EntityPlayer player, Entity source, float radius)
        {
            World world = GameManager.Instance?.World;
            if (world?.aiDirector == null || player == null || source == null || player.IsDead() ||
                player.IsIgnoredByAI() || !GameStats.GetBool(EnumGameStats.IsSpawnEnemies))
            {
                return;
            }

            float now = Time.time;
            if (lastRaised.TryGetValue(player.entityId, out float last) && now - last < MinInterval)
            {
                return;
            }

            lastRaised[player.entityId] = now;
            var alarm = new Alarm { Player = player, Position = source.position, Radius = radius, StartedAt = now, LastBusyAt = now };
            lock (world.sleeperVolumes)
            {
                FindVolumes(world, alarm);
                Alert(world, alarm);
            }

            active.Add(alarm);
        }

        internal static void Update()
        {
            float now = Time.time;
            if (active.Count == 0 || now < nextUpdateAt)
            {
                return;
            }

            nextUpdateAt = now + UpdateInterval;
            World world = GameManager.Instance?.World;
            if (world == null)
            {
                Clear();
                return;
            }

            lock (world.sleeperVolumes)
            {
                for (int i = active.Count - 1; i >= 0; i--)
                {
                    Alarm alarm = active[i];
                    if (alarm.Player == null || alarm.Player.IsDead() || now - alarm.StartedAt >= MaxSeconds)
                    {
                        active.RemoveAt(i);
                        continue;
                    }

                    Alert(world, alarm);
                    if (now - alarm.StartedAt >= AlertSeconds && now - alarm.LastBusyAt >= SettleSeconds)
                    {
                        active.RemoveAt(i);
                    }
                }
            }
        }

        internal static void Clear()
        {
            active.Clear();
            lastRaised.Clear();
            started.Clear();
        }

        // Collects the volumes in range and their group-mates, and starts spawning the ones that
        // haven't spawned while there's room under the enemy cap.
        private static void FindVolumes(World world, Alarm alarm)
        {
            Vector3 position = alarm.Position;
            float radius = alarm.Radius;
            int minX = Utils.Fastfloor((position.x - radius) / 16f);
            int maxX = Utils.Fastfloor((position.x + radius) / 16f);
            int minZ = Utils.Fastfloor((position.z - radius) / 16f);
            int maxZ = Utils.Fastfloor((position.z + radius) / 16f);
            for (int x = minX; x <= maxX; x++)
            {
                for (int z = minZ; z <= maxZ; z++)
                {
                    if (world.GetChunkSync(x, z) is Chunk chunk)
                    {
                        volumeIds.UnionWith(chunk.GetSleeperVolumes());
                    }
                }
            }

            // Blood moon spawns push the enemy count up quickly, so leave unspawned rooms for later.
            bool canStart = !world.aiDirector.BloodMoonComponent.BloodMoonActive;
            int startedBusy = StartedBusyCount(world.entityAsyncManager);
            foreach (int id in volumeIds)
            {
                if (!world.sleeperVolumes.TryGetValue(id, out SleeperVolume volume) ||
                    (SleeperVolume.ETriggerType)(volume.flags & 7) == SleeperVolume.ETriggerType.Passive ||
                    DistanceToBox(position, volume.BoxMin, volume.BoxMax) > radius)
                {
                    continue;
                }

                AddWithGroup(alarm.Volumes, volume);
                if (!canStart || !CanStart(volume) || started.ContainsKey(volume))
                {
                    continue;
                }

                // TouchGroup starts every unspawned volume in the group, so budget for all of them.
                // A group bigger than the budget may still start when nothing else is spawning.
                int starting = CountStartable(volume);
                if ((startedBusy > 0 && startedBusy + starting > MaxStartedBusy) || !HasRoomFor(startedBusy + starting))
                {
                    continue;
                }

                // Vanilla unculls a POI before spawning into it, so its interior is complete.
                if (volume.prefabInstance != null)
                {
                    world.UncullPOI(volume.prefabInstance);
                }

                // Same call vanilla makes when a player walks into the volume's trigger area. It
                // starts the whole group spawning.
                volume.TouchGroup(world, alarm.Player, setActive: false);
                foreach (SleeperVolume member in Group(volume))
                {
                    started[member] = Time.time;
                }

                startedBusy += starting;
            }

            volumeIds.Clear();
        }

        // Wakes each hostile in range once per alarm and sends it to the noise. Deer and other timid
        // animals aren't hostiles; vanilla already makes them run from a loud player.
        private static void Alert(World world, Alarm alarm)
        {
            // Sleepers from the alarm's volumes, including passive ones that just spawned.
            foreach (SleeperVolume volume in alarm.Volumes)
            {
                if (IsBusy(world.entityAsyncManager, volume))
                {
                    alarm.LastBusyAt = Time.time;
                }

                // Read the entity list directly. World.GetEntity forces a sleeper that's still
                // loading to finish on the spot, which hitches and logs a warning.
                foreach (int entityId in volume.respawnMap.Keys)
                {
                    if (world.Entities.dict.TryGetValue(entityId, out Entity entity) && entity is EntityEnemy sleeper &&
                        (sleeper.position - alarm.Position).sqrMagnitude <= alarm.Radius * alarm.Radius)
                    {
                        Wake(sleeper, alarm, activate: true);
                    }
                }
            }

            // Everything else in range. Passive sleepers here belong to volumes the alarm leaves alone.
            world.GetEntitiesAround(EntityFlags.AIHearing, alarm.Position, alarm.Radius, nearby);
            foreach (Entity entity in nearby)
            {
                if (entity is EntityEnemy enemy && !enemy.IsSleeperPassive)
                {
                    Wake(enemy, alarm, activate: false);
                }
            }

            nearby.Clear();
        }

        private static void Wake(EntityEnemy enemy, Alarm alarm, bool activate)
        {
            if (enemy.IsDead() || !alarm.Alerted.Add(enemy.entityId) || enemy.GetAttackTarget() != null)
            {
                return;
            }

            if (activate)
            {
                enemy.SetSleeperActive();
            }

            enemy.ConditionalTriggerSleeperWakeUp();
            enemy.SetInvestigatePosition(alarm.Position, enemy.CalcInvestigateTicks(InvestigateTicks, alarm.Player));
        }

        // Not spawned, not cleared, not a trigger-only room, and not already touched this tick.
        private static bool CanStart(SleeperVolume volume)
        {
            return !volume.isSpawned && !volume.wasCleared && volume.playerTouchedToUpdate == null &&
                   (SleeperVolume.ETriggerType)(volume.flags & 7) != SleeperVolume.ETriggerType.Trigger;
        }

        // Spawning, or waiting on a sleeper the game is still creating. Vanilla keeps ids in
        // pendingSpawnMap after the sleeper exists or dies, so ask the async manager which ones are
        // really still pending. playerTouchedToUpdate doesn't count: vanilla sets it again every
        // tick while a player stands near the volume.
        private static bool IsBusy(EntityAsyncManager loader, SleeperVolume volume)
        {
            if (volume.isSpawning)
            {
                return true;
            }

            if (loader != null)
            {
                foreach (int entityId in volume.pendingSpawnMap)
                {
                    if (loader.IsEntityPending(entityId))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // Started volumes still spawning, server-wide. Forgets the ones that have finished.
        private static int StartedBusyCount(EntityAsyncManager loader)
        {
            float now = Time.time;
            foreach (KeyValuePair<SleeperVolume, float> entry in started)
            {
                float age = now - entry.Value;
                if (age >= MaxSeconds || (age >= StartGrace && !IsBusy(loader, entry.Key)))
                {
                    finished.Add(entry.Key);
                }
            }

            foreach (SleeperVolume volume in finished)
            {
                started.Remove(volume);
            }

            finished.Clear();
            return started.Count;
        }

        // How many volumes TouchGroup would start for this volume's group.
        private static int CountStartable(SleeperVolume volume)
        {
            if (volume.groupId == 0 || volume.prefabInstance == null)
            {
                return 1;
            }

            int count = 0;
            foreach (SleeperVolume mate in volume.prefabInstance.sleeperVolumes)
            {
                if (mate.groupId == volume.groupId && CanStart(mate))
                {
                    count++;
                }
            }

            return Mathf.Max(count, 1);
        }

        private static bool HasRoomFor(int spawningVolumes)
        {
            int enemies = GameStats.GetInt(EnumGameStats.EnemyCount) + spawningVolumes * SleepersPerVolume;
            return enemies < GamePrefs.GetInt(EnumGamePrefs.MaxSpawnedZombies) * SpawnLimit;
        }

        private static void AddWithGroup(HashSet<SleeperVolume> set, SleeperVolume volume)
        {
            foreach (SleeperVolume member in Group(volume))
            {
                set.Add(member);
            }
        }

        // The volume and the volumes vanilla spawns and activates together with it.
        private static IEnumerable<SleeperVolume> Group(SleeperVolume volume)
        {
            if (volume.groupId == 0 || volume.prefabInstance == null)
            {
                yield return volume;
                yield break;
            }

            foreach (SleeperVolume mate in volume.prefabInstance.sleeperVolumes)
            {
                if (mate.groupId == volume.groupId)
                {
                    yield return mate;
                }
            }
        }

        private static float DistanceToBox(Vector3 point, Vector3i min, Vector3i max)
        {
            var closest = new Vector3(
                Mathf.Clamp(point.x, min.x, max.x),
                Mathf.Clamp(point.y, min.y, max.y),
                Mathf.Clamp(point.z, min.z, max.z));
            return Vector3.Distance(point, closest);
        }
    }
}
