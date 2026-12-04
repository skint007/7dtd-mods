using System.Collections.Generic;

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
    /// npc.xml faction its NPCs belong to, which decides who they fight.
    /// </summary>
    internal sealed class Faction
    {
        internal readonly int Index;
        internal readonly string Id;
        internal readonly string Name;
        internal readonly string NpcFaction;
        internal readonly int StartingStanding;
        // Map and chat color, as "RRGGBB".
        internal readonly string Color;
        internal readonly HashSet<string> Allies = new HashSet<string>();
        internal readonly HashSet<string> Rivals = new HashSet<string>();

        internal Faction(int index, string id, string name, string npcFaction, int startingStanding, string color)
        {
            Index = index;
            Id = id;
            Name = name;
            NpcFaction = npcFaction;
            StartingStanding = startingStanding;
            Color = color;
        }

        /// <summary>Player cvar holding standing with this faction, from -100 to 100.</summary>
        internal string StandingCVar => "cgStanding_" + Id;

        internal bool IsRivalOf(Faction other) => other != null && other != this && Rivals.Contains(other.Id);

        internal bool IsAllyOf(Faction other) => other != null && other != this && Allies.Contains(other.Id);
    }

    /// <summary>
    /// The fixed faction table and the standing rules. Relationships are symmetric: declaring
    /// A an ally or rival of B also makes B one of A.
    /// </summary>
    internal static class Factions
    {
        internal const int MinStanding = -100;
        internal const int MaxStanding = 100;

        // Player cvar holding the 1-based index of the faction the player joined, or 0.
        internal const string MemberCVar = "cgFaction";

        internal static readonly List<Faction> All = new List<Faction>();
        private static readonly Dictionary<string, Faction> byId = new Dictionary<string, Faction>();

        static Factions()
        {
            Add("whiteriver", "Whiteriver", "whiteriver", 0, "3F8FD8");
            Add("duke", "The Duke", "duke", 0, "C8A040");
            Add("traders", "Free Traders", "trader", 10, "50B050");
            Add("bandits", "Bandits", "bandits", -60, "C04040");

            Ally("whiteriver", "traders");
            Rival("whiteriver", "duke");
            Rival("duke", "traders");
            foreach (Faction faction in All)
            {
                if (faction.Id != "bandits")
                {
                    Rival("bandits", faction.Id);
                }
            }
        }

        private static void Add(string id, string name, string npcFaction, int startingStanding, string color)
        {
            Faction faction = new Faction(All.Count + 1, id, name, npcFaction, startingStanding, color);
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

        /// <summary>Finds a faction by id or by a case-insensitive prefix of its id or name.</summary>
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

            string lower = idOrName.ToLowerInvariant();
            return All.Find(f => f.Id.StartsWith(lower) || f.Name.ToLowerInvariant().StartsWith(lower));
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
