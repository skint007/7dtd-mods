using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Runs the territory on the server (or host): builds the bases from the base POIs world
    /// generation placed, on a new save, runs the distant war on game time, marks bases near players as live,
    /// saves, and sends the bases to clients.
    /// </summary>
    internal static class FactionServer
    {
        // A base is live while a player is within this many meters of it, and for a while after,
        // so a player dying or stepping out doesn't make its fight vanish.
        internal const float LiveRange = 200f;
        private const float LiveGraceSeconds = 30f;
        // Game time between rounds of the distant war: 4 in-game hours.
        private const ulong WarInterval = 4000;
        private const float LiveCheckSeconds = 2f;
        private const float SaveSeconds = 300f;
        private const float SoonSaveSeconds = 5f;
        private const float BaseRaidChance = 0.25f;

        internal static Territory Territory { get; private set; }

        private static ulong nextWarTick;
        private static float nextLiveCheck;
        private static float nextSave;
        private static bool dirty;
        private static bool broadcastPending;
        private static float nextBroadcast;
        // Factions that had no base at the last check, so losing the last one or getting one
        // back is announced once.
        private static readonly HashSet<Faction> broken = new HashSet<Faction>();

        internal static bool Running => Territory != null;

        internal static void Start()
        {
            World world = GameManager.Instance.World;
            Territory = new Territory(GamePrefs.GetString(EnumGamePrefs.GameName).GetHashCode());
            Factions.ResetSlots();
            PlayerStore.Start();
            Research.Start();
            Cure.Clear();
            Ending.Clear();
            // Saves from before the base POIs held trader compounds, which have no prefab.
            if (!TerritoryStore.Load(Territory) || Territory.Bases.Count == 0 || Territory.Bases.Any(b => BasePrefab.Find(b.Prefab) == null))
            {
                Build();
            }

            // A host or solo player can spawn before this runs, so their spawn missed the refresh.
            foreach (EntityPlayer player in world.Players.list)
            {
                PlayerStore.Push(player);
            }

            nextWarTick = world.worldTime + WarInterval;
            CheckBroken(announce: false);
            Debug.Log($"[ContestedGround] {Territory.Bases.Count} faction bases: " +
                string.Join(", ", Factions.Active.Select(f => $"{f.Name} {Territory.Bases.Count(b => b.Owner == f)}")));
            Broadcast();
            Research.Broadcast();
            StoryPois.Start();
        }

        private static void Build()
        {
            // New ids follow the old ones, so contracts still naming an old base find none and
            // end, rather than pointing at a different base.
            int id = Mathf.Max(Territory.NextId, Territory.Bases.Count > 0 ? Territory.Bases.Max(b => b.Id) + 1 : 1);
            // The same fort keeps its supply chest and its pantry.
            Dictionary<Vector3i, FactionBase> before = Territory.Bases.GroupBy(b => b.Position).ToDictionary(g => g.Key, g => g.First());
            Territory.Bases.Clear();
            foreach (PrefabInstance poi in GameManager.Instance.GetDynamicPrefabDecorator()?.allPrefabs ?? new List<PrefabInstance>())
            {
                string name = poi.prefab?.PrefabName ?? poi.location.Name;
                if (BasePrefab.Find(name) != null)
                {
                    // YOffset is how many of the prefab's layers sit below the terrain.
                    int ground = poi.boundingBoxPosition.y - (poi.prefab?.yOffset ?? 0);
                    FactionBase old = before.TryGetValue(poi.boundingBoxPosition, out FactionBase found) ? found : null;
                    Territory.Bases.Add(new FactionBase { Id = id++, Position = poi.boundingBoxPosition, Size = poi.boundingBoxSize, Prefab = name, Rotation = poi.rotation & 3, GroundY = ground,
                        Chest = old?.Chest, Pantry = old?.Pantry });
                }
            }

            Territory.NextId = id;
            if (Territory.Bases.Count == 0)
            {
                Debug.LogWarning("[ContestedGround] This world has no faction base POIs, so there are no bases. Bases come from world generation: start a new generated world with the mod installed.");
            }

            // Player factions start with no base.
            Territory.Assign(Factions.All.Where(f => !f.PlayerMade).ToList());
            dirty = !TerritoryStore.Save(Territory);
        }

        /// <summary>Throws away the bases and builds them again from the base POIs.</summary>
        internal static void Rebuild()
        {
            // The old guards, observers and news belong to the old bases.
            NpcSpawner.DespawnAll();
            NpcNews.StartOver();
            ClearObservers();
            Build();
            CheckBroken(announce: false);
            Broadcast();
        }

        internal static void Stop()
        {
            if (Territory != null)
            {
                // Whatever goes wrong here, the rest still has to be cleared for the next world.
                try
                {
                    Cure.ShuttingDown();
                }
                catch (System.Exception e)
                {
                    Debug.LogException(e);
                }

                TerritoryStore.Save(Territory);
            }

            ClearObservers();
            PlayerStore.Stop();
            Territory = null;
            broken.Clear();
            dirty = false;
            broadcastPending = false;
            NpcSpawner.Clear();
            SpawnGrace.Clear();
            SpecialZombies.Clear();
            BloodMoon.Reset();
            Contracts.Clear();
            Claims.Clear();
            KillRewards.Clear();
            SupplyChest.Clear();
            BaseChests.Clear();
            Kitchen.Clear();
            Samples.Clear();
            Story.Stop();
            Research.Stop();
            Cure.Clear();
            Ending.Clear();
            StoryPois.Stop();
        }

        internal static void Update()
        {
            if (Territory == null)
            {
                return;
            }

            float now = Time.time;
            if (now >= nextLiveCheck)
            {
                nextLiveCheck = now + LiveCheckSeconds;
                UpdateLive();
                Claims.Update(LiveCheckSeconds);
            }

            if (broadcastPending && now >= nextBroadcast)
            {
                broadcastPending = false;
                nextBroadcast = now + 1f;
                Broadcast();
            }

            Perf.Run("BloodMoon", BloodMoon.Update);
            Perf.Run("NpcSpawner", NpcSpawner.Update);
            Perf.Run("SpecialZombies", SpecialZombies.Update);
            Perf.Run("Contracts", Contracts.Update);
            Perf.Run("DeadDrops", DeadDrops.Update);
            Perf.Run("StoryPois", StoryPois.Update);
            Perf.Run("NpcDebug", NpcDebug.Update);
            Perf.Run("SupplyChest", SupplyChest.Update);
            Perf.Run("Kitchen", Kitchen.Update);
            Perf.Run("Research", Research.Update);
            Perf.Run("Story", Story.Update);
            Perf.Run("Samples", Samples.Update);

            World world = GameManager.Instance.World;
            if (world.worldTime >= nextWarTick)
            {
                nextWarTick = world.worldTime + WarInterval;
                if (Settings.WarPace > 0f)
                {
                    Territory.RaidChance = BaseRaidChance * Settings.WarPace;
                    Report(Territory.Tick(Factions.Active.ToList()));
                    CheckBroken(announce: true);
                    dirty = true;
                    Broadcast();
                }
            }

            if (now >= nextSave)
            {
                nextSave = now + SaveSeconds;
                // A failed save stays dirty and is tried again next time.
                if (dirty || PlayerStore.Dirty)
                {
                    dirty = !TerritoryStore.Save(Territory);
                }
            }
        }

        private static void UpdateLive()
        {
            List<EntityPlayer> players = GameManager.Instance.World.Players.list;
            float now = Time.time;
            foreach (FactionBase b in Territory.Bases)
            {
                if (observers.ContainsKey(b.Id) || players.Any(p => b.DistanceTo(p.position) <= LiveRange))
                {
                    b.LastPlayerNear = now;
                }

                b.Live = now - b.LastPlayerNear <= LiveGraceSeconds;
                if (b.Live && BloodMoon.Active)
                {
                    b.DefendedTonight = true;
                }
            }
        }

        // Admin testing: chunk observers that keep a base loaded and live with no player there.
        private static readonly Dictionary<int, ChunkManager.ChunkObserver> observers = new Dictionary<int, ChunkManager.ChunkObserver>();

        /// <summary>Starts or stops keeping a base loaded and live without a player. Returns whether it's now observed.</summary>
        private static void ClearObservers()
        {
            foreach (ChunkManager.ChunkObserver observer in observers.Values)
            {
                GameManager.Instance.RemoveChunkObserver(observer);
            }

            observers.Clear();
        }

        internal static bool ToggleObserver(FactionBase b)
        {
            if (observers.TryGetValue(b.Id, out ChunkManager.ChunkObserver observer))
            {
                GameManager.Instance.RemoveChunkObserver(observer);
                observers.Remove(b.Id);
                return false;
            }

            // No visual meshes on a dedicated server: building them throws there (VoxelMesh.CopyToMesh),
            // which leaves the base's chunks without colliders and its NPCs falling through.
            observers[b.Id] = GameManager.Instance.AddChunkObserver(b.Center, !GameManager.IsDedicatedServer, 7, -1);
            return true;
        }

        // The game only runs AI for entities near a player, and none at all with nobody online.
        // While a base is observed, run everyone's AI, so NPC fights can be tested headless.
        [HarmonyLib.HarmonyPatch(typeof(World), nameof(World.EntityActivityUpdate))]
        private static class FullAiWhileObserving
        {
            private static void Postfix(World __instance)
            {
                if (observers.Count > 0 && __instance.Players.list.Count == 0)
                {
                    foreach (EntityAlive entity in __instance.EntityAlives)
                    {
                        entity.aiActiveScale = 1f;
                    }
                }
            }
        }

        /// <summary>Runs the distant war once right now. For testing.</summary>
        internal static List<BaseEvent> ForceWarTick()
        {
            Territory.RaidChance = BaseRaidChance * Mathf.Max(Settings.WarPace, 1f);
            List<BaseEvent> events = Territory.Tick(Factions.Active.ToList());
            Report(events);
            Changed();
            return events;
        }

        /// <summary>Applies blood moon losses to bases nobody defended, then starts a fresh night.</summary>
        internal static void BloodMoonEnded()
        {
            Report(Territory.BloodMoon());
            foreach (FactionBase b in Territory.Bases)
            {
                b.DefendedTonight = false;
            }

            Changed();
        }

        /// <summary>Changes a base's strength and reports a capture or fall at 0. See <see cref="Territory.AddStrength"/>.</summary>
        internal static void AddStrength(FactionBase b, float amount, Faction attacker = null)
        {
            BaseEvent? result = Territory.AddStrength(b, amount, attacker);
            if (result.HasValue)
            {
                Report(new List<BaseEvent> { result.Value });
            }

            Changed();
        }

        /// <summary>Gives a base to a faction and reports it.</summary>
        internal static void Capture(FactionBase b, Faction faction)
        {
            Report(new List<BaseEvent> { Territory.Capture(b, faction) });
            Changed();
        }

        /// <summary>
        /// Marks the territory changed: clients get the new list on the next update (at most
        /// once a second, however many changes there were) and it saves later.
        /// </summary>
        internal static void Changed()
        {
            dirty = true;
            broadcastPending = true;
            CheckBroken(announce: true);
        }

        /// <summary>A player faction was founded. It holds no base, which is no news.</summary>
        internal static void Founded(Faction faction)
        {
            // A world without bases has no broken factions at all.
            if (IsBroken(faction))
            {
                broken.Add(faction);
            }

            Research.Forget(faction);
            Changed();
            SaveSoon();
        }

        /// <summary>A player faction disbanded: its bases fell and its slot is free.</summary>
        internal static void Disbanded(Faction faction)
        {
            broken.Remove(faction);
            Research.Forget(faction);
            Story.Forget(faction);
            Changed();
            SaveSoon();
        }

        /// <summary>
        /// Saves within a few seconds rather than at the next save time, for changes a crash
        /// mustn't lose: the player's game already took their dukes for a founding. Several in a
        /// row make one save, so a client sending request after request can't make the server
        /// write the file each time.
        /// </summary>
        /// <summary>Saves right now: for a win or a loss a crash a moment later mustn't undo.</summary>
        internal static void SaveNow()
        {
            if (Territory != null)
            {
                dirty = !TerritoryStore.Save(Territory);
            }
        }

        /// <summary>Something saved with the bases changed that clients don't see: saved with the next save.</summary>
        internal static void SaveLater()
        {
            dirty = true;
        }

        internal static void SaveSoon()
        {
            dirty = true;
            nextSave = Mathf.Min(nextSave, Time.time + SoonSaveSeconds);
        }

        /// <summary>Whether a faction holds no base right now. See <see cref="Territory.IsBroken"/>.</summary>
        internal static bool IsBroken(Faction faction) => Territory != null && Territory.IsBroken(faction);

        // Announces factions that just lost their last base or just got one back.
        private static void CheckBroken(bool announce)
        {
            if (Territory == null)
            {
                return;
            }

            foreach (Faction faction in Factions.Active)
            {
                bool now = Territory.IsBroken(faction);
                if (now ? !broken.Add(faction) : !broken.Remove(faction))
                {
                    continue;
                }

                if (!announce)
                {
                    continue;
                }

                if (now)
                {
                    Debug.Log($"[ContestedGround] {faction.Name} has no bases left");
                    Standing.Announce($"[{faction.Color}]{faction.Name}[-] has lost their last base. Their fighters are pulling out until they take one back.");
                    TellMembers(faction, $"{faction.Name} has lost their last base. See chat.", $"{faction.Name} has no bases left. They send no fighters and give no contracts until they hold one again. " +
                        $"Hold a fallen base for {Claims.ClaimSeconds:0} seconds to claim it for them, or leave them now at no standing cost (faction leave, or at any quartermaster).");
                    foreach (EntityPlayer player in GameManager.Instance.World.Players.list)
                    {
                        if (Contracts.TypeOf(player) != ContractType.None && Contracts.GiverOf(player) == faction)
                        {
                            Standing.Tell(player, $"{faction.Name}, who gave you your contract, lost their last base. Finish the job and they still pay; dropping it costs nothing now.");
                        }
                    }
                }
                else
                {
                    Debug.Log($"[ContestedGround] {faction.Name} holds a base again");
                    Standing.Announce($"[{faction.Color}]{faction.Name}[-] holds a base again and is back in the war.");
                    string back = $"{faction.Name} holds a base again: their fighters and contracts are back.";
                    TellMembers(faction, back, back);
                }
            }
        }

        // A short line on screen, and the whole of it in chat.
        private static void TellMembers(Faction faction, string tip, string chat)
        {
            foreach (EntityPlayer player in GameManager.Instance.World.Players.list)
            {
                if (Standing.MemberOf(player) == faction)
                {
                    Standing.Notify(player, tip);
                    Standing.Tell(player, chat);
                }
            }
        }

        private static void Report(List<BaseEvent> events)
        {
            foreach (BaseEvent e in events)
            {
                if (e.Captured || e.Fell)
                {
                    Research.Race.BaseLost(e.Base, e.PreviousOwner);
                }

                if (e.LiveRaid)
                {
                    NpcSpawner.StartRaid(e.Base, e.Attacker);
                }
                else if (e.Fell)
                {
                    Standing.Announce($"{e.PreviousOwner?.Name ?? "A"} base #{e.Base.Id} has fallen. It's open for anyone to claim.");
                }
                else if (e.Captured)
                {
                    string from = e.PreviousOwner != null ? $" from {e.PreviousOwner.Name}" : "";
                    Standing.Announce($"{e.Attacker.Name} took base #{e.Base.Id}{from}.");
                }
            }
        }

        private static List<BaseView> Views()
        {
            return Territory.Bases.Select(b => new BaseView
            {
                Id = b.Id,
                Center = b.Center,
                Radius = b.Radius,
                Size = new Vector2(b.Size.x, b.Size.z),
                Owner = b.Owner,
                Strength = b.Strength,
                Raider = b.RaidingFaction,
                Tier = b.Tier,
            }).ToList();
        }

        /// <summary>Sends the bases to every client, and to the host's own view.</summary>
        internal static void Broadcast()
        {
            if (Territory == null)
            {
                return;
            }

            List<BaseView> views = Views();
            if (!GameManager.IsDedicatedServer)
            {
                ClientTerritory.Set(views);
            }

            // The player factions first, so the bases' owners have their names.
            ConnectionManager connections = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (!connections.IsSinglePlayer)
            {
                connections.SendPackage(NetPackageManager.GetPackage<NetPackageCgFactions>().Setup(), _onlyClientsAttachedToAnEntity: true);
                connections.SendPackage(NetPackageManager.GetPackage<NetPackageCgBases>().Setup(views), _onlyClientsAttachedToAnEntity: true);
            }
        }

        /// <summary>Sends the bases to one client, when its player spawns.</summary>
        internal static void SendTo(ClientInfo client)
        {
            if (Territory != null && client != null)
            {
                client.SendPackage(NetPackageManager.GetPackage<NetPackageCgFactions>().Setup());
                client.SendPackage(NetPackageManager.GetPackage<NetPackageCgBases>().Setup(Views()));
                Research.SendTo(client);
            }
        }
    }
}
