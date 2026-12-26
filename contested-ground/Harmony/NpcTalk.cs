using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// Talking to any NPC that isn't a quartermaster: guards, sentries, officers, patrols,
    /// neutral wanderers and prisoners. Pressing talk asks the server (RequestType.Talk, topic
    /// 0), which checks the NPC will talk, has them greet the player out loud and sends back what
    /// they say first; the client puts it in the cgTalk dialog (Config/dialogs.xml) and opens it.
    /// Each topic the player picks asks the server again (<see cref="DialogActionCgTalk"/>), which
    /// checks again and writes the answer from what it knows (<see cref="TalkLines"/>), so only
    /// what the player hears counts as heard. Quartermasters reach the same talk from their own
    /// dialog ("Heard anything lately?"). The game's dialog window has no place for the NPC's
    /// words, so <see cref="XUiC_CgDialogStatement"/> adds one.
    /// </summary>
    internal static class NpcTalk
    {
        internal const string DialogId = "cgTalk";
        // Config/npc.xml entry whose dialog_id is cgTalk. The game's dialog window finds the
        // dialog through the NPC's npcID, which only quartermasters have, so it's lent to the NPC
        // while the window opens.
        internal const string NpcInfoId = "cgTalk";
        // How close the server lets a talk start (the activation reach is about 3.5 m), and how
        // far a patrol or wanderer may have walked on while the player reads.
        private const float TalkRange = 6f, KeepTalkingRange = 30f, ArmsReach = 3f;
        // Player entity id -> the NPCs they last started talking to, newest last. Topics only go to
        // those: a few, since on a slow link a player can start two talks before either opens.
        private static readonly Dictionary<int, List<int>> talkingTo = new Dictionary<int, List<int>>();
        private const int TalksKept = 3;

        // What a statement shows until the server's answer arrives (Localization cgTalkPending).
        private const string Pending = "...";

        /// <summary>The dialog's statements by topic number: 0 is the greeting. Only cooks are asked about their kitchen (Kitchen.cs).</summary>
        internal static readonly string[] Statements = { "start", "news", "bases", "war", "self", "lore", Kitchen.Topic };

        /// <summary>
        /// The "topic" a quartermaster's own dialog asks for: the server checks they'll talk, the
        /// same as for a talk, and the client then opens their faction dialog.
        /// </summary>
        internal const int FactionBusiness = 255;


        /// <summary>Client: asks the server to talk, or says in a tooltip why the NPC won't.</summary>
        internal static void Talk(EntityCgNpc npc, EntityPlayerLocal player)
        {
            LocalPlayerUI ui = player?.PlayerUI;
            if (ui == null)
            {
                return;
            }

            string refusal = ClientRefusal(npc, player, ui);
            if (refusal != null)
            {
                GameManager.ShowTooltip(player, refusal, string.Empty, "ui_denied");
                return;
            }

            Requests.Send(RequestType.Talk, npc.entityId, 0);
        }

        // What the client can tell by itself; the server checks again.
        private static string ClientRefusal(EntityCgNpc npc, EntityPlayerLocal player, LocalPlayerUI ui)
        {
            string name = npc.LocalizedEntityName;
            if (!npc.IsAlive())
            {
                return $"{name} is dead.";
            }

            if (Downed.IsDowned(npc))
            {
                return $"{name} is down and bleeding.";
            }

            if (npc is EntityCgTurned)
            {
                return $"{name} only snarls.";
            }

            if (!Dialog.DialogList.ContainsKey(DialogId) || NPCInfo.npcInfoList == null || !NPCInfo.npcInfoList.ContainsKey(NpcInfoId))
            {
                Debug.LogWarning($"[ContestedGround] Can't talk to NPC {npc.entityId}: dialog '{DialogId}' or NPC info '{NpcInfoId}' is missing.");
                return $"{name} has nothing to say (Contested Ground's dialog data didn't load).";
            }

            if (ui.windowManager.IsModalWindowOpen() && ui.windowManager.GetModalWindow().Id != "radial")
            {
                return "Close the open window first.";
            }

            if (npc.Faction != null && Standing.RankWith(player, npc.Faction) == Rank.Hostile)
            {
                return $"{npc.Faction.Name} won't talk to you.";
            }

            return Fighting(npc) ? FightingText(npc) : null;
        }

        /// <summary>Whether the NPC has a live target. On a client, the one the server sent.</summary>
        internal static bool Fighting(EntityCgNpc npc)
        {
            EntityAlive target = npc.GetAttackTargetLocal();
            return target != null && target.IsAlive() && !Npcs.Gone(target);
        }

        internal static string FightingText(EntityCgNpc npc) => $"{npc.LocalizedEntityName} is fighting. Talk once it's over.";

        /// <summary>
        /// Server: a player asked an NPC about a topic (0: started talking). Sends them the
        /// answer, or returns why the NPC won't talk when they've only just asked.
        /// </summary>
        internal static string Handle(EntityPlayer player, int npcId, int topic)
        {
            if ((topic < 0 || topic >= Statements.Length) && topic != FactionBusiness)
            {
                return null;
            }

            // A topic only for the NPC the player started talking to; anything else is a client
            // that skipped the start, and gets no answer.
            bool starting = topic == 0 || topic == FactionBusiness;
            if (!starting && (!talkingTo.TryGetValue(player.entityId, out List<int> partners) || !partners.Contains(npcId)))
            {
                return null;
            }

            EntityCgNpc npc = GameManager.Instance.World.GetEntity(npcId) as EntityCgNpc;
            string refusal = npc == null || Npcs.Gone(npc) ? "They've gone." : ServerRefusal(npc, player, starting);
            if (refusal != null)
            {
                // A tooltip doesn't show over an open dialog, so mid-talk the refusal is the answer.
                if (topic > 0 && topic != FactionBusiness)
                {
                    Send(player, npcId, topic, refusal);
                }

                return topic == 0 || topic == FactionBusiness ? refusal : null;
            }

            if (starting)
            {
                // Players who left are forgotten, so a reused entity id starts clean.
                foreach (int gone in talkingTo.Keys.Where(id => !(GameManager.Instance.World.GetEntity(id) is EntityPlayer)).ToList())
                {
                    talkingTo.Remove(gone);
                }

                if (!talkingTo.TryGetValue(player.entityId, out List<int> recent))
                {
                    talkingTo[player.entityId] = recent = new List<int>();
                }

                recent.Remove(npcId);
                recent.Add(npcId);
                if (recent.Count > TalksKept)
                {
                    recent.RemoveAt(0);
                }
            }

            string text;
            if (topic == FactionBusiness)
            {
                text = "";
            }
            else if (topic == 0)
            {
                text = TalkLines.Greeting(npc, player);
                NpcVoices.Greet(npc);
            }
            else
            {
                text = TalkLines.Topic(npc, player, topic);
            }

            Send(player, npcId, topic, text);
            return null;
        }

        /// <summary>Server: whether the player started talking to this NPC lately, so answers may go to them.</summary>
        internal static bool TalkingTo(EntityPlayer player, int npcId) => talkingTo.TryGetValue(player.entityId, out List<int> partners) && partners.Contains(npcId);

        /// <summary>Server: what an NPC says for a statement of the talk the player has open with them.</summary>
        internal static void Answer(EntityPlayer player, int npcId, string statement, string text)
        {
            int topic = System.Array.IndexOf(Statements, statement);
            if (topic > 0)
            {
                Send(player, npcId, topic, text);
            }
        }

        private static void Send(EntityPlayer player, int npcId, int topic, string text)
        {
            if (player is EntityPlayerLocal)
            {
                Show(npcId, topic, text);
            }
            else
            {
                SingletonMonoBehaviour<ConnectionManager>.Instance.Clients.ForEntityId(player.entityId)?.SendPackage(NetPackageManager.GetPackage<NetPackageCgTalk>().Setup(npcId, topic, text));
            }
        }

        /// <summary>
        /// Server: why the NPC won't talk to the player now, or null if they will. Starting a talk
        /// needs the player close with nothing in the way; going on with one only within earshot.
        /// </summary>
        internal static string ServerRefusal(EntityCgNpc npc, EntityPlayer player, bool starting = true)
        {
            string name = npc.LocalizedEntityName;
            if (!npc.IsAlive())
            {
                return $"{name} is dead.";
            }

            if (Downed.IsDowned(npc))
            {
                return $"{name} is down and bleeding.";
            }

            if (npc is EntityCgTurned)
            {
                return $"{name} only snarls.";
            }

            if (!player.IsAlive() || player.IsSpectator)
            {
                return "You can't talk right now.";
            }

            if (npc.Faction != null && Standing.RankWith(player, npc.Faction) == Rank.Hostile)
            {
                return $"{npc.Faction.Name} won't talk to you.";
            }

            // In a fight: a live target, or a hunt it's on.
            if (Fighting(npc) || NpcSpawner.HuntOf(npc.entityId) >= 0)
            {
                return FightingText(npc);
            }

            if (NpcSpawner.IsRaiding(npc.entityId))
            {
                return $"{name} is on a raid and won't stop to talk.";
            }

            if (starting ? npc.GetDistanceSq(player) > TalkRange * TalkRange || !InView(npc, player) : npc.GetDistanceSq(player) > KeepTalkingRange * KeepTalkingRange)
            {
                return starting ? $"Get closer to {name} to talk." : $"{name} has walked off.";
            }

            return null;
        }

        // Whether the player can see the NPC past the blocks: a clear line from the player's eyes
        // to the NPC's head, chest or middle. Within arm's reach it's taken as seen: an NPC
        // standing in a window or doorway has its frame across every line, yet the player's
        // interact ray reached them.
        private static bool InView(EntityCgNpc npc, EntityPlayer player)
        {
            if (npc.GetDistanceSq(player) <= ArmsReach * ArmsReach)
            {
                return true;
            }

            Vector3 from = player.getHeadPosition();
            foreach (Vector3 to in new[] { npc.getHeadPosition(), npc.getChestPosition(), npc.position + Vector3.up * 0.9f })
            {
                Vector3 direction = to - from;
                if (direction.magnitude < 0.5f)
                {
                    return true;
                }

                // Blocks only, as explosions test cover: someone walking past doesn't count.
                Ray ray = new Ray(from, direction);
                if (!Voxel.Raycast(npc.world, ray, direction.magnitude - 0.3f, 65536, 66, 0f))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Client: the server's words for a statement arrived. Topic 0 opens the dialog.</summary>
        internal static void Show(int npcId, int topic, string text)
        {
            if (topic == FactionBusiness)
            {
                EntityPlayerLocal local = GameManager.Instance.World?.GetPrimaryPlayer();
                if (GameManager.Instance.World?.GetEntity(npcId) is EntityCgNpc quartermaster && quartermaster.Role == NpcRole.Quartermaster)
                {
                    Quartermaster.Open(quartermaster, local);
                }

                return;
            }

            if (topic == 0)
            {
                GameManager.Instance.StartCoroutine(Open(npcId, text));
                return;
            }

            // An answer for the dialog that's open with this NPC.
            EntityPlayerLocal player = GameManager.Instance.World?.GetPrimaryPlayer();
            if (player?.PlayerUI?.xui?.Dialog?.Respondent is EntityCgNpc npc && npc.entityId == npcId && Dialog.DialogList.TryGetValue(DialogId, out Dialog dialog))
            {
                SetText(dialog, topic, text);
            }
        }

        private static void SetText(Dialog dialog, int topic, string text)
        {
            DialogStatement statement = dialog.GetStatement(Statements[topic]);
            if (statement != null)
            {
                statement.Text = text;
            }
        }

        // Waits a frame, and for a dialog that's closing (the quartermaster's, whose chat option
        // led here) to finish closing, since opening the window while it's open does nothing.
        private static IEnumerator Open(int npcId, string greeting)
        {
            yield return null;
            float until = Time.time + 1f;
            EntityPlayerLocal player = GameManager.Instance.World?.GetPrimaryPlayer();
            LocalPlayerUI ui = player?.PlayerUI;
            // A second greeting from a double press, with the talk already open: nothing to do.
            if (ui != null && ui.windowManager.IsWindowOpen("dialog") && ui.xui.Dialog.DialogWindowGroup?.CurrentDialog?.ID == DialogId
                && (ui.xui.Dialog.Respondent as EntityCgNpc)?.entityId == npcId)
            {
                yield break;
            }

            while (ui != null && ui.windowManager.IsWindowOpen("dialog") && Time.time < until)
            {
                yield return null;
            }

            if (ui == null || player.IsDead() || !(GameManager.Instance.World.GetEntity(npcId) is EntityCgNpc npc) || !npc.IsAlive()
                || !Dialog.DialogList.TryGetValue(DialogId, out Dialog dialog) || (ui.windowManager.IsModalWindowOpen() && ui.windowManager.GetModalWindow().Id != "radial"))
            {
                yield break;
            }

            // It may have started a fight since the server said yes.
            if (Fighting(npc))
            {
                GameManager.ShowTooltip(player, FightingText(npc), string.Empty, "ui_denied");
                yield break;
            }

            SetText(dialog, 0, greeting);
            for (int i = 1; i < Statements.Length; i++)
            {
                SetText(dialog, i, Pending);
            }

            ui.xui.Dialog.Respondent = npc;
            ui.xui.Dialog.KeepZoomOnClose = false;
            // The window reads the dialog id through the NPC's npcID as it opens.
            string own = npc.npcID;
            npc.npcID = NpcInfoId;
            try
            {
                XUiC_DialogWindowGroup.Open(ui.xui);
            }
            finally
            {
                npc.npcID = own;
            }
        }

        /// <summary>Client: a statement shows "..." until the server's answer for it comes.</summary>
        internal static void Pend(string statement)
        {
            if (Dialog.DialogList.TryGetValue(DialogId, out Dialog dialog))
            {
                DialogStatement found = dialog.GetStatement(statement);
                if (found != null)
                {
                    found.Text = Pending;
                }
            }
        }

        /// <summary>Client: a topic was picked. Shows "..." until the answer comes, and asks for it.</summary>
        internal static void Ask(EntityPlayer player, string topic)
        {
            int index = System.Array.IndexOf(Statements, topic);
            if (index <= 0 || !((player as EntityPlayerLocal)?.PlayerUI?.xui?.Dialog?.Respondent is EntityCgNpc npc) || !Dialog.DialogList.TryGetValue(DialogId, out Dialog dialog))
            {
                return;
            }

            SetText(dialog, index, Pending);
            Requests.Send(RequestType.Talk, npc.entityId, index);
        }
    }

    /// <summary>
    /// A topic in the cgTalk dialog (Config/dialogs.xml), as type="ContestedGround.CgTalk,
    /// ContestedGround" with id = news, bases, war, self, lore or kitchen. Asks the server for the answer.
    /// </summary>
    [Preserve]
    public class DialogActionCgTalk : BaseDialogAction
    {
        public override ActionTypes ActionType => ActionTypes.AddBuff;

        public override void PerformAction(EntityPlayer player) => NpcTalk.Ask(player, ID);

        public override BaseDialogAction Clone()
        {
            DialogActionCgTalk copy = new DialogActionCgTalk();
            CopyValues(copy);
            return copy;
        }
    }

    /// <summary>
    /// Shows what one of our NPCs is saying above the dialog's responses (window
    /// cgDialogStatement in Config/XUi_InGame). The game's dialog window group only has the
    /// response list, since its traders say their part out loud, so nothing showed a statement's
    /// text. Empty and hidden for anyone else's dialog, so traders look as they did. Answers
    /// arrive from the server after the statement opens, so it watches the text each frame. If the
    /// NPC starts fighting, it closes the dialog.
    /// </summary>
    [Preserve]
    public class XUiC_CgDialogStatement : XUiController
    {
        private string shown = "";

        public override void OnOpen()
        {
            base.OnOpen();
            shown = "";
            RefreshBindings();
        }

        public override void Update(float _dt)
        {
            base.Update(_dt);
            EntityCgNpc npc = xui.Dialog?.Respondent as EntityCgNpc;
            // Gone or dead: nobody left to talk to.
            if (npc != null && (Npcs.Gone(npc) || !npc.IsAlive()))
            {
                xui.playerUI.windowManager.Close("dialog");
                return;
            }

            if (npc != null && NpcTalk.Fighting(npc))
            {
                xui.playerUI.windowManager.Close("dialog");
                GameManager.ShowTooltip(xui.playerUI.entityPlayer, NpcTalk.FightingText(npc), string.Empty, "ui_denied");
                return;
            }

            string text = npc != null ? xui.Dialog.DialogWindowGroup?.CurrentDialog?.CurrentStatement?.Text ?? "" : "";
            if (text != shown)
            {
                shown = text;
                RefreshBindings();
            }
        }

        public override bool GetBindingValueInternal(ref string value, string bindingName)
        {
            switch (bindingName)
            {
                case "statement":
                    value = shown;
                    return true;
                case "hasstatement":
                    value = (shown.Length > 0).ToString();
                    return true;
                default:
                    return base.GetBindingValueInternal(ref value, bindingName);
            }
        }
    }

    /// <summary>
    /// Admin and testing: prints what an NPC would say to a player if they talked now, with
    /// the reason if they wouldn't, without opening anything or saying a line out loud. It counts
    /// as heard, like talking does.
    /// </summary>
    [Preserve]
    public class ConsoleCmdCgTalk : ConsoleCmdAbstract
    {
        public override string[] getCommands() => new[] { "cgtalk" };

        public override string getDescription() => "Contested Ground: what an NPC would say to a player who talked to them.";

        public override string getHelp() => "cgtalk <npc id> [player] - the NPC's talk dialog text for you (or the player), and whether they'd talk now";

        public override void Execute(List<string> args, CommandSenderInfo sender)
        {
            if (args.Count < 1 || !int.TryParse(args[0], out int id) || !(GameManager.Instance.World.GetEntity(id) is EntityCgNpc npc) || !FactionServer.Running)
            {
                CommandUtil.Out(getHelp());
                return;
            }

            // Headless tests have no caller: the first player will do.
            EntityPlayer player = CommandUtil.Player(args.Count > 1 ? args[1] : null, sender) ?? GameManager.Instance.World.Players.list.FirstOrDefault();
            if (player == null)
            {
                CommandUtil.Out("No player to talk.");
                return;
            }

            string refusal = NpcTalk.ServerRefusal(npc, player);
            CommandUtil.Out($"NPC {id} ({npc.LocalizedEntityName}, {NpcVoices.VoiceOf(npc)}, {NpcVoices.PersonalityOf(npc)}) to {player.EntityName}: {refusal ?? "would talk"}");
            CommandUtil.Out($"  start: {TalkLines.Greeting(npc, player)}");
            for (int i = 1; i < NpcTalk.Statements.Length; i++)
            {
                CommandUtil.Out($"  {NpcTalk.Statements[i]}: {TalkLines.Topic(npc, player, i)}");
            }
        }
    }

    /// <summary>Server to client: what an NPC says for one statement of the talk dialog.</summary>
    [Preserve]
    public class NetPackageCgTalk : NetPackage
    {
        private int npcId;
        private int topic;
        private string text = "";

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageCgTalk Setup(int _npcId, int _topic, string _text)
        {
            npcId = _npcId;
            topic = _topic;
            text = _text ?? "";
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            npcId = _reader.ReadInt32();
            topic = _reader.ReadByte();
            text = _reader.ReadString();
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter writer = _writer;
            writer.Write(npcId);
            writer.Write((byte)topic);
            writer.Write(text);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (_world != null && ((topic >= 0 && topic < NpcTalk.Statements.Length) || topic == NpcTalk.FactionBusiness))
            {
                NpcTalk.Show(npcId, topic, text);
            }
        }
    }
}
