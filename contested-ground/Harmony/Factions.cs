using System.Collections.Generic;
using System.Linq;

namespace ContestedGround
{
    /// <summary>Standing ranks, from worst to best. See <see cref="Factions.RankOf"/>.</summary>
    internal enum Rank
    {
        Hostile,
        Unfriendly,
        Neutral,
        Friendly,
        Honored,
    }

    /// <summary>
    /// One faction. Id is used in cvar names, saves, and console commands. NpcFaction is the
    /// npc.xml faction its NPCs belong to. Who they fight comes from Rivals.
    ///
    /// A player faction is a spare slot that ships with its NPC classes, uniform and color, and
    /// is inactive until a player founds it (PlayerFactions.cs). Then it has the name they gave
    /// it. Inactive slots are left out of everything players see, and nobody is their ally or rival.
    /// </summary>
    internal sealed class Faction
    {
        internal readonly int Index;
        internal readonly string Id;
        // A player faction's name is the one its founder picked. A disbanded one keeps it until the
        // slot is founded again; a slot never founded goes by its own.
        internal string Name;
        internal readonly string NpcFaction;
        internal readonly int StartingStanding;
        // Map and chat color, as "RRGGBB".
        internal readonly string Color;
        internal readonly HashSet<string> Allies = new HashSet<string>();
        internal readonly HashSet<string> Rivals = new HashSet<string>();
        // A player faction slot's own name, like "Rose Banner", which it goes by while free. Null
        // for the NPC factions.
        internal readonly string SlotName;
        // The NPC factions always are; a player faction from its founding until it disbands.
        internal bool Active;

        internal bool PlayerMade => SlotName != null;

        internal Faction(int index, string id, string name, string npcFaction, int startingStanding, string color, string slotName = null)
        {
            Index = index;
            Id = id;
            Name = name;
            NpcFaction = npcFaction;
            StartingStanding = startingStanding;
            Color = color;
            SlotName = slotName;
            Active = slotName == null;
        }

        /// <summary>Player cvar holding standing with this faction, from -100 to 100.</summary>
        internal string StandingCVar => "cgStanding_" + Id;

        internal bool IsRivalOf(Faction other) => other != null && other != this && Active && other.Active && Rivals.Contains(other.Id);

        internal bool IsAllyOf(Faction other) => other != null && other != this && Active && other.Active && Allies.Contains(other.Id);
    }

    /// <summary>
    /// The faction table and the standing rules. Relationships are symmetric: declaring A an ally
    /// or rival of B also makes B one of A. The table never changes size, so indexes stay good in
    /// cvars and network packages; player faction slots switch on and off instead.
    /// </summary>
    internal static class Factions
    {
        internal const int MinStanding = -100;
        internal const int MaxStanding = 100;

        // Player cvar holding the 1-based index of the faction the player joined, or 0.
        internal const string MemberCVar = "cgFaction";

        /// <summary>Every faction, player faction slots included, whether founded or not.</summary>
        internal static readonly List<Faction> All = new List<Faction>();
        private static readonly Dictionary<string, Faction> byId = new Dictionary<string, Faction>();

        /// <summary>The factions in play: the NPC ones and the founded player factions.</summary>
        internal static IEnumerable<Faction> Active => All.Where(f => f.Active);

        /// <summary>The player faction slots, founded or free.</summary>
        internal static IEnumerable<Faction> Slots => All.Where(f => f.PlayerMade);

        static Factions()
        {
            Add("whiteriver", "Whiteriver", "whiteriver", 0, "3F8FD8");
            Add("duke", "The Duke", "duke", 0, "C8A040");
            Add("traders", "Free Traders", "trader", 10, "50B050");
            Add("bandits", "Bandits", "bandits", -60, "C04040");
            // Player faction slots. Each one's uniform is in NpcLooks; Config has its NPC classes,
            // quartermaster info and map marker.
            Add("player1", "Rose Banner", "none", 0, "D0569C", "Rose Banner");
            Add("player2", "Violet Banner", "none", 0, "8A5CD0", "Violet Banner");
            Add("player3", "Teal Banner", "none", 0, "2FB5A8", "Teal Banner");

            Ally("whiteriver", "traders");
            Rival("whiteriver", "duke");
            Rival("duke", "traders");
            // The Bandits fight everyone, player factions too.
            foreach (Faction faction in All)
            {
                if (faction.Id != "bandits")
                {
                    Rival("bandits", faction.Id);
                }
            }
        }

        private static void Add(string id, string name, string npcFaction, int startingStanding, string color, string slotName = null)
        {
            Faction faction = new Faction(All.Count + 1, id, name, npcFaction, startingStanding, color, slotName);
            All.Add(faction);
            byId[id] = faction;
        }

        private static void Ally(string a, string b)
        {
            byId[a].Allies.Add(b);
            byId[b].Allies.Add(a);
        }

        private static void Rival(string a, string b)
        {
            byId[a].Rivals.Add(b);
            byId[b].Rivals.Add(a);
        }

        /// <summary>Frees every player faction slot, for a new game or a save without them.</summary>
        internal static void ResetSlots()
        {
            foreach (Faction slot in Slots)
            {
                slot.Active = false;
                slot.Name = slot.SlotName;
            }
        }

        /// <summary>
        /// A faction by its exact id, founded or not, as saves and NPC class names have it. Null
        /// for anything else: player-chosen names must never match here.
        /// </summary>
        internal static Faction ById(string id) => id != null && byId.TryGetValue(id, out Faction faction) ? faction : null;

        /// <summary>
        /// Finds a faction for a person typing: by id (any slot, founded or not) or by a
        /// case-insensitive prefix of an active faction's id or name.
        /// </summary>
        internal static Faction Find(string idOrName)
        {
            if (string.IsNullOrEmpty(idOrName))
            {
                return null;
            }

            if (byId.TryGetValue(idOrName, out Faction exact))
            {
                return exact;
            }

            // A whole name beats another faction's prefix: "Band" may be a player faction.
            string lower = idOrName.ToLowerInvariant();
            return Active.FirstOrDefault(f => f.Name.ToLowerInvariant() == lower)
                ?? Active.FirstOrDefault(f => f.Id.StartsWith(lower) || f.Name.ToLowerInvariant().StartsWith(lower));
        }

        /// <summary>Faction by 1-based index, as stored in <see cref="MemberCVar"/>. Null for 0.</summary>
        internal static Faction ByIndex(int index) => index >= 1 && index <= All.Count ? All[index - 1] : null;

        internal static Rank RankOf(int standing)
        {
            if (standing <= -50) return Rank.Hostile;
            if (standing <= -11) return Rank.Unfriendly;
            if (standing < 25) return Rank.Neutral;
            if (standing < 60) return Rank.Friendly;
            return Rank.Honored;
        }

        // Standing needed to join a faction.
        internal const int JoinStanding = 25;

        // Share of a standing change that spreads to a faction's allies (gain) and rivals (loss).
        internal const float AllyShare = 0.5f;
        internal const float RivalShare = 0.5f;
    }
}
