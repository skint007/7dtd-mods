using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>How a contract step shows its progress in the quest tracker.</summary>
    internal enum StepKind : byte
    {
        // A box that's ticked when the step is done.
        Check,
        // A line with the server's status text on the right, such as "2 left" or "12 s".
        Count,
        // A walk to the contract's waypoint: the client shows the distance, live.
        Goto,
    }

    /// <summary>One objective of a contract as the player sees it.</summary>
    internal struct ContractStep
    {
        internal string Text;
        internal string Status;
        internal StepKind Kind;
        internal bool Done;
    }

    /// <summary>What the icon over a contract's target means.</summary>
    internal enum TargetMark : byte
    {
        None,
        Kill,
        Rescue,
        // Someone to walk home: story contracts' scientists and researchers.
        Escort,
    }

    /// <summary>How a contract ended, for the popup the holder sees.</summary>
    internal enum ContractOutcome : byte
    {
        Completed,
        Failed,
        Dropped,
        CalledOff,
    }

    /// <summary>
    /// Everything a client shows about the player's contract: the journal entry, the tracker's
    /// objectives, the waypoint, and the target to mark. The server builds it
    /// (<see cref="Contracts.ViewOf"/>) and sends it whenever it changes; the client only
    /// draws it (<see cref="ContractJournal"/>).
    /// </summary>
    internal sealed class ContractView
    {
        // Numbers the contracts a player takes, so the client tells a new one from an update.
        internal int Serial;
        // Which of the player's two contracts this is: the journal keeps an entry for each.
        internal ContractSlot Slot;
        internal ContractType Type;
        // The quests.xml class the journal entry uses: its name is the title.
        internal string QuestId;
        internal Faction Giver;
        internal int BaseId;
        internal string Description = "";
        internal string Reward = "";
        internal readonly List<ContractStep> Steps = new List<ContractStep>();
        // Where the waypoint and the map marker point: the target base, or the block a job is about.
        internal Vector3 Waypoint;
        // The officer, prisoner or other person the contract is about, once spawned: -1 before.
        internal int TargetId = -1;
        internal Vector3 TargetPos;
        internal TargetMark Mark;

        /// <summary>The quests.xml class for a contract type: cg_contract_assassinate and so on.</summary>
        internal static string QuestIdOf(ContractType type) => "cg_contract_" + type.ToString().ToLowerInvariant();

        internal void Check(string text, bool done) => Steps.Add(new ContractStep { Text = text, Kind = StepKind.Check, Done = done, Status = "" });

        internal void Count(string text, string status, bool done) => Steps.Add(new ContractStep { Text = text, Kind = StepKind.Count, Done = done, Status = done ? "" : status ?? "" });

        internal void Goto(string text, bool done) => Steps.Add(new ContractStep { Text = text, Kind = StepKind.Goto, Done = done, Status = "" });

        /// <summary>
        /// The parts of the view that change what the client shows, so the server sends only
        /// when one changed. The target's position counts in 2 m steps.
        /// </summary>
        internal string Signature()
        {
            string steps = string.Join("|", Steps.Select(s => $"{s.Kind}:{s.Done}:{s.Text}:{s.Status}"));
            Vector3Int target = Vector3Int.RoundToInt(TargetPos / 2f);
            return $"{Serial};{Slot};{QuestId};{Giver?.Index};{BaseId};{Description};{Reward};{steps};{Vector3Int.RoundToInt(Waypoint)};{TargetId};{target};{Mark}";
        }

        internal void Write(BinaryWriter writer)
        {
            writer.Write(Serial);
            writer.Write((byte)Slot);
            writer.Write((byte)Type);
            writer.Write(QuestId ?? "");
            writer.Write((byte)(Giver?.Index ?? 0));
            writer.Write(BaseId);
            writer.Write(Description ?? "");
            writer.Write(Reward ?? "");
            writer.Write((byte)Steps.Count);
            foreach (ContractStep step in Steps)
            {
                writer.Write((byte)step.Kind);
                writer.Write(step.Done);
                writer.Write(step.Text ?? "");
                writer.Write(step.Status ?? "");
            }

            Write(writer, Waypoint);
            writer.Write(TargetId);
            Write(writer, TargetPos);
            writer.Write((byte)Mark);
        }

        internal static ContractView Read(BinaryReader reader)
        {
            ContractView view = new ContractView
            {
                Serial = reader.ReadInt32(),
                Slot = (ContractSlot)reader.ReadByte(),
                Type = (ContractType)reader.ReadByte(),
                QuestId = reader.ReadString(),
                Giver = Factions.ByIndex(reader.ReadByte()),
                BaseId = reader.ReadInt32(),
                Description = reader.ReadString(),
                Reward = reader.ReadString(),
            };
            int count = reader.ReadByte();
            for (int i = 0; i < count; i++)
            {
                view.Steps.Add(new ContractStep { Kind = (StepKind)reader.ReadByte(), Done = reader.ReadBoolean(), Text = reader.ReadString(), Status = reader.ReadString() });
            }

            view.Waypoint = ReadVector(reader);
            view.TargetId = reader.ReadInt32();
            view.TargetPos = ReadVector(reader);
            view.Mark = (TargetMark)reader.ReadByte();
            return view;
        }

        private static void Write(BinaryWriter writer, Vector3 v)
        {
            writer.Write(v.x);
            writer.Write(v.y);
            writer.Write(v.z);
        }

        private static Vector3 ReadVector(BinaryReader reader) => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
    }

    /// <summary>
    /// The server side of contract tracking: sends each player's <see cref="ContractView"/> for
    /// each of their contract slots when it changes, and the outcome when a contract ends.
    /// Clients never send anything back here; abandoning goes through <see cref="Requests"/>
    /// like before. Server only.
    /// </summary>
    internal static class ContractSync
    {
        // Player entity id and slot -> the serial of their contract, and the signature last sent.
        private static readonly Dictionary<(int, ContractSlot), int> serials = new Dictionary<(int, ContractSlot), int>();
        private static readonly Dictionary<(int, ContractSlot), string> sent = new Dictionary<(int, ContractSlot), string>();
        // Contracts whose next view is one the player just took, so it pops up as started.
        private static readonly HashSet<(int, ContractSlot)> fresh = new HashSet<(int, ContractSlot)>();
        private static int nextSerial;

        internal static void Clear()
        {
            serials.Clear();
            sent.Clear();
            fresh.Clear();
        }

        /// <summary>A player took a contract: it gets a new serial and goes out at once, as new.</summary>
        internal static void Begin(EntityPlayer player, ContractSlot slot)
        {
            (int, ContractSlot) key = (player.entityId, slot);
            serials[key] = ++nextSerial;
            sent.Remove(key);
            fresh.Add(key);
            Refresh(player, slot);
        }

        /// <summary>The serial of a player's contract in a slot, given one the first time it's asked for.</summary>
        internal static int SerialOf(EntityPlayer player, ContractSlot slot)
        {
            (int, ContractSlot) key = (player.entityId, slot);
            if (!serials.TryGetValue(key, out int serial))
            {
                serials[key] = serial = ++nextSerial;
            }

            return serial;
        }

        /// <summary>Sends a player's view of a slot if it changed since the last send.</summary>
        internal static void Refresh(EntityPlayer player, ContractSlot slot)
        {
            ContractView view = Contracts.ViewOf(player, slot);
            if (view == null)
            {
                return;
            }

            (int, ContractSlot) key = (player.entityId, slot);
            string signature = view.Signature();
            if (sent.TryGetValue(key, out string last) && last == signature)
            {
                return;
            }

            sent[key] = signature;
            bool isNew = fresh.Remove(key);
            if (player is EntityPlayerLocal)
            {
                ContractJournal.Apply(view, isNew);
                return;
            }

            Client(player)?.SendPackage(NetPackageManager.GetPackage<NetPackageCgContract>().Setup(view, isNew));
        }

        /// <summary>
        /// Sends a player's views again at the next refresh even if they haven't changed: they
        /// (re)spawned, and a player who rejoined keeps their entity id but not their journal.
        /// </summary>
        internal static void Forget(int entityId)
        {
            foreach (ContractSlot slot in Contracts.Slots)
            {
                sent.Remove((entityId, slot));
            }
        }

        /// <summary>Refreshes every player's views and forgets players who left.</summary>
        internal static void Update(World world)
        {
            foreach (EntityPlayer player in world.Players.list)
            {
                foreach (ContractSlot slot in Contracts.Slots)
                {
                    Refresh(player, slot);
                }
            }

            foreach ((int, ContractSlot) gone in serials.Keys.Concat(sent.Keys).Distinct().Where(key => !(world.GetEntity(key.Item1) is EntityPlayer)).ToList())
            {
                serials.Remove(gone);
                sent.Remove(gone);
                fresh.Remove(gone);
            }
        }

        /// <summary>
        /// Tells a player their contract in a slot ended, and how. Call before it's cleared. With
        /// <paramref name="tell"/> false it only forgets it: the player isn't there to see.
        /// </summary>
        internal static void Ended(EntityPlayer player, ContractSlot slot, ContractType type, ContractOutcome outcome, bool tell = true)
        {
            if (type == ContractType.None)
            {
                return;
            }

            (int, ContractSlot) key = (player.entityId, slot);
            int serial = SerialOf(player, slot);
            // The class the journal shows it under, so a client without the entry can still say how it ended.
            string questId = Contracts.ViewOf(player, slot)?.QuestId ?? ContractView.QuestIdOf(type);
            serials.Remove(key);
            sent.Remove(key);
            fresh.Remove(key);
            if (tell)
            {
                Send(player, serial, outcome, questId);
            }
        }

        /// <summary>
        /// Tells a player back from being away that a contract of theirs ended meanwhile: the
        /// popup only, since their journal never had it this time.
        /// </summary>
        internal static void EndedAway(EntityPlayer player, ContractType type, ContractOutcome outcome)
        {
            // Serial 0 is never a contract's, so the client just shows the popup.
            Send(player, 0, outcome, ContractView.QuestIdOf(type));
        }

        private static void Send(EntityPlayer player, int serial, ContractOutcome outcome, string questId)
        {
            if (player is EntityPlayerLocal)
            {
                ContractJournal.End(serial, outcome, questId);
                return;
            }

            Client(player)?.SendPackage(NetPackageManager.GetPackage<NetPackageCgContract>().Setup(serial, outcome, questId));
        }

        private static ClientInfo Client(EntityPlayer player) => SingletonMonoBehaviour<ConnectionManager>.Instance.Clients.ForEntityId(player.entityId);
    }

    /// <summary>Server to client: the player's contract view, or how their contract ended.</summary>
    [Preserve]
    public class NetPackageCgContract : NetPackage
    {
        private ContractView view;
        private bool isNew;
        private int serial;
        private ContractOutcome outcome;
        private string questId;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageCgContract Setup(ContractView _view, bool _isNew)
        {
            view = _view;
            isNew = _isNew;
            return this;
        }

        internal NetPackageCgContract Setup(int _serial, ContractOutcome _outcome, string _questId)
        {
            view = null;
            serial = _serial;
            outcome = _outcome;
            questId = _questId ?? "";
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            if (_reader.ReadBoolean())
            {
                isNew = _reader.ReadBoolean();
                view = ContractView.Read(_reader);
            }
            else
            {
                view = null;
                serial = _reader.ReadInt32();
                outcome = (ContractOutcome)_reader.ReadByte();
                questId = _reader.ReadString();
            }
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter writer = _writer;
            writer.Write(view != null);
            if (view != null)
            {
                writer.Write(isNew);
                view.Write(writer);
            }
            else
            {
                writer.Write(serial);
                writer.Write((byte)outcome);
                writer.Write(questId ?? "");
            }
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (_world == null || SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
            {
                return;
            }

            if (view != null)
            {
                ContractJournal.Apply(view, isNew);
            }
            else
            {
                ContractJournal.End(serial, outcome, questId);
            }
        }
    }
}
