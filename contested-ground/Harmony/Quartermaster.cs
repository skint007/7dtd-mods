using System;
using System.Linq;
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
        /// <summary>
        /// Asks the server whether the quartermaster will talk (it knows whether they're in a
        /// fight; a client only hears of a target when it changes), or says in a tooltip why not.
        /// The dialog opens on the server's answer (<see cref="Open"/>).
        /// </summary>
        internal static void Talk(EntityCgNpc npc, EntityPlayerLocal player)
        {
            LocalPlayerUI ui = player?.PlayerUI;
            if (ui == null)
            {
                Debug.LogWarning($"[ContestedGround] Can't talk to quartermaster {npc.entityId}: the player has no UI.");
                return;
            }

            string refusal = Refusal(npc, player, ui);
            if (refusal != null)
            {
                GameManager.ShowTooltip(player, refusal, string.Empty, "ui_denied");
                return;
            }

            Requests.Send(RequestType.Talk, npc.entityId, NpcTalk.FactionBusiness);
        }

        /// <summary>Client: the server said yes. Opens the dialog unless something changed meanwhile.</summary>
        internal static void Open(EntityCgNpc npc, EntityPlayerLocal player)
        {
            LocalPlayerUI ui = player?.PlayerUI;
            if (ui == null || Refusal(npc, player, ui) != null)
            {
                return;
            }

            ui.xui.Dialog.Respondent = npc;
            ui.xui.Dialog.KeepZoomOnClose = false;
            XUiC_DialogWindowGroup.Open(ui.xui);
        }

        // Why the quartermaster won't talk right now, or null if they will.
        private static string Refusal(EntityCgNpc npc, EntityPlayerLocal player, LocalPlayerUI ui)
        {
            string name = npc.LocalizedEntityName;
            if (!npc.IsAlive())
            {
                return $"{name} is dead.";
            }

            // Missing data only happens if the mod's config didn't load; say so in the log too.
            // Not npc.NPCInfo: it throws for an id that isn't in npc.xml.
            NPCInfo info = !string.IsNullOrEmpty(npc.npcID) && NPCInfo.npcInfoList != null && NPCInfo.npcInfoList.TryGetValue(npc.npcID, out NPCInfo found) ? found : null;
            if (info == null || !Dialog.DialogList.ContainsKey(info.DialogID ?? string.Empty))
            {
                Debug.LogWarning($"[ContestedGround] Quartermaster {npc.entityId} ({EntityClass.list[npc.entityClass].entityClassName}) has no dialog: NPCID '{npc.npcID}', dialog '{info?.DialogID}'.");
                return $"{name} has nothing to say (Contested Ground's dialog data didn't load).";
            }

            if (ui.windowManager.IsModalWindowOpen() && ui.windowManager.GetModalWindow().Id != "radial")
            {
                return "Close the open window first.";
            }

            // One whose base changed hands is on their way out (NpcSpawner), and the base's
            // business is the new owner's. They walk out of it, so go by the nearest base.
            BaseView? here = FactionInfo.Nearest(npc.position);
            if (npc.Faction != null && here.HasValue && here.Value.Owner != npc.Faction)
            {
                // A disbanded player faction's slot name isn't theirs.
                return npc.Faction.Active ? $"{npc.Faction.Name} no longer holds this base. {name} is packing up." : $"{npc.Faction.Name} has disbanded. {name} is packing up.";
            }

            if (npc.Faction != null && Standing.RankWith(player, npc.Faction) == Rank.Hostile)
            {
                return $"{npc.Faction.Name} won't talk to you.";
            }

            return NpcTalk.Fighting(npc) ? NpcTalk.FightingText(npc) : null;
        }
    }

    /// <summary>
    /// The quartermaster's faction options in their dialog (Config/dialogs.xml), as
    /// type="ContestedGround.Cg, ContestedGround" with id = standing, join, leave, contract,
    /// abandon, turnin or chat, plus found in the trader's dialog. Runs on the client: standing
    /// opens the faction screen, found the founding window, chat the talk any NPC has
    /// (NpcTalk.cs), and the rest ask the server.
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
                case "found":
                    // From the trader's dialog, which closes on this option.
                    FoundWindow.OpenSoon();
                    break;
                case "chat":
                    // The dialog closes on this option; the talk dialog opens once the server answers.
                    if ((player as EntityPlayerLocal)?.PlayerUI?.xui?.Dialog?.Respondent is EntityCgNpc npc)
                    {
                        Requests.Send(RequestType.Talk, npc.entityId);
                    }

                    break;
            }
        }

        // Asks the server to take the mutant samples. It counts them in its copy of the
        // player's inventory and has this game take them out (Samples.cs).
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
                GameManager.ShowTooltip(local, "Turn samples in at a faction base.", string.Empty, "ui_denied");
                return;
            }

            if (local.bag.GetItemCount(sample) + local.inventory.GetItemCount(sample) == 0)
            {
                GameManager.ShowTooltip(local, "You don't have any mutant samples.");
                return;
            }

            // To this quartermaster, not whoever holds the base by the time the server hears: the
            // one in the dialog, else the nearest one in reach.
            EntityCgNpc quartermaster = local.PlayerUI?.xui?.Dialog?.Respondent as EntityCgNpc
                ?? local.world.Entities.list.OfType<EntityCgNpc>().Where(n => n.Role == NpcRole.Quartermaster && n.IsAlive() && (n.position - local.position).sqrMagnitude < 25f)
                    .OrderBy(n => (n.position - local.position).sqrMagnitude).FirstOrDefault();
            if (quartermaster == null)
            {
                GameManager.ShowTooltip(local, "Hand samples to a quartermaster.", string.Empty, "ui_denied");
                return;
            }

            Requests.Send(RequestType.TurnIn, quartermaster.entityId);
        }

        public override BaseDialogAction Clone()
        {
            DialogActionCg copy = new DialogActionCg();
            CopyValues(copy);
            return copy;
        }
    }
}
