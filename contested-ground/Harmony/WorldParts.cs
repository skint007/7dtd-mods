using System;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Every system that has something to do as a world starts, runs, saves or ends, in the order
    /// they take their turn. A new system is a row here and nothing else.
    ///
    /// Where the order matters: the founded factions are read before the players, whose memberships
    /// only count for those; a kill is paid for before it's taken as a turning or the cure's end;
    /// and a player who left downed gets what they're owed (Downed) before the story talks to them.
    /// </summary>
    internal static class WorldParts
    {
        internal static readonly WorldPart[] All =
        {
            new WorldPart("Bases")
            {
                Starting = FactionServer.Starting, Read = FactionServer.Read, Write = FactionServer.Write, Started = FactionServer.Started,
                Update = FactionServer.UpdateBases, Joined = FactionServer.SendTo, Stop = FactionServer.Stop,
            },
            new WorldPart("Player factions") { Starting = Factions.ResetSlots, Read = PlayerFactions.Read, Write = PlayerFactions.Write, Stop = Factions.ResetSlots },
            new WorldPart("Players") { Starting = PlayerStore.Start, Read = PlayerStore.Read, Write = PlayerStore.Write, Started = PlayerStore.PushAll, Stop = PlayerStore.Stop },
            new WorldPart("Spawn grace") { Spawned = SpawnGrace.OnSpawned, Stop = SpawnGrace.Clear },
            new WorldPart("Kill rewards") { Killed = KillRewards.OnKilled, Stop = KillRewards.Clear },
            new WorldPart("Blood moon") { Update = BloodMoon.Update, Stop = BloodMoon.Reset },
            new WorldPart("NPC spawner") { Update = NpcSpawner.Update, Stop = NpcSpawner.Clear },
            new WorldPart("Special zombies") { Update = SpecialZombies.Update, Killed = (killed, killer) => SpecialZombies.OnKilled(killed), Stop = SpecialZombies.Clear },
            new WorldPart("Downed") { Update = Downed.Update, ClientUpdate = Downed.ClientUpdate, Joined = Downed.SendSettings, Spawned = Downed.OnPlayerSpawned, Stop = Downed.Clear },
            new WorldPart("Turning")
            {
                Read = Turning.Read, Write = Turning.Write, Update = Turning.Update, Loading = Turning.SendLooks, Spawned = Turning.OnPlayerSpawned,
                Killed = (killed, killer) => Turning.OnKilled(killed), Stop = Turning.Clear,
            },
            new WorldPart("Contracts") { Update = Contracts.Update, Spawned = (player, how) => ContractSync.Forget(player.entityId), Stop = Contracts.Clear },
            new WorldPart("Dead drops") { Update = DeadDrops.Update },
            new WorldPart("Claims") { Stop = Claims.Clear },
            new WorldPart("NPC diagnostics") { Update = NpcDebug.Update },
            new WorldPart("Supply chests") { Update = SupplyChest.Update, Stop = SupplyChest.Clear },
            new WorldPart("Base chests") { Stop = BaseChests.Clear },
            new WorldPart("Kitchen") { Update = Kitchen.Update, Stop = Kitchen.Clear },
            new WorldPart("Research")
            {
                Starting = Research.Start, Read = root => Research.Race.Read(root), Write = root => Research.Race.Write(root), Started = Research.Broadcast,
                Update = Research.Update, Joined = Research.SendTo, Stop = Research.Stop,
            },
            new WorldPart("Story POIs") { Started = StoryPois.Start, Update = StoryPois.Update, Stop = StoryPois.Stop },
            new WorldPart("Story") { Update = Story.Update, Spawned = (player, how) => Story.Spawned(player), Stop = Story.Stop },
            new WorldPart("Samples") { Update = Samples.Update, Stop = Samples.Clear },
            new WorldPart("Cure") { Update = Cure.Update, Closing = Cure.ShuttingDown, Spawned = (player, how) => Cure.Spawned(player), Killed = (killed, killer) => Cure.OnKilled(killed), Stop = Cure.Clear },
            new WorldPart("Ending") { Update = Ending.Update, Spawned = (player, how) => Ending.Spawned(player), Stop = Ending.Clear },
            new WorldPart("War") { Update = FactionServer.UpdateWar },
            new WorldPart("NPC news") { Update = NpcNews.Update, Stop = NpcNews.StartOver },
            new WorldPart("NPC voices") { Update = NpcVoices.Tick },
            new WorldPart("Hunts") { Spawned = (player, how) => NpcSpawner.EndStaleHunt(player) },
            // Last: the client's copy comes from its own save, which may be stale or edited, so what
            // the server has, with whatever the parts above made of it, goes out again.
            new WorldPart("Player copies") { Spawned = (player, how) => PlayerStore.Push(player) },
            new WorldPart("Saving") { Update = WorldSave.Update, Stop = WorldSave.Clear },

            // On players' games only.
            new WorldPart("Snatcher drag") { ClientUpdate = SnatchDrag.Update },
            new WorldPart("Base markers") { ClientUpdate = BaseMarkers.UpdateContract, Stop = ClientTerritory.Clear },
            new WorldPart("Faction screen") { ClientUpdate = FactionInfo.Update },
            new WorldPart("Contract window") { ClientUpdate = ContractPicker.Update },
            new WorldPart("Founding window") { ClientUpdate = FoundWindow.Update },
            new WorldPart("Client story") { ClientUpdate = ClientStory.Update, Stop = ClientStory.Clear },
        };

        internal static readonly WorldSession Session = new WorldSession(All, Failed);

        private static void Failed(WorldPart part, Exception e)
        {
            Debug.LogError($"[ContestedGround] {part.Name} failed:");
            Debug.LogException(e);
        }
    }
}
