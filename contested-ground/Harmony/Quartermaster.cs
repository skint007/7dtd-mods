using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// Each base's quartermaster (NpcRole.Quartermaster, placed by NpcSpawner) is who players
    /// talk to about the faction: standing, joining and leaving, contracts, and mutant samples.
    /// Talking opens the cgQuartermaster dialog. Client side.
    /// </summary>
    internal static class Quartermaster
    {
        internal static void Talk(EntityCgNpc npc, EntityPlayerLocal player)
        {
            LocalPlayerUI ui = player?.PlayerUI;
            if (ui == null || !npc.IsAlive() || npc.NPCInfo == null || (ui.windowManager.IsModalWindowOpen() && ui.windowManager.GetModalWindow().Id != "radial"))
            {
                return;
            }

            if (npc.Faction != null && Standing.RankWith(player, npc.Faction) == Rank.Hostile)
            {
                GameManager.ShowTooltip(player, $"{npc.Faction.Name} won't talk to you.", string.Empty, "ui_denied");
                return;
            }

            ui.xui.Dialog.Respondent = npc;
            ui.xui.Dialog.KeepZoomOnClose = false;
            XUiC_DialogWindowGroup.Open(ui.xui);
        }
    }

    /// <summary>
    /// The quartermaster's faction options in their dialog (Config/dialogs.xml), as
    /// type="ContestedGround.Cg, ContestedGround" with id = standing, join, leave, contract,
    /// abandon or turnin. Runs on the client: standing opens the faction screen, the rest ask
    /// the server.
    /// </summary>
    [Preserve]
    public class DialogActionCg : BaseDialogAction
    {
        public override ActionTypes ActionType => ActionTypes.AddBuff;

        public override void PerformAction(EntityPlayer player)
        {
            switch (ID)
            {
                case "standing":
                    // The dialog closes on this option; the faction screen opens after it.
                    FactionInfo.OpenSoon();
                    break;
                case "join":
                    Requests.Send(RequestType.Join);
                    break;
                case "leave":
                    Requests.Send(RequestType.Leave);
                    break;
                case "contract":
                    Requests.Send(RequestType.Contract);
                    break;
                case "abandon":
                    Requests.Send(RequestType.AbandonContract);
                    break;
                case "turnin":
                    TurnIn();
                    break;
            }
        }

        // Takes the mutant samples out of the local player's inventory and reports how many.
        private static void TurnIn()
        {
            EntityPlayerLocal local = GameManager.Instance.World.GetPrimaryPlayer();
            ItemValue sample = ItemClass.GetItem(SpecialZombies.SampleItem);
            if (local == null || sample.IsEmpty())
            {
                return;
            }

            if (ClientTerritory.At(local.position, 30f)?.Owner == null)
            {
                return;
            }

            // The server credits up to 10 at a time, so only hand over that many.
            int count = Mathf.Min(Requests.MaxTurnIn, local.bag.GetItemCount(sample) + local.inventory.GetItemCount(sample));
            if (count == 0)
            {
                GameManager.ShowTooltip(local, "You don't have any mutant samples.");
                return;
            }

            int fromBag = local.bag.DecItem(sample, count);
            local.inventory.DecItem(sample, count - fromBag);
            Requests.Send(RequestType.TurnIn, count);
        }

        public override BaseDialogAction Clone()
        {
            DialogActionCg copy = new DialogActionCg();
            CopyValues(copy);
            return copy;
        }
    }
}
