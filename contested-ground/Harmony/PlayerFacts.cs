using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// One thing about a player that the server keeps in their record and copies to their client in
    /// cvars. Ask <see cref="Of"/> anywhere: the server answers from the record, a client from its copy.
    /// </summary>
    internal sealed class PlayerFact<T> : IPlayerFact
    {
        private readonly string[] cvars;
        private readonly Func<PlayerRecord, T> kept;
        private readonly Func<T, float[]> encode;
        private readonly Func<float?[], T> decode;

        /// <summary>
        /// <paramref name="encode"/> gives a value for each cvar, <paramref name="decode"/> takes them
        /// back, null for one that isn't set.
        /// </summary>
        internal PlayerFact(Func<PlayerRecord, T> kept, Func<T, float[]> encode, Func<float?[], T> decode, params string[] cvars)
        {
            this.kept = kept;
            this.encode = encode;
            this.decode = decode;
            this.cvars = cvars;
        }

        internal T Of(EntityPlayer player) => PlayerStore.Active
            ? kept(PlayerStore.Of(player))
            : Read(cvar => player.Buffs.HasCustomVar(cvar) ? player.Buffs.GetCustomVar(cvar) : (float?)null);

        /// <summary>The fact as a set of cvars has it.</summary>
        internal T Read(Func<string, float?> cvar) => decode(Array.ConvertAll(cvars, c => cvar(c)));

        public void Write(PlayerRecord record, Action<string, float> set)
        {
            float[] values = encode(kept(record));
            for (int i = 0; i < cvars.Length; i++)
            {
                set(cvars[i], values[i]);
            }
        }

        // Cvar names ignore case.
        public bool Uses(string cvar) => cvars.Contains(cvar, StringComparer.OrdinalIgnoreCase);
    }

    internal interface IPlayerFact
    {
        /// <summary>Gives each of its cvars the value the record has.</summary>
        void Write(PlayerRecord record, Action<string, float> set);

        bool Uses(string cvar);
    }

    /// <summary>
    /// Everything a client is told about its player's record, each with its cvar names and how it's
    /// written in them. Nothing else knows either: a new fact is one line here. The cvars are only a
    /// copy, since vanilla lets clients change them and saves remote players from what they send, so
    /// the server never reads one back (but see <see cref="Import"/>) and drops clients' changes to
    /// them (<see cref="ServerOwned"/>).
    /// </summary>
    internal static class PlayerFacts
    {
        private static readonly List<IPlayerFact> all = new List<IPlayerFact>();
        private static readonly Dictionary<Faction, PlayerFact<int>> standings = Factions.All.ToDictionary(f => f, StandingFact);

        internal static readonly PlayerFact<Faction> Member = OfFaction(r => r.Member, "cgFaction");

        /// <summary>The contracts held, by <see cref="ContractSlot"/>: what, at which base, for whom.</summary>
        internal static readonly PlayerFact<ContractType>[] ContractType =
        {
            Number(r => r.Contract, t => (int)t, n => (ContractType)n, "cgContract"),
            Number(r => r.Job(ContractSlot.Story).Type, t => (int)t, n => (ContractType)n, "cgStoryContract"),
        };

        internal static readonly PlayerFact<int>[] ContractBase =
        {
            Number(r => r.ContractBase, n => n, n => n, "cgContractBase"),
            Number(r => r.Job(ContractSlot.Story).Base, n => n, n => n, "cgStoryContractBase"),
        };

        internal static readonly PlayerFact<Faction>[] ContractGiver =
        {
            OfFaction(r => r.ContractGiver, "cgContractGiver"),
            OfFaction(r => r.Job(ContractSlot.Story).Giver, "cgStoryContractGiver"),
        };

        /// <summary>The block the regular contract points at. Y is written plus 1, so 0 means none.</summary>
        internal static readonly PlayerFact<Vector3i?> ContractTarget = Keep(new PlayerFact<Vector3i?>(r => r.ContractTarget,
            t => new float[] { t?.x ?? 0, t.HasValue ? t.Value.y + 1 : 0, t?.z ?? 0 },
            v => Round(v[1]) == 0 ? (Vector3i?)null : new Vector3i(Round(v[0]), Round(v[1]) - 1, Round(v[2])),
            "cgContractTX", "cgContractTY", "cgContractTZ"));

        /// <summary>Dukes paid toward founding a faction, kept for the next try.</summary>
        internal static readonly PlayerFact<int> FoundCredit = Number(r => r.FoundCredit, n => n, n => n, "cgFoundCredit");

        internal static readonly PlayerFact<StoryStep> StoryStep = Number(r => r.Story, s => (int)s, n => (StoryStep)n, "cgStoryStep");

        internal static readonly PlayerFact<Faction> StoryFaction = OfFaction(r => r.StoryFaction, "cgStoryFaction");

        /// <summary>Standing with a faction, -100 to 100.</summary>
        internal static PlayerFact<int> Standing(Faction faction) => standings[faction];

        // Vanilla leaves cvars that are exactly 0 out of the player save, which would bring a
        // standing of 0 back as the starting standing. A hair above 0 reads as 0.
        private static PlayerFact<int> StandingFact(Faction faction) => Keep(new PlayerFact<int>(r => r.StandingWith(faction),
            n => new[] { n == 0 ? 0.01f : n }, v => v[0].HasValue ? Round(v[0]) : faction.StartingStanding, "cgStanding_" + faction.Id));

        private static PlayerFact<T> Number<T>(Func<PlayerRecord, T> kept, Func<T, int> encode, Func<int, T> decode, string cvar) =>
            Keep(new PlayerFact<T>(kept, value => new float[] { encode(value) }, v => decode(Round(v[0])), cvar));

        // As its 1-based index, 0 for none.
        private static PlayerFact<Faction> OfFaction(Func<PlayerRecord, Faction> kept, string cvar) => Number(kept, f => f?.Index ?? 0, Factions.ByIndex, cvar);

        private static PlayerFact<T> Keep<T>(PlayerFact<T> fact)
        {
            all.Add(fact);
            return fact;
        }

        private static int Round(float? value) => Mathf.RoundToInt(value ?? 0f);

        /// <summary>Gives every fact's cvars the value the record has.</summary>
        internal static void Write(PlayerRecord record, Action<string, float> set) => all.ForEach(fact => fact.Write(record, set));

        /// <summary>
        /// Whether a cvar is one only the server may change: the facts', and two more it sets itself,
        /// who hunts a player and a host's own first aid kit use while down (no client may set that
        /// for them).
        /// </summary>
        internal static bool ServerOwned(string cvar) => cvar != null
            && (all.Any(fact => fact.Uses(cvar)) || cvar.Equals(NpcSpawner.HuntedCVar, StringComparison.OrdinalIgnoreCase) || cvar.Equals(Downed.FirstAidCVar, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Fills a pending record from a player's cvars, as the versions before the server kept
        /// records left them: the one time they're believed. Those knew no player factions, so one
        /// there can only be an edited cvar or one that outlived a lost save, and joining one takes
        /// its quartermaster.
        /// </summary>
        internal static void Import(PlayerRecord record, IDictionary<string, float> cvars)
        {
            float? Cvar(string name) => cvars.TryGetValue(name, out float value) ? value : (float?)null;
            foreach (Faction faction in Factions.All.Where(f => !f.PlayerMade))
            {
                int standing = Mathf.Clamp(Standing(faction).Read(Cvar), Factions.MinStanding, Factions.MaxStanding);
                if (standing != faction.StartingStanding)
                {
                    record.Standing[faction.Id] = standing;
                }
            }

            Faction member = Member.Read(Cvar);
            record.Member = member?.PlayerMade == true ? null : member;
            Faction giver = ContractGiver[0].Read(Cvar);
            if (giver?.PlayerMade != true)
            {
                record.Contract = ContractType[0].Read(Cvar);
                record.ContractBase = ContractBase[0].Read(Cvar);
                record.ContractGiver = giver;
            }

            record.Pending = false;
        }
    }
}
