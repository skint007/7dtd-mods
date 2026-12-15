using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Scripting;
using Random = UnityEngine.Random;

namespace ContestedGround
{
    /// <summary>
    /// Talking to any NPC that isn't a quartermaster: guards, sentries, officers, patrols,
    /// neutral wanderers and prisoners. Pressing talk asks the server (RequestType.Talk), which
    /// checks the NPC will talk, writes what they say from what it knows (<see cref="TalkLines"/>)
    /// and sends it back; the client puts it in the cgTalk dialog (Config/dialogs.xml) and opens
    /// it. Quartermasters reach the same talk from their own dialog ("Heard anything lately?").
    /// </summary>
    internal static class NpcTalk
    {
        internal const string DialogId = "cgTalk";
        // Config/npc.xml entry whose dialog_id is cgTalk. The game's dialog window finds the
        // dialog through the NPC's npcID, which only quartermasters have, so it's lent to the NPC
        // while the window opens.
        internal const string NpcInfoId = "cgTalk";
        // How close the server lets a talk start; the activation reach is about 3.5 m.
        private const float TalkRange = 6f;

        /// <summary>The dialog's statements, in the order the server sends their text.</summary>
        internal static readonly string[] Statements = { "start", "news", "bases", "war", "self", "lore" };

        /// <summary>Client: asks the server what the NPC says, or says in a tooltip why they won't talk.</summary>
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

            Requests.Send(RequestType.Talk, npc.entityId);
        }

        // What the client can tell by itself; the server checks again.
        private static string ClientRefusal(EntityCgNpc npc, EntityPlayerLocal player, LocalPlayerUI ui)
        {
            string name = npc.LocalizedEntityName;
            if (!npc.IsAlive())
            {
                return $"{name} is dead.";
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

            EntityAlive target = npc.GetAttackTarget();
            if (target != null && target.IsAlive())
            {
                return $"{name} is fighting. Talk once it's over.";
            }

            return null;
        }

        /// <summary>
        /// Server: a player asked to talk to an NPC. Sends them what the NPC says and has the
        /// NPC greet them out loud, or returns why the NPC won't talk.
        /// </summary>
        internal static string Handle(EntityPlayer player, int npcId)
        {
            if (!(GameManager.Instance.World.GetEntity(npcId) is EntityCgNpc npc) || Npcs.Gone(npc))
            {
                return "They've gone.";
            }

            string refusal = ServerRefusal(npc, player);
            if (refusal != null)
            {
                return refusal;
            }

            NpcNews.Update();
            string[] texts = TalkLines.For(npc, player);
            NpcVoices.Greet(npc);
            if (player is EntityPlayerLocal)
            {
                Show(npcId, texts);
            }
            else
            {
                SingletonMonoBehaviour<ConnectionManager>.Instance.Clients.ForEntityId(player.entityId)?.SendPackage(NetPackageManager.GetPackage<NetPackageCgTalk>().Setup(npcId, texts));
            }

            return null;
        }

        /// <summary>Server: why the NPC won't talk to the player now, or null if they will.</summary>
        internal static string ServerRefusal(EntityCgNpc npc, EntityPlayer player)
        {
            string name = npc.LocalizedEntityName;
            if (!npc.IsAlive())
            {
                return $"{name} is dead.";
            }

            if (npc.Faction != null && Standing.RankWith(player, npc.Faction) == Rank.Hostile)
            {
                return $"{npc.Faction.Name} won't talk to you.";
            }

            // In a fight: a live target, a hunt or a raid it's still on.
            EntityAlive target = npc.GetAttackTarget();
            if ((target != null && target.IsAlive() && !Npcs.Gone(target)) || NpcSpawner.HuntOf(npc.entityId) >= 0)
            {
                return $"{name} is fighting. Talk once it's over.";
            }

            if (NpcSpawner.IsRaiding(npc.entityId))
            {
                return $"{name} is on a raid and won't stop to talk.";
            }

            if (npc.GetDistanceSq(player) > TalkRange * TalkRange)
            {
                return $"Get closer to {name} to talk.";
            }

            return null;
        }

        /// <summary>Client: the server's words for each statement arrived. Opens the dialog.</summary>
        internal static void Show(int npcId, string[] texts)
        {
            GameManager.Instance.StartCoroutine(Open(npcId, texts));
        }

        // Waits a frame, and for a dialog that's closing (the quartermaster's, whose chat option
        // led here) to finish closing, since opening the window while it's open does nothing.
        private static IEnumerator Open(int npcId, string[] texts)
        {
            yield return null;
            float until = Time.time + 1f;
            EntityPlayerLocal player = GameManager.Instance.World?.GetPrimaryPlayer();
            LocalPlayerUI ui = player?.PlayerUI;
            while (ui != null && ui.windowManager.IsWindowOpen("dialog") && Time.time < until)
            {
                yield return null;
            }

            if (ui == null || player.IsDead() || !(GameManager.Instance.World.GetEntity(npcId) is EntityCgNpc npc) || !npc.IsAlive()
                || !Dialog.DialogList.TryGetValue(DialogId, out Dialog dialog) || (ui.windowManager.IsModalWindowOpen() && ui.windowManager.GetModalWindow().Id != "radial"))
            {
                yield break;
            }

            for (int i = 0; i < Statements.Length && i < texts.Length; i++)
            {
                DialogStatement statement = dialog.GetStatement(Statements[i]);
                if (statement != null)
                {
                    statement.Text = texts[i];
                }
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
    }

    /// <summary>
    /// Admin and testing: prints what an NPC would say to a player if they talked now, with
    /// the reason if they wouldn't, without opening anything or saying a line out loud.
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

            NpcNews.Update();
            string refusal = NpcTalk.ServerRefusal(npc, player);
            CommandUtil.Out($"NPC {id} ({npc.LocalizedEntityName}, {NpcVoices.VoiceOf(npc)}, {NpcVoices.PersonalityOf(npc)}) to {player.EntityName}: {refusal ?? "would talk"}");
            string[] texts = TalkLines.For(npc, player);
            for (int i = 0; i < texts.Length; i++)
            {
                CommandUtil.Out($"  {NpcTalk.Statements[i]}: {texts[i]}");
            }
        }
    }

    /// <summary>Server to client: what an NPC says, one text per <see cref="NpcTalk.Statements"/> entry.</summary>
    [Preserve]
    public class NetPackageCgTalk : NetPackage
    {
        private int npcId;
        private string[] texts = new string[0];

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageCgTalk Setup(int _npcId, string[] _texts)
        {
            npcId = _npcId;
            texts = _texts;
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            npcId = _reader.ReadInt32();
            int count = _reader.ReadByte();
            texts = new string[count];
            for (int i = 0; i < count; i++)
            {
                texts[i] = _reader.ReadString();
            }
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter writer = _writer;
            writer.Write(npcId);
            int count = Mathf.Min(texts.Length, 32);
            writer.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                writer.Write(texts[i] ?? "");
            }
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (_world != null)
            {
                NpcTalk.Show(npcId, texts);
            }
        }
    }
}
