using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using Xunit;

namespace ContestedGround.Tests
{
    [Collection("Factions")]
    public class CureRaceTests : IDisposable
    {
        private readonly Faction whiteriver = Factions.ById("whiteriver");
        private readonly Faction duke = Factions.ById("duke");
        private readonly Faction traders = Factions.ById("traders");
        private readonly Faction bandits = Factions.ById("bandits");
        private readonly Faction founded = Factions.ById("player1");
        private readonly FakeRaceWorld world = new FakeRaceWorld();
        private readonly CureRace race;

        public CureRaceTests()
        {
            Factions.ResetSlots();
            world.At(3, 12);
            world.Base(1, whiteriver);
            world.Base(2, duke);
            world.Base(3, traders);
            world.Base(4, bandits);
            race = new CureRace(world);
            race.PostScientists();
            world.News();
        }

        public void Dispose() => Factions.ResetSlots();

        // Whiteriver has a player, full research and the strain, and starts the cure at noon on day 3.
        private void StartCure()
        {
            world.Join(whiteriver, "ann");
            race.Set(whiteriver, 100f);
            race.DeliverStrain(whiteriver);
            Assert.Null(race.StartCure(whiteriver, "Ann"));
            world.News();
        }

        private void NightFalls()
        {
            world.At(3, 22);
            Sky(true);
        }

        private void Sky(bool red)
        {
            world.RedSky = red;
            race.SkyChanged(red);
        }

        private void Morning()
        {
            world.At(4, 4);
            Sky(false);
        }

        // ---- Research ----

        [Fact]
        public void Left_alone_an_npc_faction_wins_in_about_the_days_set()
        {
            int day = 3;
            for (; !race.Over && day < 200; day++)
            {
                for (int hour = 0; hour < 24; hour++)
                {
                    world.At(day, hour);
                    race.Drip();
                }

                if (day % 7 == 0)
                {
                    race.Jump();
                }
            }

            Assert.InRange(day - 3, Settings.RivalResearchDays - 7, Settings.RivalResearchDays + 7);
        }

        [Fact]
        public void A_faction_with_players_stops_at_the_goal_and_one_without_wins()
        {
            world.Join(whiteriver, "ann");
            race.Set(whiteriver, 99f);
            race.Add(whiteriver, 5f);
            Assert.Equal("whiteriver research done", world.News());
            Assert.False(race.Over);
            Assert.Equal(0f, race.Add(whiteriver, -20f));

            race.Set(duke, 100f);
            Assert.Equal("duke won, released, ending Rule", world.News());
            Assert.Equal(duke, race.Winner);
            Assert.Equal(0f, race.Add(traders, 5f));
        }

        [Fact]
        public void A_full_faction_whose_last_member_left_got_there_first()
        {
            world.Join(whiteriver, "ann");
            race.Set(whiteriver, 100f);
            world.Members.Clear();
            race.Set(duke, 100f);
            Assert.Equal(whiteriver, race.Winner);
        }

        [Fact]
        public void No_base_no_research()
        {
            world.Territory.Bases.RemoveAll(b => b.Owner == duke);
            Assert.Equal(0f, race.Add(duke, 5f));
            Assert.NotNull(race.Blocked(duke));
        }

        [Fact]
        public void Players_work_counts_again_at_the_blood_moon_once()
        {
            race.AddFromPlayers(duke, 10f);
            race.Jump();
            float jump = race.NpcJump();
            Assert.Equal(10f + jump + 10f * Settings.BloodMoonPlayerBonus, race.Get(duke), 3);
            race.Jump();
            Assert.Equal(10f + 2 * jump + 10f * Settings.BloodMoonPlayerBonus, race.Get(duke), 3);
        }

        [Fact]
        public void A_player_faction_needs_a_scientist_first_and_is_forgotten_when_it_disbands()
        {
            founded.Active = true;
            world.Base(5, founded);
            Assert.Equal(0f, race.Add(founded, 5f));
            Assert.True(race.GrantScientist(founded));
            Assert.Equal("player1 has a scientist, player1 scientist at 5", world.News());
            Assert.Equal(5f, race.Add(founded, 5f));
            race.Forget(founded);
            Assert.Equal(0f, race.Get(founded));
            Assert.False(race.HasScientist(founded));
        }

        [Fact]
        public void A_scientist_moves_when_their_base_is_lost_but_not_for_an_equal_one()
        {
            FactionBase other = world.Base(5, duke);
            race.PostScientists();
            Assert.Equal(2, race.ScientistBase(duke).Id);
            world.Territory.Find(2).Owner = whiteriver;
            Assert.Null(race.ScientistBase(duke));
            race.PostScientists();
            Assert.Same(other, race.ScientistBase(duke));
            Assert.Equal("duke scientist moved to 5", world.News());
        }

        // ---- The cure ----

        [Fact]
        public void What_the_cure_needs()
        {
            world.Join(whiteriver, "ann");
            Assert.Contains("isn't finished", race.NotReady(whiteriver));
            race.Set(whiteriver, 100f);
            Assert.Contains("strain", race.NotReady(whiteriver));
            race.DeliverStrain(whiteriver);
            world.RedSky = true;
            Assert.Contains("blood moon", race.NotReady(whiteriver));
            world.RedSky = false;
            Assert.Null(race.StartCure(whiteriver, "Ann"));
            Assert.Contains("already being made", race.NotReady(whiteriver));
        }

        [Fact]
        public void The_cure_is_saved_before_anyone_is_told()
        {
            world.Join(whiteriver, "ann");
            race.Set(whiteriver, 100f);
            race.DeliverStrain(whiteriver);
            world.Told.Clear();
            race.StartCure(whiteriver, "Ann");
            Assert.True(world.Told.IndexOf("save now") < world.Told.IndexOf("whiteriver starts the cure at 1, moon forced"));
        }

        [Fact]
        public void Holding_the_base_until_morning_wins()
        {
            StartCure();
            NightFalls();
            Assert.Equal("the night falls", world.News());
            Assert.Same(world.Territory.Find(1), race.CheckCure());
            Morning();
            Assert.Equal("cure over, whiteriver made the cure, whiteriver won, released, ending Free", world.News());
        }

        [Fact]
        public void Holding_out_beats_a_rival_who_would_have_finished_at_the_dawn_jump()
        {
            StartCure();
            race.Set(duke, 99.9f);
            NightFalls();
            Morning();
            Assert.Equal(whiteriver, race.Winner);
        }

        [Fact]
        public void A_rival_who_finished_during_the_night_beats_the_dawn()
        {
            StartCure();
            NightFalls();
            race.Set(duke, 100f);
            world.News();
            Morning();
            Assert.Equal(duke, race.Winner);
            Assert.True(race.HasStrain(whiteriver));
            Assert.StartsWith("cure over, called off: The Duke finished", world.News());
        }

        [Fact]
        public void Losing_the_base_at_night_loses_the_strain_and_keeps_the_research()
        {
            StartCure();
            NightFalls();
            FactionBase b = world.Territory.Find(1);
            world.News();
            b.Owner = duke;
            race.BaseLost(b, whiteriver);
            // Taking it straight back doesn't save the cure.
            b.Owner = whiteriver;
            Assert.Equal("cure over, whiteriver lost the strain, whiteriver failed: The Duke took base #1", world.News());
            Assert.Equal(100f, race.Get(whiteriver));
            Assert.Contains("strain", race.NotReady(whiteriver));
        }

        [Fact]
        public void Losing_the_base_before_dusk_only_calls_it_off()
        {
            StartCure();
            FactionBase b = world.Territory.Find(1);
            b.Owner = null;
            race.BaseLost(b, whiteriver);
            Assert.Equal("cure over, called off: base #1 fell", world.News());
            Assert.True(race.HasStrain(whiteriver));
        }

        [Fact]
        public void The_scientist_only_matters_under_the_cures_own_sky()
        {
            StartCure();
            race.ScientistLost("killed");
            Assert.Equal(whiteriver, race.Maker);
            // Vanilla's sky turns red a frame before the race hears of it.
            world.At(3, 22);
            world.RedSky = true;
            race.ScientistLost("killed");
            Assert.Null(race.Maker);
            Assert.EndsWith("whiteriver failed: killed", world.News());
        }

        [Fact]
        public void A_night_cut_short_by_the_clock_makes_no_cure()
        {
            StartCure();
            NightFalls();
            world.At(3, 12);
            Sky(false);
            Assert.False(race.Over);
            Assert.True(race.HasStrain(whiteriver));
            Assert.Contains("the clock was changed", world.News());
        }

        [Fact]
        public void The_last_member_leaving_calls_it_off_and_the_faction_wins_off_screen()
        {
            StartCure();
            world.Members.Clear();
            Assert.Null(race.CheckCure());
            race.CheckFull();
            Assert.Equal("cure over, called off: it has nobody left to make it, whiteriver won, released, ending Free", world.News());
        }

        [Fact]
        public void An_empty_night_doesnt_pile_up_losses()
        {
            StartCure();
            NightFalls();
            world.At(3, 23);
            Assert.Equal(15f * Settings.CureRaids, race.TakeDrain(), 3);
            Assert.Equal(0f, race.TakeDrain());
        }

        [Fact]
        public void Everyone_but_allies_is_at_war_with_the_maker_on_the_night_only()
        {
            StartCure();
            Assert.False(race.AtWar(whiteriver, bandits));
            NightFalls();
            Assert.True(race.AtWar(whiteriver, duke) && race.AtWar(bandits, whiteriver));
            Assert.False(race.AtWar(whiteriver, traders) || race.AtWar(duke, bandits));
            Assert.Equal(new[] { duke, bandits }, race.Attackers());
        }

        [Fact]
        public void The_blood_moon_that_was_due_is_put_back_after_a_restart()
        {
            StartCure();
            CureRace again = Restart();
            world.PlannedBloodMoon = 0;
            again.CheckCure();
            Assert.Equal(7, world.PlannedBloodMoon);
            // Vanilla moved on: nothing left to put back.
            world.BloodMoonDay = 7;
            world.PlannedBloodMoon = 0;
            again.CheckCure();
            again.CheckCure();
            Assert.Equal(0, world.PlannedBloodMoon);
        }

        [Fact]
        public void A_restart_mid_night_goes_on_and_a_night_that_never_came_back_is_called_off()
        {
            StartCure();
            NightFalls();
            CureRace again = Restart();
            world.News();
            again.SkyChanged(true);
            Assert.Equal("the night goes on", world.News());

            CureRace lost = Restart(again);
            world.RedSky = false;
            world.At(4, 5);
            Assert.Null(lost.CheckCure());
            Assert.Contains("the blood moon never came", world.News());
            Assert.True(lost.HasStrain(whiteriver));
        }

        // ---- The ending ----

        [Theory]
        [InlineData("whiteriver", "Free")]
        [InlineData("duke", "Rule")]
        [InlineData("traders", "Markets")]
        [InlineData("bandits", "Lost")]
        public void Each_winner_has_its_ending(string id, string ending)
        {
            race.Set(Factions.ById(id), 100f);
            Assert.Equal(ending, race.Kind.ToString());
            Assert.Equal(id != "bandits", world.Told.Contains("released"));
        }

        private void FoundedWins(params string[] members)
        {
            founded.Active = true;
            world.Base(5, founded);
            race.GrantScientist(founded);
            world.Join(founded, members);
            race.Set(founded, 100f);
            race.DeliverStrain(founded);
            Assert.Null(race.StartCure(founded, members[0]));
            NightFalls();
            Morning();
            Assert.Equal(EndingKind.Vote, race.Kind);
            world.News();
        }

        [Fact]
        public void A_vote_ends_when_everyone_has_voted_and_ties_go_to_the_first_choice()
        {
            FoundedWins("ann", "bob");
            Assert.NotNull(race.VoteRefused(duke, true, EndingKind.Rule));
            Assert.NotNull(race.VoteRefused(founded, true, EndingKind.Lost));
            Assert.Null(race.VoteRefused(founded, true, EndingKind.Markets));
            Assert.False(race.Vote("ann", EndingKind.Markets));
            Assert.True(race.Vote("bob", EndingKind.Rule));
            Assert.Equal(EndingKind.Rule, race.Kind);
        }

        [Fact]
        public void Votes_of_those_who_left_dont_count_and_nobody_waits_for_them()
        {
            FoundedWins("ann", "bob", "cat");
            race.Vote("ann", EndingKind.Markets);
            race.Vote("bob", EndingKind.Rule);
            world.Join(founded, "ann");
            race.CheckEnding();
            Assert.Equal(EndingKind.Markets, race.Kind);
        }

        [Fact]
        public void With_no_votes_the_cure_is_given_out_free_after_a_day()
        {
            FoundedWins("ann");
            race.CheckEnding();
            Assert.Equal(EndingKind.Vote, race.Kind);
            world.Time += CureRace.VoteTicks;
            race.CheckEnding();
            Assert.Equal(EndingKind.Free, race.Kind);
        }

        [Fact]
        public void The_cloud_thins_with_each_blood_moon_counted_once()
        {
            race.Set(whiteriver, 100f);
            world.BloodMoonDay = 7;
            world.At(7, 22);
            world.RedSky = true;
            // The horde comes in the frame the sky turns, before the moon is counted.
            Assert.Equal(1f - Settings.CloudThinning, race.HordeScale(), 3);
            race.SkyChanged(true);
            race.SkyChanged(true);
            Assert.Equal(1, race.Moons);
            Assert.Equal(1f - Settings.CloudThinning, race.HordeScale(), 3);
        }

        [Fact]
        public void The_night_the_cure_was_made_isnt_a_moon_after_it()
        {
            StartCure();
            NightFalls();
            race.Set(duke, 100f);
            race.CheckCure();
            Assert.Equal(1f, race.HordeScale());
            race.SkyChanged(true);
            Assert.Equal(0, race.Moons);
        }

        // ---- Saving ----

        private static XmlElement Save(CureRace race)
        {
            XmlDocument doc = new XmlDocument();
            XmlElement root = doc.CreateElement("ContestedGround");
            doc.AppendChild(root);
            race.Write(root);
            return root;
        }

        private CureRace Restart(CureRace from = null)
        {
            CureRace again = new CureRace(world);
            again.Read(Save(from ?? race));
            return again;
        }

        [Theory]
        [InlineData("<Research drip=\"52000\"><Faction id=\"whiteriver\" value=\"99.99997\" strain=\"true\" base=\"1\" since=\"3.5\" /><Faction id=\"duke\" value=\"12.25\" base=\"2\" /></Research><CureMoon day=\"3\" next=\"7\" /><Cure faction=\"whiteriver\" base=\"1\" day=\"3\" phase=\"night\" by=\"Ann\" />")]
        [InlineData("<Research drip=\"52000\" winnerName=\"Bandits\" winner=\"bandits\" day=\"2\" /><Ending kind=\"5\" name=\"Lost\" moons=\"3\" counted=\"21\" day=\"2\" applied=\"40000\"><Told player=\"Steam_1\" /></Ending>")]
        [InlineData("<Research drip=\"52000\" winnerName=\"Rust Saints\" winner=\"\" day=\"2\" /><Ending kind=\"1\" name=\"Vote\" moons=\"0\" counted=\"0\" day=\"2\" applied=\"0\" voteUntil=\"64000\"><Vote player=\"Steam_1\" kind=\"3\" /></Ending>")]
        public void A_save_from_before_reads_and_writes_the_same(string xml)
        {
            Assert.Equal(xml, RoundTrip(xml, skyWasRed: xml.Contains("night")));
        }

        private string RoundTrip(string xml, bool skyWasRed)
        {
            XmlDocument doc = new XmlDocument();
            doc.LoadXml("<ContestedGround>" + xml + "</ContestedGround>");
            CureRace read = new CureRace(world);
            read.Read(doc.DocumentElement);
            if (skyWasRed)
            {
                world.BloodMoonDay = 3;
                read.SkyChanged(true);
            }

            return Save(read).InnerXml;
        }

        /// <summary>Set CG_SAVES to a folder of ContestedGround.xml files to check real saves.</summary>
        [Fact]
        public void Real_saves_read_and_write_the_same()
        {
            string folder = Environment.GetEnvironmentVariable("CG_SAVES");
            if (string.IsNullOrEmpty(folder))
            {
                return;
            }

            foreach (string file in Directory.GetFiles(folder, "*.xml"))
            {
                XmlDocument doc = new XmlDocument();
                doc.Load(file);
                Factions.ResetSlots();
                PlayerFactions.Read(doc.DocumentElement);
                world.Time = ulong.MaxValue / 2;
                string before = string.Concat(new[] { "Research", "CureMoon", "Cure", "Ending" }.Select(n => doc.DocumentElement[n]?.OuterXml));
                if (before != "")
                {
                    CureRace read = new CureRace(world);
                    read.Read(doc.DocumentElement);
                    // The game's runtime writes more digits of the same number.
                    string Numbers(string xml) => Regex.Replace(xml, "value=\"([^\"]*)\"", m => $"value=\"{float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)}\"");
                    Assert.Equal(Numbers(before), Numbers(Save(read).InnerXml));
                }
            }
        }
    }
}
