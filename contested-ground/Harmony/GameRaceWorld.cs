using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// The race's world in the game (<see cref="IRaceWorld"/>): vanilla's clock and blood moons, the
    /// territory and its members, and who's told what when something happens. Server only.
    /// </summary>
    internal sealed class GameRaceWorld : IRaceWorld
    {
        /// <summary>What a voter without a persistent id votes under, before their entity id.</summary>
        internal const string EntityVoter = "entity:";

        private static World World => GameManager.Instance?.World;

        private static AIDirectorBloodMoonComponent Moon => World?.aiDirector?.BloodMoonComponent;

        private static List<EntityPlayer> Players => World?.Players.list ?? new List<EntityPlayer>();

        public Territory Territory => FactionServer.Territory;

        public ulong Time => World?.worldTime ?? 0;

        public int DawnHour => GameUtils.CalcDuskDawnHours(GameStats.GetInt(EnumGameStats.DayLightLength)).dawnHour;

        public bool RedSky => Moon?.BloodMoonActive == true;

        public int BloodMoonDay => GameStats.GetInt(EnumGameStats.BloodMoonDay);

        public int BloodMoonFrequency => GamePrefs.GetInt(EnumGamePrefs.BloodMoonFrequency);

        public int BloodMoonRange => GamePrefs.GetInt(EnumGamePrefs.BloodMoonRange);

        public bool? ForceBloodMoon(out int planned)
        {
            planned = 0;
            AIDirectorBloodMoonComponent moon = Moon;
            if (moon == null)
            {
                return null;
            }

            bool forced = moon.SetForToday(_keepNextDay: true);
            planned = moon.bmDayNextOverride;
            return forced;
        }

        public int? PlannedBloodMoon
        {
            get => Moon?.bmDayNextOverride;
            set
            {
                Moon.bmDayNextOverride = value ?? 0;
                Log($"Put back the blood moon planned for day {value}");
            }
        }

        public bool HasMembers(Faction faction) =>
            PlayerStore.Active ? PlayerStore.All.Any(r => r.Member == faction) : Players.Any(p => Standing.MemberOf(p) == faction);

        public List<string> Voters(Faction faction) => PlayerStore.Active
            ? PlayerStore.All.Where(r => r.Member == faction).Select(PlayerStore.IdOf).Where(id => id != null).ToList()
            : new List<string>();

        public bool StillMember(string voter, Faction faction)
        {
            if (voter.StartsWith(EntityVoter))
            {
                return int.TryParse(voter.Substring(EntityVoter.Length), out int id) && World.GetEntity(id) is EntityPlayer p && Standing.MemberOf(p) == faction;
            }

            return PlayerStore.ById(voter)?.Member == faction;
        }

        public void Changed()
        {
            Research.SendLater();
            PlayerStore.Dirty = true;
        }

        public void SaveSoon() => FactionServer.SaveSoon();

        public void SaveNow() => FactionServer.SaveNow();

        // ---- The meters ----

        public void Researched(Faction faction, float before, float after, string reason)
        {
            if (reason != null)
            {
                Log($"{faction.Name} research {before:0.#} -> {after:0.#}: {reason}");
            }
        }

        public void Milestone(Faction faction, int quarter)
        {
            string how = quarter == 1 ? "a quarter of the way" : quarter == 2 ? "halfway" : "three quarters of the way";
            Standing.Announce($"{Colored(faction)} is {how} to a cure.");
        }

        public void ResearchDone(Faction faction)
        {
            Log($"{faction.Name} finished the cure research; its players have to make the cure");
            Standing.Announce($"{Colored(faction)} has finished the cure research. Now they have to make it.");
            string next = Research.HasStrain(faction)
                ? $"Talk to {Story.ScientistName(faction)} to make the cure. It sets off a blood moon at the base, and every rival comes for it."
                : "It still needs the original strain from ground zero: ask a quartermaster for the job.";
            foreach (EntityPlayer player in Members(faction))
            {
                Standing.Notify(player, "The cure research is finished.");
                Standing.Tell(player, $"{faction.Name}'s cure research is finished. {next}");
            }
        }

        public void ScientistGranted(Faction faction)
        {
            Log($"{faction.Name} has a scientist");
            Standing.Announce($"{Colored(faction)} has a scientist now and has joined the race for the cure.");
        }

        public void ScientistPosted(Faction faction, FactionBase b, bool moved)
        {
            Log($"{Story.Possessive(faction.Name)} scientist works at base #{b.Id} (tier {b.Tier})");
            if (!moved)
            {
                return;
            }

            foreach (EntityPlayer player in Players.Where(p => Standing.MemberOf(p) == faction || Story.SummonedBy(p) == faction))
            {
                Standing.Tell(player, $"{Story.Possessive(faction.Name)} scientist has moved to base #{b.Id}, their tier {b.Tier} base.");
            }
        }

        public void StrainDelivered(Faction faction)
        {
            Log($"{Story.Possessive(faction.Name)} scientist has the original strain");
            Standing.Announce($"{Colored(faction)} has the original strain from ground zero.");
        }

        public void StrainLost(Faction faction) => Log($"{faction.Name} lost the original strain");

        public void Won(Faction faction)
        {
            Log($"{faction.Name} won the race for the cure on day {Research.Race.WonDay}");
            Standing.Announce($"{Colored(faction)} has finished the cure research. The race for the cure is over.");
            // On screen too: players can turn chat off. Vanilla drops messages to the dead, so
            // they get it when they're back.
            foreach (EntityPlayer player in Players)
            {
                if (player.IsAlive())
                {
                    Standing.Notify(player, $"{faction.Name} has finished the cure research.");
                }
                else
                {
                    Research.TellOnRespawn(player);
                }
            }
        }

        // ---- The night the cure is made ----

        public void CureStarted(Faction maker, FactionBase b, string who, bool forcedMoon)
        {
            string when = Cure.WhenDark();
            Cure.Clear();
            Log($"{who} started the cure for {maker.Name} at base #{b.Id}; blood moon day {Research.Race.CureDay}{(forcedMoon ? " (set by the cure)" : " (already due)")}");
            Standing.Announce($"{Colored(maker)} is making the cure at {b.Label}. The sky goes red {when}, the worst cloud yet, and every rival will come for the base.");
            foreach (EntityPlayer p in Players)
            {
                if (Standing.MemberOf(p) == maker)
                {
                    Standing.Notify(p, $"The cure: hold base #{b.Id} until morning.");
                    Standing.Tell(p, $"{who} asked {Story.ScientistName(maker)} to make the cure. The blood moon comes {when}. Hold {b.Label} until morning and keep the scientist alive. Lose either and the strain is lost.");
                }
                else
                {
                    Cure.WarnRival(p, maker, b);
                }
            }
        }

        public void CureNight(Faction maker, FactionBase b, bool resumed)
        {
            Cure.NightFell(resumed);
            Log($"The cure's night has {(resumed ? "gone on" : "begun")} at base #{b.Id}: horde x{Settings.CureHorde:0.##}, specials x{Settings.CureSpecials:0.##}, attackers {string.Join(", ", Research.Race.Attackers().Select(a => a.Name))}");
            Standing.Announce(resumed ? $"The cure's night goes on at {b.Label}. {maker.Name} has to hold it until morning."
                : $"The sky over {b.Label} is the reddest yet. {maker.Name} has to hold it until morning to finish the cure.");
        }

        public void CureOver() => Cure.CallOffRaids();

        public void CureMade(Faction maker, FactionBase b)
        {
            Log($"{maker.Name} held base #{b.Id} until morning: the cure is made");
            // The Bandits hold theirs to ransom, or burn it (Ending.cs): it doesn't go into the air.
            Standing.Announce(maker.Id == "bandits"
                ? $"{Colored(maker)} held {b.Label} until morning. The cure is made, and it's in Bandit hands."
                : $"{Colored(maker)} held {b.Label} until morning. The cure is made, and it's going into the air the way the virus came.");
        }

        public void CureFailed(Faction maker, string why, bool shutdown)
        {
            // Back where it came from, for the next one to fetch. Not loaded now, it's put back
            // when a strain job's holder comes near (StoryContracts). No block changes while the
            // world shuts down.
            if (!shutdown)
            {
                StoryPois.Restock(StoryPois.GroundZero);
            }

            Log($"The cure failed for {maker.Name}: {why}");
            Standing.Announce($"{Colored(maker)} failed to make the cure: {why}. The strain is lost, back at ground zero.");
            foreach (EntityPlayer p in Members(maker))
            {
                Standing.Notify(p, "The cure failed. The strain is lost.");
                Standing.Tell(p, $"The cure failed: {why}. The research is kept. Fetch the strain from ground zero again (a quartermaster has the job), then try again.");
            }
        }

        public void CureCalledOff(Faction maker, string why)
        {
            Log($"The cure for {maker?.Name} was called off: {why}");
            if (maker != null && maker.Active && !Research.Over)
            {
                Standing.Announce($"{Colored(maker)} has stopped making the cure: {why}.");
            }
        }

        // ---- The ending ----

        public void CureReleased() => Turning.SetEnabled(false);

        public void VoteOpened(Faction winner)
        {
            Log($"{winner.Name} won the race; its members vote on the ending until {Research.Race.VoteUntil}");
            Standing.Announce($"The cure is in the air: the dead stop rising. {Colored(winner)} decides what the world does with it.");
            foreach (EntityPlayer p in Players)
            {
                if (Standing.MemberOf(p) == winner)
                {
                    Standing.Notify(p, "Vote on what the cure is for, at your scientist.");
                    Standing.Tell(p, $"{winner.Name} made the cure. Talk to {Story.ScientistName(winner)} within a game day and vote: give it out free (Whiteriver's way), "
                        + "hand it out for loyalty (the Duke's way: checkpoints and tolls), or sell it (the Free Traders' way: markets). With no votes, it's given out free.");
                }
                else
                {
                    Standing.Notify(p, "The cure is in the air: the dead stop rising.");
                }
            }
        }

        public void EndingApplied(EndingKind kind)
        {
            Faction ruler = Ending.Ruler;
            Log($"The ending: {kind} ({Ending.Title(kind)}), run by {ruler?.Name ?? "nobody"}");
            Standing.Announce(kind == EndingKind.Lost
                ? $"[{ruler?.Color ?? "C04040"}]{ruler?.Name ?? "The Bandits"}[-] made the cure, and burned it. {Ending.Changes(kind, ruler)}"
                : $"The cure is in the air: the dead stop rising, and the cloud thins with every blood moon. {Ending.Changes(kind, ruler)}");
            foreach (EntityPlayer p in Players)
            {
                Ending.Tell(p);
            }
        }

        public void MoonCounted(int moons)
        {
            Log($"Blood moon {moons} since the cure: horde x{Research.Race.HordeScale():0.##}, specials x{Research.Race.SpecialScale(null):0.##}");
            if (Research.Race.Kind == EndingKind.Lost)
            {
                Standing.Announce("The cloud is thicker than ever tonight. The Bandits burned the cure, and the air only gets worse.");
            }
            else if (moons <= 4)
            {
                Standing.Announce("Blood moon. The cloud is thinner than it was: the cure is working.");
            }
        }

        private static IEnumerable<EntityPlayer> Members(Faction faction) => Players.Where(p => Standing.MemberOf(p) == faction).ToList();

        private static string Colored(Faction faction) => $"[{faction.Color}]{faction.Name}[-]";

        private static void Log(string text) => Debug.Log("[ContestedGround] " + text);
    }
}
