using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HarmonyLib;
using UnityEngine;

namespace CommonSense
{
    /// <summary>
    /// Server side. Some passenger car wrecks have a working alarm. Searching one for the first
    /// time, or hitting it with a salvage tool, sets it off: it wails for 10 seconds and chirps,
    /// and hostiles within <see cref="Radius"/> wake up and come to check it out. Destroying the car,
    /// or stripping it to a wreck, cuts the alarm off with no chirp.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Whether a car has an alarm comes from the world seed and the car's position, so it's the
    /// same car for every player and after a restart. Each alarm goes off once. Cars whose alarm
    /// has gone off are kept in a file in the save folder.
    /// </para>
    /// <para>
    /// Everything runs where the AI lives: the dedicated server, or the host. The host's own hits
    /// are seen in <see cref="LocalWrenchPatch"/>. A client's hits reach the server as block
    /// changes, which <see cref="RemoteWrenchPatch"/> checks against what that player is holding,
    /// so the mod still adds no network messages.
    /// </para>
    /// </remarks>
    internal static class CarAlarms
    {
        // The wail loops so it can be stopped. The chirp plays once after it.
        internal const string SoundName = "commonsense_caralarm";
        private const string ChirpSoundName = "commonsense_caralarm_chirp";

        // As far as a horn reaches. A car alarm is at least as loud.
        internal const float Radius = 40f;

        // Chance from 0 to 1 that a car has an alarm. Set from settings.xml on the server.
        internal static float Chance = 0.2f;

        // How long the alarm wails before the chirp, and how often it re-raises the alarm in that
        // time. Each raise wakes hostiles for a few seconds, so this keeps them coming the whole time.
        private const float RingSeconds = 10f;
        private const float RaiseEvery = 3f;

        // A salvage tool reaches a few metres, and a car is about 6 m long from its origin block.
        private const float MaxReach = 9f;

        // Car families that can have an alarm. Burnt and fully wrecked (Damage2) shells have no
        // battery. Police cars already have vanilla's own alarm. Buses and work trucks are left out.
        private static readonly string[] Families =
        {
            "cntCar03Sedan", "cntSedan", "cntFrontCrumpledSedan", "cntMinivan", "cntPickupTruck", "cntSUV",
        };

        private static readonly FastTags<TagGroup.Global> SalvageTool = FastTags<TagGroup.Global>.Parse("salvageTool");

        private sealed class Ringing
        {
            public EntityPlayer Player;
            public Vector3i Car;
            public Vector3 Position;
            public float Until;
            public float NextRaiseAt;
        }

        private static readonly Dictionary<int, bool> isCarByType = new Dictionary<int, bool>();
        private static readonly List<Ringing> ringing = new List<Ringing>();
        private static readonly HashSet<Vector3i> tripped = new HashSet<Vector3i>();
        private static string trippedFile;

        internal static bool IsServer => SingletonMonoBehaviour<ConnectionManager>.Instance?.IsServer == true;

        /// <summary>True for the main block of a car that can have an alarm.</summary>
        internal static bool IsCar(BlockValue block)
        {
            if (block.isair || block.ischild)
            {
                return false;
            }

            if (!isCarByType.TryGetValue(block.type, out bool isCar))
            {
                string name = block.Block?.GetBlockName() ?? string.Empty;
                isCar = !name.Contains("Damage2") && !name.Contains("Helper") &&
                        Array.Exists(Families, family => name.StartsWith(family, StringComparison.Ordinal));
                isCarByType[block.type] = isCar;
            }

            return isCar;
        }

        internal static bool HoldsSalvageTool(EntityAlive entity)
        {
            return entity?.inventory?.holdingItem?.HasAnyTags(SalvageTool) == true;
        }

        /// <summary>
        /// Sets off the alarm of the car at <paramref name="position"/>, credited to
        /// <paramref name="player"/>, if it has one that hasn't gone off yet.
        /// </summary>
        internal static void TryTrip(EntityPlayer player, Vector3i position)
        {
            World world = GameManager.Instance?.World;
            if (Chance <= 0f || world == null || player == null || player.IsDead() || !IsServer)
            {
                return;
            }

            LoadTripped();
            if (tripped.Contains(position) || !HasAlarm(world.Seed, position))
            {
                return;
            }

            tripped.Add(position);
            SaveTripped(position);

            Vector3 center = position.ToVector3() + Vector3.one * 0.5f;
            Audio.Manager.BroadcastPlay(center, SoundName);

            // The sound node's noise feeds the heat map and the player's stealth noise, like vanilla's
            // police car alarm. The alarm reaches further than that noise does, so raise one too.
            world.aiDirector?.OnSoundPlayedAtPosition(player.entityId, center, SoundName, 1f);
            float now = Time.time;
            ringing.Add(new Ringing { Player = player, Car = position, Position = center, Until = now + RingSeconds, NextRaiseAt = now });
            Update();
        }

        internal static void Update()
        {
            if (ringing.Count == 0)
            {
                return;
            }

            World world = GameManager.Instance?.World;
            if (world == null)
            {
                ringing.Clear();
                return;
            }

            float now = Time.time;
            for (int i = ringing.Count - 1; i >= 0; i--)
            {
                Ringing alarm = ringing[i];

                // A destroyed or stripped car has no battery left, so the alarm cuts off.
                bool destroyed = !IsCar(world.GetBlock(alarm.Car));
                if (destroyed || now >= alarm.Until)
                {
                    Audio.Manager.BroadcastStop(alarm.Position, SoundName);
                    if (!destroyed)
                    {
                        Audio.Manager.BroadcastPlay(alarm.Position, ChirpSoundName);
                    }

                    ringing.RemoveAt(i);
                    continue;
                }

                if (now >= alarm.NextRaiseAt)
                {
                    Alarms.Raise(alarm.Player, alarm.Position, Radius);
                    alarm.NextRaiseAt = now + RaiseEvery;
                }
            }
        }

        /// <summary>Forgets alarms and tripped cars when the world shuts down.</summary>
        internal static void Clear()
        {
            // The wail loops until it's stopped, so don't leave one running.
            foreach (Ringing alarm in ringing)
            {
                Audio.Manager.BroadcastStop(alarm.Position, SoundName);
            }

            ringing.Clear();
            tripped.Clear();
            trippedFile = null;
        }

        internal static bool InReach(EntityPlayer player, Vector3i position)
        {
            // Written so a NaN position fails the check too.
            return Vector3.Distance(player.position, position.ToVector3() + Vector3.one * 0.5f) <= MaxReach;
        }

        // A fixed share of cars, picked by hashing the world seed with the car's position.
        private static bool HasAlarm(int seed, Vector3i position)
        {
            uint hash = (uint)seed;
            hash = Mix(hash ^ (uint)position.x * 0x85EBCA77u);
            hash = Mix(hash ^ (uint)position.y * 0xC2B2AE3Du);
            hash = Mix(hash ^ (uint)position.z * 0x27D4EB2Fu);
            return (hash >> 8) / 16777216f < Chance;
        }

        // The MurmurHash3 finalizer.
        private static uint Mix(uint hash)
        {
            hash ^= hash >> 16;
            hash *= 0x85EBCA6Bu;
            hash ^= hash >> 13;
            hash *= 0xC2B2AE35u;
            hash ^= hash >> 16;
            return hash;
        }

        // One "x,y,z" line per car whose alarm has gone off, in the current save's folder.
        private static void LoadTripped()
        {
            string file = Path.Combine(GameIO.GetSaveGameDir(), "CommonSenseCarAlarms.txt");
            if (file == trippedFile)
            {
                return;
            }

            trippedFile = file;
            tripped.Clear();
            if (!File.Exists(file))
            {
                return;
            }

            try
            {
                foreach (string line in File.ReadAllLines(file))
                {
                    string[] parts = line.Split(',');
                    if (parts.Length == 3 &&
                        int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x) &&
                        int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y) &&
                        int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int z))
                    {
                        tripped.Add(new Vector3i(x, y, z));
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Common Sense] Could not read {file}: {e.Message}");
            }
        }

        private static void SaveTripped(Vector3i position)
        {
            try
            {
                File.AppendAllText(trippedFile, string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}\n", position.x, position.y, position.z));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Common Sense] Could not write {trippedFile}: {e.Message}");
            }
        }
    }

    /// <summary>
    /// Searching a car that nobody has searched yet. Runs on the server after it grants the player
    /// the car's storage, just before vanilla marks the storage as searched.
    /// </summary>
    [HarmonyPatch(typeof(TEFeatureStorage), nameof(TEFeatureStorage.OnLockResponseServer))]
    internal static class CarSearchPatch
    {
        [HarmonyPrefix]
        private static void Before(TEFeatureStorage __instance, int _lockingPlayerID)
        {
            // The same "first search" test vanilla uses to decide whether to fill the loot.
            ItemStackGrid grid = __instance.itemGrid;
            if (grid == null || grid.PlayerOwned || grid.Touched || CarAlarms.Chance <= 0f)
            {
                return;
            }

            World world = GameManager.Instance?.World;
            Vector3i position = __instance.ToWorldPos();
            if (world != null && CarAlarms.IsCar(world.GetBlock(position)) && world.GetEntity(_lockingPlayerID) is EntityPlayer player)
            {
                CarAlarms.TryTrip(player, position);
            }
        }
    }

    /// <summary>
    /// The host or single player hitting a car with a salvage tool. Block damage runs on the
    /// attacker's machine, so this only sees the host's own hits. Clients' hits are handled by
    /// <see cref="RemoteWrenchPatch"/>.
    /// </summary>
    [HarmonyPatch(typeof(BlockCompositeTileEntity), nameof(BlockCompositeTileEntity.OnBlockDamaged))]
    internal static class LocalWrenchPatch
    {
        [HarmonyPrefix]
        private static void Before(BlockValueRef _bvRef, BlockValue _blockValue, int _damagePoints, int _entityIdThatDamaged)
        {
            if (_damagePoints <= 0 || CarAlarms.Chance <= 0f || _bvRef.Type != BlockValueRefType.Block ||
                !CarAlarms.IsCar(_blockValue) || !CarAlarms.IsServer)
            {
                return;
            }

            EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
            if (player != null && player.entityId == _entityIdThatDamaged && CarAlarms.HoldsSalvageTool(player))
            {
                CarAlarms.TryTrip(player, _bvRef.BlockPosition);
            }
        }
    }

    /// <summary>
    /// A client hitting a car with a salvage tool. The client damages the block and sends the
    /// server the change, credited to that player. A change that damages or downgrades a car,
    /// made by a player holding a salvage tool next to it, counts as a hit.
    /// </summary>
    [HarmonyPatch(typeof(GameManager), nameof(GameManager.ChangeBlocks))]
    internal static class RemoteWrenchPatch
    {
        [HarmonyPrefix]
        private static void Before(GameManager __instance, PlatformUserIdentifierAbs persistentPlayerId, List<BlockChangeInfo> _blocksToChange)
        {
            // Changes with no player are the host's own, or the world's, such as explosions and
            // zombies breaking blocks.
            if (persistentPlayerId == null || _blocksToChange == null || CarAlarms.Chance <= 0f || !CarAlarms.IsServer)
            {
                return;
            }

            World world = __instance.World;
            int entityId = __instance.persistentPlayers?.GetPlayerData(persistentPlayerId)?.EntityId ?? -1;
            if (world == null || entityId == -1 || !(world.GetEntity(entityId) is EntityPlayer player) || !CarAlarms.HoldsSalvageTool(player))
            {
                return;
            }

            foreach (BlockChangeInfo change in _blocksToChange)
            {
                if (!(change.bChangeBlockValue || change.bChangeDamage) || change.blockValueRef.Type != BlockValueRefType.Block)
                {
                    continue;
                }

                Vector3i position = change.blockValueRef.BlockPosition;
                BlockValue before = world.GetBlock(position);
                BlockValue after = change.blockValue;
                bool damaged = after.type != before.type || after.damage > before.damage;
                if (damaged && CarAlarms.IsCar(before) && CarAlarms.InReach(player, position))
                {
                    CarAlarms.TryTrip(player, position);
                }
            }
        }
    }
}
