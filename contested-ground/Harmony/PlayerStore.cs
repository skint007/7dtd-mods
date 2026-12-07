using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;
using HarmonyLib;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>One player's faction state as the server keeps it.</summary>
    internal sealed class PlayerRecord
    {
        // Faction id -> standing. A faction missing here is at its starting standing.
        internal readonly Dictionary<string, int> Standing = new Dictionary<string, int>();
        internal Faction Member;
        internal ContractType Contract;
        internal int ContractBase;
        internal Faction ContractGiver;
        // A player from before the server kept this state: their cvars are imported once, the
        // first time the server sees them.
        internal bool Pending;

        internal int StandingWith(Faction faction) => Standing.TryGetValue(faction.Id, out int value) ? value : faction.StartingStanding;
    }

    /// <summary>
    /// The server's copy of every player's standing, membership and contract, keyed by their
    /// persistent id and saved in ContestedGround.xml with the bases. It's the source of truth:
    /// the matching player cvars are only a copy the server pushes for the client's UI, since
    /// vanilla lets clients change their cvars and saves remote players from what the client sends.
    /// Server (or host) only.
    /// </summary>
    internal static class PlayerStore
    {
        private static readonly Dictionary<string, PlayerRecord> records = new Dictionary<string, PlayerRecord>();
        // Players the persistent player list can't name yet. Kept for the session, never saved.
        private static readonly Dictionary<int, PlayerRecord> unnamed = new Dictionary<int, PlayerRecord>();

        /// <summary>Whether the store is up, so server code reads it instead of the cvars.</summary>
        internal static bool Active { get; private set; }

        /// <summary>Changed since the last save.</summary>
        internal static bool Dirty;

        /// <summary>
        /// Starts an empty store in which every player the save already knows imports their cvars
        /// once. Loading a save that has the players section replaces this.
        /// </summary>
        internal static void Start()
        {
            records.Clear();
            unnamed.Clear();
            foreach (PlatformUserIdentifierAbs id in GameManager.Instance.persistentPlayers?.Players.Keys ?? (IEnumerable<PlatformUserIdentifierAbs>)new PlatformUserIdentifierAbs[0])
            {
                records[id.CombinedString] = new PlayerRecord { Pending = true };
            }

            // Vanilla drops long-gone players from players.xml but keeps their character, named
            // by the same id, so they still get their import when they come back.
            try
            {
                string dir = GameIO.GetPlayerDataDir();
                if (Directory.Exists(dir))
                {
                    foreach (string file in Directory.GetFiles(dir, "*." + PlayerDataFile.EXT))
                    {
                        string id = Path.GetFileNameWithoutExtension(file);
                        if (PlatformUserIdentifierAbs.TryFromCombinedString(id, out _))
                        {
                            records[id] = new PlayerRecord { Pending = true };
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ContestedGround] Couldn't list the player saves: {ex.Message}");
            }

            Dirty = records.Count > 0;
            Active = true;
        }

        internal static void Stop()
        {
            Active = false;
            Dirty = false;
            records.Clear();
            unnamed.Clear();
        }

        /// <summary>A player's record, created (or imported from their cvars) the first time.</summary>
        internal static PlayerRecord Of(EntityPlayer player)
        {
            string id = GameManager.Instance.persistentPlayers?.GetPlayerDataFromEntityID(player.entityId)?.PrimaryId?.CombinedString;
            if (id == null)
            {
                if (!unnamed.TryGetValue(player.entityId, out PlayerRecord temp))
                {
                    Debug.LogWarning($"[ContestedGround] No persistent id for player {player.entityId} yet; their faction state won't be saved.");
                    unnamed[player.entityId] = temp = new PlayerRecord();
                }

                return temp;
            }

            if (!records.TryGetValue(id, out PlayerRecord record))
            {
                records[id] = record = new PlayerRecord();
                Dirty = true;
            }

            if (record.Pending)
            {
                Import(record, player.Buffs.CVars);
                Debug.Log($"[ContestedGround] Imported {id}'s faction state from their cvars.");
            }

            return record;
        }

        /// <summary>Fills a pending record from a player's cvars, as the old versions kept them.</summary>
        internal static void Import(PlayerRecord record, IDictionary<string, float> cvars)
        {
            float Read(string name) => cvars.TryGetValue(name, out float value) ? value : 0f;
            foreach (Faction faction in Factions.All)
            {
                if (cvars.ContainsKey(faction.StandingCVar))
                {
                    record.Standing[faction.Id] = Mathf.Clamp(Mathf.RoundToInt(Read(faction.StandingCVar)), Factions.MinStanding, Factions.MaxStanding);
                }
            }

            record.Member = Factions.ByIndex(Mathf.RoundToInt(Read(Factions.MemberCVar)));
            record.Contract = (ContractType)Mathf.RoundToInt(Read(Contracts.TypeCVar));
            record.ContractBase = Mathf.RoundToInt(Read(Contracts.BaseCVar));
            record.ContractGiver = Factions.ByIndex(Mathf.RoundToInt(Read(Contracts.GiverCVar)));
            record.Pending = false;
            Dirty = true;
        }

        /// <summary>Marks a player's record changed: it saves later, and the cvar copy goes out now.</summary>
        internal static void Changed(EntityPlayer player)
        {
            Dirty = true;
            Push(player);
        }

        /// <summary>
        /// Copies a player's record to their cvars, which the game sends to their client. Forced
        /// sends go out even when the server's copy already matches, since vanilla's buff sync
        /// can overwrite the server's copy with the client's, stale or edited.
        /// </summary>
        internal static void Push(EntityPlayer player)
        {
            PlayerRecord record = Of(player);
            foreach (Faction faction in Factions.All)
            {
                // Vanilla leaves cvars that are exactly 0 out of the player save, which would
                // bring a standing of 0 back as the starting standing. A hair above 0 reads as 0.
                int value = record.StandingWith(faction);
                Set(player, faction.StandingCVar, value == 0 ? 0.01f : value);
            }

            Set(player, Factions.MemberCVar, record.Member?.Index ?? 0);
            Set(player, Contracts.TypeCVar, (int)record.Contract);
            Set(player, Contracts.BaseCVar, record.ContractBase);
            Set(player, Contracts.GiverCVar, record.ContractGiver?.Index ?? 0);
        }

        private static void Set(EntityPlayer player, string cvar, float value)
        {
            player.Buffs.SetCustomVar(cvar, value, _forceSendToClients: true);
        }

        /// <summary>Whether a cvar is one only the server may change. Cvar names ignore case.</summary>
        internal static bool ServerOwned(string cvar)
        {
            bool Is(string name) => string.Equals(cvar, name, StringComparison.OrdinalIgnoreCase);
            return cvar != null && (cvar.StartsWith("cgStanding_", StringComparison.OrdinalIgnoreCase) || Is(Factions.MemberCVar)
                || Is(Contracts.TypeCVar) || Is(Contracts.BaseCVar) || Is(Contracts.GiverCVar) || Is(NpcSpawner.HuntedCVar));
        }

        /// <summary>Reads the saved players section, replacing what <see cref="Start"/> set up.</summary>
        internal static void Read(XmlElement section)
        {
            // Read everything first, so a bad entry leaves the import-everyone start in place.
            Dictionary<string, PlayerRecord> read = new Dictionary<string, PlayerRecord>();
            foreach (XmlElement e in section.SelectNodes("Player"))
            {
                PlayerRecord record = new PlayerRecord { Pending = e.GetAttribute("pending") == "true" };
                foreach (Faction faction in Factions.All)
                {
                    if (e.HasAttribute(faction.Id))
                    {
                        record.Standing[faction.Id] = Int(e, faction.Id);
                    }
                }

                record.Member = Factions.Find(e.GetAttribute("member"));
                record.Contract = e.HasAttribute("contract") ? (ContractType)Int(e, "contract") : ContractType.None;
                record.ContractBase = e.HasAttribute("contractBase") ? Int(e, "contractBase") : 0;
                record.ContractGiver = Factions.Find(e.GetAttribute("contractGiver"));
                read[e.GetAttribute("id")] = record;
            }

            records.Clear();
            foreach (KeyValuePair<string, PlayerRecord> entry in read)
            {
                records[entry.Key] = entry.Value;
            }

            Dirty = false;
        }

        internal static void Write(XmlDocument doc, XmlElement root)
        {
            XmlElement section = doc.CreateElement("Players");
            root.AppendChild(section);
            foreach (KeyValuePair<string, PlayerRecord> entry in records)
            {
                PlayerRecord record = entry.Value;
                XmlElement e = doc.CreateElement("Player");
                e.SetAttribute("id", entry.Key);
                if (record.Pending)
                {
                    e.SetAttribute("pending", "true");
                }
                else
                {
                    foreach (KeyValuePair<string, int> standing in record.Standing)
                    {
                        e.SetAttribute(standing.Key, standing.Value.ToString(CultureInfo.InvariantCulture));
                    }

                    if (record.Member != null)
                    {
                        e.SetAttribute("member", record.Member.Id);
                    }

                    if (record.Contract != ContractType.None)
                    {
                        e.SetAttribute("contract", ((int)record.Contract).ToString(CultureInfo.InvariantCulture));
                        e.SetAttribute("contractBase", record.ContractBase.ToString(CultureInfo.InvariantCulture));
                        e.SetAttribute("contractGiver", record.ContractGiver?.Id ?? "");
                    }
                }

                section.AppendChild(e);
            }
        }

        private static int Int(XmlElement e, string name) => int.Parse(e.GetAttribute(name), CultureInfo.InvariantCulture);

        /// <summary>
        /// A returning player's one-time import reads their cvars as their own saved character
        /// set them, just before the player enters the world. After that, vanilla's buff sync
        /// would let any client change them, without checking who sent it.
        /// </summary>
        [HarmonyPatch(typeof(World), nameof(World.SpawnEntityInWorld))]
        private static class ImportOnSpawn
        {
            private static void Prefix(Entity _entity)
            {
                if (Active && _entity is EntityPlayer player)
                {
                    Of(player);
                }
            }
        }

        /// <summary>
        /// Vanilla applies a client's cvar change to any entity, without checking who sent it, so
        /// a modified client could set its own standing or membership, or someone else's. Changes
        /// to the server-owned cvars that come from clients are dropped.
        /// </summary>
        [HarmonyPatch(typeof(NetPackageModifyCVar), nameof(NetPackageModifyCVar.ProcessPackage))]
        private static class DropClientChanges
        {
            // Senders already logged, so a client sending these over and over can't flood the log.
            private static readonly HashSet<string> logged = new HashSet<string>();

            private static bool Prefix(NetPackageModifyCVar __instance)
            {
                if (!SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer || !ServerOwned(__instance.cvarName))
                {
                    return true;
                }

                if (__instance.Sender != null && logged.Add(__instance.Sender.InternalId?.CombinedString ?? __instance.Sender.entityId.ToString()))
                {
                    Debug.LogWarning($"[ContestedGround] Dropping changes to faction cvars from {__instance.Sender}.");
                }

                return false;
            }
        }
    }
}
