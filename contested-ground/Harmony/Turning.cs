using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using ContestedGround;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// What a turned body looks like: the faction NPC it was, or the player's own body and the
    /// armor they died in. The server picks it when the body rises and sends it to every client
    /// before the body spawns, so every machine builds it the same.
    /// </summary>
    internal sealed class TurnedLook
    {
        private const int MaxProfileBytes = 16 * 1024;
        private const int MaxArmorPieces = 16;

        internal bool FromPlayer;
        internal NpcLook Npc;
        internal byte[] Profile;
        internal readonly List<KeyValuePair<string, int>> Armor = new List<KeyValuePair<string, int>>();
        internal string Name;

        internal bool IsMale => FromPlayer ? ReadProfile()?.IsMale ?? true : Npc.IsMale;

        internal PlayerProfile ReadProfile()
        {
            if (Profile == null || Profile.Length == 0)
            {
                return null;
            }

            try
            {
                using (BinaryReader reader = new BinaryReader(new MemoryStream(Profile)))
                {
                    return PlayerProfile.Read(reader);
                }
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        internal static TurnedLook OfNpc(EntityCgNpc npc)
        {
            return new TurnedLook { Npc = npc.Look, Name = npc.LocalizedEntityName };
        }

        internal static TurnedLook OfPlayer(EntityPlayer player)
        {
            TurnedLook look = new TurnedLook { FromPlayer = true, Name = player.PlayerDisplayName ?? player.EntityName };
            if (player.playerProfile != null)
            {
                using (MemoryStream stream = new MemoryStream())
                {
                    using (BinaryWriter writer = new BinaryWriter(stream))
                    {
                        player.playerProfile.Write(writer);
                    }

                    look.Profile = stream.ToArray();
                }
            }

            for (int slot = 0; slot < player.equipment.GetSlotCount(); slot++)
            {
                ItemValue item = player.equipment.GetSlotItem(slot);
                if (item != null && !item.IsEmpty() && item.ItemClass is ItemClassArmor)
                {
                    // What shows is the wardrobe's cosmetic for the slot, if they picked one.
                    ItemClass cosmetic = player.equipment.GetCosmeticSlot(slot, false);
                    if (cosmetic != null && cosmetic == ItemClass.MissingItem)
                    {
                        // Hidden in the wardrobe: it doesn't show.
                        continue;
                    }

                    ItemClass shown = cosmetic as ItemClassArmor ?? item.ItemClass;
                    look.Armor.Add(new KeyValuePair<string, int>(shown.Name, item.Quality));
                }
            }

            return look;
        }

        internal void Write(BinaryWriter writer)
        {
            writer.Write(FromPlayer);
            writer.Write(Name ?? "");
            if (FromPlayer)
            {
                writer.Write(Profile?.Length ?? 0);
                if (Profile != null)
                {
                    writer.Write(Profile);
                }

                writer.Write(Armor.Count);
                foreach (KeyValuePair<string, int> piece in Armor)
                {
                    writer.Write(piece.Key);
                    writer.Write(piece.Value);
                }
            }
            else
            {
                writer.Write(Npc.Body ?? "");
                writer.Write(Npc.IsMale);
                writer.Write(Npc.Set ?? "");
                writer.Write(Npc.Helmet);
                writer.Write(Npc.Quality);
            }
        }

        internal static TurnedLook Read(BinaryReader reader)
        {
            TurnedLook look = new TurnedLook { FromPlayer = reader.ReadBoolean(), Name = reader.ReadString() };
            if (look.FromPlayer)
            {
                // Bounded: packets are read before their direction is checked, so a client
                // could send one of these to the server.
                int length = reader.ReadInt32();
                if (length < 0 || length > MaxProfileBytes)
                {
                    throw new InvalidDataException($"turned look profile of {length} bytes");
                }

                look.Profile = length > 0 ? reader.ReadBytes(length) : null;
                int count = reader.ReadInt32();
                if (count < 0 || count > MaxArmorPieces)
                {
                    throw new InvalidDataException($"turned look with {count} armor pieces");
                }

                for (int i = 0; i < count; i++)
                {
                    look.Armor.Add(new KeyValuePair<string, int>(reader.ReadString(), reader.ReadInt32()));
                }
            }
            else
            {
                look.Npc = new NpcLook
                {
                    Body = reader.ReadString(),
                    IsMale = reader.ReadBoolean(),
                    Set = reader.ReadString(),
                    Helmet = reader.ReadBoolean(),
                    Quality = reader.ReadInt32(),
                };
            }

            return look;
        }
    }

    /// <summary>
    /// The dead rise unless killed by a headshot (DESIGN.md, Story). A faction NPC that dies of
    /// anything else gets back up 5 to 10 seconds later as a turned body (<see
    /// cref="EntityCgTurned"/>) that keeps its look: face, uniform and all. A player who bleeds
    /// out, or is finished off while down by anything but a headshot, rises the same way with
    /// their own face and the armor they died in, and carries the pack vanilla would have
    /// dropped: killing them drops it. The player respawns as usual.
    ///
    /// <see cref="Enabled"/> is the switch the cure turns off: with it off nobody goes down or
    /// turns, and a body shot just kills. Bodies that already turned stay. It's saved with the
    /// world in ContestedGround.xml. Server only, except the looks, which every machine keeps.
    /// </summary>
    internal static class Turning
    {
        internal const string ClassName = "cgTurned";
        private const float RiseMin = 5f;
        private const float RiseMax = 10f;
        // A player's pack reaches the server a moment after their death; wait this long for it.
        // A death pack follows the death within network latency. Short, so a pack dropped on
        // quitting from the death screen (when the death dropped none) isn't taken for it.
        private const float PackWait = 10f;
        // A carrier whose area unloaded comes back once a player is this close again: inside
        // the 48 m within which vanilla keeps a dynamic entity from despawning.
        private const float ReturnRange = 40f;
        // A death pack lands this close to where its player died.
        private const float PackReach = 6f;

        /// <summary>
        /// Whether the dead rise, and whether a killing blow downs instead (Downed.Enabled).
        /// On until the cure is out. Saved with the world; clients get it from the server.
        /// </summary>
        internal static bool Enabled { get; private set; } = true;

        /// <summary>Entity id of each turned body to its look. Server and clients.</summary>
        internal static readonly Dictionary<int, TurnedLook> Looks = new Dictionary<int, TurnedLook>();

        private sealed class Rise
        {
            internal Vector3 Position;
            internal float Yaw;
            internal float At;
            internal TurnedLook Look;
            internal int CorpseId = -1;
            internal Carrier Carrier;
        }

        /// <summary>A turned player's body and pack, kept until it's killed. Saved.</summary>
        private sealed class Carrier
        {
            internal int PlayerId = -1;
            // The owner's persistent id, for their map when they're offline as the pack drops.
            internal string OwnerKey;
            // The death pack's map marker, kept at the death site (Spawn Near Backpack uses it)
            // until the body drops the pack.
            internal int MarkerId = -1;
            internal TurnedLook Look;
            internal readonly List<ItemStack> Pack = new List<ItemStack>();
            internal Vector3 Position;
            internal int EntityId = -1;
            // Where they died: a death pack lands here, wherever the body has wandered since.
            internal Vector3 DeathPosition;
            internal float PackUntil;
            // The death pack is spawned after the death, so with a newer id; one the player
            // dropped before (loaded back with its chunk) has an older one.
            internal int PackMinId;
            // Up already. Not yet means the body is still to rise from this death.
            internal bool Risen;
        }

        private static readonly List<Rise> rising = new List<Rise>();
        private static readonly List<Carrier> carriers = new List<Carrier>();
        private static readonly List<EntityBackpack> packsToTake = new List<EntityBackpack>();
        // Packs this dropped from killed bodies: never a death pack to take.
        private static readonly HashSet<int> droppedPacks = new HashSet<int>();

        private static bool IsServer => SingletonMonoBehaviour<ConnectionManager>.Instance?.IsServer == true;

        /// <summary>The cure's switch. Server: saves it and tells every client.</summary>
        internal static void SetEnabled(bool enabled)
        {
            if (Enabled == enabled)
            {
                return;
            }

            Enabled = enabled;
            if (IsServer)
            {
                if (!enabled)
                {
                    // Nobody rises any more: a player's body that hadn't yet leaves their pack
                    // where they died.
                    rising.Clear();
                    // (Where the ground isn't loaded, Update drops it once it is.)
                    foreach (Carrier carrier in carriers.Where(c => !c.Risen && Loaded(c.Position)).ToList())
                    {
                        carriers.Remove(carrier);
                        DropPack(carrier, carrier.Position);
                    }
                }

                WorldSave.Soon();
                Downed.SendSettings(null);
            }
        }

        /// <summary>Client: the server's switch.</summary>
        internal static void Heard(bool enabled)
        {
            if (!IsServer)
            {
                Enabled = enabled;
            }
        }

        internal static void Clear()
        {
            Enabled = true;
            Looks.Clear();
            rising.Clear();
            carriers.Clear();
            packsToTake.Clear();
            droppedPacks.Clear();
        }

        // ---- Saving ----

        internal static void Read(XmlElement root)
        {
            carriers.Clear();
            Enabled = root.GetAttribute("turning") != "false";
            foreach (XmlElement e in root.SelectNodes("Turned"))
            {
                try
                {
                    Carrier carrier = new Carrier
                    {
                        PlayerId = int.Parse(e.GetAttribute("player"), CultureInfo.InvariantCulture),
                        OwnerKey = e.GetAttribute("owner"),
                        MarkerId = e.HasAttribute("marker") ? int.Parse(e.GetAttribute("marker"), CultureInfo.InvariantCulture) : -1,
                        Position = StringParsers.ParseVector3(e.GetAttribute("pos")),
                        // Saved before rising still rises: next time a player is near.
                        // Older saves have no flag: those bodies had risen.
                        Risen = e.GetAttribute("risen") != "false",
                    };
                    using (BinaryReader reader = new BinaryReader(new MemoryStream(System.Convert.FromBase64String(e.GetAttribute("look")))))
                    {
                        carrier.Look = TurnedLook.Read(reader);
                    }

                    carrier.DeathPosition = carrier.Position;
                    carrier.Pack.AddRange(ReadPack(e.GetAttribute("pack")));
                    carriers.Add(carrier);
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning($"[ContestedGround] Skipping a turned body in the save: {ex.Message}");
                }
            }
        }

        internal static void Write(XmlElement root)
        {
            XmlDocument doc = root.OwnerDocument;
            if (!Enabled)
            {
                root.SetAttribute("turning", "false");
            }

            World world = GameManager.Instance.World;
            foreach (Carrier carrier in carriers)
            {
                Vector3 position = world?.GetEntity(carrier.EntityId) is EntityAlive alive && alive.IsAlive() ? alive.position : carrier.Position;
                XmlElement e = doc.CreateElement("Turned");
                e.SetAttribute("player", carrier.PlayerId.ToString(CultureInfo.InvariantCulture));
                e.SetAttribute("owner", carrier.OwnerKey ?? "");
                e.SetAttribute("marker", carrier.MarkerId.ToString(CultureInfo.InvariantCulture));
                if (!carrier.Risen)
                {
                    e.SetAttribute("risen", "false");
                }
                e.SetAttribute("pos", string.Format(CultureInfo.InvariantCulture, "{0:0.##},{1:0.##},{2:0.##}", position.x, position.y, position.z));
                using (MemoryStream stream = new MemoryStream())
                {
                    using (BinaryWriter writer = new BinaryWriter(stream))
                    {
                        carrier.Look.Write(writer);
                    }

                    e.SetAttribute("look", System.Convert.ToBase64String(stream.ToArray()));
                }

                e.SetAttribute("pack", WritePack(carrier.Pack));
                root.AppendChild(e);
            }
        }

        private static string WritePack(List<ItemStack> pack)
        {
            using (MemoryStream stream = new MemoryStream())
            {
                using (PooledBinaryWriter writer = MemoryPools.poolBinaryWriter.AllocSync(false))
                {
                    writer.SetBaseStream(stream);
                    GameUtils.WriteItemStack(writer, pack);
                }

                return System.Convert.ToBase64String(stream.ToArray());
            }
        }

        private static IEnumerable<ItemStack> ReadPack(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return new ItemStack[0];
            }

            using (MemoryStream stream = new MemoryStream(System.Convert.FromBase64String(text)))
            {
                using (PooledBinaryReader reader = MemoryPools.poolBinaryReader.AllocSync(false))
                {
                    reader.SetBaseStream(stream);
                    return GameUtils.ReadItemStack(reader).Where(s => !s.IsEmpty()).ToList();
                }
            }
        }

        // ---- Server ----

        /// <summary>Server: a faction NPC died. It rises unless a headshot killed it.</summary>
        internal static void OnKilled(EntityAlive killed)
        {
            // A player's body dying: its pack drops here and now. The kill can remove the body
            // at once (vanilla's Celebrate Kills), before Update would see it dead.
            Carrier carrier = killed is EntityCgTurned ? carriers.FirstOrDefault(c => c.EntityId == killed.entityId) : null;
            if (carrier != null)
            {
                carriers.Remove(carrier);
                DropPack(carrier, killed.position);
                WorldSave.Soon();
                return;
            }

            // A faction's scientist doesn't rise: the story needs them, and they come back after
            // a fight as they always have (Story.cs).
            if (!Enabled || !(killed is EntityCgNpc npc) || npc is EntityCgTurned || npc.Role == NpcRole.Scientist
                || Downed.IsHeadshot(killed.lastDamageResponse))
            {
                return;
            }

            rising.Add(new Rise
            {
                Position = npc.position,
                Yaw = npc.rotation.y,
                At = Time.time + Random.Range(RiseMin, RiseMax),
                Look = TurnedLook.OfNpc(npc),
                CorpseId = npc.entityId,
            });
        }

        /// <summary>Server: a downed player died of something other than a headshot. They rise, with their pack.</summary>
        internal static void OnPlayerDied(EntityPlayer player)
        {
            if (!Enabled || player == null || rising.Any(r => r.Carrier?.PlayerId == player.entityId))
            {
                return;
            }

            // Their pack comes from their game as they die; the carrier takes it.
            Carrier carrier = new Carrier
            {
                PlayerId = player.entityId,
                OwnerKey = GameManager.Instance.persistentPlayers?.GetPlayerDataFromEntityID(player.entityId)?.PrimaryId?.CombinedString,
                Look = TurnedLook.OfPlayer(player),
                Position = player.position,
                DeathPosition = player.position,
                // No death pack comes at all with Drop On Death set to nothing or delete: don't
                // take the next one, which would be a pack dropped on quitting.
                PackUntil = DeathDropsPack ? Time.time + PackWait : 0f,
                PackMinId = EntityFactory.nextEntityID,
            };
            carriers.Add(carrier);
            rising.Add(new Rise
            {
                Position = player.position,
                Yaw = player.rotation.y,
                At = Time.time + Random.Range(RiseMin, RiseMax),
                Look = carrier.Look,
                Carrier = carrier,
            });
            WorldSave.Soon();
        }

        internal static void Update()
        {
            World world = GameManager.Instance.World;
            if (world == null)
            {
                return;
            }

            float now = Time.time;
            for (int i = rising.Count - 1; i >= 0; i--)
            {
                Rise rise = rising[i];
                if (now < rise.At)
                {
                    continue;
                }

                rising.RemoveAt(i);
                if (rise.CorpseId != -1 && world.GetEntity(rise.CorpseId) is EntityAlive corpse)
                {
                    rise.Position = corpse.position;
                    world.RemoveEntity(rise.CorpseId, EnumRemoveEntityReason.Despawned);
                }

                Carrier carrier = rise.Carrier;
                if (carrier != null && !carriers.Contains(carrier))
                {
                    continue;
                }

                EntityCgTurned turned = Spawn(rise.Look, rise.Position, rise.Yaw);
                if (carrier != null)
                {
                    carrier.Risen = true;
                    carrier.EntityId = turned?.entityId ?? -1;
                }
            }

            foreach (EntityBackpack pack in packsToTake)
            {
                TakePack(pack);
            }

            packsToTake.Clear();

            for (int i = carriers.Count - 1; i >= 0; i--)
            {
                Carrier carrier = carriers[i];
                if (carrier.EntityId == -1)
                {
                    // Turning went off before this body rose: its pack drops where they died, once
                    // the ground there is loaded (a backpack in an unloaded chunk is never saved).
                    if (!carrier.Risen && !Enabled)
                    {
                        if (Loaded(carrier.Position))
                        {
                            carriers.RemoveAt(i);
                            DropPack(carrier, carrier.Position);
                            WorldSave.Soon();
                        }

                        continue;
                    }

                    // Its area unloaded: back once a player is near and the ground there is loaded.
                    // A body still to rise when the world last stopped rises now, as one came back.
                    if ((carrier.Risen || !rising.Any(r => r.Carrier == carrier)) && PlayerNear(world, carrier.Position) && Loaded(carrier.Position))
                    {
                        carrier.EntityId = Spawn(carrier.Look, carrier.Position, 0f)?.entityId ?? -1;
                        carrier.Risen = true;
                    }

                    continue;
                }

                Entity entity = world.GetEntity(carrier.EntityId);
                if (entity is EntityAlive alive && !Npcs.Gone(alive) && alive.IsAlive())
                {
                    carrier.Position = alive.position;
                    continue;
                }

                if (entity is EntityAlive dead && dead.IsDead())
                {
                    carriers.RemoveAt(i);
                    DropPack(carrier, dead.position);
                }
                else
                {
                    // Unloaded with its area. Its look goes with it until it comes back.
                    Looks.Remove(carrier.EntityId);
                    carrier.EntityId = -1;
                }

                WorldSave.Soon();
            }
        }

        private static bool DeathDropsPack
        {
            get
            {
                // The sandbox option vanilla reads (SandboxOptionManager sets it), not the old game pref.
                EntityPlayerLocal.DropOption option = EntityPlayerLocal.DropOnDeathOption;
                return option != EntityPlayerLocal.DropOption.None && option != EntityPlayerLocal.DropOption.DeleteAll;
            }
        }

        private static bool Loaded(Vector3 position) => GameManager.Instance.World?.GetChunkFromWorldPos(World.worldToBlockPos(position)) != null;

        private static bool PlayerNear(World world, Vector3 position)
        {
            foreach (EntityPlayer player in world.Players.list)
            {
                if (player.IsAlive() && (player.position - position).sqrMagnitude < ReturnRange * ReturnRange)
                {
                    return true;
                }
            }

            return false;
        }

        // Every client learns the look first, so the body is built right when it arrives.
        private static EntityCgTurned Spawn(TurnedLook look, Vector3 position, float yaw)
        {
            int classId = EntityClass.FromString(ClassName);
            if (!EntityClass.list.ContainsKey(classId))
            {
                Debug.LogWarning($"[ContestedGround] Missing entity class {ClassName}");
                return null;
            }

            int id = EntityFactory.nextEntityID++;
            Looks[id] = look;
            ConnectionManager connections = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (!connections.IsSinglePlayer)
            {
                // Every logged-in client, not just those already in the world: one still loading gets
                // the body with its first entities.
                foreach (ClientInfo client in connections.Clients.List.Where(c => c.loginDone))
                {
                    client.SendPackage(NetPackageManager.GetPackage<NetPackageCgTurnedLooks>().Setup(new Dictionary<int, TurnedLook> { [id] = look }));
                }
            }

            if (!(EntityFactory.CreateEntity(classId, id, position + Vector3.up * 0.2f, new Vector3(0f, yaw, 0f)) is EntityCgTurned turned))
            {
                Looks.Remove(id);
                return null;
            }

            turned.SetSpawnerSource(EnumSpawnerSource.Dynamic);
            GameManager.Instance.World.SpawnEntityInWorld(turned);
            NpcDebug.Log(turned, $"rises: {look.Name}");
            return turned;
        }

        /// <summary>
        /// Server: a player respawning after death has had their death pack sent already; a pack
        /// from them after this is a different one (dropped on quitting, say).
        /// </summary>
        internal static void OnPlayerSpawned(EntityPlayer player, RespawnType reason)
        {
            if (player == null || reason != RespawnType.Died)
            {
                return;
            }

            foreach (Carrier carrier in carriers.Where(c => c.PlayerId == player.entityId))
            {
                carrier.PackUntil = 0f;
            }
        }

        /// <summary>
        /// Server: a player is being told again that they bled out (their game missed it before
        /// they dropped). Their death pack comes now, so the newest carrier from them waits again.
        /// </summary>
        internal static void ExpectPackAgain(EntityPlayer player)
        {
            Carrier carrier = carriers.LastOrDefault(c => c.PlayerId == player.entityId && c.Pack.Count == 0);
            if (carrier != null && DeathDropsPack)
            {
                carrier.PackUntil = Time.time + PackWait;
                carrier.PackMinId = EntityFactory.nextEntityID;
                carrier.DeathPosition = player.position;
            }
        }

        /// <summary>Server: every turned body's look, for a client joining.</summary>
        internal static void SendLooks(ClientInfo client)
        {
            if (client == null)
            {
                return;
            }

            World world = GameManager.Instance.World;
            Dictionary<int, TurnedLook> live = Looks.Where(l => world?.GetEntity(l.Key) != null).ToDictionary(l => l.Key, l => l.Value);
            if (live.Count > 0)
            {
                client.SendPackage(NetPackageManager.GetPackage<NetPackageCgTurnedLooks>().Setup(live));
            }
        }

        // Vanilla's death backpack reaches the server as an entity to spawn. A turned player's
        // body carries it instead, so the pack is where the body goes.
        [HarmonyPatch(typeof(World), nameof(World.SpawnEntityInWorld))]
        private static class TakeDeathPack
        {
            private static void Postfix(Entity _entity)
            {
                if (_entity is EntityBackpack pack && pack.RefPlayerId != -1 && IsServer && CarrierFor(pack) != null)
                {
                    // Not from inside the spawn: next frame.
                    packsToTake.Add(pack);
                }
            }
        }

        // The carrier waiting for this pack: its player's, from a death just now, near where they
        // died, and a pack made after it.
        private static Carrier CarrierFor(EntityBackpack pack)
        {
            if (droppedPacks.Contains(pack.entityId))
            {
                return null;
            }

            return carriers.LastOrDefault(c => c.PlayerId == pack.RefPlayerId && Time.time < c.PackUntil
                && pack.entityId >= c.PackMinId && (pack.position - c.DeathPosition).sqrMagnitude < PackReach * PackReach);
        }

        private static void TakePack(EntityBackpack pack)
        {
            Carrier carrier = CarrierFor(pack);
            if (carrier == null || pack.bag == null || Npcs.Gone(pack))
            {
                return;
            }

            pack.bag.PerformActionOnSlots(stack =>
            {
                if (!stack.IsEmpty())
                {
                    carrier.Pack.Add(stack.Clone());
                }
            });
            carrier.PackUntil = 0f;
            pack.bag.Clear();
            pack.removeBackpack("turned");
            // Removing it took its marker off their map; vanilla's Spawn Near Backpack goes by
            // that marker, so put it back where they died until the body drops the pack.
            PersistentPlayerData owner = OwnerData(carrier);
            if (owner != null)
            {
                owner.AddDroppedBackpack(pack.entityId, new Vector3i(carrier.DeathPosition), GameUtils.WorldTimeToTotalMinutes(GameManager.Instance.World.worldTime));
                carrier.MarkerId = pack.entityId;
                SendMarkers(carrier, owner);
            }

            NpcDebug.Log(GameManager.Instance.World.GetEntity(carrier.EntityId), $"carries {carrier.Look.Name}'s pack: {carrier.Pack.Count} stacks");
            WorldSave.Soon();
        }

        private static PersistentPlayerData OwnerData(Carrier carrier)
        {
            PersistentPlayerList players = GameManager.Instance.persistentPlayers;
            return players?.Players.Values.FirstOrDefault(p => p.EntityId == carrier.PlayerId)
                ?? (string.IsNullOrEmpty(carrier.OwnerKey) ? null : players?.Players.Values.FirstOrDefault(p => p.PrimaryId?.CombinedString == carrier.OwnerKey));
        }

        // Their map's backpack markers, to their game, the way vanilla sends them.
        private static void SendMarkers(Carrier carrier, PersistentPlayerData owner)
        {
            World world = GameManager.Instance.World;
            if (world?.GetEntity(carrier.PlayerId) is EntityPlayerLocal host && GameManager.Instance.persistentLocalPlayer != null)
            {
                host.SetDroppedBackpackPositions(GameManager.Instance.persistentLocalPlayer.GetDroppedBackpackPositions());
            }
            else if (world?.GetEntity(carrier.PlayerId) is EntityPlayer player && owner.EntityId == player.entityId)
            {
                SingletonMonoBehaviour<ConnectionManager>.Instance.SendPackage(
                    NetPackageManager.GetPackage<NetPackagePlayerSetBackpackPosition>().Setup(player.entityId, owner.GetDroppedBackpackPositions()), false, player.entityId);
            }
        }

        // The pack drops where the body fell, as the player's backpack, marked on their map.
        private static void DropPack(Carrier carrier, Vector3 position)
        {
            // The marker kept at the death site goes: the pack is here now.
            PersistentPlayerData previous = carrier.MarkerId != -1 ? OwnerData(carrier) : null;
            previous?.TryRemoveDroppedBackpack(carrier.MarkerId);
            carrier.MarkerId = -1;

            if (carrier.Pack.Count == 0)
            {
                return;
            }

            if (!(EntityFactory.CreateEntity("Backpack".GetHashCode(), position + Vector3.up) is EntityBackpack pack))
            {
                return;
            }

            foreach (ItemStack stack in carrier.Pack)
            {
                pack.bag.AddItem(stack);
            }

            pack.RefPlayerId = carrier.PlayerId;
            // The way vanilla drops a death backpack: SpawnEntityServer also records it on the
            // owner's map, wherever they are.
            EntityCreationData data = new EntityCreationData(pack)
            {
                entityName = string.Format(Localization.Get("playersBackpack"), carrier.Look.Name),
                id = -1,
            };
            int id = EntityFactory.nextEntityID;
            droppedPacks.Add(id);
            Entity dropped = GameManager.Instance.SpawnEntityServer(data);
            if (dropped != null && dropped.entityId != id)
            {
                droppedPacks.Add(dropped.entityId);
            }

            pack.OnEntityUnload();
            PersistentPlayerList players = GameManager.Instance.persistentPlayers;
            // Vanilla marks it for the persistent player whose live entity id matches; one who
            // logged out has -1 there.
            if (dropped != null && players != null && !players.Players.Values.Any(p => p.EntityId == carrier.PlayerId) && !string.IsNullOrEmpty(carrier.OwnerKey))
            {
                // Vanilla only finds an owner who is online: mark it for an offline one too.
                PersistentPlayerData owner = players.Players.Values.FirstOrDefault(p => p.PrimaryId?.CombinedString == carrier.OwnerKey);
                owner?.AddDroppedBackpack(dropped.entityId, new Vector3i(dropped.position), GameUtils.WorldTimeToTotalMinutes(GameManager.Instance.World.worldTime));
            }

            // Vanilla refreshes the map of a host's own player itself; the old marker's removal
            // goes to a remote one here.
            PersistentPlayerData ownerNow = OwnerData(carrier);
            if (ownerNow != null)
            {
                SendMarkers(carrier, ownerNow);
            }
        }

        /// <summary>
        /// Turrets and motion sensors treat the turned as zombies, not as strangers (vanilla goes
        /// by C# type, and they're NPCs underneath).
        /// </summary>
        [HarmonyPatch]
        private static class TrapsSeeZombies
        {
            [HarmonyPrefix]
            [HarmonyPatch(typeof(AutoTurretFireController), nameof(AutoTurretFireController.shouldIgnoreTarget))]
            private static bool Turret(AutoTurretFireController __instance, Entity _target, ref bool __result)
            {
                if (!(_target is EntityCgTurned))
                {
                    return true;
                }

                __result = Vector3.Dot(_target.position - __instance.TileEntity.ToWorldPos().ToVector3(), __instance.Cone.transform.forward) > 0f
                    || !_target.IsAlive() || !__instance.TileEntity.TargetZombies;
                return false;
            }

            [HarmonyPrefix]
            [HarmonyPatch(typeof(MotionSensorController), nameof(MotionSensorController.shouldIgnoreTarget))]
            private static bool Sensor(MotionSensorController __instance, Entity _target, ref bool __result)
            {
                if (!(_target is EntityCgTurned))
                {
                    return true;
                }

                __result = Vector3.Dot(_target.position - __instance.TileEntity.ToWorldPos().ToVector3(), __instance.Cone.transform.forward) > 0f
                    || !_target.IsAlive() || !__instance.TileEntity.TargetZombies;
                return false;
            }
        }

        /// <summary>
        /// The armor a turned body wears is only its look: it doesn't soak up damage, so a
        /// player's wardrobe (or what they happened to wear) can't make their body harder to kill.
        /// </summary>
        [HarmonyPatch]
        private static class TurnedArmorIsJustALook
        {
            [HarmonyPrefix]
            [HarmonyPatch(typeof(Equipment), nameof(Equipment.CalcDamage))]
            private static bool Damage(Equipment __instance) => !(__instance.m_entity is EntityCgTurned);

            // Nor anything else it would give (more health, speed...).
            [HarmonyPrefix]
            [HarmonyPatch(typeof(Equipment), nameof(Equipment.ModifyValue))]
            private static bool Effects(Equipment __instance) => !(__instance.m_entity is EntityCgTurned);
        }

        /// <summary>Zombies leave the turned alone: the agent in them knows its own.</summary>
        [HarmonyPatch(typeof(EAITarget), "check")]
        private static class ZombiesIgnoreTurned
        {
            private static void Postfix(EAITarget __instance, EntityAlive _e, ref bool __result)
            {
                if (__result && _e is EntityCgTurned && __instance.theEntity is EntityZombie)
                {
                    __result = false;
                }
            }
        }

        /// <summary>Server: one line per turned player body, for the test command.</summary>
        internal static string Report()
        {
            if (carriers.Count == 0 && rising.Count == 0)
            {
                return $"Turning is {(Enabled ? "on" : "off")}. Nobody is rising or carrying a pack.";
            }

            float now = Time.time;
            IEnumerable<string> lines = rising.Select(r => $"{r.Look.Name} rises in {Mathf.Max(0f, r.At - now):0.0}s at {r.Position.x:0} {r.Position.y:0} {r.Position.z:0}")
                .Concat(carriers.Select(c => $"{c.Look.Name}'s body ({(c.EntityId != -1 ? $"entity {c.EntityId}" : "not spawned")}) carries {c.Pack.Count} stacks at {c.Position.x:0} {c.Position.y:0} {c.Position.z:0}"));
            return $"Turning is {(Enabled ? "on" : "off")}.\n" + string.Join("\n", lines);
        }
    }

    /// <summary>Server to clients: turned bodies' looks, sent before the bodies spawn.</summary>
    [Preserve]
    public class NetPackageCgTurnedLooks : NetPackage
    {
        private readonly Dictionary<int, TurnedLook> looks = new Dictionary<int, TurnedLook>();

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageCgTurnedLooks Setup(Dictionary<int, TurnedLook> _looks)
        {
            looks.Clear();
            foreach (KeyValuePair<int, TurnedLook> entry in _looks)
            {
                looks[entry.Key] = entry.Value;
            }

            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            looks.Clear();
            int count = _reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                int id = _reader.ReadInt32();
                looks[id] = TurnedLook.Read(_reader);
            }
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter writer = _writer;
            writer.Write(looks.Count);
            foreach (KeyValuePair<int, TurnedLook> entry in looks)
            {
                writer.Write(entry.Key);
                entry.Value.Write(writer);
            }
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
            {
                return;
            }

            foreach (KeyValuePair<int, TurnedLook> entry in looks)
            {
                Turning.Looks[entry.Key] = entry.Value;
            }
        }
    }
}

/// <summary>
/// A turned body: a dead faction NPC or player the agent got up again (Turning.cs). Built and
/// moving like an NPC, with the look it had in life, but on nobody's side: it goes after every
/// player and NPC it sees, and zombies leave it alone. Not a faction NPC for standing,
/// contracts, voices, or picking people up, and it doesn't go down: it's already dead.
/// In the global namespace because the game finds it by name from XML.
/// </summary>
[Preserve]
public class EntityCgTurned : EntityCgNpc
{
    private TurnedLook turnedLook;

    internal TurnedLook TurnedLook => turnedLook ??= Turning.Looks.TryGetValue(entityId, out TurnedLook look) ? look : null;

    internal override NpcLook PickLook()
    {
        TurnedLook look = TurnedLook;
        if (look == null)
        {
            return NpcLooks.For(entityId, null, NpcRole.Melee);
        }

        return look.FromPlayer ? new NpcLook { IsMale = look.IsMale } : look.Npc;
    }

    internal override Archetype BodyArchetype()
    {
        PlayerProfile profile = TurnedLook?.FromPlayer == true ? TurnedLook.ReadProfile() : null;
        return profile != null ? profile.CreateTempArchetype() : base.BodyArchetype();
    }

    internal override void Dress()
    {
        TurnedLook look = TurnedLook;
        if (look == null || !look.FromPlayer)
        {
            base.Dress();
            return;
        }

        foreach (KeyValuePair<string, int> piece in look.Armor)
        {
            ItemClass item = ItemClass.GetItemClass(piece.Key, true);
            if (item is ItemClassArmor armor)
            {
                equipment.SetSlotItem((int)armor.EquipSlot, new ItemValue(item.Id, piece.Value, piece.Value));
            }
        }
    }

    internal override bool Talks => false;

    public override void CopyPropertiesFromEntityClass()
    {
        base.CopyPropertiesFromEntityClass();
        walkType = TurnedBody.GaitFor(entityId).Type;
        // The dead don't call out in pain like the living.
        soundHurt = IsMale ? "zombiemalepain" : "zombiefemalepain";
        soundHurtSmall = soundHurt;
        soundDeath = IsMale ? "zombiemaledeath" : "zombiefemaledeath";
        soundRandom = IsMale ? "zombiemaleroam" : "zombiefemaleroam";
        soundAlert = IsMale ? "zombiemalealert" : "zombiefemalealert";
        soundAttack = IsMale ? "zombiemaleattack" : "zombiefemaleattack";
    }

    public override string LocalizedEntityName
    {
        get
        {
            string name = TurnedLook?.Name;
            return string.IsNullOrEmpty(name) ? Localization.Get("cgTurned") : string.Format(Localization.Get("cgTurnedNamed"), name);
        }
    }

    public override string EntityName => LocalizedEntityName;

    // Gone when nobody's near, like a zombie. A player's body comes back with its pack later
    // (Turning.Update).
    public override bool canDespawn() => true;

    // Never saved with the chunk, alive or dead: a player's body comes back from the mod's own
    // save with its look, and a chunk-saved one would load without it.
    public override bool IsSavedToFile() => false;

    public override void OnEntityUnload()
    {
        base.OnEntityUnload();
        // The server forgets it; clients keep it in case the body comes back into view, since
        // the server only sends looks when a body rises and when a player spawns in.
        if (SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
        {
            Turning.Looks.Remove(entityId);
        }
    }
}
