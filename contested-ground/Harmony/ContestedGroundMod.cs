using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Entry point. Applies the Harmony patches and passes the game's events on to the mod's systems
    /// (<see cref="WorldParts"/>). Settings start at their defaults, and when Gears is installed
    /// <see cref="ContestedGroundGears"/> replaces them with the world's.
    /// </summary>
    public sealed class ContestedGroundMod : IModApi
    {
        public void InitMod(Mod mod)
        {
            Debug.Log($"[ContestedGround] Loading {mod.VersionString}");
            new Harmony("com.skint007.contestedground").PatchAll(Assembly.GetExecutingAssembly());
            NpcVoices.Load(mod.Path);
            AudioLogs.Load(mod.Path);
            ModEvents.GameStartDone.RegisterHandler(OnGameStartDone);
            ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
            ModEvents.WorldShuttingDown.RegisterHandler(OnWorldShuttingDown);
            ModEvents.PlayerSpawnedInWorld.RegisterHandler(OnPlayerSpawnedInWorld);
            ModEvents.PlayerSpawning.RegisterHandler(OnPlayerSpawning);
            ModEvents.PlayerJoinedGame.RegisterHandler(OnPlayerJoinedGame);
            ModEvents.EntityKilled.RegisterHandler(OnEntityKilled);
        }

        private static WorldSession Session => WorldParts.Session;

        private static bool IsServer => SingletonMonoBehaviour<ConnectionManager>.Instance?.IsServer == true;

        private static void OnGameStartDone(ref ModEvents.SGameStartDoneData _)
        {
            if (IsServer)
            {
                Session.Start(TerritoryStore.Load);
            }
        }

        private static void OnGameUpdate(ref ModEvents.SGameUpdateData _)
        {
            if (IsServer)
            {
                Session.Update();
            }

            if (!GameManager.IsDedicatedServer)
            {
                Session.ClientUpdate();
            }
        }

        private static void OnWorldShuttingDown(ref ModEvents.SWorldShuttingDownData _) => Session.Stop(WorldSave.Now);

        // Fires on the server for each client's player, and on clients too. Only the server
        // has anything to do.
        private static void OnPlayerSpawnedInWorld(ref ModEvents.SPlayerSpawnedInWorldData data)
        {
            if (!IsServer)
            {
                return;
            }

            if (data.ClientInfo != null)
            {
                Session.Joined(data.ClientInfo);
            }

            if (GameManager.Instance.World.GetEntity(data.EntityId) is EntityPlayer player)
            {
                Session.Spawned(player, data.RespawnType);
            }
        }

        // Fires on the server as a player starts entering the game, before their world and any
        // entity in it reach them: turned bodies are built from looks they need first.
        private static void OnPlayerJoinedGame(ref ModEvents.SPlayerJoinedGameData data)
        {
            if (IsServer)
            {
                Session.Loading(data.ClientInfo);
            }
        }

        // Again as their player is added, for bodies that rose while they were loading.
        private static void OnPlayerSpawning(ref ModEvents.SPlayerSpawningData data)
        {
            if (IsServer)
            {
                Session.Loading(data.ClientInfo);
            }
        }

        // Fires where the killed entity is simulated: the server for zombies and NPCs.
        private static void OnEntityKilled(ref ModEvents.SEntityKilledData data)
        {
            if (IsServer)
            {
                Session.Killed(data.KilledEntitiy as EntityAlive, data.KillingEntity as EntityAlive);
            }
        }
    }
}
