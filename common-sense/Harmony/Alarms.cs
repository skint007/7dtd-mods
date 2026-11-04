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
    /// An alarm treats each volume in range the way vanilla treats a volume a player walks into: it
    /// spawns the volume if needed, then activates it once spawning finishes. Activation is what
    /// lets vanilla's own noise and sight checks reach the sleepers. The alarm then wakes every
    /// active sleeper in range and sends it to the noise.
    /// </para>
    /// <para>
    /// Some volumes are left alone so POIs still play the way they were built: cleared rooms,
    /// rooms that only spawn from a trigger such as opening a door, and always-passive sleepers,
    /// which vanilla never wakes by noise. Spawning also stops while the world is near its enemy
    /// cap, because a volume that can't spawn anything marks itself cleared for good.
    /// </para>
    /// </remarks>
    internal static class Alarms
    {
        internal const float HornRadius = 40f;
        internal const float ShoutRadius = 25f;

        // Keep alerting for at least this long, so hostiles walking into range still respond.
        private const float AlertSeconds = 6f;

        // Give up on volumes that never finish spawning, for example when their POI unloads.
        private const float MaxSeconds = 30f;

        private const float UpdateInterval = 0.5f;

        // Ignore repeats from the same player sooner than this, so spamming a horn stays cheap.
        private const float MinInterval = 1f;

        // Vanilla stops sleeper spawns at 2.1x MaxSpawnedZombies, and the enemy count only updates
        // once a second. Start new volumes only well under that, and only a few at a time.
        private const float SpawnHeadroom = 1.2f;
        private const int MaxPendingVolumes = 4;

        // About a minute, like vanilla's noise investigation.
        private const int InvestigateTicks = 1200;

        private sealed class Alarm
        {
            public EntityPlayer Player;
            public Vector3 Position;
            public float Radius;
            public float StartedAt;
            public readonly List<SleeperVolume> Pending = new List<SleeperVolume>();
            public readonly HashSet<int> Alerted = new HashSet<int>();
        }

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
            var alarm = new Alarm { Player = player, Position = source.position, Radius = radius, StartedAt = now };
            lock (world.sleeperVolumes)
            {
                TouchVolumes(world, alarm);
            }

            active.Add(alarm);
            Alert(world, alarm);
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

            for (int i = active.Count - 1; i >= 0; i--)
            {
                Alarm alarm = active[i];
                if (alarm.Player == null || alarm.Player.IsDead() || now - alarm.StartedAt >= MaxSeconds)
                {
                    active.RemoveAt(i);
                    continue;
                }

                if (alarm.Pending.Count > 0)
                {
                    lock (world.sleeperVolumes)
                    {
                        ActivateSpawned(world, alarm);
                    }
                }

                Alert(world, alarm);
                if (alarm.Pending.Count == 0 && now - alarm.StartedAt >= AlertSeconds)
                {
                    active.RemoveAt(i);
                }
            }
        }

        internal static void Clear()
        {
            active.Clear();
            lastRaised.Clear();
        }

        // Activates volumes in range that are already spawned, and starts spawning the rest.
        private static void TouchVolumes(World world, Alarm alarm)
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

            int pending = PendingCount();
            foreach (int id in volumeIds)
            {
                if (!world.sleeperVolumes.TryGetValue(id, out SleeperVolume volume) ||
                    DistanceToBox(position, volume.BoxMin, volume.BoxMax) > radius)
                {
                    continue;
                }

                var trigger = (SleeperVolume.ETriggerType)(volume.flags & 7);
                if (trigger == SleeperVolume.ETriggerType.Passive)
                {
                    continue;
                }

                if (volume.isSpawned)
                {
                    // Same as vanilla's response to a loud noise inside a volume. A volume that's
                    // still spawning gets activated when it finishes.
                    if (volume.isSpawning)
                    {
                        alarm.Pending.Add(volume);
                        pending++;
                    }
                    else
                    {
                        volume.TouchGroup(world, alarm.Player, setActive: true);
                    }

                    continue;
                }

                if (trigger == SleeperVolume.ETriggerType.Trigger || volume.wasCleared ||
                    pending >= MaxPendingVolumes || !AIDirector.CanSpawn(SpawnHeadroom))
                {
                    continue;
                }

                // Vanilla unculls a POI before spawning into it, so its interior is complete.
                if (volume.prefabInstance != null)
                {
                    world.UncullPOI(volume.prefabInstance);
                }

                volume.TouchGroup(world, alarm.Player, setActive: false);
                alarm.Pending.Add(volume);
                pending++;
            }

            volumeIds.Clear();
        }

        // Activates the alarm's volumes that have finished spawning.
        private static void ActivateSpawned(World world, Alarm alarm)
        {
            for (int i = alarm.Pending.Count - 1; i >= 0; i--)
            {
                SleeperVolume volume = alarm.Pending[i];
                if (volume.isSpawned && !volume.isSpawning)
                {
                    volume.TouchGroup(world, alarm.Player, setActive: true);
                    alarm.Pending.RemoveAt(i);
                }
            }
        }

        // Wakes each active hostile in range once per alarm and sends it to the noise. Deer and
        // other timid animals aren't hostiles; vanilla already makes them run from a loud player.
        private static void Alert(World world, Alarm alarm)
        {
            world.GetEntitiesAround(EntityFlags.AIHearing, alarm.Position, alarm.Radius, nearby);
            foreach (Entity entity in nearby)
            {
                // Passive sleepers aren't marked alerted, so they respond if their volume activates later.
                if (!(entity is EntityEnemy enemy) || enemy.IsDead() || enemy.IsSleeperPassive ||
                    !alarm.Alerted.Add(enemy.entityId))
                {
                    continue;
                }

                // Leave anything that's already fighting.
                if (enemy.GetAttackTarget() != null)
                {
                    continue;
                }

                enemy.ConditionalTriggerSleeperWakeUp();
                enemy.SetInvestigatePosition(alarm.Position, enemy.CalcInvestigateTicks(InvestigateTicks, alarm.Player));
            }

            nearby.Clear();
        }

        private static int PendingCount()
        {
            int count = 0;
            foreach (Alarm alarm in active)
            {
                count += alarm.Pending.Count;
            }

            return count;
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
