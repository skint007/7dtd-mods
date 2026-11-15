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
    /// <para>An alarm is three independent pieces, each with its own short lifetime:</para>
    /// <list type="bullet">
    /// <item>A sweep, one per player, wakes hostiles in range for a few seconds and sends them to
    /// the noise. A newer horn or shout from the same player replaces it.</item>
    /// <item>A watch, one per sleeper volume in range (and its group-mates, since vanilla spawns a
    /// group together), wakes that volume's sleepers as they spawn. It ends once the volume has
    /// finished spawning, or after <see cref="MaxSeconds"/>.</item>
    /// <item>A server-wide start queue holds volumes in range that haven't spawned. Only a few
    /// alarm-started volumes spawn at once, so the rest wait their turn, newest first, until they
    /// start or expire.</item>
    /// </list>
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

        // How long a sweep keeps waking hostiles that walk into range, and the least time a watch
        // keeps watching its volume.
        private const float AlertSeconds = 6f;

        // Sleepers can still be created a moment after a volume stops spawning.
        private const float SettleSeconds = 2f;

        // A watch, and a volume's slot in the spawn budget, never last longer than this.
        private const float MaxSeconds = 30f;

        // A queued volume that hasn't started by now is dropped. The player has likely moved on.
        private const float QueueSeconds = 15f;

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

        // Wakes hostiles around one noise. Watches use the same fields for their volume's sleepers.
        private sealed class Noise
        {
            public EntityPlayer Player;
            public Vector3 Position;
            public float Radius;

            // When the noise happened, and when this sweep or watch started.
            public float HeardAt;
            public float Since;
            public float LastBusyAt;
            public readonly HashSet<int> Alerted = new HashSet<int>();
        }

        // A volume waiting to start, and the noise that queued it.
        private sealed class Queued
        {
            public EntityPlayer Player;
            public Vector3 Position;
            public float Radius;
            public float Since;
        }

        private static readonly Dictionary<int, Noise> sweeps = new Dictionary<int, Noise>();
        private static readonly Dictionary<SleeperVolume, Noise> watches = new Dictionary<SleeperVolume, Noise>();
        private static readonly Dictionary<SleeperVolume, Queued> queue = new Dictionary<SleeperVolume, Queued>();

        // Volumes alarms started that may still be spawning, server-wide, with when they started.
        // Entries expire after MaxSeconds so a volume that never settles can't hold a slot.
        private static readonly Dictionary<SleeperVolume, float> started = new Dictionary<SleeperVolume, float>();

        private static readonly Dictionary<int, float> lastRaised = new Dictionary<int, float>();
        private static readonly List<Entity> nearby = new List<Entity>();
        private static readonly HashSet<int> volumeIds = new HashSet<int>();
        private static readonly List<SleeperVolume> volumeScratch = new List<SleeperVolume>();
        private static readonly List<int> idScratch = new List<int>();
        private static readonly List<SleeperVolume> finishedScratch = new List<SleeperVolume>();
        private static float nextUpdateAt;

        /// <summary>
        /// Raises an alarm centred on <paramref name="source"/>, credited to <paramref name="player"/>.
        /// Uses the source's own position rather than a position from the network. Does nothing
        /// where the AI doesn't run.
        /// </summary>
        internal static void Raise(EntityPlayer player, Entity source, float radius)
        {
            if (source != null)
            {
                Raise(player, source.position, radius);
            }
        }

        /// <summary>
        /// Raises an alarm centred on <paramref name="position"/>, credited to <paramref name="player"/>.
        /// Only call it with a position the server worked out itself.
        /// </summary>
        internal static void Raise(EntityPlayer player, Vector3 position, float radius)
        {
            World world = GameManager.Instance?.World;
            if (world?.aiDirector == null || player == null || player.IsDead() ||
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
            var sweep = new Noise { Player = player, Position = position, Radius = radius, HeardAt = now, Since = now };
            sweeps[player.entityId] = sweep;

            lock (world.sleeperVolumes)
            {
                AddVolumes(world, player, position, radius, now);
                StartQueued(world);
            }

            Sweep(world, sweep);
        }

        internal static void Update()
        {
            float now = Time.time;
            if ((sweeps.Count == 0 && watches.Count == 0 && queue.Count == 0) || now < nextUpdateAt)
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

            idScratch.AddRange(sweeps.Keys);
            foreach (int playerId in idScratch)
            {
                Noise sweep = sweeps[playerId];
                if (now - sweep.Since >= AlertSeconds || !IsAlive(sweep.Player))
                {
                    sweeps.Remove(playerId);
                }
                else
                {
                    Sweep(world, sweep);
                }
            }

            idScratch.Clear();

            lock (world.sleeperVolumes)
            {
                StartQueued(world);

                volumeScratch.AddRange(watches.Keys);
                foreach (SleeperVolume volume in volumeScratch)
                {
                    Noise watch = watches[volume];
                    if (IsBusy(world.entityAsyncManager, volume))
                    {
                        watch.LastBusyAt = now;
                    }

                    WakeSleepers(world, watch, volume);
                    if (now - watch.Since >= MaxSeconds ||
                        (now - watch.Since >= AlertSeconds && now - watch.LastBusyAt >= SettleSeconds))
                    {
                        watches.Remove(volume);
                    }
                }

                volumeScratch.Clear();
            }
        }

        internal static void Clear()
        {
            sweeps.Clear();
            watches.Clear();
            queue.Clear();
            started.Clear();
            lastRaised.Clear();
        }

        // Watches the volumes in range and their group-mates, and queues the ones that need starting.
        private static void AddVolumes(World world, EntityPlayer player, Vector3 position, float radius, float now)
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

            foreach (int id in volumeIds)
            {
                if (!world.sleeperVolumes.TryGetValue(id, out SleeperVolume volume) ||
                    (SleeperVolume.ETriggerType)(volume.flags & 7) == SleeperVolume.ETriggerType.Passive ||
                    DistanceToBox(position, volume.BoxMin, volume.BoxMax) > radius)
                {
                    continue;
                }

                Watch(world, volume, player, position, radius, now, now);
                if (CanStart(volume))
                {
                    queue[volume] = new Queued { Player = player, Position = position, Radius = radius, Since = now };
                }
            }

            volumeIds.Clear();
        }

        // Starts queued volumes, newest first, while there's budget and cap room. Drops the ones
        // that expired, no longer need starting, or lost their player.
        private static void StartQueued(World world)
        {
            if (queue.Count == 0)
            {
                return;
            }

            float now = Time.time;
            // Blood moon spawns push the enemy count up quickly, so leave unspawned rooms for later.
            bool bloodMoon = world.aiDirector.BloodMoonComponent.BloodMoonActive;
            int startedBusy = StartedBusyCount(world.entityAsyncManager);

            volumeScratch.AddRange(queue.Keys);
            volumeScratch.Sort((a, b) => queue[b].Since.CompareTo(queue[a].Since));
            foreach (SleeperVolume volume in volumeScratch)
            {
                Queued entry = queue[volume];
                if (bloodMoon || now - entry.Since >= QueueSeconds || !IsAlive(entry.Player) ||
                    !CanStart(volume) || started.ContainsKey(volume))
                {
                    queue.Remove(volume);
                    continue;
                }

                // TouchGroup starts every unspawned volume in the group, so budget for all of them.
                // A group bigger than the budget may still start when nothing else is spawning.
                int starting = 0;
                foreach (SleeperVolume member in Group(volume))
                {
                    if (WillTouchStart(world, member))
                    {
                        starting++;
                    }
                }

                // A group too big for the budget starts alone, reserving room for a full batch, the
                // way vanilla starts the whole group when a player walks in.
                bool fits = startedBusy == 0 || startedBusy + starting <= MaxStartedBusy;
                if (!fits || !HasRoomFor(Mathf.Min(startedBusy + starting, MaxStartedBusy)))
                {
                    continue;
                }

                // Vanilla unculls a POI before spawning into it, so its interior is complete.
                if (volume.prefabInstance != null)
                {
                    world.UncullPOI(volume.prefabInstance);
                }

                foreach (SleeperVolume member in Group(volume))
                {
                    if (WillTouchStart(world, member) && !started.ContainsKey(member))
                    {
                        started[member] = now;
                    }
                }

                // Same call vanilla makes when a player walks into the volume's trigger area. It
                // starts the whole group spawning. Watch the group from now, since it may have
                // waited longer than its watches last, unless a newer noise already watches it.
                volume.TouchGroup(world, entry.Player, setActive: false);
                Watch(world, volume, entry.Player, entry.Position, entry.Radius, entry.Since, now);
                queue.Remove(volume);
                startedBusy += starting;
            }

            volumeScratch.Clear();
        }

        // Watches a volume and its group-mates for a noise heard at heardAt, and wakes the sleepers
        // already there. A noise that reaches the volume beats one that doesn't, since sleepers are
        // only woken within the noise's radius. Between two that both reach it, or both don't, the
        // newer wins, so sleepers go where they last heard something. A watch that stays still
        // gets its lifetime renewed, so it covers a volume that only starts spawning now.
        private static void Watch(World world, SleeperVolume volume, EntityPlayer player, Vector3 position, float radius,
            float heardAt, float now)
        {
            foreach (SleeperVolume member in Group(volume))
            {
                if (watches.TryGetValue(member, out Noise current))
                {
                    bool reaches = Reaches(member, position, radius);
                    bool currentReaches = Reaches(member, current.Position, current.Radius);
                    if (currentReaches && !reaches || (currentReaches == reaches && current.HeardAt > heardAt))
                    {
                        current.Since = Mathf.Max(current.Since, now);
                        current.LastBusyAt = now;
                        continue;
                    }
                }

                var watch = new Noise
                {
                    Player = player, Position = position, Radius = radius, HeardAt = heardAt, Since = now, LastBusyAt = now,
                };
                watches[member] = watch;
                WakeSleepers(world, watch, member);
            }
        }

        // Wakes a watched volume's sleepers within range, including passive ones that just spawned.
        // Reads the entity list directly: World.GetEntity forces a sleeper that's still loading to
        // finish on the spot, which hitches and logs a warning.
        private static void WakeSleepers(World world, Noise watch, SleeperVolume volume)
        {
            float radiusSq = watch.Radius * watch.Radius;
            foreach (int entityId in volume.respawnMap.Keys)
            {
                if (world.Entities.dict.TryGetValue(entityId, out Entity entity) && entity is EntityEnemy sleeper &&
                    (sleeper.position - watch.Position).sqrMagnitude <= radiusSq)
                {
                    Wake(sleeper, watch, activate: true);
                }
            }
        }

        // Wakes hostiles in range that aren't passive and sends them to the noise. Passive sleepers
        // belong to volumes the alarm leaves alone or hasn't reached; watches handle the rest. Deer
        // and other timid animals aren't hostiles; vanilla already makes them run from a loud player.
        private static void Sweep(World world, Noise sweep)
        {
            world.GetEntitiesAround(EntityFlags.AIHearing, sweep.Position, sweep.Radius, nearby);
            foreach (Entity entity in nearby)
            {
                if (entity is EntityEnemy enemy && !enemy.IsSleeperPassive)
                {
                    Wake(enemy, sweep, activate: false);
                }
            }

            nearby.Clear();
        }

        private static void Wake(EntityEnemy enemy, Noise noise, bool activate)
        {
            if (enemy.IsDead() || !noise.Alerted.Add(enemy.entityId) || enemy.GetAttackTarget() != null)
            {
                return;
            }

            if (activate)
            {
                enemy.SetSleeperActive();
            }

            int ticks = IsAlive(noise.Player) ? enemy.CalcInvestigateTicks(InvestigateTicks, noise.Player) : InvestigateTicks;
            enemy.ConditionalTriggerSleeperWakeUp();
            enemy.SetInvestigatePosition(noise.Position, ticks);
        }

        private static bool IsAlive(EntityPlayer player)
        {
            return player != null && !player.IsDead();
        }

        // Whether the alarm may start this volume itself: not spawned, not cleared, not a
        // trigger-only room, and not already being started by a player standing near it.
        private static bool CanStart(SleeperVolume volume)
        {
            return !volume.isSpawned && !volume.wasCleared && volume.playerTouchedToUpdate == null &&
                   (SleeperVolume.ETriggerType)(volume.flags & 7) != SleeperVolume.ETriggerType.Trigger;
        }

        // Whether TouchGroup would start this group member spawning on its next tick. Mirrors
        // TouchGroup and UpdatePlayerTouched, which also respawn a cleared room once its respawn
        // time has passed.
        private static bool WillTouchStart(World world, SleeperVolume volume)
        {
            return !volume.isSpawned && !volume.IsTriggerAndNoRespawn && volume.playerTouchedToUpdate == null &&
                   (!volume.wasCleared || world.worldTime >= volume.respawnTime);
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
                    finishedScratch.Add(entry.Key);
                }
            }

            foreach (SleeperVolume volume in finishedScratch)
            {
                started.Remove(volume);
            }

            finishedScratch.Clear();
            return started.Count;
        }

        private static bool HasRoomFor(int spawningVolumes)
        {
            int enemies = GameStats.GetInt(EnumGameStats.EnemyCount) + spawningVolumes * SleepersPerVolume;
            return enemies < GamePrefs.GetInt(EnumGamePrefs.MaxSpawnedZombies) * SpawnLimit;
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

        private static bool Reaches(SleeperVolume volume, Vector3 position, float radius)
        {
            return DistanceToBox(position, volume.BoxMin, volume.BoxMax) <= radius;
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
