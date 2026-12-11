using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// Factions players found. Each is one of the spare slots in <see cref="Factions"/>, which
    /// ship with NPC classes, a uniform and a color. A player founds one at a trader for dukes
    /// and becomes its first member. It starts with no base, so like any broken faction it sends
    /// no NPCs until a member claims a fallen base (<see cref="Claims"/>); from then on its bases
    /// get guards, sentries and a quartermaster like everyone's, and others join there. Its
    /// rivals are the Bandits. When its last member leaves, online or not, it disbands: its bases
    /// fall, its contracts end, everyone's standing with it is forgotten, and the slot is free.
    ///
    /// The server keeps the founded slots in ContestedGround.xml and sends them to clients. The
    /// dukes come out of the player's inventory on their own game, as with sample turn-ins, so the
    /// server takes the client's word for the payment. A founding the server refuses keeps what was
    /// paid as credit for the next try rather than handing dukes back, so a modified client can't
    /// make dukes from refused requests.
    /// </summary>
    internal static class PlayerFactions
    {
        internal const int Cost = 25000;
        internal const int MinLevel = 10;
        // A founder starts Honored with their faction.
        internal const int FounderStanding = 60;
        internal const int MaxNameLength = 24;
        internal const string DukesItem = "casinoCoin";
        // cg member none, neutral NPCs, fallen bases.
        private static readonly string[] Reserved = { "none", "neutral", "fallen", "nobody" };

        /// <summary>Player cvar: dukes paid toward a founding the server refused. Server-owned.</summary>
        internal const string CreditCVar = "cgFoundCredit";

        /// <summary>A name as it would be kept: trimmed, single spaces.</summary>
        internal static string Clean(string name) => string.Join(" ", (name ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));

        /// <summary>Why a faction name won't do, or null. Clients and the server check the same.</summary>
        internal static string NameProblem(string name)
        {
            name = Clean(name);
            if (name.Length < 3 || name.Length > MaxNameLength)
            {
                return $"The name needs 3 to {MaxNameLength} characters.";
            }

            // No brackets: chat and the UI read [RRGGBB] as a color.
            if (!name.All(c => char.IsLetterOrDigit(c) || c == ' ' || c == '\'' || c == '-' || c == '.' || c == '&'))
            {
                return "Use letters, numbers, spaces and ' - . & only.";
            }

            // Nor a faction id, a free banner's name, or a word commands give a meaning of its own.
            bool Same(string other) => string.Equals(other, name, StringComparison.OrdinalIgnoreCase);
            if (Reserved.Any(Same) || Factions.All.Any(f => Same(f.Id) || (f.PlayerMade && Same(f.SlotName)) || (f.Active && Same(f.Name))))
            {
                return "There's already a faction by that name.";
            }

            return null;
        }

        /// <summary>
        /// Why this player can't found a faction in this slot under this name, or null. The parts
        /// both sides can check: the server adds being at a trader and the payment.
        /// </summary>
        internal static string Problem(EntityPlayer player, Faction slot, string name)
        {
            if (slot == null || !slot.PlayerMade)
            {
                return "Pick a banner.";
            }

            if (slot.Active)
            {
                return $"{slot.Name} has that banner now. Pick another.";
            }

            Faction member = Standing.MemberOf(player);
            if (member != null)
            {
                return $"Leave {member.Name} first.";
            }

            if (player.Progression != null && player.Progression.Level < MinLevel)
            {
                return $"You need level {MinLevel} to found a faction.";
            }

            return NameProblem(name);
        }

        /// <summary>
        /// Founds a faction for a player who paid <paramref name="paid"/> dukes. Returns the reply
        /// to show them. Server only.
        /// </summary>
        internal static string Found(EntityPlayer player, Faction slot, string name, int paid)
        {
            if (!PlayerStore.Active)
            {
                return "Factions aren't ready yet.";
            }

            PlayerRecord record = PlayerStore.Of(player);
            // Not capped at the cost: payments sent before the reply to an earlier one arrived
            // must not be lost. Leftover credit stays for later.
            int credit = (int)Math.Min(int.MaxValue, (long)record.FoundCredit + Mathf.Clamp(paid, 0, Cost));
            string why = Problem(player, slot, name);
            if (why == null && GameManager.Instance.World.GetTraderAreaAt(World.worldToBlockPos(player.position)) == null)
            {
                why = "Found a faction at a trader.";
            }

            if (why == null && StillOut(slot))
            {
                why = $"The last faction under the {slot.SlotName} is still pulling its people out. Try again in a minute.";
            }

            if (why == null && credit < Cost)
            {
                why = $"Founding a faction costs {Cost:N0} dukes.";
            }

            if (why != null)
            {
                if (credit != record.FoundCredit)
                {
                    record.FoundCredit = credit;
                    PlayerStore.Changed(player);
                    FactionServer.SaveSoon();
                }

                return credit > 0 ? $"{why} The {credit:N0} dukes you paid count toward your next try." : why;
            }

            record.FoundCredit = credit - Cost;
            PlayerStore.Changed(player);
            Start(player, slot, Clean(name));
            return null;
        }

        /// <summary>
        /// Whether NPCs of a slot's last faction are still around: they withdraw unseen after it
        /// disbands, and a new faction in the slot would inherit them. Server only.
        /// </summary>
        internal static bool StillOut(Faction slot) => GameManager.Instance.World.Entities.list.Any(e => e is EntityCgNpc npc && npc.Faction == slot && npc.IsAlive());

        /// <summary>Founds the faction with the player as its first member, without any checks. Server only.</summary>
        internal static void Start(EntityPlayer player, Faction slot, string name)
        {
            slot.Name = name;
            slot.Active = true;
            // Nothing should be left from the slot's last faction, but don't let it carry over.
            foreach (PlayerRecord record in PlayerStore.All)
            {
                Forget(record, slot);
            }

            Standing.SetMember(player, slot);
            Standing.Set(player, slot, FounderStanding);
            FactionServer.Founded(slot);
            Debug.Log($"[ContestedGround] {player.EntityName} founded {name} ({slot.Id})");
            Standing.Announce($"{player.EntityName} founded [{slot.Color}]{name}[-]. They hold no base yet.");
            Standing.Notify(player, $"You founded {name}.");
            Standing.Tell(player, $"You founded {name}. It holds no base yet: hold a fallen base for {Claims.ClaimSeconds:0} seconds to claim it, and its guards and quartermaster come with it. "
                + "Others join at its quartermaster once it has one. When its last member leaves, it disbands.");
        }

        /// <summary>
        /// Ends a player faction: its bases fall, its contracts end, everyone's standing and
        /// donation credit with it is forgotten, and the slot is free. Server only.
        /// </summary>
        internal static void Disband(Faction slot)
        {
            if (!slot.PlayerMade || !slot.Active)
            {
                return;
            }

            string name = slot.Name;
            Territory territory = FactionServer.Territory;
            foreach (FactionBase b in territory?.Bases ?? new List<FactionBase>())
            {
                if (b.Owner == slot)
                {
                    b.Owner = null;
                    b.Strength = 0f;
                }

                if (b.RaidingFaction == slot)
                {
                    b.RaidingFaction = null;
                }
            }

            Contracts.DropGiver(slot);
            foreach (PlayerRecord record in PlayerStore.All)
            {
                Forget(record, slot);
                if (record.Member == slot)
                {
                    record.Member = null;
                }
            }

            // It keeps its name until the slot is founded again, so hunters, quartermasters and
            // windows still about name it rather than the free banner.
            slot.Active = false;
            PlayerStore.Dirty = true;
            foreach (EntityPlayer player in GameManager.Instance.World.Players.list)
            {
                PlayerStore.Push(player);
            }

            FactionServer.Disbanded(slot);
            Debug.Log($"[ContestedGround] {name} ({slot.Id}) disbanded");
            Standing.Announce($"[{slot.Color}]{name}[-] has disbanded. Their bases are open to claim.");
        }

        /// <summary>Disbands a player faction nobody belongs to any more, online or not. Server only.</summary>
        internal static void DisbandIfEmpty(Faction faction)
        {
            if (faction != null && faction.PlayerMade && faction.Active && !PlayerStore.All.Any(r => r.Member == faction))
            {
                Disband(faction);
            }
        }

        // Clears what a record holds for a faction: standing, credit, and which faction its
        // donations count for, so they pay nobody rather than a new faction in the same slot.
        private static void Forget(PlayerRecord record, Faction slot)
        {
            record.Standing.Remove(slot.Id);
            record.Credit.Remove(slot.Id);
            record.Donations.Where(d => d.Faction == slot.Id).ToList().ForEach(d => d.Faction = "");
            record.Taken.Where(d => d.Faction == slot.Id).ToList().ForEach(d => d.Faction = null);
        }

        /// <summary>Reads the founded slots from the save. Slots it doesn't name stay free.</summary>
        internal static void Read(XmlElement root)
        {
            foreach (XmlElement e in root.SelectNodes("Faction"))
            {
                Faction slot = Factions.ById(e.GetAttribute("id"));
                if (slot != null && slot.PlayerMade)
                {
                    slot.Name = e.GetAttribute("name");
                    slot.Active = true;
                }
            }
        }

        internal static void Write(XmlDocument doc, XmlElement root)
        {
            foreach (Faction slot in Factions.Slots.Where(f => f.Active))
            {
                XmlElement e = doc.CreateElement("Faction");
                e.SetAttribute("id", slot.Id);
                e.SetAttribute("name", slot.Name);
                root.AppendChild(e);
            }
        }

        /// <summary>Sends a founding for the local player, or handles it directly on a host.</summary>
        internal static void Send(Faction slot, string name, int paid)
        {
            ConnectionManager connections = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (connections.IsServer)
            {
                EntityPlayer player = GameManager.Instance.World.GetPrimaryPlayer();
                string reply = Found(player, slot, name, paid);
                if (reply != null)
                {
                    Standing.Notify(player, reply);
                }
            }
            else
            {
                // The player's stats (level included) first: vanilla doesn't send them after
                // every level-up, and the server checks the level it has.
                EntityPlayer local = GameManager.Instance.World.GetPrimaryPlayer();
                if (local != null)
                {
                    connections.SendToServer(NetPackageManager.GetPackage<NetPackagePlayerStats>().Setup(local));
                }

                connections.SendToServer(NetPackageManager.GetPackage<NetPackageCgFound>().Setup(slot.Index, name, paid));
            }
        }
    }

    /// <summary>Client to server: found a faction in a slot, with what the client took out of the player's inventory.</summary>
    [Preserve]
    public class NetPackageCgFound : NetPackage
    {
        private int slot;
        private string name;
        private int paid;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

        internal NetPackageCgFound Setup(int _slot, string _name, int _paid)
        {
            slot = _slot;
            name = _name;
            paid = _paid;
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            slot = _reader.ReadByte();
            name = _reader.ReadString();
            paid = _reader.ReadInt32();
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter writer = _writer;
            writer.Write((byte)slot);
            writer.Write(name ?? "");
            writer.Write(paid);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            // Only trust the sender's own player.
            if (_world != null && Sender != null && FactionServer.Running && _world.GetEntity(Sender.entityId) is EntityPlayer player)
            {
                string reply = PlayerFactions.Found(player, Factions.ByIndex(slot), name, paid);
                if (reply != null)
                {
                    Standing.Notify(player, reply);
                }
            }
        }
    }

    /// <summary>Server to client: which player faction slots are founded, and their names.</summary>
    [Preserve]
    public class NetPackageCgFactions : NetPackage
    {
        private readonly List<(int index, bool active, string name)> slots = new List<(int, bool, string)>();

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageCgFactions Setup()
        {
            slots.Clear();
            slots.AddRange(Factions.Slots.Select(f => (f.Index, f.Active, f.Name)));
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            slots.Clear();
            int count = _reader.ReadByte();
            for (int i = 0; i < count; i++)
            {
                slots.Add((_reader.ReadByte(), _reader.ReadBoolean(), _reader.ReadString()));
            }
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter writer = _writer;
            writer.Write((byte)slots.Count);
            foreach ((int index, bool active, string name) in slots)
            {
                writer.Write((byte)index);
                writer.Write(active);
                writer.Write(name);
            }
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (_world == null || SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
            {
                return;
            }

            foreach ((int index, bool active, string name) in slots)
            {
                Faction slot = Factions.ByIndex(index);
                if (slot != null && slot.PlayerMade)
                {
                    slot.Active = active;
                    slot.Name = name;
                }
            }
        }
    }

    /// <summary>
    /// Opens the founding window once the trader's dialog has closed. Client side.
    /// </summary>
    internal static class FoundWindow
    {
        internal const string WindowGroup = "cgFound";

        private static float openAt = -1f;

        internal static void OpenSoon() => openAt = Time.time + 0.3f;

        internal static void Update()
        {
            if (openAt < 0f || Time.time < openAt)
            {
                return;
            }

            openAt = -1f;
            EntityPlayerLocal player = GameManager.Instance.World?.GetPrimaryPlayer();
            GUIWindowManager windows = player?.PlayerUI?.windowManager;
            if (windows != null && !player.IsDead() && !windows.IsWindowOpen(WindowGroup))
            {
                windows.Open(WindowGroup, true);
            }
        }
    }

    /// <summary>
    /// The founding window (Config/XUi_InGame/windows.xml, window cgFoundWindow): a name, a pick
    /// of the player faction slots (s0name and so on, taken ones greyed out), and the price.
    /// Founding takes the dukes here and asks the server, which answers on screen.
    /// </summary>
    [Preserve]
    public class XUiC_CgFoundWindow : XUiController
    {
        private readonly List<Faction> slots = Factions.Slots.ToList();
        private readonly List<XUiC_SimpleButton> pickButtons = new List<XUiC_SimpleButton>();
        private XUiC_TextInput nameInput;
        private int picked = -1;
        private string problem = "";
        private float nextRefresh;

        public override void Init()
        {
            base.Init();
            nameInput = GetChildById("txtName") as XUiC_TextInput;
            for (int i = 0; i < slots.Count; i++)
            {
                int row = i;
                XUiC_SimpleButton pick = GetChildById("btnSlot" + i) as XUiC_SimpleButton;
                pickButtons.Add(pick);
                if (pick != null)
                {
                    pick.OnPressed += (_sender, _button) =>
                    {
                        picked = row;
                        problem = "";
                        Refresh();
                    };
                }
            }

            if (GetChildById("btnFound") is XUiC_SimpleButton found)
            {
                found.OnPressed += (_sender, _button) => Found();
            }

            if (GetChildById("btnClose") is XUiC_SimpleButton close)
            {
                close.OnPressed += (_sender, _button) => xui.playerUI.windowManager.Close(FoundWindow.WindowGroup);
            }
        }

        public override void OnOpen()
        {
            base.OnOpen();
            picked = slots.FindIndex(s => !s.Active);
            problem = "";
            if (nameInput != null)
            {
                nameInput.Text = "";
            }

            Refresh();
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            // Another player may found one meanwhile.
            if (Time.time >= nextRefresh)
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            nextRefresh = Time.time + 1f;
            // Someone else took the picked banner: say so rather than switch to another.
            if (picked >= 0 && slots[picked].Active)
            {
                picked = -1;
                problem = "Someone else took that banner. Pick another.";
            }

            for (int i = 0; i < pickButtons.Count; i++)
            {
                if (pickButtons[i] != null)
                {
                    pickButtons[i].Enabled = !slots[i].Active;
                }
            }

            RefreshBindings();
        }

        private static int Credit(EntityPlayer player) => Mathf.RoundToInt(player.Buffs.GetCustomVar(PlayerFactions.CreditCVar));

        private void Found()
        {
            EntityPlayerLocal player = xui?.playerUI?.entityPlayer;
            if (player == null)
            {
                return;
            }

            string name = PlayerFactions.Clean(nameInput?.Text);
            Faction slot = picked >= 0 ? slots[picked] : null;
            ItemValue dukes = ItemClass.GetItem(PlayerFactions.DukesItem);
            int owed = Mathf.Max(0, PlayerFactions.Cost - Credit(player));
            int have = player.bag.GetItemCount(dukes) + player.inventory.GetItemCount(dukes);
            string why = PlayerFactions.Problem(player, slot, name);
            if (why == null && have < owed)
            {
                why = $"You need {owed:N0} dukes. You have {have:N0}.";
            }

            if (why != null)
            {
                problem = why;
                RefreshBindings();
                return;
            }

            int fromBag = player.bag.DecItem(dukes, owed);
            player.inventory.DecItem(dukes, owed - fromBag);
            PlayerFactions.Send(slot, name, owed);
            xui.playerUI.windowManager.Close(FoundWindow.WindowGroup);
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            EntityPlayer player = xui?.playerUI?.entityPlayer;
            bool row = bindingName.Length >= 3 && bindingName[0] == 's' && char.IsDigit(bindingName[1]);
            if (row)
            {
                int index = bindingName[1] - '0';
                value = SlotField(index < slots.Count ? slots[index] : null, index == picked, bindingName.Substring(2));
                return true;
            }

            switch (bindingName)
            {
                case "intro":
                    int credit = player != null ? Credit(player) : 0;
                    string paid = credit > 0 ? $" (you've paid {credit:N0} already)" : "";
                    value = $"Start a faction of your own. It costs {PlayerFactions.Cost:N0} dukes{paid} and needs level {PlayerFactions.MinLevel}. "
                        + $"It starts with no base: hold a fallen base for {Claims.ClaimSeconds:0} seconds to claim one, and guards and a quartermaster in your uniform come with it. "
                        + "Others join at your quartermaster. Its rivals are the Bandits. When the last member leaves, it disbands.";
                    return true;
                case "problem":
                    value = problem;
                    return true;
                default:
                    return base.GetBindingValueInternal(ref value, bindingName);
            }
        }

        private static string SlotField(Faction slot, bool isPicked, string field)
        {
            if (field == "visible")
            {
                return (slot != null).ToString();
            }

            if (slot == null)
            {
                return field.EndsWith("color") || field == "back" ? "255,255,255,255" : "";
            }

            switch (field)
            {
                case "color":
                    return FactionInfo.XuiColor(slot.Color);
                case "back":
                    return isPicked ? "72,72,72,255" : "36,36,36,255";
                case "name":
                    return $"{FactionInfo.Colored(slot.SlotName, slot.Color)}, {NpcLooks.Uniform(slot)} uniform";
                case "state":
                    return slot.Active ? $"Taken by {slot.Name}" : isPicked ? "Picked" : "Free";
                default:
                    return "";
            }
        }
    }
}
