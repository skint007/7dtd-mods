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
    /// scientist, and a disbanded one's is forgotten. The rules are in <see cref="CureRace"/>, which
    /// this keeps going and copies to clients.
    ///
    /// Winning: an NPC faction no player belongs to wins the moment its meter reaches
    /// <see cref="Goal"/>. A faction with players (members, or a player faction) stops there:
    /// its research is done, and it wins once its players make the cure (Cure.cs) by holding
    /// its scientist's base through the blood moon that sets off. After either no meter moves.
    /// </summary>
    internal static class Research
    {
        internal const float Goal = CureRace.Goal;
        private const float ScientistCheckSeconds = 5f;

        // Where clients were last told each faction's scientist stands, so a spot found once the
        // base loads goes out without waiting for the next change.
        private static readonly Dictionary<Faction, Vector3> sentSpots = new Dictionary<Faction, Vector3>();
        // Players who were dead when the race was won, to be told when they're back.
        private static readonly HashSet<int> toldOnRespawn = new HashSet<int>();
        private static float nextScientistCheck;
        private static bool sendPending;
        private static float nextSend;

        /// <summary>The race on this server. Not begun, and empty, while none is running.</summary>
        internal static CureRace Race { get; private set; } = new CureRace(new GameRaceWorld());

        internal static Faction Winner => Race.Winner;

        internal static string WinnerName => Race.WinnerName;

        internal static bool Over => Race.Over;

        internal static bool HasStrain(Faction faction) => Race.HasStrain(faction);

        internal static bool DeliverStrain(Faction faction) => Race.DeliverStrain(faction);

        internal static bool Finished(Faction faction) => Race.Finished(faction);

        internal static float Get(Faction faction) => Race.Get(faction);

        internal static bool HasScientist(Faction faction) => Race.HasScientist(faction);

        internal static string Blocked(Faction faction) => Race.Blocked(faction);

        internal static float Add(Faction faction, float amount, string reason = null) => Race.Add(faction, amount, reason);

        internal static float AddFromPlayers(Faction faction, float amount, string reason = null) => Race.AddFromPlayers(faction, amount, reason);

        internal static bool GrantScientist(Faction faction) => Race.GrantScientist(faction);

        internal static FactionBase ScientistBase(Faction faction) => Race.ScientistBase(faction);

        internal static void Forget(Faction slot) => Race.Forget(slot);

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

        /// <summary>The race was won while this player was dead: they're told when they're back.</summary>
        internal static void TellOnRespawn(EntityPlayer player) => toldOnRespawn.Add(player.entityId);

        /// <summary>A player spawned: tells them about a win they missed while dead. Server only.</summary>
        internal static void Respawned(EntityPlayer player)
        {
            if (toldOnRespawn.Remove(player.entityId) && Over)
            {
                Standing.Notify(player, $"{WinnerName} has finished the cure research.");
            }
        }

        /// <summary>A new race, for a world starting up. Its save is read into it next.</summary>
        internal static void Start()
        {
            Race = new CureRace(new GameRaceWorld());
            sentSpots.Clear();
            sendPending = false;
        }

        internal static void Stop()
        {
            Start();
            toldOnRespawn.Clear();
        }

        internal static void Update()
        {
            Race.Drip();
            float now = Time.time;
            if (now >= nextScientistCheck)
            {
                nextScientistCheck = now + ScientistCheckSeconds;
                Race.PostScientists();
                CheckSpots();
                Race.CheckFull();
            }

            if (sendPending && now >= nextSend)
            {
                sendPending = false;
                nextSend = now + 1f;
                Broadcast();
            }
        }

        /// <summary>Clients get the race as it is now within a second.</summary>
        internal static void SendLater() => sendPending = true;

        /// <summary>One line per faction, for the admin command.</summary>
        internal static string Report()
        {
            System.Text.StringBuilder text = new System.Text.StringBuilder();
            text.AppendLine($"Race: {(Over ? $"won by {WinnerName} on day {Race.WonDay}" : "on")}. Off-screen research {Race.DripPerDay():0.##} a day; blood moon jump {Race.NpcJump():0.##} plus {Settings.BloodMoonPlayerBonus:0%} of players' work.");
            foreach (Faction faction in Factions.Active)
            {
                FactionBase b = ScientistBase(faction);
                string scientist = !HasScientist(faction) ? "no scientist (locked)" : b != null ? $"scientist at base #{b.Id} (tier {b.Tier})" : "scientist, no base";
                string blocked = Blocked(faction);
                string done = Finished(faction) ? (Race.MustMake(faction) ? ", research done (players make the cure)" : ", research done") : "";
                text.AppendLine($"  {faction.Id}: {Get(faction):0.##}{done}, {scientist}{(HasStrain(faction) ? ", has the strain" : "")}, {Race.FromPlayers(faction):0.##} from players since the blood moon{(blocked != null && !Over ? " - " + blocked : "")}");
            }

            return text.ToString().TrimEnd();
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
