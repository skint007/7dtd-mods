using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// The contract window's client side. Asking a quartermaster for work sends the offers here
    /// (NetPackageCgOffers, or a direct call on a host), and the window opens once the dialog
    /// has closed. A pick goes back to the server as the offer's type and base, and the server
    /// checks it against what it would offer now.
    /// </summary>
    internal static class ContractPicker
    {
        internal const string WindowGroup = "cgContracts";
        // The most offers the server sends: the Bandit quartermaster's five kinds against two
        // bases, and its four story contracts.
        internal const int MaxOffers = 16;
        // Rows the window shows at a time.
        internal const int Rows = 10;

        /// <summary>The offers the server last sent, in its order.</summary>
        internal static readonly List<ContractOffer> Offers = new List<ContractOffer>();

        /// <summary>Goes up with every new list, so an open window redraws its rows at once.</summary>
        internal static int Version;

        private static float openAt = -1f;

        /// <summary>Sends a player the offers and opens their contract window. Server only.</summary>
        internal static void SendTo(EntityPlayer player, List<ContractOffer> offers)
        {
            if (player is EntityPlayerLocal)
            {
                Show(offers);
                return;
            }

            SingletonMonoBehaviour<ConnectionManager>.Instance.Clients.ForEntityId(player.entityId)?.SendPackage(NetPackageManager.GetPackage<NetPackageCgOffers>().Setup(offers));
        }

        internal static void Show(List<ContractOffer> offers)
        {
            Offers.Clear();
            Offers.AddRange(offers);
            Version++;
            // The quartermaster dialog closes on this option; open after it has.
            openAt = Time.time + 0.3f;
        }

        internal static void Update()
        {
            if (openAt < 0f || Time.time < openAt)
            {
                return;
            }

            openAt = -1f;
            EntityPlayerLocal player = GameManager.Instance.World?.GetPrimaryPlayer();
            GUIWindowManager windows = player?.PlayerUI?.windowManager;
            // Opening a modal window closes the others, so a reply that arrives after the player
            // died mustn't take the respawn screen with it.
            if (windows != null && !player.IsDead() && !windows.IsWindowOpen(WindowGroup))
            {
                windows.Open(WindowGroup, true);
            }
        }

        /// <summary>Asks the server for an offer.</summary>
        internal static void Take(ContractOffer offer)
        {
            Requests.Send(RequestType.TakeContract, (int)offer.Type | (offer.Giver?.Index ?? 0) << 8, offer.BaseId);
        }
    }

    /// <summary>
    /// The contract window (Config/XUi_InGame/windows.xml, window cgContractsWindow): the
    /// player's contracts, each with a Drop button, then the work a quartermaster offers for the
    /// slots they have free, each with a Take button, <see cref="ContractPicker.Rows"/> rows a
    /// page. Row bindings are named o0title, o1job and so on.
    /// </summary>
    [Preserve]
    public class XUiC_CgContractsWindow : XUiController
    {
        private static readonly string[] OwnBindings = { "giver", "nooffers", "paging", "page" };
        private float nextRefresh;
        private int shownVersion;
        private int page;

        // One row: a contract the player holds (its slot), or an offer (its index).
        private struct Row
        {
            internal ContractSlot? Held;
            internal int Offer;
        }

        private readonly List<Row> rows = new List<Row>();

        private int Pages => Mathf.Max(1, (rows.Count + ContractPicker.Rows - 1) / ContractPicker.Rows);

        public override void Init()
        {
            base.Init();
            for (int i = 0; i < ContractPicker.Rows; i++)
            {
                int line = i;
                if (GetChildById("btnTake" + i) is XUiC_SimpleButton take)
                {
                    take.OnPressed += (_sender, _button) =>
                    {
                        if (RowAt(line) is Row row && row.Held == null && row.Offer < ContractPicker.Offers.Count)
                        {
                            ContractPicker.Take(ContractPicker.Offers[row.Offer]);
                            xui.playerUI.windowManager.Close(ContractPicker.WindowGroup);
                        }
                    };
                }

                if (GetChildById("btnDrop" + i) is XUiC_SimpleButton drop)
                {
                    drop.OnPressed += (_sender, _button) =>
                    {
                        if (RowAt(line) is Row row && row.Held is ContractSlot slot)
                        {
                            Requests.Send(RequestType.AbandonContract, (int)slot);
                            xui.playerUI.windowManager.Close(ContractPicker.WindowGroup);
                        }
                    };
                }
            }

            if (GetChildById("btnPrev") is XUiC_SimpleButton prev)
            {
                prev.OnPressed += (_sender, _button) => Turn(-1);
            }

            if (GetChildById("btnNext") is XUiC_SimpleButton next)
            {
                next.OnPressed += (_sender, _button) => Turn(1);
            }

            if (GetChildById("btnClose") is XUiC_SimpleButton close)
            {
                close.OnPressed += (_sender, _button) => xui.playerUI.windowManager.Close(ContractPicker.WindowGroup);
            }
        }

        public override void OnOpen()
        {
            // Before the base, which refreshes the bindings: the rows from the last time the
            // window was open belong to other offers.
            page = 0;
            BuildRows();
            base.OnOpen();
            RefreshBindings();
        }

        public override void OnClose()
        {
            base.OnClose();
            // Offers are only good where they were made; the next ask brings new ones.
            ContractPicker.Offers.Clear();
            rows.Clear();
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            // The player faction offering this work disbanded meanwhile.
            if (ContractPicker.Offers.Exists(o => o.Giver != null && !o.Giver.Active))
            {
                xui.playerUI.windowManager.Close(ContractPicker.WindowGroup);
                return;
            }

            if (Time.time >= nextRefresh || shownVersion != ContractPicker.Version)
            {
                nextRefresh = Time.time + 0.5f;
                shownVersion = ContractPicker.Version;
                BuildRows();
                RefreshBindings();
            }
        }

        private void Turn(int by)
        {
            page = Mathf.Clamp(page + by, 0, Pages - 1);
            RefreshBindings();
        }

        // The player's contracts first, then the offers for a slot they have free whose base
        // this game knows.
        private void BuildRows()
        {
            rows.Clear();
            EntityPlayer player = xui?.playerUI?.entityPlayer;
            if (player == null)
            {
                return;
            }

            foreach (ContractSlot slot in Contracts.Slots)
            {
                if (FactionInfo.Contract(player, out _, out _, out _, slot))
                {
                    rows.Add(new Row { Held = slot });
                }
            }

            for (int i = 0; i < ContractPicker.Offers.Count; i++)
            {
                ContractOffer offer = ContractPicker.Offers[i];
                if (Contracts.TypeOf(player, Contracts.SlotOf(offer.Type)) == ContractType.None && (Contracts.IsPoiJob(offer.Type) || FactionInfo.FindBase(offer.BaseId).HasValue))
                {
                    rows.Add(new Row { Offer = i });
                }
            }

            page = Mathf.Clamp(page, 0, Pages - 1);
        }

        private Row? RowAt(int line)
        {
            int index = page * ContractPicker.Rows + line;
            return index < rows.Count ? rows[index] : (Row?)null;
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            bool row = bindingName.Length >= 2 && bindingName[0] == 'o' && char.IsDigit(bindingName[1]);
            EntityPlayer player = xui?.playerUI?.entityPlayer;
            if (player == null)
            {
                // Answer for our bindings before there's a player, or they're left unwired (see
                // XUiC_CgFactionsWindow).
                if (!row && System.Array.IndexOf(OwnBindings, bindingName) < 0)
                {
                    return base.GetBindingValueInternal(ref value, bindingName);
                }

                value = bindingName.EndsWith("visible") || bindingName.EndsWith("take") || bindingName.EndsWith("drop") || bindingName == "nooffers" || bindingName == "paging" ? "false"
                    : bindingName.EndsWith("color") ? "255,255,255,255"
                    : "";
                return true;
            }

            if (row)
            {
                value = RowField(player, RowAt(bindingName[1] - '0'), bindingName.Substring(2));
                return true;
            }

            switch (bindingName)
            {
                case "giver":
                    Faction giver = ContractPicker.Offers.Count > 0 ? ContractPicker.Offers[0].Giver : null;
                    value = giver != null ? $"Work for {FactionInfo.Name(giver)}" : "";
                    return true;
                case "nooffers":
                    value = (rows.Count == 0).ToString();
                    return true;
                case "paging":
                    value = (Pages > 1).ToString();
                    return true;
                case "page":
                    value = $"{page + 1} / {Pages}";
                    return true;
                default:
                    return base.GetBindingValueInternal(ref value, bindingName);
            }
        }

        private static string RowField(EntityPlayer player, Row? at, string field)
        {
            if (field == "visible")
            {
                return at.HasValue.ToString();
            }

            if (!at.HasValue)
            {
                return field == "take" || field == "drop" ? "false" : "";
            }

            Row row = at.Value;
            // An offer from a list that has since been replaced or cleared.
            if (row.Held == null && row.Offer >= ContractPicker.Offers.Count)
            {
                return field == "take" || field == "drop" ? "false" : "";
            }

            if (field == "take")
            {
                return (row.Held == null).ToString();
            }

            if (field == "drop")
            {
                return (row.Held != null).ToString();
            }

            string title, job, reward;
            BaseView? target;
            bool story;
            if (row.Held is ContractSlot slot)
            {
                FactionInfo.Contract(player, out title, out job, out reward, slot);
                target = FactionInfo.FindBase(Contracts.BaseOf(player, slot));
                story = slot == ContractSlot.Story;
                title = (story ? "Your story contract: " : "Your contract: ") + title;
            }
            else
            {
                ContractOffer offer = ContractPicker.Offers[row.Offer];
                target = FactionInfo.FindBase(offer.BaseId);
                if (Contracts.IsPoiJob(offer.Type))
                {
                    Contracts.PoiContractText(offer.Type, offer.Giver, out title, out job, out reward);
                }
                else if (!target.HasValue)
                {
                    return "";
                }
                else
                {
                    FactionInfo.ContractText(offer.Type, offer.Giver, target.Value, player.position, out title, out job, out reward);
                }

                story = Contracts.IsStory(offer.Type);
                if (story)
                {
                    title = "Story: " + title;
                }
            }

            switch (field)
            {
                case "title":
                    return title;
                case "job":
                    return job;
                case "reward":
                    return reward.Length > 0 ? "Reward: " + reward : "";
                case "color":
                    // Story work stands out in gold; the rest in the target's colors.
                    return story ? "255,208,64,255" : FactionInfo.XuiColor(target?.Owner?.Color ?? "A0A0A0");
                default:
                    return "";
            }
        }
    }

    /// <summary>Server to client: the contracts a quartermaster offers the player.</summary>
    [Preserve]
    public class NetPackageCgOffers : NetPackage
    {
        private readonly List<ContractOffer> offers = new List<ContractOffer>();

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageCgOffers Setup(List<ContractOffer> _offers)
        {
            offers.Clear();
            offers.AddRange(_offers);
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            offers.Clear();
            int count = _reader.ReadByte();
            for (int i = 0; i < count; i++)
            {
                offers.Add(new ContractOffer
                {
                    Type = (ContractType)_reader.ReadByte(),
                    BaseId = _reader.ReadInt32(),
                    Giver = Factions.ByIndex(_reader.ReadByte()),
                });
            }
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter writer = _writer;
            int count = Mathf.Min(offers.Count, ContractPicker.MaxOffers);
            writer.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                writer.Write((byte)offers[i].Type);
                writer.Write(offers[i].BaseId);
                writer.Write((byte)(offers[i].Giver?.Index ?? 0));
            }
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (_world != null)
            {
                ContractPicker.Show(offers);
            }
        }
    }
}
