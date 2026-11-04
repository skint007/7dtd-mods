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
    /// Some volumes are left alone so POIs still play the way they were built: cleared rooms,
    /// rooms that only spawn from a trigger such as opening a door, and always-passive sleepers.
    /// Sleepers take a moment to spawn, so an alarm keeps alerting new arrivals for a few seconds.
    /// </remarks>
    internal static class Alarms
    {
        internal const float HornRadius = 40f;
        internal const float ShoutRadius = 25f;

        private const float AlertSeconds = 6f;
        private const float AlertInterval = 0.5f;

        // Ignore repeats from the same player sooner than this, so spamming a horn stays cheap.
        private const float MinInterval = 1f;

        // About a minute, like vanilla's noise investigation.
        private const int InvestigateTicks = 1200;

        private sealed class Alarm
        {
            public EntityPlayer Player;
            public Vector3 Position;
            public float Radius;
            public float StartedAt;
            public float NextAlertAt;
            public readonly HashSet<int> Alerted = new HashSet<int>();
        }

        private static readonly List<Alarm> active = new List<Alarm>();
        private static readonly List<Entity> nearby = new List<Entity>();
        private static readonly HashSet<int> volumeIds = new HashSet<int>();

        /// <summary>Raises an alarm from a loud player noise. Does nothing where the AI doesn't run.</summary>
        internal static void Raise(EntityPlayer player, Vector3 position, float radius)
        {
            World world = GameManager.Instance?.World;
            if (world?.aiDirector == null || player == null || player.IsDead() || player.IsIgnoredByAI() ||
                !GameStats.GetBool(EnumGameStats.IsSpawnEnemies))
            {
                return;
            }

            float now = Time.time;
            int existing = active.FindIndex(a => a.Player == player);
            if (existing >= 0)
            {
                if (now - active[existing].StartedAt < MinInterval)
                {
                    return;
                }

                // A newer alarm from the same player replaces the old one.
                active.RemoveAt(existing);
            }

            SpawnSleepers(world, player, position, radius);
            var alarm = new Alarm { Player = player, Position = position, Radius = radius, StartedAt = now };
            active.Add(alarm);
            Alert(world, alarm);
        }

        internal static void Update()
        {
            if (active.Count == 0)
            {
                return;
            }

            World world = GameManager.Instance?.World;
            if (world == null)
            {
                active.Clear();
                return;
            }

            float now = Time.time;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Alarm alarm = active[i];
                if (now - alarm.StartedAt >= AlertSeconds || alarm.Player == null || alarm.Player.IsDead())
                {
                    active.RemoveAt(i);
                }
                else if (now >= alarm.NextAlertAt)
                {
                    Alert(world, alarm);
                }
            }
        }

        internal static void Clear()
        {
            active.Clear();
        }

        // Wakes each hostile in range once per alarm and sends it to the noise. Deer and other timid
        // animals aren't hostiles; vanilla already makes them run from a loud player.
        private static void Alert(World world, Alarm alarm)
        {
            alarm.NextAlertAt = Time.time + AlertInterval;
            world.GetEntitiesAround(EntityFlags.AIHearing, alarm.Position, alarm.Radius, nearby);
            foreach (Entity entity in nearby)
            {
                if (!(entity is EntityEnemy enemy) || enemy.IsDead() || !alarm.Alerted.Add(enemy.entityId))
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

        // Spawns the sleeper volumes that overlap the alarm's range, the way vanilla does when a
        // player walks into a volume's trigger area. The alarm then wakes them as they appear.
        private static void SpawnSleepers(World world, EntityPlayer player, Vector3 position, float radius)
        {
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

            lock (world.sleeperVolumes)
            {
                foreach (int id in volumeIds)
                {
                    if (world.sleeperVolumes.TryGetValue(id, out SleeperVolume volume) && ShouldSpawn(volume) &&
                        DistanceToBox(position, volume.BoxMin, volume.BoxMax) <= radius)
                    {
                        // Vanilla unculls a POI before spawning into it, so its interior is complete.
                        if (volume.prefabInstance != null)
                        {
                            world.UncullPOI(volume.prefabInstance);
                        }

                        volume.TouchGroup(world, player, setActive: false);
                    }
                }
            }

            volumeIds.Clear();
        }

        private static bool ShouldSpawn(SleeperVolume volume)
        {
            var trigger = (SleeperVolume.ETriggerType)(volume.flags & 7);
            return !volume.isSpawned && !volume.wasCleared &&
                   trigger != SleeperVolume.ETriggerType.Passive && trigger != SleeperVolume.ETriggerType.Trigger;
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
