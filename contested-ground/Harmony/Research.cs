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
    /// scientist, and a disbanded one's is forgotten. The first meter to reach
    /// <see cref="Goal"/> wins the race: <see cref="Winner"/> is saved and <see cref="RaceWon"/>
    /// fires once. After that no meter moves.
    /// </summary>
    internal static class Research
    {
        internal const float Goal = 100f;
        // Off-screen research is added once a game hour.
        private const ulong DripInterval = 1000;
        private const float ScientistCheckSeconds = 5f;

        private static readonly Dictionary<Faction, ResearchState> states = new Dictionary<Faction, ResearchState>();
        private static ulong lastDrip;
        private static float nextScientistCheck;
        private static bool sendPending;
        private static float nextSend;

        /// <summary>The faction that finished the cure research first, or null while the race is on. Saved.</summary>
        internal static Faction Winner { get; private set; }

        /// <summary>The game day the race was won, or 0.</summary>
        internal static int WonDay { get; private set; }

        internal static bool Over => Winner != null;

        /// <summary>
        /// Fires once, on the server, when a faction's meter reaches <see cref="Goal"/>. What
        /// happens next is the cure finale's (issue #108). Not raised again for a winner read
        /// from the save.
        /// </summary>
        internal static event Action<Faction> RaceWon;

        /// <summary>Fires on the server when a faction gets a scientist (<see cref="GrantScientist"/>).</summary>
        internal static event Action<Faction> ScientistGranted;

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
                return $"{Winner.Name} has already finished the cure research.";
            }

            if (!HasScientist(faction))
            {
                return $"{faction.Name} has no scientist to do the research yet.";
            }

            if (FactionServer.IsBroken(faction))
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
                Win(faction);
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
                if (ScientistBase(faction) != null)
                {
                    continue;
                }

                FactionBase best = BestBase(faction);
                int now = best?.Id ?? 0;
                if (now == state.Base)
                {
                    continue;
                }

                bool moved = state.Base != 0 && best != null;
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

        private static void Win(Faction faction)
        {
            Winner = faction;
            WonDay = GameUtils.WorldTimeToDays(GameManager.Instance.World.worldTime);
            Debug.Log($"[ContestedGround] {faction.Name} won the race for the cure on day {WonDay}");
            Standing.Announce($"[{faction.Color}]{faction.Name}[-] has finished the cure research. The race for the cure is over.");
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
            int frequency = GamePrefs.GetInt(EnumGamePrefs.BloodMoonFrequency);
            float jumps = frequency > 0 ? days / frequency * Settings.BloodMoonResearch : 0f;
            return Mathf.Max(0f, Goal - jumps) / days;
        }

        /// <summary>Applies the blood moon jump to every meter. Server only.</summary>
        internal static void BloodMoonEnded()
        {
            foreach (Faction faction in Factions.Active.ToList())
            {
                ResearchState state = StateOf(faction);
                float jump = (faction.PlayerMade ? 0f : Settings.BloodMoonResearch) + state.SinceBloodMoon * Settings.BloodMoonPlayerBonus;
                state.SinceBloodMoon = 0f;
                Add(faction, jump, "blood moon");
            }

            Changed();
        }

        internal static void Start()
        {
            states.Clear();
            Winner = null;
            WonDay = 0;
            lastDrip = GameManager.Instance.World.worldTime;
            sendPending = false;
        }

        internal static void Stop()
        {
            states.Clear();
            Winner = null;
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
            WonDay = 0;
            if (!(root["Research"] is XmlElement section))
            {
                return;
            }

            Faction winner = Factions.ById(section.GetAttribute("winner"));
            Winner = winner != null && winner.Active ? winner : null;
            WonDay = Winner != null ? Int(section, "day") : 0;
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
                    Value = Mathf.Clamp(Float(e, "value"), 0f, Goal),
                    Scientist = !faction.PlayerMade || e.GetAttribute("scientist") == "true",
                    Base = Int(e, "base"),
                    SinceBloodMoon = Float(e, "since"),
                };
            }
        }

        internal static void Write(XmlDocument doc, XmlElement root)
        {
            XmlElement section = doc.CreateElement("Research");
            if (Winner != null)
            {
                section.SetAttribute("winner", Winner.Id);
                section.SetAttribute("day", WonDay.ToString(CultureInfo.InvariantCulture));
            }

            foreach (KeyValuePair<Faction, ResearchState> entry in states.Where(e => e.Key.Active))
            {
                XmlElement e = doc.CreateElement("Faction");
                e.SetAttribute("id", entry.Key.Id);
                e.SetAttribute("value", entry.Value.Value.ToString("0.####", CultureInfo.InvariantCulture));
                if (entry.Key.PlayerMade && entry.Value.Scientist)
                {
                    e.SetAttribute("scientist", "true");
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
            text.AppendLine($"Race: {(Over ? $"won by {Winner.Name} on day {WonDay}" : "on")}. Off-screen research {DripPerDay():0.##} a day; blood moon jump {Settings.BloodMoonResearch:0.#} plus {Settings.BloodMoonPlayerBonus:0%} of players' work.");
            foreach (Faction faction in Factions.Active)
            {
                states.TryGetValue(faction, out ResearchState state);
                FactionBase b = ScientistBase(faction);
                string scientist = !HasScientist(faction) ? "no scientist (locked)" : b != null ? $"scientist at base #{b.Id} (tier {b.Tier})" : "scientist, no base";
                string blocked = Blocked(faction);
                text.AppendLine($"  {faction.Id}: {Get(faction):0.##}, {scientist}, {state?.SinceBloodMoon ?? 0f:0.##} from players since the blood moon{(blocked != null && !Over ? " - " + blocked : "")}");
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

        private static List<ResearchView> Views()
        {
            List<ResearchView> views = new List<ResearchView>();
            foreach (Faction faction in Factions.All)
            {
                FactionBase b = ScientistBase(faction);
                Vector3 spot = Vector3.zero;
                if (b != null && !NpcSpawner.ScientistSpot(b, out spot))
                {
                    spot = b.Center;
                }

                views.Add(new ResearchView { Faction = faction, Value = Get(faction), Scientist = HasScientist(faction), Base = b?.Id ?? 0, Spot = spot });
            }

            return views;
        }

        /// <summary>Sends the meters to every client, and to the host's own copy.</summary>
        internal static void Broadcast()
        {
            List<ResearchView> views = Views();
            if (!GameManager.IsDedicatedServer)
            {
                ClientResearch.Set(views, Winner);
            }

            ConnectionManager connections = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (!connections.IsSinglePlayer)
            {
                connections.SendPackage(NetPackageManager.GetPackage<NetPackageCgResearch>().Setup(views, Winner), _onlyClientsAttachedToAnEntity: true);
            }
        }

        /// <summary>Sends the meters to one client, when its player spawns.</summary>
        internal static void SendTo(ClientInfo client)
        {
            client?.SendPackage(NetPackageManager.GetPackage<NetPackageCgResearch>().Setup(Views(), Winner));
        }
    }

    /// <summary>What a client knows about one faction's research.</summary>
    internal struct ResearchView
    {
        internal Faction Faction;
        internal float Value;
        internal bool Scientist;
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

        internal static void Set(List<ResearchView> list, Faction winner)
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
        }

        internal static ResearchView? Of(Faction faction) => faction != null && views.TryGetValue(faction, out ResearchView view) ? view : (ResearchView?)null;

        internal static void Clear()
        {
            views.Clear();
            Winner = null;
        }
    }

    /// <summary>Server to client: every faction's research meter and where its scientist is.</summary>
    [Preserve]
    public class NetPackageCgResearch : NetPackage
    {
        private readonly List<ResearchView> views = new List<ResearchView>();
        private Faction winner;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageCgResearch Setup(List<ResearchView> _views, Faction _winner)
        {
            views.Clear();
            views.AddRange(_views);
            winner = _winner;
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            views.Clear();
            winner = Factions.ByIndex(_reader.ReadByte());
            int count = _reader.ReadByte();
            for (int i = 0; i < count; i++)
            {
                views.Add(new ResearchView
                {
                    Faction = Factions.ByIndex(_reader.ReadByte()),
                    Value = _reader.ReadSingle(),
                    Scientist = _reader.ReadBoolean(),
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
            writer.Write((byte)views.Count);
            foreach (ResearchView view in views)
            {
                writer.Write((byte)(view.Faction?.Index ?? 0));
                writer.Write(view.Value);
                writer.Write(view.Scientist);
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
                ClientResearch.Set(views, winner);
            }
        }
    }
}
