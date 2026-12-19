using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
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
        // The contracts held, one per ContractSlot: the regular one and the story one.
        internal readonly HeldContract[] Jobs = { new HeldContract(), new HeldContract() };
        // Contracts that ended while the player was away or loading in, to tell them once they're back.
        internal readonly List<EndedAway> EndedAway = new List<EndedAway>();
        // A player from before the server kept this state: their cvars are imported once, the
        // first time the server sees them.
        internal bool Pending;
        // What they put in supply chests that repairs haven't used yet (Donations.cs).
        internal readonly List<Donation> Donations = new List<Donation>();
        // What they took out of supply chests that others had given, or nobody had. Putting the
        // item back repays these first, giving each donation back to its donor.
        internal readonly List<Donation> Taken = new List<Donation>();
        // Faction id -> what their used donations earned and how much of it was paid today.
        internal readonly Dictionary<string, DonationCredit> Credit = new Dictionary<string, DonationCredit>();
        // Dukes paid toward founding a faction that the server refused, kept for the next try.
        internal int FoundCredit;
        // How far they've got in the story (Story.cs), and the faction it's about: the one whose
        // scientist asked for them once Act 1 is over.
        internal StoryStep Story;
        internal Faction StoryFaction;
        // Hurt a faction NPC before reaching NpcSpawner.MinHuntLevel: hunt squads may come early.
        internal bool Instigated;

        internal int StandingWith(Faction faction) => Standing.TryGetValue(faction.Id, out int value) ? value : faction.StartingStanding;

        internal HeldContract Job(ContractSlot slot) => Jobs[(int)slot];

        // The regular contract, as the code before story contracts knew it.
        internal ContractType Contract { get => Jobs[0].Type; set => Jobs[0].Type = value; }

        internal int ContractBase { get => Jobs[0].Base; set => Jobs[0].Base = value; }

        internal Faction ContractGiver { get => Jobs[0].Giver; set => Jobs[0].Giver = value; }

        // The block a Bandit job points at, for the map marker. Not saved: the job finds it again.
        internal Vector3i? ContractTarget { get => Jobs[0].Target; set => Jobs[0].Target = value; }
    }

    /// <summary>Some of one item a player put in a supply chest, not used by repairs yet.</summary>
    internal sealed class Donation
    {
        internal Vector3i Chest;
        // The faction that owned the base when it was given: only that faction pays for it.
        internal string Faction;
        internal string Item;
        internal int Count;
        // When it was given, across all players: repairs use the oldest first.
        internal long Seq;
        // In a list of what a player took out (PlayerRecord.Taken): the id of whose donation it
        // was, or null for items nobody gave.
        internal string Owner;
    }

    /// <summary>A player's credit with one faction for donations its repairs used.</summary>
    internal sealed class DonationCredit
    {
        // Value of what was used and not yet paid as standing, kept to the fraction.
        internal double Dukes;
        // The game day Earned counts for.
        internal int Day;
        internal int Earned;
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

        /// <summary>The order number of the newest donation (<see cref="Donation.Seq"/>).</summary>
        internal static long LastDonation;

        /// <summary>The id a record is saved under, or null for one that isn't.</summary>
        internal static string IdOf(PlayerRecord record) => records.FirstOrDefault(entry => entry.Value == record).Key;

        /// <summary>The record saved under an id, or null.</summary>
        internal static PlayerRecord ById(string id) => id != null && records.TryGetValue(id, out PlayerRecord record) ? record : null;

        /// <summary>Every record, saved or not.</summary>
        internal static IEnumerable<PlayerRecord> All => records.Values.Concat(unnamed.Values);

        /// <summary>
        /// Starts an empty store in which every player the save already knows imports their cvars
        /// once. Loading a save that has the players section replaces this.
        /// </summary>
        internal static void Start()
        {
            records.Clear();
            unnamed.Clear();
            LastDonation = 0;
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
            // Not player factions: saves from before them can't hold standing with one.
            foreach (Faction faction in Factions.All.Where(f => !f.PlayerMade))
            {
                if (cvars.ContainsKey(faction.StandingCVar))
                {
                    record.Standing[faction.Id] = Mathf.Clamp(Mathf.RoundToInt(Read(faction.StandingCVar)), Factions.MinStanding, Factions.MaxStanding);
                }
            }

            // Never a player faction: saves from before them can't hold one, so only an edited cvar
            // or one that outlived a lost save could, and joining one takes its quartermaster.
            Faction member = Factions.ByIndex(Mathf.RoundToInt(Read(Factions.MemberCVar)));
            record.Member = member != null && !member.PlayerMade ? member : null;
            // Likewise a contract from one.
            Faction giver = Factions.ByIndex(Mathf.RoundToInt(Read(Contracts.GiverCVar)));
            bool contract = giver == null || !giver.PlayerMade;
            record.Contract = contract ? (ContractType)Mathf.RoundToInt(Read(Contracts.TypeCVar)) : ContractType.None;
            record.ContractBase = contract ? Mathf.RoundToInt(Read(Contracts.BaseCVar)) : 0;
            record.ContractGiver = contract ? giver : null;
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
            HeldContract story = record.Job(ContractSlot.Story);
            Set(player, Contracts.StoryTypeCVar, (int)story.Type);
            Set(player, Contracts.StoryBaseCVar, story.Base);
            Set(player, Contracts.StoryGiverCVar, story.Giver?.Index ?? 0);
            Set(player, PlayerFactions.CreditCVar, record.FoundCredit);
            Set(player, ContestedGround.Story.StepCVar, (int)record.Story);
            Set(player, ContestedGround.Story.FactionCVar, record.StoryFaction?.Index ?? 0);
            Vector3i target = record.ContractTarget ?? default;
            Set(player, Contracts.TargetXCVar, target.x);
            Set(player, Contracts.TargetYCVar, record.ContractTarget.HasValue ? target.y + 1 : 0);
            Set(player, Contracts.TargetZCVar, target.z);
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
                || Is(Contracts.TypeCVar) || Is(Contracts.BaseCVar) || Is(Contracts.GiverCVar) || Is(NpcSpawner.HuntedCVar)
                || Is(Contracts.TargetXCVar) || Is(Contracts.TargetYCVar) || Is(Contracts.TargetZCVar) || Is(PlayerFactions.CreditCVar)
                || Is(Contracts.StoryTypeCVar) || Is(Contracts.StoryBaseCVar) || Is(Contracts.StoryGiverCVar)
                || Is(ContestedGround.Story.StepCVar) || Is(ContestedGround.Story.FactionCVar)
                // A host's own first aid kit use while down (Downed.cs): no client may set it for them.
                || Is(Downed.FirstAidCVar));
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

                Faction member = Factions.ById(e.GetAttribute("member"));
                record.Member = member != null && member.Active ? member : null;
                record.Contract = e.HasAttribute("contract") ? (ContractType)Int(e, "contract") : ContractType.None;
                record.ContractBase = e.HasAttribute("contractBase") ? Int(e, "contractBase") : 0;
                // A contract from a player faction the save doesn't have founded is dropped.
                Faction giver = Factions.ById(e.GetAttribute("contractGiver"));
                if (giver != null && !giver.Active)
                {
                    Contracts.EndAway(record, record.Contract, ContractOutcome.CalledOff, "While you were away: the faction that gave you your contract is gone, so the contract is over.");
                    record.Contract = ContractType.None;
                    record.ContractBase = 0;
                    giver = null;
                }

                record.ContractGiver = giver;
                // The story contract likewise.
                HeldContract storyJob = record.Job(ContractSlot.Story);
                storyJob.Type = e.HasAttribute("storyContract") ? (ContractType)Int(e, "storyContract") : ContractType.None;
                storyJob.Base = e.HasAttribute("storyContractBase") ? Int(e, "storyContractBase") : 0;
                storyJob.Freed = e.GetAttribute("storyFreed") == "true";
                storyJob.Down = e.GetAttribute("storyDown") == "true";
                storyJob.LastSeen = TryVector(e.GetAttribute("storyLastSeen"));
                storyJob.Poi = TryVector(e.GetAttribute("storyPoi")) is Vector3 poi ? new Vector3i(Mathf.RoundToInt(poi.x), Mathf.RoundToInt(poi.y), Mathf.RoundToInt(poi.z)) : (Vector3i?)null;
                Faction storyGiver = Factions.ById(e.GetAttribute("storyContractGiver"));
                if (storyJob.Type != ContractType.None && (storyGiver == null || !storyGiver.Active))
                {
                    Contracts.EndAway(record, storyJob.Type, ContractOutcome.CalledOff, "While you were away: the faction that gave you your story contract is gone, so the contract is over.");
                    storyJob.Clear();
                }
                else
                {
                    storyJob.Giver = storyGiver;
                }

                foreach (XmlElement away in e.SelectNodes("EndedAway"))
                {
                    record.EndedAway.Add(new EndedAway { Type = (ContractType)Int(away, "type"), Outcome = (ContractOutcome)Int(away, "outcome"), Why = away.GetAttribute("why") });
                }
                record.FoundCredit = e.HasAttribute("foundCredit") ? Int(e, "foundCredit") : 0;
                record.Instigated = e.GetAttribute("instigated") == "true";
                // An unreadable step starts the story over rather than failing the whole save.
                record.Story = int.TryParse(e.GetAttribute("story"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int story) ? (StoryStep)story : StoryStep.None;
                // A story about a player faction the save doesn't have founded goes back to
                // Act 1, so the player's next faction asks for them.
                Faction storyFaction = Factions.ById(e.GetAttribute("storyFaction"));
                record.StoryFaction = storyFaction != null && storyFaction.Active ? storyFaction : null;
                if (record.Story >= StoryStep.Summoned && record.StoryFaction == null)
                {
                    record.Story = StoryStep.Broadcast;
                }
                foreach (XmlElement d in e.SelectNodes("Donation"))
                {
                    record.Donations.Add(new Donation { Chest = Vector3i.Parse(d.GetAttribute("chest")), Faction = d.GetAttribute("faction"),
                        Item = d.GetAttribute("item"), Count = Int(d, "count"), Seq = long.Parse(d.GetAttribute("seq"), CultureInfo.InvariantCulture) });
                }

                foreach (XmlElement t in e.SelectNodes("Taken"))
                {
                    record.Taken.Add(new Donation { Chest = Vector3i.Parse(t.GetAttribute("chest")), Faction = NullIfEmpty(t.GetAttribute("faction")), Item = t.GetAttribute("item"),
                        Count = Int(t, "count"), Seq = long.Parse(t.GetAttribute("seq"), CultureInfo.InvariantCulture), Owner = NullIfEmpty(t.GetAttribute("owner")) });
                }

                foreach (XmlElement c in e.SelectNodes("Credit"))
                {
                    record.Credit[c.GetAttribute("faction")] = new DonationCredit { Dukes = double.Parse(c.GetAttribute("dukes"), CultureInfo.InvariantCulture),
                        Day = Int(c, "day"), Earned = Int(c, "earned") };
                }

                read[e.GetAttribute("id")] = record;
            }

            // Taken out ones too, so a donation given back keeps a place no new one shares.
            LastDonation = read.Values.SelectMany(r => r.Donations.Concat(r.Taken)).Select(d => d.Seq).Where(seq => seq != long.MaxValue).DefaultIfEmpty(0).Max();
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

                    HeldContract story = record.Job(ContractSlot.Story);
                    if (story.Type != ContractType.None)
                    {
                        e.SetAttribute("storyContract", ((int)story.Type).ToString(CultureInfo.InvariantCulture));
                        e.SetAttribute("storyContractBase", story.Base.ToString(CultureInfo.InvariantCulture));
                        e.SetAttribute("storyContractGiver", story.Giver?.Id ?? "");
                        if (story.Freed)
                        {
                            e.SetAttribute("storyFreed", "true");
                        }

                        if (story.Down)
                        {
                            e.SetAttribute("storyDown", "true");
                        }

                        if (story.Poi is Vector3i poi)
                        {
                            e.SetAttribute("storyPoi", string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", poi.x, poi.y, poi.z));
                        }

                        if (story.LastSeen is Vector3 seen)
                        {
                            e.SetAttribute("storyLastSeen", string.Format(CultureInfo.InvariantCulture, "{0:0.##},{1:0.##},{2:0.##}", seen.x, seen.y, seen.z));
                        }
                    }

                    foreach (EndedAway away in record.EndedAway)
                    {
                        XmlElement a = doc.CreateElement("EndedAway");
                        a.SetAttribute("type", ((int)away.Type).ToString(CultureInfo.InvariantCulture));
                        a.SetAttribute("outcome", ((int)away.Outcome).ToString(CultureInfo.InvariantCulture));
                        a.SetAttribute("why", away.Why ?? "");
                        e.AppendChild(a);
                    }

                    if (record.FoundCredit > 0)
                    {
                        e.SetAttribute("foundCredit", record.FoundCredit.ToString(CultureInfo.InvariantCulture));
                    }

                    if (record.Instigated)
                    {
                        e.SetAttribute("instigated", "true");
                    }

                    if (record.Story != StoryStep.None)
                    {
                        e.SetAttribute("story", ((int)record.Story).ToString(CultureInfo.InvariantCulture));
                    }

                    if (record.StoryFaction != null)
                    {
                        e.SetAttribute("storyFaction", record.StoryFaction.Id);
                    }

                    foreach (Donation donation in record.Donations)
                    {
                        XmlElement d = doc.CreateElement("Donation");
                        d.SetAttribute("chest", $"{donation.Chest.x},{donation.Chest.y},{donation.Chest.z}");
                        d.SetAttribute("faction", donation.Faction);
                        d.SetAttribute("item", donation.Item);
                        d.SetAttribute("count", donation.Count.ToString(CultureInfo.InvariantCulture));
                        d.SetAttribute("seq", donation.Seq.ToString(CultureInfo.InvariantCulture));
                        e.AppendChild(d);
                    }

                    foreach (Donation taken in record.Taken)
                    {
                        XmlElement t = doc.CreateElement("Taken");
                        t.SetAttribute("chest", $"{taken.Chest.x},{taken.Chest.y},{taken.Chest.z}");
                        t.SetAttribute("item", taken.Item);
                        t.SetAttribute("count", taken.Count.ToString(CultureInfo.InvariantCulture));
                        t.SetAttribute("seq", taken.Seq.ToString(CultureInfo.InvariantCulture));
                        t.SetAttribute("faction", taken.Faction ?? "");
                        t.SetAttribute("owner", taken.Owner ?? "");
                        e.AppendChild(t);
                    }

                    foreach (KeyValuePair<string, DonationCredit> credit in record.Credit)
                    {
                        XmlElement c = doc.CreateElement("Credit");
                        c.SetAttribute("faction", credit.Key);
                        c.SetAttribute("dukes", credit.Value.Dukes.ToString("R", CultureInfo.InvariantCulture));
                        c.SetAttribute("day", credit.Value.Day.ToString(CultureInfo.InvariantCulture));
                        c.SetAttribute("earned", credit.Value.Earned.ToString(CultureInfo.InvariantCulture));
                        e.AppendChild(c);
                    }
                }

                section.AppendChild(e);
            }
        }

        // "x,y,z" as written above, or null.
        private static Vector3? TryVector(string text)
        {
            string[] parts = (text ?? "").Split(',');
            return parts.Length == 3 && float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
                && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
                && float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float z) ? new Vector3(x, y, z) : (Vector3?)null;
        }

        private static string NullIfEmpty(string value) => string.IsNullOrEmpty(value) ? null : value;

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
