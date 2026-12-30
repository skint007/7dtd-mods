using System.Collections.Generic;
using System.Linq;

namespace ContestedGround.Tests
{
    /// <summary>
    /// A world for the race with a clock, a sky and members the test sets. What the race tells it is
    /// kept in <see cref="Told"/>, in order.
    /// </summary>
    internal sealed class FakeRaceWorld : IRaceWorld
    {
        internal readonly List<string> Told = new List<string>();
        internal readonly Dictionary<Faction, List<string>> Members = new Dictionary<Faction, List<string>>();

        public Territory Territory { get; set; } = new Territory(1);

        public ulong Time { get; set; }

        public int DawnHour => 4;

        public bool RedSky { get; set; }

        public int BloodMoonDay { get; set; } = 7;

        public int BloodMoonFrequency => 7;

        public int BloodMoonRange => 0;

        public int? PlannedBloodMoon { get; set; } = 0;

        /// <summary>The clock at a day and an hour.</summary>
        internal void At(int day, float hour) => Time = (ulong)((day - 1) * 24000 + hour * 1000);

        internal FactionBase Base(int id, Faction owner)
        {
            FactionBase b = new FactionBase { Id = id, Owner = owner, Strength = 80f, Position = new Vector3i(id * 500, 40, 0), Size = new Vector3i(42, 20, 42) };
            Territory.Bases.Add(b);
            return b;
        }

        internal void Join(Faction faction, params string[] players) => Members[faction] = players.ToList();

        /// <summary>What was told since the last call, without the saves and the plain changes.</summary>
        internal string News()
        {
            string news = string.Join(", ", Told.Where(t => t != "changed" && !t.StartsWith("save")));
            Told.Clear();
            return news;
        }

        public bool? ForceBloodMoon(out int planned)
        {
            planned = BloodMoonDay;
            int today = (int)(Time / 24000) + 1;
            if (BloodMoonDay == today)
            {
                return false;
            }

            PlannedBloodMoon = BloodMoonDay;
            BloodMoonDay = today;
            return true;
        }

        public bool HasMembers(Faction faction) => Voters(faction).Count > 0;

        public List<string> Voters(Faction faction) => Members.TryGetValue(faction, out List<string> players) ? players : new List<string>();

        public bool StillMember(string voter, Faction faction) => Voters(faction).Contains(voter);

        public void Changed() => Told.Add("changed");

        public void Researched(Faction faction, float before, float after, string reason)
        {
        }

        public void Milestone(Faction faction, int quarter) => Told.Add($"{faction.Id} quarter {quarter}");

        public void ResearchDone(Faction faction) => Told.Add($"{faction.Id} research done");

        public void ScientistGranted(Faction faction) => Told.Add($"{faction.Id} has a scientist");

        public void ScientistPosted(Faction faction, FactionBase b, bool moved) => Told.Add($"{faction.Id} scientist {(moved ? "moved to" : "at")} {b.Id}");

        public void StrainDelivered(Faction faction) => Told.Add($"{faction.Id} has the strain");

        public void StrainLost(Faction faction) => Told.Add($"{faction.Id} lost the strain");

        public void CureStarted(Faction maker, FactionBase b, string who, bool forcedMoon) => Told.Add($"{maker.Id} starts the cure at {b.Id}{(forcedMoon ? ", moon forced" : "")}");

        public void CureNight(Faction maker, FactionBase b, bool resumed) => Told.Add($"the night {(resumed ? "goes on" : "falls")}");

        public void CureOver() => Told.Add("cure over");

        public void CureMade(Faction maker, FactionBase b) => Told.Add($"{maker.Id} made the cure");

        public void CureFailed(Faction maker, string why, bool shutdown) => Told.Add($"{maker.Id} failed: {why}{(shutdown ? " (shutdown)" : "")}");

        public void CureCalledOff(Faction maker, string why) => Told.Add($"called off: {why}");

        public void Won(Faction faction) => Told.Add($"{faction.Id} won");

        public void CureReleased() => Told.Add("released");

        public void VoteOpened(Faction winner) => Told.Add("vote opened");

        public void EndingApplied(EndingKind kind) => Told.Add($"ending {kind}");

        public void MoonCounted(int moons) => Told.Add($"moon {moons}");

        public void SaveSoon() => Told.Add("save soon");

        public void SaveNow() => Told.Add("save now");
    }
}
