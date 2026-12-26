using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>One faction's cure research, as the server keeps it.</summary>
    internal sealed class ResearchState
    {
        // 0 to Research.Goal.
        internal float Value;
        // NPC factions always have one. A player faction gets one from a story contract
        // (Research.GrantScientist); until then its meter is locked.
        internal bool Scientist;
        // The base the scientist works at, or 0 for none yet. Kept while the faction holds it.
        internal int Base;
        // Research players brought in since the last blood moon. Part of it is added again
        // when the blood moon ends (Settings.BloodMoonPlayerBonus).
        internal float SinceBloodMoon;
        // A player brought its scientist the original strain from ground zero (a story
        // contract), which making the cure needs.
        internal bool Strain;
    }

    /// <summary>
    /// The race for the cure: one research meter per faction for the whole world, kept on the
    /// server in ContestedGround.xml and copied to clients for the faction screen. Server (or
    /// host) only, apart from <see cref="ClientResearch"/>.
    ///
    /// What fills a meter:
    /// - NPC factions fill theirs off-screen, a little every game hour, so one left alone
    ///   finishes in about <see cref="Settings.RivalResearchDays"/> game days, blood moon jumps
    ///   included.
    /// - Every blood moon, when it ends: <see cref="Settings.BloodMoonResearch"/> for each NPC
    ///   faction, plus <see cref="Settings.BloodMoonPlayerBonus"/> of what players brought the
    ///   faction since the last one.
    /// - Players' work, through <see cref="AddFromPlayers"/>: samples today (Samples.cs), story
    ///   contracts and POIs later.
    ///
    /// A broken faction's meter is frozen, a player faction's is locked until it has a
    /// scientist, and a disbanded one's is forgotten.
    ///
    /// Winning: an NPC faction no player belongs to wins the moment its meter reaches
    /// <see cref="Goal"/>. A faction with players (members, or a player faction) stops there:
    /// its research is done, and it wins once its players make the cure (Cure.cs) by holding
    /// its scientist's base through the blood moon that sets off. Either way the win saves
    /// <see cref="Winner"/> and fires <see cref="RaceWon"/> once. After that no meter moves.
    /// </summary>
    internal static class Research
    {
        internal const float Goal = 100f;
        // Off-screen research is added once a game hour.
        private const ulong DripInterval = 1000;
        private const float ScientistCheckSeconds = 5f;
        // The most of the race blood moon jumps alone may cover for an NPC faction.
        private const float MaxJumpShare = 0.6f;

        private static readonly Dictionary<Faction, ResearchState> states = new Dictionary<Faction, ResearchState>();
        // Where clients were last told each faction's scientist stands, so a spot found once the
        // base loads goes out without waiting for the next change.
        private static readonly Dictionary<Faction, Vector3> sentSpots = new Dictionary<Faction, Vector3>();
        // Players who were dead when the race was won, to be told when they're back.
        private static readonly HashSet<int> toldOnRespawn = new HashSet<int>();
        private static ulong lastDrip;
        private static float nextScientistCheck;
        private static bool sendPending;
        private static float nextSend;

        /// <summary>
        /// The faction that finished the cure research first, or null while the race is on. A
        /// player faction that won and then disbanded leaves this null with the race still over
        /// (<see cref="WinnerName"/>), so a new faction in its slot doesn't inherit the win. Saved.
        /// </summary>
        internal static Faction Winner { get; private set; }

        /// <summary>The winner's name when it won, or null while the race is on. Saved.</summary>
        internal static string WinnerName { get; private set; }

        /// <summary>The game day the race was won, or 0.</summary>
        internal static int WonDay { get; private set; }

        internal static bool Over => WinnerName != null;

        /// <summary>
        /// Fires once, on the server, when a faction wins the race: an NPC-only faction's meter
        /// reaches <see cref="Goal"/>, or players hold their base through the cure's night
        /// (<see cref="FinishCure"/>). Not raised again for a winner read from the save.
        /// </summary>
        internal static event Action<Faction> RaceWon;

        /// <summary>Fires on the server when a faction gets a scientist (<see cref="GrantScientist"/>).</summary>
        internal static event Action<Faction> ScientistGranted;

        /// <summary>Fires on the server when a faction's scientist gets the original strain (<see cref="DeliverStrain"/>).</summary>
        internal static event Action<Faction> StrainDelivered;

        /// <summary>Whether a player brought the faction's scientist the original strain from ground zero.</summary>
        internal static bool HasStrain(Faction faction) => faction != null && states.TryGetValue(faction, out ResearchState state) && state.Strain;

        /// <summary>
        /// The faction's scientist has the original strain: what the story contract to fetch it
        /// calls. Returns false if they had it already. Server only.
        /// </summary>
        internal static bool DeliverStrain(Faction faction)
        {
            if (faction == null || !faction.Active || HasStrain(faction))
            {
                return false;
            }

            StateOf(faction).Strain = true;
            Debug.Log($"[ContestedGround] {Story.Possessive(faction.Name)} scientist has the original strain");
            Standing.Announce($"[{faction.Color}]{faction.Name}[-] has the original strain from ground zero.");
            try
            {
                StrainDelivered?.Invoke(faction);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ContestedGround] A strain handler failed: {ex}");
            }

            Changed();
            return true;
        }

        /// <summary>
        /// The strain was lost making the cure (Cure.cs): the faction has to fetch it from ground
        /// zero again. Its research is kept. Server only.
        /// </summary>
        internal static void LoseStrain(Faction faction)
        {
            if (!HasStrain(faction))
            {
                return;
            }

            StateOf(faction).Strain = false;
            Debug.Log($"[ContestedGround] {faction.Name} lost the original strain");
            Changed();
        }

        /// <summary>
        /// Whether the faction's research is done: its meter is full and the race isn't over. A
        /// faction with players then has to make the cure to win (Cure.cs).
        /// </summary>
        internal static bool Finished(Faction faction) => !Over && faction != null && faction.Active && Get(faction) >= Goal;

        private static ResearchState StateOf(Faction faction)
        {
            if (!states.TryGetValue(faction, out ResearchState state))
            {
                states[faction] = state = new ResearchState { Scientist = !faction.PlayerMade };
            }

            return state;
        }

        /// <summary>A faction's research, 0 to <see cref="Goal"/>.</summary>
        internal static float Get(Faction faction) => faction != null && states.TryGetValue(faction, out ResearchState state) ? state.Value : 0f;

        /// <summary>Whether the faction has a scientist: NPC factions always, player factions once granted one.</summary>
        internal static bool HasScientist(Faction faction) => faction != null && faction.Active && (!faction.PlayerMade || (states.TryGetValue(faction, out ResearchState state) && state.Scientist));

        /// <summary>Whether research can't go up for this faction right now, and why (null if it can).</summary>
        internal static string Blocked(Faction faction)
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

            // Not FactionServer.IsBroken: a world with no bases at all has no broken factions,
            // and nobody there has anywhere to do the research.
            if (FactionServer.Territory?.Bases.Any(b => b.Owner == faction) != true)
            {
                return $"{faction.Name} holds no base, so its research is on hold.";
            }

            return null;
        }

        /// <summary>
        /// Adds research to a faction (or takes it away, for sabotage, with a negative amount).
        /// Returns the change actually made: 0 when <see cref="Blocked"/>. Announces every
        /// quarter of the way and the win. Server only.
        /// </summary>
        internal static float Add(Faction faction, float amount, string reason = null)
        {
            if (amount == 0f || Blocked(faction) != null)
            {
                return 0f;
            }

            ResearchState state = StateOf(faction);
            // Done is done: finished research neither grows nor is set back (by theft or a
            // wrecked lab), so after a failed cure the strain alone unlocks another try.
            if (state.Value >= Goal)
            {
                return 0f;
            }

            float before = state.Value;
            state.Value = Mathf.Clamp(before + amount, 0f, Goal);
            float change = state.Value - before;
            if (change == 0f)
            {
                return 0f;
            }

            if (reason != null)
            {
                Debug.Log($"[ContestedGround] {faction.Name} research {before:0.#} -> {state.Value:0.#}: {reason}");
            }

            int quarterBefore = Mathf.FloorToInt(before / (Goal / 4f));
            int quarterAfter = Mathf.FloorToInt(state.Value / (Goal / 4f));
            if (state.Value >= Goal)
            {
                if (Cure.MustMake(faction))
                {
                    ResearchDone(faction);
                }
                else
                {
                    // A faction that was already full and has just lost its last member got there
                    // first.
                    CheckFull();
                    Win(faction);
                }
            }
            else if (quarterAfter > quarterBefore && quarterAfter > 0)
            {
                string how = quarterAfter == 1 ? "a quarter of the way" : quarterAfter == 2 ? "halfway" : "three quarters of the way";
                Standing.Announce($"[{faction.Color}]{faction.Name}[-] is {how} to a cure.");
            }

            Changed();
            return change;
        }

        /// <summary>
        /// Research players brought a faction (samples, story contracts, POI finds): added now,
        /// and remembered so the next blood moon adds a share again. Returns the change made.
        /// Server only.
        /// </summary>
        internal static float AddFromPlayers(Faction faction, float amount, string reason = null)
        {
            float added = Add(faction, amount, reason);
            if (added > 0f)
            {
                StateOf(faction).SinceBloodMoon += added;
            }

            return added;
        }

        /// <summary>
        /// Gives a player faction its scientist, unlocking its research: what a story contract
        /// that brings one in calls. NPC factions always have theirs. Returns false if it already
        /// had one or isn't active. Server only.
        /// </summary>
        internal static bool GrantScientist(Faction faction)
        {
            if (faction == null || !faction.Active || HasScientist(faction))
            {
                return false;
            }

            StateOf(faction).Scientist = true;
            Debug.Log($"[ContestedGround] {faction.Name} has a scientist");
            Standing.Announce($"[{faction.Color}]{faction.Name}[-] has a scientist now and has joined the race for the cure.");
            UpdateScientists();
            ScientistGranted?.Invoke(faction);
            Changed();
            return true;
        }

        /// <summary>
        /// The base a faction's scientist works at, or null when it has none (no scientist, or
        /// no base). They stay at the same base while the faction holds it. Server only.
        /// </summary>
        internal static FactionBase ScientistBase(Faction faction)
        {
            if (!HasScientist(faction) || FactionServer.Territory == null || !states.TryGetValue(faction, out ResearchState state))
            {
                return null;
            }

            FactionBase b = FactionServer.Territory.Find(state.Base);
            return b?.Owner == faction ? b : null;
        }

        // Its tier 5 base, else its highest tier; the strongest of those, then the oldest.
        private static FactionBase BestBase(Faction faction) =>
            FactionServer.Territory?.Bases.Where(b => b.Owner == faction).OrderByDescending(b => b.Tier).ThenByDescending(b => b.Strength).ThenBy(b => b.Id).FirstOrDefault();

        // Moves scientists whose base fell or changed hands to their faction's next best base.
        private static void UpdateScientists()
        {
            if (FactionServer.Territory == null)
            {
                return;
            }

            foreach (Faction faction in Factions.Active)
            {
                if (!HasScientist(faction))
                {
                    continue;
                }

                ResearchState state = StateOf(faction);
                FactionBase current = ScientistBase(faction);
                // Not while they're making the cure: it's tied to their base for the night.
                if (current != null && Cure.Making(faction))
                {
                    continue;
                }

                FactionBase best = BestBase(faction);
                // They stay put while the faction holds their base, unless it takes a higher tier one.
                if (current != null && (best == null || best.Tier <= current.Tier))
                {
                    continue;
                }

                int now = best?.Id ?? 0;
                if (now == state.Base)
                {
                    continue;
                }

                bool moved = (state.Base != 0 || current != null) && best != null;
                state.Base = now;
                Changed();
                if (best != null)
                {
                    Debug.Log($"[ContestedGround] {Story.Possessive(faction.Name)} scientist works at base #{best.Id} (tier {best.Tier})");
                }

                if (moved)
                {
                    foreach (EntityPlayer player in GameManager.Instance.World.Players.list)
                    {
                        if (Standing.MemberOf(player) == faction || Story.SummonedBy(player) == faction)
                        {
                            Standing.Tell(player, $"{Story.Possessive(faction.Name)} scientist has moved to base #{best.Id}, their tier {best.Tier} base.");
                        }
                    }
                }
            }
        }

        // Tells clients again when a scientist's spot has changed: found once their base
        // loaded, or moved with them.
        private static void CheckSpots()
        {
            foreach (Faction faction in Factions.All)
            {
                Vector3 spot = SpotOf(ScientistBase(faction));
                if (!sentSpots.TryGetValue(faction, out Vector3 sent) || sent != spot)
                {
                    sendPending = true;
                }
            }
        }

        // Where a base's scientist stands, or its middle until the spot can be found; zero for none.
        private static Vector3 SpotOf(FactionBase b) => b == null ? Vector3.zero : NpcSpawner.ScientistAt(b, out Vector3 spot) ? spot : b.Center;

        /// <summary>A player spawned: tells them about a win they missed while dead. Server only.</summary>
        internal static void Respawned(EntityPlayer player)
        {
            if (toldOnRespawn.Remove(player.entityId) && Over)
            {
                Standing.Notify(player, $"{WinnerName} has finished the cure research.");
            }
        }

        // A faction with players finished its research: now they make the cure.
        private static void ResearchDone(Faction faction)
        {
            Debug.Log($"[ContestedGround] {faction.Name} finished the cure research; its players have to make the cure");
            Standing.Announce($"[{faction.Color}]{faction.Name}[-] has finished the cure research. Now they have to make it.");
            foreach (EntityPlayer player in GameManager.Instance.World.Players.list)
            {
                if (Standing.MemberOf(player) == faction)
                {
                    string next = HasStrain(faction)
                        ? $"Talk to {Story.ScientistName(faction)} to make the cure. It sets off a blood moon at the base, and every rival comes for it."
                        : "It still needs the original strain from ground zero: ask a quartermaster for the job.";
                    Standing.Notify(player, "The cure research is finished.");
                    Standing.Tell(player, $"{faction.Name}'s cure research is finished. {next}");
                }
            }
        }

        /// <summary>
        /// The faction's players held its base through the cure's night: it wins the race.
        /// Server only.
        /// </summary>
        internal static void FinishCure(Faction faction)
        {
            if (Over || faction == null || !faction.Active)
            {
                return;
            }

            StateOf(faction).Value = Goal;
            Changed();
            Win(faction);
        }

        // An NPC-only faction at the goal wins (players left it, or it was saved full); a
        // faction with players waits for its cure. The first such faction wins.
        internal static void CheckFull()
        {
            if (Over)
            {
                return;
            }

            Faction full = Factions.Active.FirstOrDefault(f => Get(f) >= Goal && !Cure.MustMake(f) && !Cure.Making(f));
            if (full != null)
            {
                Win(full);
            }
        }

        private static void Win(Faction faction)
        {
            if (Over)
            {
                return;
            }

            Winner = faction;
            WinnerName = faction.Name;
            WonDay = GameUtils.WorldTimeToDays(GameManager.Instance.World.worldTime);
            Debug.Log($"[ContestedGround] {faction.Name} won the race for the cure on day {WonDay}");
            Standing.Announce($"[{faction.Color}]{faction.Name}[-] has finished the cure research. The race for the cure is over.");
            // On screen too: players can turn chat off. Vanilla drops messages to the dead, so
            // they get it when they're back.
            foreach (EntityPlayer player in GameManager.Instance.World.Players.list)
            {
                if (player.IsAlive())
                {
                    Standing.Notify(player, $"{faction.Name} has finished the cure research.");
                }
                else
                {
                    toldOnRespawn.Add(player.entityId);
                }
            }
            // Clients see the race is over (a win off-screen may come with no other change).
            Changed();
            FactionServer.SaveSoon();
            try
            {
                RaceWon?.Invoke(faction);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ContestedGround] A race-won handler failed: {ex}");
            }
        }

        /// <summary>
        /// Research an NPC faction does on its own in one game day: enough that, with a blood
        /// moon jump every BloodMoonFrequency days, it finishes in RivalResearchDays.
        /// </summary>
        internal static float DripPerDay()
        {
            float days = Mathf.Max(1f, Settings.RivalResearchDays);
            return Mathf.Max(0f, Goal - BloodMoonsIn(days) * NpcJump()) / days;
        }

        // How many blood moons to expect in so many game days. They come every
        // BloodMoonFrequency days plus 0 to BloodMoonRange more (AIDirectorBloodMoonComponent),
        // whether or not enemies spawn (BloodMoon.cs jumps on the red sky).
        private static float BloodMoonsIn(float days)
        {
            int frequency = GamePrefs.GetInt(EnumGamePrefs.BloodMoonFrequency);
            if (frequency <= 0)
            {
                return 0f;
            }

            return days / (frequency + Mathf.Max(0, GamePrefs.GetInt(EnumGamePrefs.BloodMoonRange)) / 2f);
        }

        /// <summary>
        /// The blood moon jump for an NPC faction: the setting, cut down when blood moons come so
        /// often that jumps alone would cover more than <see cref="MaxJumpShare"/> of the race in
        /// RivalResearchDays, so the race still takes about that long.
        /// </summary>
        internal static float NpcJump()
        {
            float moons = BloodMoonsIn(Mathf.Max(1f, Settings.RivalResearchDays));
            return moons > 0f ? Mathf.Min(Settings.BloodMoonResearch, Goal * MaxJumpShare / moons) : Settings.BloodMoonResearch;
        }

        /// <summary>Applies the blood moon jump to every meter. Server only.</summary>
        internal static void BloodMoonEnded()
        {
            foreach (Faction faction in Factions.Active.ToList())
            {
                ResearchState state = StateOf(faction);
                float jump = (faction.PlayerMade ? 0f : NpcJump()) + state.SinceBloodMoon * Settings.BloodMoonPlayerBonus;
                state.SinceBloodMoon = 0f;
                Add(faction, jump, "blood moon");
            }

            Changed();
        }

        internal static void Start()
        {
            states.Clear();
            sentSpots.Clear();
            Winner = null;
            WinnerName = null;
            WonDay = 0;
            lastDrip = GameManager.Instance.World.worldTime;
            sendPending = false;
        }

        internal static void Stop()
        {
            states.Clear();
            sentSpots.Clear();
            toldOnRespawn.Clear();
            Winner = null;
            WinnerName = null;
            WonDay = 0;
        }

        internal static void Update()
        {
            World world = GameManager.Instance.World;
            ulong time = world.worldTime;
            if (time < lastDrip)
            {
                // The clock was set back.
                lastDrip = time;
            }
            else if (time - lastDrip >= DripInterval)
            {
                float days = (time - lastDrip) / 24000f;
                lastDrip = time;
                float drip = DripPerDay() * days;
                foreach (Faction faction in Factions.Active.Where(f => !f.PlayerMade).ToList())
                {
                    Add(faction, drip);
                }
            }

            float now = Time.time;
            if (now >= nextScientistCheck)
            {
                nextScientistCheck = now + ScientistCheckSeconds;
                UpdateScientists();
                CheckSpots();
                CheckFull();
            }

            if (sendPending && now >= nextSend)
            {
                sendPending = false;
                nextSend = now + 1f;
                Broadcast();
            }
        }

        /// <summary>Forgets a player faction slot's research and scientist, when it disbands or is founded again.</summary>
        internal static void Forget(Faction slot)
        {
            if (slot != null && slot.PlayerMade && states.Remove(slot))
            {
                Changed();
            }

            // A win stays won, but a new faction in the slot isn't the winner.
            if (slot != null && Winner == slot)
            {
                Winner = null;
                Changed();
            }
        }

        // Clients get the new meters within a second, and it saves later.
        private static void Changed()
        {
            sendPending = true;
            PlayerStore.Dirty = true;
        }

        internal static void Read(XmlElement root)
        {
            states.Clear();
            Winner = null;
            WinnerName = null;
            WonDay = 0;
            if (!(root["Research"] is XmlElement section))
            {
                return;
            }

            // The last off-screen research tick, so the part of an hour since then isn't lost.
            ulong drip = ulong.TryParse(section.GetAttribute("drip"), NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong saved) ? saved : 0;
            ulong time = GameManager.Instance.World.worldTime;
            if (drip > 0 && drip <= time)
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

                states[faction] = new ResearchState
                {
                    // A full meter that hasn't won is a faction waiting to make the cure; one
                    // nobody plays for any more wins on the first update (CheckFull).
                    Value = Mathf.Clamp(Float(e, "value"), 0f, Goal),
                    Scientist = !faction.PlayerMade || e.GetAttribute("scientist") == "true",
                    Base = Int(e, "base"),
                    SinceBloodMoon = Float(e, "since"),
                    Strain = e.GetAttribute("strain") == "true",
                };
            }
        }

        internal static void Write(XmlDocument doc, XmlElement root)
        {
            XmlElement section = doc.CreateElement("Research");
            section.SetAttribute("drip", lastDrip.ToString(CultureInfo.InvariantCulture));
            if (Over)
            {
                section.SetAttribute("winnerName", WinnerName);
                section.SetAttribute("winner", Winner?.Id ?? "");
                section.SetAttribute("day", WonDay.ToString(CultureInfo.InvariantCulture));
            }

            foreach (KeyValuePair<Faction, ResearchState> entry in states.Where(e => e.Key.Active))
            {
                XmlElement e = doc.CreateElement("Faction");
                e.SetAttribute("id", entry.Key.Id);
                // Round trip exactly: 99.99997 written as "100" would read back as finished.
                e.SetAttribute("value", entry.Value.Value.ToString("R", CultureInfo.InvariantCulture));
                if (entry.Key.PlayerMade && entry.Value.Scientist)
                {
                    e.SetAttribute("scientist", "true");
                }

                if (entry.Value.Strain)
                {
                    e.SetAttribute("strain", "true");
                }

                if (entry.Value.Base != 0)
                {
                    e.SetAttribute("base", entry.Value.Base.ToString(CultureInfo.InvariantCulture));
                }

                if (entry.Value.SinceBloodMoon > 0f)
                {
                    e.SetAttribute("since", entry.Value.SinceBloodMoon.ToString("0.####", CultureInfo.InvariantCulture));
                }

                section.AppendChild(e);
            }

            root.AppendChild(section);
        }

        // Missing or unreadable numbers read as 0, so a bad value can't make the whole save
        // unreadable (TerritoryStore would rebuild the bases).
        private static float Float(XmlElement e, string name) =>
            float.TryParse(e.GetAttribute(name), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && !float.IsNaN(value) ? value : 0f;

        private static int Int(XmlElement e, string name) =>
            int.TryParse(e.GetAttribute(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : 0;

        /// <summary>One line per faction, for the admin command.</summary>
        internal static string Report()
        {
            System.Text.StringBuilder text = new System.Text.StringBuilder();
            text.AppendLine($"Race: {(Over ? $"won by {WinnerName} on day {WonDay}" : "on")}. Off-screen research {DripPerDay():0.##} a day; blood moon jump {NpcJump():0.##} plus {Settings.BloodMoonPlayerBonus:0%} of players' work.");
            foreach (Faction faction in Factions.Active)
            {
                states.TryGetValue(faction, out ResearchState state);
                FactionBase b = ScientistBase(faction);
                string scientist = !HasScientist(faction) ? "no scientist (locked)" : b != null ? $"scientist at base #{b.Id} (tier {b.Tier})" : "scientist, no base";
                string blocked = Blocked(faction);
                string done = Finished(faction) ? (Cure.MustMake(faction) ? ", research done (players make the cure)" : ", research done") : "";
                text.AppendLine($"  {faction.Id}: {Get(faction):0.##}{done}, {scientist}{(HasStrain(faction) ? ", has the strain" : "")}, {state?.SinceBloodMoon ?? 0f:0.##} from players since the blood moon{(blocked != null && !Over ? " - " + blocked : "")}");
            }

            return text.ToString().TrimEnd();
        }

        /// <summary>Sets a meter exactly, for testing. Runs the usual checks for winning.</summary>
        internal static void SetForTest(Faction faction, float value)
        {
            if (Over)
            {
                return;
            }

            ResearchState state = StateOf(faction);
            state.Value = Mathf.Clamp(value, 0f, Goal - 0.01f);
            Changed();
            if (value >= Goal)
            {
                Add(faction, 1f, "set by an admin");
            }
        }

        // Remember says the views go to everyone, so CheckSpots knows what all clients have.
        private static List<ResearchView> Views(bool remember)
        {
            List<ResearchView> views = new List<ResearchView>();
            foreach (Faction faction in Factions.All)
            {
                FactionBase b = ScientistBase(faction);
                Vector3 spot = SpotOf(b);
                if (remember)
                {
                    sentSpots[faction] = spot;
                }

                views.Add(new ResearchView { Faction = faction, Value = Get(faction), Scientist = HasScientist(faction), Strain = HasStrain(faction), Base = b?.Id ?? 0, Spot = spot });
            }

            return views;
        }

        /// <summary>Sends the meters to every client, and to the host's own copy.</summary>
        internal static void Broadcast()
        {
            List<ResearchView> views = Views(remember: true);
            if (!GameManager.IsDedicatedServer)
            {
                ClientResearch.Set(views, Winner, WinnerName, Cure.View(), Ending.View());
            }

            ConnectionManager connections = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (!connections.IsSinglePlayer)
            {
                connections.SendPackage(NetPackageManager.GetPackage<NetPackageCgResearch>().Setup(views, Winner, WinnerName, Cure.View(), Ending.View()), _onlyClientsAttachedToAnEntity: true);
            }
        }

        /// <summary>Sends the meters to one client, when its player spawns.</summary>
        internal static void SendTo(ClientInfo client)
        {
            client?.SendPackage(NetPackageManager.GetPackage<NetPackageCgResearch>().Setup(Views(remember: false), Winner, WinnerName, Cure.View(), Ending.View()));
        }
    }

    /// <summary>What a client knows about one faction's research.</summary>
    internal struct ResearchView
    {
        internal Faction Faction;
        internal float Value;
        internal bool Scientist;
        // The scientist has the original strain, which making the cure needs.
        internal bool Strain;
        // The scientist's base id, or 0, and where they stand (the base's middle until the
        // server has found the spot).
        internal int Base;
        internal Vector3 Spot;
    }

    /// <summary>The client's copy of the research meters, for the faction screen and the scientist marker.</summary>
    internal static class ClientResearch
    {
        private static readonly Dictionary<Faction, ResearchView> views = new Dictionary<Faction, ResearchView>();

        internal static Faction Winner { get; private set; }

        // Set once the race is over, even if the winner has since disbanded.
        internal static string WinnerName { get; private set; }

        /// <summary>The cure being made, if any.</summary>
        internal static CureView Cure { get; private set; }

        /// <summary>The ending, once the race is won.</summary>
        internal static EndingView Ending { get; private set; }

        internal static void Set(List<ResearchView> list, Faction winner, string winnerName, CureView cure, EndingView ending)
        {
            views.Clear();
            foreach (ResearchView view in list)
            {
                if (view.Faction != null)
                {
                    views[view.Faction] = view;
                }
            }

            Winner = winner;
            WinnerName = winnerName;
            Cure = cure;
            Ending = ending;
        }

        internal static ResearchView? Of(Faction faction) => faction != null && views.TryGetValue(faction, out ResearchView view) ? view : (ResearchView?)null;

        internal static void Clear()
        {
            views.Clear();
            Winner = null;
            WinnerName = null;
            Cure = default;
            Ending = default;
        }
    }

    /// <summary>Server to client: every faction's research meter and where its scientist is.</summary>
    [Preserve]
    public class NetPackageCgResearch : NetPackage
    {
        private readonly List<ResearchView> views = new List<ResearchView>();
        private Faction winner;
        private string winnerName;
        private CureView cure;
        private EndingView ending;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageCgResearch Setup(List<ResearchView> _views, Faction _winner, string _winnerName, CureView _cure, EndingView _ending)
        {
            ending = _ending;
            views.Clear();
            views.AddRange(_views);
            winner = _winner;
            winnerName = _winnerName;
            cure = _cure;
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            views.Clear();
            winner = Factions.ByIndex(_reader.ReadByte());
            winnerName = _reader.ReadBoolean() ? _reader.ReadString() : null;
            cure = new CureView { Faction = Factions.ByIndex(_reader.ReadByte()), Base = _reader.ReadInt32(), Night = _reader.ReadBoolean() };
            ending = new EndingView { Kind = (EndingKind)_reader.ReadByte(), Moons = _reader.ReadByte() };
            int count = _reader.ReadByte();
            for (int i = 0; i < count; i++)
            {
                views.Add(new ResearchView
                {
                    Faction = Factions.ByIndex(_reader.ReadByte()),
                    Value = _reader.ReadSingle(),
                    Scientist = _reader.ReadBoolean(),
                    Strain = _reader.ReadBoolean(),
                    Base = _reader.ReadInt32(),
                    Spot = new Vector3(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle()),
                });
            }
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter writer = _writer;
            writer.Write((byte)(winner?.Index ?? 0));
            writer.Write(winnerName != null);
            if (winnerName != null)
            {
                writer.Write(winnerName);
            }

            writer.Write((byte)(cure.Faction?.Index ?? 0));
            writer.Write(cure.Base);
            writer.Write(cure.Night);
            writer.Write((byte)ending.Kind);
            writer.Write(ending.Moons);
            writer.Write((byte)views.Count);
            foreach (ResearchView view in views)
            {
                writer.Write((byte)(view.Faction?.Index ?? 0));
                writer.Write(view.Value);
                writer.Write(view.Scientist);
                writer.Write(view.Strain);
                writer.Write(view.Base);
                writer.Write(view.Spot.x);
                writer.Write(view.Spot.y);
                writer.Write(view.Spot.z);
            }
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (_world != null && !SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
            {
                ClientResearch.Set(views, winner, winnerName, cure, ending);
            }
        }
    }
}
