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
        internal const int MaxOffers = 10;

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

        /// <summary>Asks the server for the offer in a row of the window.</summary>
        internal static void Take(int index)
        {
            if (index < Offers.Count)
            {
                ContractOffer offer = Offers[index];
                Requests.Send(RequestType.TakeContract, (int)offer.Type | (offer.Giver?.Index ?? 0) << 8, offer.BaseId);
            }
        }
    }

    /// <summary>
    /// The contract window (Config/XUi_InGame/windows.xml, window cgContractsWindow): the work a
    /// quartermaster offers, one row each with a Take button, or the player's contract with an
    /// Abandon button. Row bindings are named o0title, o1job and so on.
    /// </summary>
    [Preserve]
    public class XUiC_CgContractsWindow : XUiController
    {
        private static readonly string[] OwnBindings = { "giver", "hascontract", "nooffers", "contracttitle", "contractjob", "contractreward" };
        private float nextRefresh;
        private int shownVersion;

        public override void Init()
        {
            base.Init();
            for (int i = 0; i < ContractPicker.MaxOffers; i++)
            {
                int row = i;
                if (GetChildById("btnTake" + i) is XUiC_SimpleButton take)
                {
                    take.OnPressed += (_sender, _button) =>
                    {
                        ContractPicker.Take(row);
                        xui.playerUI.windowManager.Close(WindowGroup);
                    };
                }
            }

            if (GetChildById("btnAbandon") is XUiC_SimpleButton abandon)
            {
                abandon.OnPressed += (_sender, _button) =>
                {
                    Requests.Send(RequestType.AbandonContract);
                    xui.playerUI.windowManager.Close(WindowGroup);
                };
            }

            if (GetChildById("btnClose") is XUiC_SimpleButton close)
            {
                close.OnPressed += (_sender, _button) => xui.playerUI.windowManager.Close(WindowGroup);
            }
        }

        public override void OnOpen()
        {
            base.OnOpen();
            RefreshBindings();
        }

        public override void OnClose()
        {
            base.OnClose();
            // Offers are only good where they were made; the next ask brings new ones.
            ContractPicker.Offers.Clear();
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
                RefreshBindings();
            }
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

                value = bindingName.EndsWith("visible") || bindingName == "hascontract" || bindingName == "nooffers" ? "false"
                    : bindingName.EndsWith("color") ? "255,255,255,255"
                    : "";
                return true;
            }

            bool hasContract = FactionInfo.Contract(player, out string title, out string job, out string reward);
            if (row)
            {
                value = OfferField(player, bindingName[1] - '0', bindingName.Substring(2), hasContract);
                return true;
            }

            switch (bindingName)
            {
                case "giver":
                    Faction giver = ContractPicker.Offers.Count > 0 ? ContractPicker.Offers[0].Giver : null;
                    value = giver != null ? $"Work for {FactionInfo.Name(giver)}" : "";
                    return true;
                case "hascontract":
                    value = hasContract.ToString();
                    return true;
                case "nooffers":
                    value = (!hasContract && !ContractPicker.Offers.Exists(o => FactionInfo.FindBase(o.BaseId).HasValue)).ToString();
                    return true;
                case "contracttitle":
                    value = title;
                    return true;
                case "contractjob":
                    value = job;
                    return true;
                case "contractreward":
                    value = reward.Length > 0 ? "Reward: " + reward : "";
                    return true;
                default:
                    return base.GetBindingValueInternal(ref value, bindingName);
            }
        }

        private static string OfferField(EntityPlayer player, int index, string field, bool hasContract)
        {
            BaseView? target = !hasContract && index < ContractPicker.Offers.Count ? FactionInfo.FindBase(ContractPicker.Offers[index].BaseId) : null;
            if (field == "visible")
            {
                return target.HasValue.ToString();
            }

            if (!target.HasValue)
            {
                return "";
            }

            ContractOffer offer = ContractPicker.Offers[index];
            FactionInfo.ContractText(offer.Type, offer.Giver, target.Value, player.position, out string title, out string job, out string reward);
            switch (field)
            {
                case "title":
                    return title;
                case "job":
                    return job;
                case "reward":
                    return "Reward: " + reward;
                case "color":
                    return FactionInfo.XuiColor(target.Value.Owner?.Color ?? "A0A0A0");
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
