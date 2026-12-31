using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>How the world changed after the race for the cure. Saved as the number.</summary>
    internal enum EndingKind : byte
    {
        // The race is on.
        None = 0,
        // A player faction won and its members are voting on its ending.
        Vote = 1,
        // Whiteriver's: the cure given out free. Settlements come back, the roads get safer.
        Free = 2,
        // The Duke's: the cure for loyalty. Checkpoints and tolls on the roads.
        Rule = 3,
        // The Free Traders': the cure sold. Markets come back.
        Markets = 4,
        // The Bandits': the cure is lost. The air never clears.
        Lost = 5,
    }

    /// <summary>
    /// What the race needs to know about the world, and tells it when something happened. The game
    /// is one (<see cref="GameRaceWorld"/>), the tests have another.
    /// </summary>
    internal interface IRaceWorld
    {
        /// <summary>The bases, or null while there are none to speak of.</summary>
        Territory Territory { get; }

        /// <summary>World time: 1000 a game hour, 24000 a day, day 1 from 0.</summary>
        ulong Time { get; }

        /// <summary>The hour the sun comes up, when a blood moon ends.</summary>
        int DawnHour { get; }

        /// <summary>Vanilla's blood moon is up.</summary>
        bool RedSky { get; }

        /// <summary>The day of the blood moon that's up, or the next one.</summary>
        int BloodMoonDay { get; }

        /// <summary>Days between blood moons, and how many more there can be at random. 0 days: none.</summary>
        int BloodMoonFrequency { get; }

        int BloodMoonRange { get; }

        /// <summary>
        /// Makes tonight a blood moon. True if it wasn't going to be one, with the day of the one that
        /// was due instead. Null when the game has no blood moons.
        /// </summary>
        bool? ForceBloodMoon(out int planned);

        /// <summary>
        /// The day vanilla keeps the blood moon planned after a forced one, in memory only. 0:
        /// forgotten. Null when the game has no blood moons.
        /// </summary>
        int? PlannedBloodMoon { get; set; }

        /// <summary>Whether an NPC faction has any player members, here or not.</summary>
        bool HasMembers(Faction faction);

        /// <summary>The ids a faction's members vote under.</summary>
        List<string> Voters(Faction faction);

        /// <summary>Whether whoever voted under this id is still in the faction.</summary>
        bool StillMember(string voter, Faction faction);

        // What happened. Each is told once, after the race's own state has changed.

        /// <summary>Something clients see changed. Saved with the next save.</summary>
        void Changed();

        void Researched(Faction faction, float before, float after, string reason);

        /// <summary>A meter passed a quarter (1), half (2) or three quarters (3).</summary>
        void Milestone(Faction faction, int quarter);

        /// <summary>A faction with players finished its research: now they have to make the cure.</summary>
        void ResearchDone(Faction faction);

        void ScientistGranted(Faction faction);

        /// <summary>A faction's scientist works at this base now. Moved: from another one.</summary>
        void ScientistPosted(Faction faction, FactionBase b, bool moved);

        void StrainDelivered(Faction faction);

        void StrainLost(Faction faction);

        void CureStarted(Faction maker, FactionBase b, string who, bool forcedMoon);

        /// <summary>The cure's red sky is up. Resumed: again, after a restart.</summary>
        void CureNight(Faction maker, FactionBase b, bool resumed);

        /// <summary>No cure is being made any more, whichever way it went. What follows says how.</summary>
        void CureOver();

        void CureMade(Faction maker, FactionBase b);

        /// <summary>The strain is lost with it. Shutdown: the world is closing, so nothing may be placed in it.</summary>
        void CureFailed(Faction maker, string why, bool shutdown);

        /// <summary>Called off without a fight: the strain is kept.</summary>
        void CureCalledOff(Faction maker, string why);

        void Won(Faction faction);

        /// <summary>The cure is in the air: nobody goes down or turns any more.</summary>
        void CureReleased();

        void VoteOpened(Faction winner);

        void EndingApplied(EndingKind kind);

        /// <summary>Another blood moon since the cure.</summary>
        void MoonCounted(int moons);

        /// <summary>What just happened mustn't be undone by a crash: within seconds, or right now.</summary>
        void SaveSoon();

        void SaveNow();
    }

    /// <summary>
    /// The race for the cure, from the first sample to how the world ends up: who has how much
    /// research, a scientist and the strain; the night the cure is made; who won; the vote and the
    /// ending. It holds all of that state and decides everything that follows from it, in order. It
    /// knows no game: it asks and tells an <see cref="IRaceWorld"/>, so a whole race runs in a test
    /// (Tests/CureRaceTests.cs).
    ///
    /// What the players see of it is with its game side: Research.cs (meters, scientists), Cure.cs
    /// (the night's raids), Ending.cs (roads, tolls, markets), and <see cref="GameRaceWorld"/> for
    /// the announcements. How the race goes is described at the top of those.
    /// </summary>
    internal sealed class CureRace
    {
        /// <summary>One faction's research.</summary>
        private sealed class Meter
        {
            // 0 to Goal.
            internal float Value;
            // NPC factions always have one. A player faction gets one from a story contract
            // (GrantScientist); until then its meter is locked.
            internal bool Scientist;
            // The base the scientist works at, or 0 for none yet. Kept while the faction holds it.
            internal int Base;
            // Research players brought in since the last blood moon. Part of it is added again
            // when the blood moon ends (Settings.BloodMoonPlayerBonus).
            internal float SinceBloodMoon;
            // A player brought its scientist the original strain from ground zero, which making
            // the cure needs.
            internal bool Strain;
        }

        private enum Phase
        {
            None,
            // Started; the red sky comes at dusk (or now, after dusk).
            Waiting,
            // The red sky is up: hold until it clears.
            Night,
        }

        internal const float Goal = 100f;
        internal const ulong VoteTicks = Day;
        private const ulong Hour = 1000;
        private const ulong Day = 24000;
        // The most of the race blood moon jumps alone may cover for an NPC faction.
        private const float MaxJumpShare = 0.6f;
        // Strength a base nobody is near loses each game hour of the cure's night, per attacking
        // faction: on the game clock, so a paused server (nobody on) doesn't wear it down.
        private const float UndefendedDrainPerHour = 15f;

        private readonly IRaceWorld world;

        private readonly Dictionary<Faction, Meter> meters = new Dictionary<Faction, Meter>();
        // World time off-screen research was last added.
        private ulong lastDrip;

        private Phase phase;
        private Faction maker;
        private int makerBase;
        // The game day whose night is the cure's.
        private int cureDay;
        // The blood moon day vanilla had planned before the cure took tonight: vanilla keeps it
        // only in memory, so it's saved here and put back after a restart.
        private int nextMoonDay;
        // The blood moon day the cure forced, kept with nextMoonDay until vanilla has moved past
        // it, whether the cure is still on or not.
        private int moonDay;
        // World time the night's losses were last counted.
        private ulong lastDrain;
        // Read from a save with the night under way: it goes on rather than begins.
        private bool resumed;

        // The blood moon day last counted in Moons, so a restart mid-night doesn't count it again.
        private int countedDay;
        // Voter -> their vote.
        private readonly Dictionary<string, EndingKind> votes = new Dictionary<string, EndingKind>();
        // Players told about the ending.
        private readonly HashSet<string> told = new HashSet<string>();

        internal CureRace(IRaceWorld world)
        {
            this.world = world;
            lastDrip = world.Time;
        }

        // ---- The meters ----

        /// <summary>
        /// The faction that finished the cure research first, or null while the race is on. A
        /// player faction that won and then disbanded leaves this null with the race still over
        /// (<see cref="WinnerName"/>), so a new faction in its slot doesn't inherit the win.
        /// </summary>
        internal Faction Winner { get; private set; }

        /// <summary>The winner's name when it won, or null while the race is on.</summary>
        internal string WinnerName { get; private set; }

        /// <summary>The game day the race was won, or 0.</summary>
        internal int WonDay { get; private set; }

        internal bool Over => WinnerName != null;

        /// <summary>A faction's research, 0 to <see cref="Goal"/>.</summary>
        internal float Get(Faction faction) => faction != null && meters.TryGetValue(faction, out Meter meter) ? meter.Value : 0f;

        /// <summary>What players brought a faction since the last blood moon.</summary>
        internal float FromPlayers(Faction faction) => faction != null && meters.TryGetValue(faction, out Meter meter) ? meter.SinceBloodMoon : 0f;

        internal bool HasStrain(Faction faction) => faction != null && meters.TryGetValue(faction, out Meter meter) && meter.Strain;

        /// <summary>Whether the faction has a scientist: NPC factions always, player factions once granted one.</summary>
        internal bool HasScientist(Faction faction) =>
            faction != null && faction.Active && (!faction.PlayerMade || (meters.TryGetValue(faction, out Meter meter) && meter.Scientist));

        /// <summary>
        /// Whether the faction's research is done: its meter is full and the race isn't over. A
        /// faction with players then has to make the cure to win.
        /// </summary>
        internal bool Finished(Faction faction) => !Over && faction != null && faction.Active && Get(faction) >= Goal;

        private Meter MeterOf(Faction faction)
        {
            if (!meters.TryGetValue(faction, out Meter meter))
            {
                meters[faction] = meter = new Meter { Scientist = !faction.PlayerMade };
            }

            return meter;
        }

        /// <summary>Whether research can't go up for this faction right now, and why (null if it can).</summary>
        internal string Blocked(Faction faction)
        {
            if (faction == null || !faction.Active)
            {
                return "There's no such faction.";
            }

            if (Over)
            {
                return $"{WinnerName} has already finished the cure research.";
            }

            if (!HasScientist(faction))
            {
                return $"{faction.Name} has no scientist to do the research yet.";
            }

            // Not Territory.IsBroken: a world with no bases at all has no broken factions, and
            // nobody there has anywhere to do the research.
            if (world.Territory?.Bases.Any(b => b.Owner == faction) != true)
            {
                return $"{faction.Name} holds no base, so its research is on hold.";
            }

            return null;
        }

        /// <summary>
        /// Adds research to a faction (or takes it away, for sabotage, with a negative amount).
        /// Returns the change actually made: 0 when <see cref="Blocked"/>.
        /// </summary>
        internal float Add(Faction faction, float amount, string reason = null)
        {
            if (amount == 0f || Blocked(faction) != null)
            {
                return 0f;
            }

            Meter meter = MeterOf(faction);
            // Done is done: finished research neither grows nor is set back (by theft or a
            // wrecked lab), so after a failed cure the strain alone unlocks another try.
            if (meter.Value >= Goal)
            {
                return 0f;
            }

            float before = meter.Value;
            meter.Value = Mathf.Clamp(before + amount, 0f, Goal);
            float change = meter.Value - before;
            if (change == 0f)
            {
                return 0f;
            }

            world.Researched(faction, before, meter.Value, reason);
            int quarterBefore = Mathf.FloorToInt(before / (Goal / 4f));
            int quarterAfter = Mathf.FloorToInt(meter.Value / (Goal / 4f));
            if (meter.Value >= Goal)
            {
                if (MustMake(faction))
                {
                    world.ResearchDone(faction);
                }
                else
                {
                    // A faction that was already full and has just lost its last member got there
                    // first.
                    CheckFull();
                    Win(faction);
                }
            }
            else if (quarterAfter > quarterBefore)
            {
                world.Milestone(faction, quarterAfter);
            }

            world.Changed();
            return change;
        }

        /// <summary>
        /// Research players brought a faction (samples, story contracts, POI finds): added now,
        /// and remembered so the next blood moon adds a share again. Returns the change made.
        /// </summary>
        internal float AddFromPlayers(Faction faction, float amount, string reason = null)
        {
            float added = Add(faction, amount, reason);
            if (added > 0f)
            {
                MeterOf(faction).SinceBloodMoon += added;
            }

            return added;
        }

        /// <summary>
        /// Research an NPC faction does on its own in one game day: enough that, with a blood
        /// moon jump every BloodMoonFrequency days, it finishes in RivalResearchDays.
        /// </summary>
        internal float DripPerDay()
        {
            float days = Mathf.Max(1f, Settings.RivalResearchDays);
            return Mathf.Max(0f, Goal - BloodMoonsIn(days) * NpcJump()) / days;
        }

        // How many blood moons to expect in so many game days. They come every
        // BloodMoonFrequency days plus 0 to BloodMoonRange more (AIDirectorBloodMoonComponent),
        // whether or not enemies spawn (they're counted by the red sky).
        private float BloodMoonsIn(float days) => world.BloodMoonFrequency <= 0 ? 0f : days / (world.BloodMoonFrequency + Mathf.Max(0, world.BloodMoonRange) / 2f);

        /// <summary>
        /// The blood moon jump for an NPC faction: the setting, cut down when blood moons come so
        /// often that jumps alone would cover more than <see cref="MaxJumpShare"/> of the race in
        /// RivalResearchDays, so the race still takes about that long.
        /// </summary>
        internal float NpcJump()
        {
            float moons = BloodMoonsIn(Mathf.Max(1f, Settings.RivalResearchDays));
            return moons > 0f ? Mathf.Min(Settings.BloodMoonResearch, Goal * MaxJumpShare / moons) : Settings.BloodMoonResearch;
        }

        /// <summary>Adds NPC factions' off-screen research, once a game hour. Cheap to call often.</summary>
        internal void Drip()
        {
            ulong time = world.Time;
            if (time < lastDrip)
            {
                // The clock was set back.
                lastDrip = time;
                return;
            }

            if (time - lastDrip < Hour)
            {
                return;
            }

            float drip = DripPerDay() * ((time - lastDrip) / (float)Day);
            lastDrip = time;
            foreach (Faction faction in Factions.Active.Where(f => !f.PlayerMade).ToList())
            {
                Add(faction, drip);
            }
        }

        /// <summary>The blood moon jump, for every meter. Part of <see cref="SkyChanged"/>; on its own for testing.</summary>
        internal void Jump()
        {
            foreach (Faction faction in Factions.Active.ToList())
            {
                Meter meter = MeterOf(faction);
                float jump = (faction.PlayerMade ? 0f : NpcJump()) + meter.SinceBloodMoon * Settings.BloodMoonPlayerBonus;
                meter.SinceBloodMoon = 0f;
                Add(faction, jump, "blood moon");
            }

            world.Changed();
        }

        /// <summary>Sets a meter exactly, for testing. Runs the usual checks for winning.</summary>
        internal void Set(Faction faction, float value)
        {
            if (Over)
            {
                return;
            }

            MeterOf(faction).Value = Mathf.Clamp(value, 0f, Goal - 0.01f);
            world.Changed();
            if (value >= Goal)
            {
                Add(faction, 1f, "set by an admin");
            }
        }

        /// <summary>Forgets a player faction slot's research and scientist, when it disbands or is founded again.</summary>
        internal void Forget(Faction slot)
        {
            if (slot != null && slot.PlayerMade && meters.Remove(slot))
            {
                world.Changed();
            }

            // A win stays won, but a new faction in the slot isn't the winner.
            if (slot != null && Winner == slot)
            {
                Winner = null;
                world.Changed();
            }
        }

        // ---- Scientists and the strain ----

        /// <summary>
        /// Gives a player faction its scientist, unlocking its research. Returns false if it already
        /// had one or isn't active.
        /// </summary>
        internal bool GrantScientist(Faction faction)
        {
            if (faction == null || !faction.Active || HasScientist(faction))
            {
                return false;
            }

            MeterOf(faction).Scientist = true;
            world.ScientistGranted(faction);
            PostScientists();
            world.Changed();
            return true;
        }

        /// <summary>
        /// The base a faction's scientist works at, or null when it has none (no scientist, or
        /// no base). They stay at the same base while the faction holds it.
        /// </summary>
        internal FactionBase ScientistBase(Faction faction)
        {
            if (!HasScientist(faction) || world.Territory == null || !meters.TryGetValue(faction, out Meter meter))
            {
                return null;
            }

            FactionBase b = world.Territory.Find(meter.Base);
            return b?.Owner == faction ? b : null;
        }

        /// <summary>Moves scientists whose base fell or changed hands to their faction's next best base.</summary>
        internal void PostScientists()
        {
            if (world.Territory == null)
            {
                return;
            }

            foreach (Faction faction in Factions.Active.Where(HasScientist).ToList())
            {
                Meter meter = MeterOf(faction);
                FactionBase current = ScientistBase(faction);
                // Not while they're making the cure: it's tied to their base for the night.
                if (current != null && Making(faction))
                {
                    continue;
                }

                // Its tier 5 base, else its highest tier; the strongest of those, then the oldest.
                FactionBase best = world.Territory.Bases.Where(b => b.Owner == faction)
                    .OrderByDescending(b => b.Tier).ThenByDescending(b => b.Strength).ThenBy(b => b.Id).FirstOrDefault();
                // They stay put while the faction holds their base, unless it takes a higher tier one.
                if (current != null && (best == null || best.Tier <= current.Tier))
                {
                    continue;
                }

                int now = best?.Id ?? 0;
                if (now == meter.Base)
                {
                    continue;
                }

                bool moved = meter.Base != 0 && best != null;
                meter.Base = now;
                world.Changed();
                if (best != null)
                {
                    world.ScientistPosted(faction, best, moved);
                }
            }
        }

        /// <summary>The faction's scientist has the original strain. Returns false if they had it already.</summary>
        internal bool DeliverStrain(Faction faction)
        {
            if (faction == null || !faction.Active || HasStrain(faction))
            {
                return false;
            }

            MeterOf(faction).Strain = true;
            world.StrainDelivered(faction);
            world.Changed();
            return true;
        }

        // Lost making the cure: the faction has to fetch it from ground zero again. Its research is kept.
        private void LoseStrain(Faction faction)
        {
            if (!HasStrain(faction))
            {
                return;
            }

            MeterOf(faction).Strain = false;
            world.StrainLost(faction);
            world.Changed();
        }

        // ---- Winning ----

        /// <summary>
        /// Whether reaching the goal doesn't win for this faction yet: it has players, who have
        /// to make the cure. A player faction always has (its founder at least).
        /// </summary>
        internal bool MustMake(Faction faction) => faction != null && faction.Active && (faction.PlayerMade || world.HasMembers(faction));

        /// <summary>
        /// An NPC-only faction at the goal wins (players left it, or it was saved full); a
        /// faction with players waits for its cure. The first such faction wins.
        /// </summary>
        internal void CheckFull()
        {
            if (Over)
            {
                return;
            }

            Faction full = Factions.Active.FirstOrDefault(f => Get(f) >= Goal && !MustMake(f) && !Making(f));
            if (full != null)
            {
                Win(full);
            }
        }

        private void Win(Faction faction)
        {
            if (Over)
            {
                return;
            }

            Winner = faction;
            WinnerName = faction.Name;
            WonDay = DayOf(world.Time);
            world.Won(faction);
            // Clients see the race is over (a win off-screen may come with no other change).
            world.Changed();
            world.SaveSoon();
            if (Kind == EndingKind.None)
            {
                BeginEnding();
            }
        }

        // ---- The night the cure is made ----

        /// <summary>The faction making the cure, or null.</summary>
        internal Faction Maker => phase != Phase.None ? maker : null;

        /// <summary>The base the cure is being made at, or null. Its id stays known when it's gone.</summary>
        internal FactionBase MakerBase => phase != Phase.None ? world.Territory?.Find(makerBase) : null;

        internal int MakerBaseId => phase != Phase.None ? makerBase : 0;

        /// <summary>The game day whose night is the cure's.</summary>
        internal int CureDay => cureDay;

        /// <summary>Who asked for the cure.</summary>
        internal string Starter { get; private set; }

        /// <summary>Whether the faction is making the cure (today or tonight).</summary>
        internal bool Making(Faction faction) => faction != null && Maker == faction;

        /// <summary>Whether tonight is the cure's night and its sky is red.</summary>
        internal bool Night => phase == Phase.Night;

        /// <summary>
        /// The cure's own red sky, not an earlier blood moon vanilla reloaded after a crash. Vanilla's
        /// sky is what counts: things happen in the frames before <see cref="SkyChanged"/>.
        /// </summary>
        internal bool CureSky => world.RedSky && world.BloodMoonDay == cureDay;

        /// <summary>Whether a faction sends raids at another's cure: every other one that isn't an ally.</summary>
        internal static bool Attacks(Faction attacker, Faction maker) => attacker != maker && attacker.Active && !attacker.IsAllyOf(maker);

        /// <summary>The factions with fighters to send at the cure.</summary>
        internal IEnumerable<Faction> Attackers() => Factions.Active.Where(a => Attacks(a, maker) && world.Territory?.IsBroken(a) != true);

        /// <summary>
        /// Whether two factions fight each other tonight because of the cure: its maker and every
        /// faction attacking it, whatever the faction table says (a player faction has no rivals there).
        /// </summary>
        internal bool AtWar(Faction a, Faction b) =>
            Night && a != null && b != null && maker != null && ((a == maker && Attacks(b, maker)) || (b == maker && Attacks(a, maker)));

        /// <summary>Why the faction can't make the cure now, or null if it can.</summary>
        internal string NotReady(Faction faction)
        {
            if (Over)
            {
                return $"{WinnerName} has already finished the cure research.";
            }

            if (phase != Phase.None)
            {
                return maker == faction ? "The cure is already being made: hold the base tonight." : $"{maker.Name} is making the cure tonight. Only one can be made at a time.";
            }

            if (!Finished(faction))
            {
                return $"The cure research isn't finished: {Mathf.FloorToInt(Get(faction))}%.";
            }

            if (!HasStrain(faction))
            {
                return "The cure needs the original strain from ground zero first. Ask a quartermaster for the job.";
            }

            if (ScientistBase(faction) == null)
            {
                return $"{faction.Name} holds no base for the scientist to work in.";
            }

            if (world.RedSky)
            {
                return "Not during a blood moon. Wait for morning.";
            }

            return null;
        }

        /// <summary>Starts the cure and sets tonight's blood moon. Returns why it can't, or null.</summary>
        internal string StartCure(Faction faction, string who)
        {
            string why = NotReady(faction);
            if (why != null)
            {
                return why;
            }

            int today = DayOf(world.Time);
            // Already a blood moon day: the cure's night is that one. Otherwise tonight is, and the
            // one that was due comes as planned.
            bool? forced = world.ForceBloodMoon(out int planned);
            if (forced == null)
            {
                return "The game has no blood moons here.";
            }

            // A retry the same day finds tonight already set: keep what the first try saved.
            if (forced.Value)
            {
                nextMoonDay = planned;
                moonDay = today;
            }
            else if (moonDay != today)
            {
                nextMoonDay = 0;
                moonDay = 0;
            }

            FactionBase b = ScientistBase(faction);
            phase = Phase.Waiting;
            maker = faction;
            makerBase = b.Id;
            cureDay = today;
            Starter = who;
            // Now: vanilla's blood moon day has changed, and a save of the world without the cure
            // would bring the red sky back after a crash with no cure under it.
            world.SaveNow();
            world.Changed();
            world.CureStarted(faction, b, who, forced.Value);
            return null;
        }

        /// <summary>
        /// The red sky came up or cleared: the one place a blood moon moves the race. Call it after
        /// the night's losses, so a faction whose last base fell at dawn is frozen before its jump.
        /// </summary>
        internal void SkyChanged(bool red)
        {
            if (red)
            {
                CountMoon();
                NightFalls();
            }
            else
            {
                // The cure first: holding out tonight wins the race before any meter jumps.
                Dawn();
                Jump();
            }
        }

        private void NightFalls()
        {
            // Only the cure's own night: after a crash vanilla may reload an earlier red sky.
            if (phase != Phase.Waiting || Over || world.BloodMoonDay != cureDay)
            {
                return;
            }

            FactionBase b = MakerBase;
            if (b == null || b.Owner != maker)
            {
                return;
            }

            phase = Phase.Night;
            lastDrain = world.Time;
            bool again = resumed;
            resumed = false;
            world.Changed();
            world.SaveSoon();
            world.CureNight(maker, b, again);
        }

        /// <summary>
        /// Morning: the cure is finished if the base held. <paramref name="admin"/> takes any time for
        /// morning, for testing.
        /// </summary>
        internal void Dawn(bool admin = false)
        {
            if (phase != Phase.Night)
            {
                return;
            }

            // Someone won the race off-screen in the last seconds of the night, or would have on
            // the next check (a faction at the goal whose last member just left).
            CheckFull();
            if (Over)
            {
                CallOff($"{WinnerName} finished the cure research first");
                return;
            }

            // The red sky went before morning (the clock was set back): no cure, strain kept.
            if (!admin && !NightPassed())
            {
                CallOff("the night ended early (the clock was changed)");
                return;
            }

            FactionBase b = MakerBase;
            if (b == null || b.Owner != maker)
            {
                Fail(Lost(b));
                return;
            }

            Faction made = maker;
            EndCure();
            world.CureMade(made, b);
            if (!Over && made.Active)
            {
                MeterOf(made).Value = Goal;
                world.Changed();
                Win(made);
            }

            // Now, not in a few seconds: vanilla may save the morning before a crash, and a cure
            // read back as unfinished after its night would be called off.
            world.SaveNow();
        }

        /// <summary>The scientist making the cure is dead, or as good as: under its red sky, the cure fails with them.</summary>
        internal void ScientistLost(string why, bool shutdown = false)
        {
            if (phase != Phase.None && CureSky && !Over)
            {
                Fail(why, shutdown);
            }
        }

        /// <summary>
        /// A base was captured or fell. The cure's base changing hands ends the cure even if its
        /// makers take it straight back.
        /// </summary>
        internal void BaseLost(FactionBase b, Faction previousOwner)
        {
            if (phase != Phase.None && b != null && b.Id == makerBase && previousOwner == maker)
            {
                LoseBase(b, Night || CureSky);
            }
        }

        /// <summary>
        /// Checks on the cure, every second or so: whether it can still be made. Returns the base
        /// while its night is on and it's to be attacked, else null.
        /// </summary>
        internal FactionBase CheckCure()
        {
            KeepPlannedMoon();
            if (phase == Phase.None)
            {
                return null;
            }

            if (Over)
            {
                CallOff($"{WinnerName} finished the cure research first");
                return null;
            }

            if (maker == null || !maker.Active)
            {
                CallOff("the faction is gone");
                return null;
            }

            // Its last member left: an NPC faction with nobody to make the cure wins off-screen
            // (CheckFull) once this is called off.
            if (!MustMake(maker))
            {
                CallOff("it has nobody left to make it");
                return null;
            }

            FactionBase b = MakerBase;
            if (b == null || b.Owner != maker)
            {
                LoseBase(b, Night);
                return null;
            }

            if (Night)
            {
                return b;
            }

            // A crash before the world saved the night it set: no red sky came.
            if (!world.RedSky && NightPassed())
            {
                CallOff("the blood moon never came (the server restarted)");
            }

            return null;
        }

        /// <summary>
        /// The strength an undefended base has lost to each attacking faction since this was last
        /// asked, on the game clock. Ask every time, attackers or not: time with nobody attacking
        /// mustn't build up into one big loss later.
        /// </summary>
        internal float TakeDrain()
        {
            ulong time = world.Time;
            ulong elapsed = time > lastDrain ? time - lastDrain : 0;
            lastDrain = time;
            return UndefendedDrainPerHour * Settings.CureRaids * elapsed / Hour;
        }

        /// <summary>For testing: the cure fails.</summary>
        internal bool FailForTest(string why)
        {
            if (phase == Phase.None)
            {
                return false;
            }

            Fail(why);
            return true;
        }

        private void LoseBase(FactionBase b, bool night)
        {
            if (night)
            {
                Fail(Lost(b));
            }
            else
            {
                CallOff(Lost(b));
            }
        }

        // How the base was lost, for the messages.
        private static string Lost(FactionBase b) => b == null ? "the base is gone" : b.Owner == null ? $"base #{b.Id} fell" : $"{b.Owner.Name} took base #{b.Id}";

        // The base fell or the scientist died on the night: the strain is lost.
        private void Fail(string why, bool shutdown = false)
        {
            Faction failed = maker;
            EndCure();
            LoseStrain(failed);
            world.SaveNow();
            world.CureFailed(failed, why, shutdown);
        }

        private void CallOff(string why)
        {
            Faction stopped = maker;
            EndCure();
            world.CureCalledOff(stopped, why);
        }

        private void EndCure()
        {
            phase = Phase.None;
            maker = null;
            makerBase = 0;
            Starter = null;
            world.CureOver();
            world.Changed();
            world.SaveSoon();
        }

        // The cure's night has gone by without its red sky.
        private bool NightPassed()
        {
            int today = DayOf(world.Time);
            return today > cureDay + 1 || (today == cureDay + 1 && HourOf(world.Time) >= world.DawnHour);
        }

        // Puts back vanilla's planned blood moon day after a restart lost it (see nextMoonDay),
        // until vanilla has moved past the cure's forced night.
        private void KeepPlannedMoon()
        {
            int? planned = world.PlannedBloodMoon;
            if (moonDay <= 0 || planned == null)
            {
                return;
            }

            if (world.BloodMoonDay != moonDay && !world.RedSky)
            {
                moonDay = 0;
                nextMoonDay = 0;
                world.SaveSoon();
                return;
            }

            if (nextMoonDay > moonDay && planned == 0)
            {
                world.PlannedBloodMoon = nextMoonDay;
            }
        }

        // ---- The ending ----

        internal EndingKind Kind { get; private set; }

        /// <summary>Blood moons that have started since the cure: the cloud thins (or thickens) with each.</summary>
        internal int Moons { get; private set; }

        /// <summary>The game day the ending began, or 0.</summary>
        internal int EndingDay { get; private set; }

        /// <summary>World time the ending took hold: after the vote, when there was one.</summary>
        internal ulong EndingSince { get; private set; }

        /// <summary>World time the vote closes.</summary>
        internal ulong VoteUntil { get; private set; }

        /// <summary>Whether the cure is out: the race is won by anyone but the Bandits.</summary>
        internal bool CureOut => Kind != EndingKind.None && Kind != EndingKind.Lost;

        private void BeginEnding()
        {
            EndingDay = DayOf(world.Time);
            Moons = 0;
            // Won under a red sky: that night isn't one of the blood moons after the cure.
            countedDay = world.RedSky ? world.BloodMoonDay : 0;
            votes.Clear();
            told.Clear();
            if (Winner?.Id == "bandits")
            {
                Apply(EndingKind.Lost);
                return;
            }

            world.CureReleased();
            if (Winner != null && Winner.PlayerMade)
            {
                OpenVote();
                world.VoteOpened(Winner);
                return;
            }

            Apply(Winner?.Id switch
            {
                "duke" => EndingKind.Rule,
                "traders" => EndingKind.Markets,
                _ => EndingKind.Free,
            });
        }

        private void OpenVote()
        {
            Kind = EndingKind.Vote;
            VoteUntil = world.Time + VoteTicks;
            EndingChanged();
        }

        private void Apply(EndingKind kind)
        {
            Kind = kind;
            EndingSince = world.Time;
            world.EndingApplied(kind);
            EndingChanged();
        }

        private void EndingChanged()
        {
            world.Changed();
            world.SaveSoon();
        }

        /// <summary>
        /// Why someone's vote for an ending doesn't count, or null when it does.
        /// <paramref name="member"/> is the faction they're in.
        /// </summary>
        internal string VoteRefused(Faction member, bool alive, EndingKind kind)
        {
            if (Kind != EndingKind.Vote || Winner == null)
            {
                return "There's no vote on.";
            }

            if (member != Winner)
            {
                return $"Only {Winner.Name}'s members vote.";
            }

            if (!alive || world.Time >= VoteUntil)
            {
                return "The vote is closed.";
            }

            return Choices.Contains(kind) ? null : "That isn't one of the choices.";
        }

        /// <summary>The endings a vote picks from. A tie goes to the first.</summary>
        internal static readonly EndingKind[] Choices = { EndingKind.Free, EndingKind.Rule, EndingKind.Markets };

        /// <summary>Takes a vote that isn't refused. Returns whether it was the last one, which ends the vote.</summary>
        internal bool Vote(string voter, EndingKind kind)
        {
            votes[voter] = kind;
            EndingChanged();
            if (!AllVoted())
            {
                return false;
            }

            CloseVote();
            return true;
        }

        /// <summary>Votes for an ending so far. Only members still in the faction count.</summary>
        internal int VotesFor(EndingKind kind) => Winner == null ? 0 : votes.Count(v => v.Value == kind && world.StillMember(v.Key, Winner));

        private bool AllVoted()
        {
            List<string> voters = world.Voters(Winner);
            return voters.Count > 0 && voters.All(votes.ContainsKey);
        }

        /// <summary>Ends the vote: the most votes win; with none, the cure is given out free.</summary>
        internal void CloseVote()
        {
            EndingKind pick = Choices.OrderByDescending(VotesFor).First();
            votes.Clear();
            Apply(pick);
        }

        /// <summary>Checks on the ending, every few seconds: a vote that's over is closed.</summary>
        internal void CheckEnding()
        {
            // A world that finished the race before endings existed.
            if (Kind == EndingKind.None && Over)
            {
                BeginEnding();
            }

            // Closed when time's up, or as soon as every member still in the faction has voted
            // (the last who hadn't may have left).
            if (Kind == EndingKind.Vote && (world.Time >= VoteUntil || Winner == null || (votes.Count > 0 && AllVoted())))
            {
                CloseVote();
            }
        }

        /// <summary>Whether a player hasn't been told about the ending yet. They count as told from here on.</summary>
        internal bool FirstHeard(string player) => told.Add(player);

        /// <summary>For testing: sets the ending outright, or opens a vote.</summary>
        internal void SetEnding(EndingKind kind)
        {
            if (kind == EndingKind.Vote)
            {
                OpenVote();
            }
            else
            {
                Apply(kind);
            }
        }

        /// <summary>For testing: sets how many blood moons have come since the cure.</summary>
        internal void SetMoons(int moons)
        {
            Moons = Mathf.Max(0, moons);
            EndingChanged();
        }

        private void CountMoon()
        {
            if (Kind == EndingKind.None || countedDay == world.BloodMoonDay)
            {
                return;
            }

            countedDay = world.BloodMoonDay;
            Moons++;
            EndingChanged();
            world.MoonCounted(Moons);
        }

        // ---- How big blood moons are, as multiples of vanilla's ----

        /// <summary>Hordes tonight: the cure's, or the cloud thinning or thickening after the race.</summary>
        internal float HordeScale() => Maker != null
            ? Night || CureSky ? Mathf.Max(1f, Settings.CureHorde) : 1f
            : AfterCure(Settings.ThinnedHordeFloor);

        /// <summary>Specials drawn by a base tonight.</summary>
        internal float SpecialScale(FactionBase b) => Maker != null
            ? Night && (b == null || b.Id == makerBase) ? Mathf.Max(1f, Settings.CureSpecials) : 1f
            : AfterCure(Settings.ThinnedSpecialsFloor);

        private float AfterCure(float floor)
        {
            // Tonight's included: vanilla starts its horde in the frame the sky goes red, before
            // it's counted.
            int n = Moons + (world.RedSky && countedDay != world.BloodMoonDay ? 1 : 0);
            return Kind == EndingKind.Lost ? Mathf.Min(Settings.BanditHardMax, 1f + Settings.BanditHardening * n)
                : CureOut ? Mathf.Max(floor, 1f - Settings.CloudThinning * n)
                : 1f;
        }

        // ---- Saving ----

        /// <summary>Reads the race from the save. Only into a race that hasn't begun.</summary>
        internal void Read(XmlElement root)
        {
            ReadResearch(root["Research"]);
            if (root["CureMoon"] is XmlElement moon)
            {
                moonDay = Int(moon, "day");
                nextMoonDay = Int(moon, "next");
            }

            ReadCure(root["Cure"]);
            ReadEnding(root["Ending"]);
        }

        private void ReadResearch(XmlElement section)
        {
            if (section == null)
            {
                return;
            }

            // The last off-screen research tick, so the part of an hour since then isn't lost.
            ulong drip = Ticks(section, "drip");
            if (drip > 0 && drip <= world.Time)
            {
                lastDrip = drip;
            }

            if (section.HasAttribute("winnerName"))
            {
                WinnerName = section.GetAttribute("winnerName");
                Faction winner = Factions.ById(section.GetAttribute("winner"));
                Winner = winner != null && winner.Active ? winner : null;
                WonDay = Int(section, "day");
            }

            foreach (XmlElement e in section.SelectNodes("Faction"))
            {
                // A player faction the save doesn't have founded starts from nothing.
                Faction faction = Factions.ById(e.GetAttribute("id"));
                if (faction == null || !faction.Active)
                {
                    continue;
                }

                meters[faction] = new Meter
                {
                    // A full meter that hasn't won is a faction waiting to make the cure; one
                    // nobody plays for any more wins on the first check (CheckFull).
                    Value = Mathf.Clamp(Float(e, "value"), 0f, Goal),
                    Scientist = !faction.PlayerMade || e.GetAttribute("scientist") == "true",
                    Base = Int(e, "base"),
                    SinceBloodMoon = Float(e, "since"),
                    Strain = e.GetAttribute("strain") == "true",
                };
            }
        }

        private void ReadCure(XmlElement e)
        {
            Faction faction = Factions.ById(e?.GetAttribute("faction"));
            if (faction == null || !faction.Active)
            {
                return;
            }

            maker = faction;
            makerBase = Int(e, "base");
            cureDay = Int(e, "day");
            Starter = e.GetAttribute("by");
            // A night under way when the server stopped carries on when the red sky is back up.
            phase = Phase.Waiting;
            resumed = e.GetAttribute("phase") == "night";
        }

        private void ReadEnding(XmlElement e)
        {
            if (e == null)
            {
                return;
            }

            Kind = (EndingKind)Int(e, "kind");
            Moons = Int(e, "moons");
            countedDay = Int(e, "counted");
            EndingDay = Int(e, "day");
            EndingSince = Ticks(e, "applied");
            VoteUntil = Ticks(e, "voteUntil");
            foreach (XmlElement vote in e.SelectNodes("Vote"))
            {
                votes[vote.GetAttribute("player")] = (EndingKind)Int(vote, "kind");
            }

            foreach (XmlElement heard in e.SelectNodes("Told"))
            {
                told.Add(heard.GetAttribute("player"));
            }
        }

        internal void Write(XmlElement root)
        {
            WriteResearch(Append(root, "Research"));
            // The blood moon vanilla had planned, which it only keeps in memory: put back after a
            // restart before the forced night is over.
            if (moonDay > 0 && nextMoonDay > 0)
            {
                XmlElement moon = Append(root, "CureMoon");
                Set(moon, "day", moonDay);
                Set(moon, "next", nextMoonDay);
            }

            if (Maker != null)
            {
                XmlElement cure = Append(root, "Cure");
                cure.SetAttribute("faction", maker.Id);
                Set(cure, "base", makerBase);
                Set(cure, "day", cureDay);
                cure.SetAttribute("phase", Night ? "night" : "waiting");
                if (!string.IsNullOrEmpty(Starter))
                {
                    cure.SetAttribute("by", Starter);
                }
            }

            if (Kind != EndingKind.None)
            {
                WriteEnding(Append(root, "Ending"));
            }
        }

        private void WriteResearch(XmlElement section)
        {
            Set(section, "drip", lastDrip);
            if (Over)
            {
                section.SetAttribute("winnerName", WinnerName);
                section.SetAttribute("winner", Winner?.Id ?? "");
                Set(section, "day", WonDay);
            }

            foreach (KeyValuePair<Faction, Meter> entry in meters.Where(m => m.Key.Active))
            {
                Meter meter = entry.Value;
                XmlElement e = Append(section, "Faction");
                e.SetAttribute("id", entry.Key.Id);
                // Round trip exactly: 99.99997 written as "100" would read back as finished.
                e.SetAttribute("value", meter.Value.ToString("R", CultureInfo.InvariantCulture));
                if (entry.Key.PlayerMade && meter.Scientist)
                {
                    e.SetAttribute("scientist", "true");
                }

                if (meter.Strain)
                {
                    e.SetAttribute("strain", "true");
                }

                if (meter.Base != 0)
                {
                    Set(e, "base", meter.Base);
                }

                if (meter.SinceBloodMoon > 0f)
                {
                    e.SetAttribute("since", meter.SinceBloodMoon.ToString("0.####", CultureInfo.InvariantCulture));
                }
            }
        }

        private void WriteEnding(XmlElement e)
        {
            Set(e, "kind", (int)Kind);
            e.SetAttribute("name", Kind.ToString());
            Set(e, "moons", Moons);
            Set(e, "counted", countedDay);
            Set(e, "day", EndingDay);
            Set(e, "applied", EndingSince);
            if (Kind == EndingKind.Vote)
            {
                Set(e, "voteUntil", VoteUntil);
            }

            foreach (KeyValuePair<string, EndingKind> vote in votes)
            {
                XmlElement v = Append(e, "Vote");
                v.SetAttribute("player", vote.Key);
                Set(v, "kind", (int)vote.Value);
            }

            foreach (string player in told)
            {
                Append(e, "Told").SetAttribute("player", player);
            }
        }

        private static XmlElement Append(XmlElement parent, string name)
        {
            XmlElement e = parent.OwnerDocument.CreateElement(name);
            parent.AppendChild(e);
            return e;
        }

        private static void Set(XmlElement e, string name, System.IFormattable value) => e.SetAttribute(name, value.ToString(null, CultureInfo.InvariantCulture));

        // Missing or unreadable numbers read as 0, so a bad value can't make the whole save
        // unreadable (TerritoryStore would rebuild the bases).
        private static float Float(XmlElement e, string name) =>
            float.TryParse(e.GetAttribute(name), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && !float.IsNaN(value) ? value : 0f;

        private static int Int(XmlElement e, string name) =>
            int.TryParse(e.GetAttribute(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : 0;

        private static ulong Ticks(XmlElement e, string name) =>
            ulong.TryParse(e.GetAttribute(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong value) ? value : 0;

        private static int DayOf(ulong time) => (int)(time / Day) + 1;

        private static int HourOf(ulong time) => (int)(time % Day / Hour);
    }
}
