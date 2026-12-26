using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Entry point. Applies the Harmony patches and hooks the game events that drive the
    /// faction server. Settings start at their defaults, and when Gears is installed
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
            Research.RaceWon += Ending.RaceWon;
        }

        private static bool IsServer => SingletonMonoBehaviour<ConnectionManager>.Instance?.IsServer == true;

        private static void OnGameStartDone(ref ModEvents.SGameStartDoneData _)
        {
            if (IsServer)
            {
                FactionServer.Start();
            }
        }

        private static void OnGameUpdate(ref ModEvents.SGameUpdateData _)
        {
            if (IsServer)
            {
                FactionServer.Update();
                Downed.Update();
                Turning.Update();
            }

            if (!GameManager.IsDedicatedServer)
            {
                Downed.ClientUpdate();
                SnatchDrag.Update();
                BaseMarkers.UpdateContract();
                FactionInfo.Update();
                ContractPicker.Update();
                FoundWindow.Update();
                ClientStory.Update();
            }
        }

        private static void OnWorldShuttingDown(ref ModEvents.SWorldShuttingDownData _)
        {
            FactionServer.Stop();
            Downed.Clear();
            Turning.Clear();
            ClientTerritory.Clear();
            ClientStory.Clear();
            // The next game's server says which player factions it has.
            Factions.ResetSlots();
        }

        // Fires on the server for each client's player, and on clients too. Only the server
        // has the bases to send.
        private static void OnPlayerSpawnedInWorld(ref ModEvents.SPlayerSpawnedInWorldData data)
        {
            if (!IsServer)
            {
                return;
            }

            if (data.ClientInfo != null)
            {
                FactionServer.SendTo(data.ClientInfo);
                Downed.SendSettings(data.ClientInfo);
            }

            if (!(GameManager.Instance.World.GetEntity(data.EntityId) is EntityPlayer player))
            {
                return;
            }

            SpawnGrace.OnSpawned(player, data.RespawnType);
            Downed.OnPlayerSpawned(player, data.RespawnType);
            Turning.OnPlayerSpawned(player, data.RespawnType);
            Story.Spawned(player);
            Cure.Spawned(player);
            Ending.Spawned(player);

            // The client's copy of its faction state comes from its own save, which may be stale
            // or edited, so the server's goes out again.
            if (PlayerStore.Active)
            {
                PlayerStore.Push(player);
            }

            // Likewise the contract's journal entry: a rejoining player keeps their entity id.
            ContractSync.Forget(player.entityId);

            // A hunt ends on death and doesn't survive a restart, so neither should its HUD
            // warning. Teleports also count as spawning, so leave it while a hunt is on.
            if (!NpcSpawner.IsHunted(player.entityId))
            {
                player.Buffs.SetCustomVar(NpcSpawner.HuntedCVar, 0f);
            }
        }

        // Fires on the server as a player starts entering the game, before their world and any
        // entity in it reach them: turned bodies are built from looks they need first.
        private static void OnPlayerJoinedGame(ref ModEvents.SPlayerJoinedGameData data)
        {
            if (IsServer)
            {
                Turning.SendLooks(data.ClientInfo);
            }
        }

        // Again as their player is added, for bodies that rose while they were loading.
        private static void OnPlayerSpawning(ref ModEvents.SPlayerSpawningData data)
        {
            if (IsServer)
            {
                Turning.SendLooks(data.ClientInfo);
            }
        }

        // Fires where the killed entity is simulated: the server for zombies and NPCs.
        private static void OnEntityKilled(ref ModEvents.SEntityKilledData data)
        {
            if (IsServer)
            {
                KillRewards.OnKilled(data.KilledEntitiy as EntityAlive, data.KillingEntity as EntityAlive);
                SpecialZombies.OnKilled(data.KilledEntitiy as EntityAlive);
                Turning.OnKilled(data.KilledEntitiy as EntityAlive);
                Cure.OnKilled(data.KilledEntitiy as EntityAlive);
            }
        }
    }
}
