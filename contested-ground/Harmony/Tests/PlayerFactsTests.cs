using System;
using System.Collections.Generic;
using Xunit;

namespace ContestedGround.Tests
{
    [Collection("Factions")]
    public class PlayerFactsTests
    {
        private static readonly Faction Duke = Factions.ById("duke");
        private static readonly Faction Bandits = Factions.ById("bandits");

        private static Dictionary<string, float> Cvars(PlayerRecord record)
        {
            Dictionary<string, float> cvars = new Dictionary<string, float>();
            PlayerFacts.Write(record, (name, value) => cvars.Add(name, value));
            return cvars;
        }

        private static Func<string, float?> From(Dictionary<string, float> cvars) => name => cvars.TryGetValue(name, out float value) ? value : (float?)null;

        private static PlayerRecord Someone()
        {
            PlayerRecord record = new PlayerRecord { Member = Duke, Contract = ContractType.Sabotage, ContractBase = 12, ContractGiver = Bandits, ContractTarget = new Vector3i(-340, 0, 77),
                FoundCredit = 2500, Story = StoryStep.Summoned, StoryFaction = Duke };
            record.Standing["duke"] = 62;
            record.Standing["bandits"] = 0;
            record.Jobs[1].Type = ContractType.Strain;
            record.Jobs[1].Giver = Duke;
            return record;
        }

        // The names and values older clients and saved characters have.
        [Fact]
        public void The_cvars_are_what_they_always_were()
        {
            Dictionary<string, float> cvars = Cvars(Someone());
            Assert.Equal(new Dictionary<string, float>
            {
                ["cgStanding_whiteriver"] = 0.01f, ["cgStanding_duke"] = 62, ["cgStanding_traders"] = 10, ["cgStanding_bandits"] = 0.01f,
                ["cgStanding_player1"] = 0.01f, ["cgStanding_player2"] = 0.01f, ["cgStanding_player3"] = 0.01f,
                ["cgFaction"] = 2, ["cgContract"] = 5, ["cgContractBase"] = 12, ["cgContractGiver"] = 4,
                ["cgStoryContract"] = 11, ["cgStoryContractBase"] = 0, ["cgStoryContractGiver"] = 2,
                ["cgContractTX"] = -340, ["cgContractTY"] = 1, ["cgContractTZ"] = 77,
                ["cgFoundCredit"] = 2500, ["cgStoryStep"] = (int)StoryStep.Summoned, ["cgStoryFaction"] = 2,
            }, cvars);
        }

        [Fact]
        public void A_client_reads_back_what_the_server_wrote()
        {
            Func<string, float?> cvars = From(Cvars(Someone()));
            Assert.Equal(62, PlayerFacts.Standing(Duke).Read(cvars));
            Assert.Equal(0, PlayerFacts.Standing(Bandits).Read(cvars));
            Assert.Same(Duke, PlayerFacts.Member.Read(cvars));
            Assert.Equal(ContractType.Sabotage, PlayerFacts.ContractType[0].Read(cvars));
            Assert.Equal(ContractType.Strain, PlayerFacts.ContractType[1].Read(cvars));
            Assert.Same(Bandits, PlayerFacts.ContractGiver[0].Read(cvars));
            // Y 0 is a real height, not "none".
            Assert.Equal(new Vector3i(-340, 0, 77), PlayerFacts.ContractTarget.Read(cvars));
            Assert.Null(PlayerFacts.ContractTarget.Read(From(Cvars(new PlayerRecord()))));
        }

        [Fact]
        public void A_new_player_starts_at_each_factions_starting_standing()
        {
            Assert.Equal(-60, PlayerFacts.Standing(Bandits).Read(_ => null));
            Assert.Null(PlayerFacts.Member.Read(_ => null));
        }

        [Fact]
        public void Every_written_cvar_is_closed_to_clients_whatever_its_case()
        {
            foreach (string name in Cvars(new PlayerRecord()).Keys)
            {
                Assert.True(PlayerFacts.ServerOwned(name) && PlayerFacts.ServerOwned(name.ToUpperInvariant()), name);
            }

            Assert.True(PlayerFacts.ServerOwned(NpcSpawner.HuntedCVar) && PlayerFacts.ServerOwned(Downed.FirstAidCVar));
            Assert.False(PlayerFacts.ServerOwned("$waterMax") || PlayerFacts.ServerOwned(null));
        }

        [Fact]
        public void An_import_takes_an_old_character_but_nothing_from_a_player_faction()
        {
            PlayerRecord record = new PlayerRecord { Pending = true };
            PlayerFacts.Import(record, new Dictionary<string, float> { ["cgStanding_duke"] = 400, ["cgStanding_player1"] = 90, ["cgFaction"] = 2, ["cgContract"] = 1, ["cgContractBase"] = 3, ["cgContractGiver"] = 5 });
            Assert.False(record.Pending);
            Assert.Equal(100, record.StandingWith(Duke));
            Assert.Equal(-60, record.StandingWith(Bandits));
            Assert.Equal(0, record.StandingWith(Factions.ById("player1")));
            Assert.Same(Duke, record.Member);
            Assert.Equal(ContractType.None, record.Contract);
        }
    }
}
