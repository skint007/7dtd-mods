using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// How far a player has got in the story. Saved as the number, so later steps go in the
    /// gaps without renumbering: story contracts (#104) after MetScientist, the cure (#108)
    /// after those.
    /// </summary>
    internal enum StoryStep
    {
        // Hasn't heard the broadcast yet.
        None = 0,
        // Heard the lab's broadcast: Act 1 is on.
        Broadcast = 10,
        // Joined a faction or reached Friendly with one, and its scientist asked for them
        // (PlayerRecord.StoryFaction). Act 1 is over.
        Summoned = 20,
        // Talked to that scientist.
        MetScientist = 30,
    }

    /// <summary>
    /// Each player's way through the story, kept on the server in their PlayerRecord
    /// (<see cref="PlayerRecord.Story"/>, <see cref="PlayerRecord.StoryFaction"/>) and copied to
    /// their cvars for the client. Server (or host) only, apart from the client classes below.
    ///
    /// Act 1: a few minutes after a player first spawns, the lab's broadcast reaches them once
    /// (a message, and a note in their pack). It ends when they join a faction or reach
    /// Friendly with one: that faction's scientist asks for them, and their map marks the
    /// scientist until they've talked.
    /// </summary>
    internal static class Story
    {
        internal const string StepCVar = "cgStoryStep";
        internal const string FactionCVar = "cgStoryFaction";
        internal const string NoteItem = "cgLabBroadcast";

        private const float UpdateSeconds = 1f;
        // How close a player must be to the scientist they say they talked to.
        internal const float TalkRange = 8f;

        // Seconds each player has been online without the broadcast, added up over reconnects.
        // Not saved: after a server restart the count starts again.
        private static readonly Dictionary<PlayerRecord, float> online = new Dictionary<PlayerRecord, float>();
        private static float nextUpdate;
        private static float lastUpdate;
        // Remote players who've finished spawning (vanilla's PlayerSpawnedInWorld), so time on the
        // loading screen doesn't count and the broadcast's message isn't lost there.
        private static readonly HashSet<int> inWorld = new HashSet<int>();

        /// <summary>A player finished spawning. Server only.</summary>
        internal static void Spawned(EntityPlayer player)
        {
            inWorld.Add(player.entityId);
            Research.Respawned(player);
        }

        /// <summary>
        /// Whether a player has finished spawning, so messages reach them. The host's own player
        /// and test stand-ins have no client and no loading screen here.
        /// </summary>
        internal static bool InWorld(EntityPlayer player) => inWorld.Contains(player.entityId) || Samples.ClientOf(player) == null;

        /// <summary>
        /// Fires on the server when a player reaches a story step, with the faction it's about
        /// (the summoning faction for <see cref="StoryStep.Summoned"/> and later), or null.
        /// </summary>
        internal static event Action<EntityPlayer, StoryStep, Faction> StepReached;

        internal static StoryStep StepOf(EntityPlayer player) => PlayerStore.Active ? PlayerStore.Of(player).Story : (StoryStep)Mathf.RoundToInt(player.Buffs.GetCustomVar(StepCVar));

        /// <summary>The faction whose scientist asked for the player, or null before Act 1 ends.</summary>
        internal static Faction SummonedBy(EntityPlayer player) => PlayerStore.Active
            ? PlayerStore.Of(player).StoryFaction
            : Factions.ByIndex(Mathf.RoundToInt(player.Buffs.GetCustomVar(FactionCVar)));

        /// <summary>
        /// Moves a player to a story step, with the faction it's about (null keeps theirs),
        /// saves it, and raises <see cref="StepReached"/>. Server only.
        /// </summary>
        internal static void Advance(EntityPlayer player, StoryStep step, Faction faction = null)
        {
            if (!PlayerStore.Active)
            {
                return;
            }

            PlayerRecord record = PlayerStore.Of(player);
            record.Story = step;
            if (faction != null)
            {
                record.StoryFaction = faction;
            }

            PlayerStore.Changed(player);
            Debug.Log($"[ContestedGround] {player.EntityName} reached story step {step}{(record.StoryFaction != null ? " with " + record.StoryFaction.Name : "")}");
            try
            {
                StepReached?.Invoke(player, step, record.StoryFaction);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[ContestedGround] A story step handler failed: {ex}");
            }
        }

        /// <summary>
        /// A player faction disbanded: players its scientist had asked for go back to Act 1, so
        /// their next faction asks for them. Server only.
        /// </summary>
        internal static void Forget(Faction slot)
        {
            foreach (PlayerRecord record in PlayerStore.All.Where(r => r.StoryFaction == slot))
            {
                record.StoryFaction = null;
                if (record.Story >= StoryStep.Summoned)
                {
                    record.Story = StoryStep.Broadcast;
                }

                PlayerStore.Dirty = true;
            }

            foreach (EntityPlayer player in GameManager.Instance.World.Players.list)
            {
                PlayerStore.Push(player);
            }
        }

        internal static void Stop()
        {
            online.Clear();
            inWorld.Clear();
            lastUpdate = 0f;
        }

        internal static void Update()
        {
            float now = Time.time;
            if (now < nextUpdate || !PlayerStore.Active)
            {
                return;
            }

            nextUpdate = now + UpdateSeconds;
            // A gap after a pause or load counts as one tick, not as time played.
            float elapsed = lastUpdate > 0f ? Mathf.Min(now - lastUpdate, UpdateSeconds * 5f) : 0f;
            lastUpdate = now;
            List<EntityPlayer> players = GameManager.Instance.World.Players.list;
            inWorld.RemoveWhere(id => !players.Any(p => p.entityId == id));

            foreach (EntityPlayer player in players.ToList())
            {
                // Nothing reaches a player on the loading or death screen: vanilla clears the
                // messages.
                if (!InWorld(player) || !player.IsAlive())
                {
                    continue;
                }

                PlayerRecord record = PlayerStore.Of(player);
                switch (record.Story)
                {
                    case StoryStep.None:
                        online.TryGetValue(record, out float played);
                        online[record] = played += elapsed;
                        if (played >= Settings.BroadcastMinutes * 60f && player.IsAlive())
                        {
                            online.Remove(record);
                            Broadcast(player);
                        }

                        break;
                    case StoryStep.Broadcast:
                        if (ActOneFaction(player, record) is Faction faction)
                        {
                            Summon(player, faction);
                        }

                        break;
                    case StoryStep.Summoned:
                        // Joining another faction before seeing the first one's scientist, or the
                        // first one having nowhere to keep theirs, or turning on the player,
                        // while another Friendly faction's scientist can see them: that one asks
                        // instead.
                        Faction better = ActOneFaction(player, record);
                        bool stuck = Research.ScientistBase(record.StoryFaction) == null || Factions.RankOf(record.StandingWith(record.StoryFaction)) == Rank.Hostile;
                        if (better != null && better != record.StoryFaction && (record.Member == better || (record.Member == null && stuck && Research.ScientistBase(better) != null)))
                        {
                            Summon(player, better);
                        }

                        break;
                }
            }
        }

        // The faction that ends Act 1 for the player: the one they joined, else the one they're
        // on best terms with at Friendly or better, preferring one whose scientist has a base to
        // work at. Null while there's none.
        private static Faction ActOneFaction(EntityPlayer player, PlayerRecord record)
        {
            if (record.Member != null && record.Member.Active)
            {
                return record.Member;
            }

            return Factions.Active.Where(f => Factions.RankOf(record.StandingWith(f)) >= Rank.Friendly)
                .OrderByDescending(f => Research.ScientistBase(f) != null).ThenByDescending(f => record.StandingWith(f)).ThenBy(f => f.Index).FirstOrDefault();
        }

        /// <summary>The lab's broadcast reaches the player: a message and a note in their pack. Server only.</summary>
        internal static void Broadcast(EntityPlayer player)
        {
            Advance(player, StoryStep.Broadcast);
            Standing.Notify(player, "Your radio crackles: a broadcast from the lab. A Lab Broadcast note is in your pack.");
            Standing.Tell(player, "[c0e0ff]Radio:[-] \"...if anyone can hear this, this is the lab. What's in the air is ours. We made it, and we can unmake it: "
                + "a cure can be made. The research team got out, and every faction out there took one of us in, or our data. "
                + "Whoever puts the pieces together first decides what the cure is for. Help them. Bring them samples from the changed ones, "
                + "the big ones that come with the red sky. And hurry. Nobody else is waiting.\"");
            Standing.Tell(player, "Get on with a faction, Friendly or as a member, and its scientist will ask for you. Every base's quartermaster has contracts "
                + "against its rivals that earn standing, and takes the specials' mutant samples for standing too. The faction screen (Factions tab) shows where you stand.");
            Give(player, NoteItem, 1);
        }

        // The scientist of the faction that ended Act 1 for the player asks for them.
        private static void Summon(EntityPlayer player, Faction faction)
        {
            Advance(player, StoryStep.Summoned, faction);
            string who = ScientistName(faction);
            FactionBase b = Research.ScientistBase(faction);
            if (b != null)
            {
                Standing.Notify(player, $"{Story.Possessive(faction.Name)} scientist wants to see you. They're marked on your map.");
                Standing.Tell(player, $"{who}, {Story.Possessive(faction.Name)} scientist, has heard about you and wants to see you at their tier {b.Tier} base, #{b.Id}. They're marked on your map and compass.");
            }
            else if (Research.HasScientist(faction))
            {
                Standing.Notify(player, $"{Story.Possessive(faction.Name)} scientist wants to see you.");
                Standing.Tell(player, $"{who}, {Story.Possessive(faction.Name)} scientist, wants to see you, but {faction.Name} holds no base to keep them in. They'll be marked on your map once it takes one.");
            }
            else
            {
                Standing.Notify(player, $"{faction.Name} has no scientist yet.");
                Standing.Tell(player, $"{faction.Name} has no scientist, so its research can't start. One has to be brought in from a rival base first: "
                    + "once it holds a base, its quartermaster has the story contract for it.");
            }
        }

        /// <summary>
        /// A player says they talked to a scientist. If it's the one who asked for them and
        /// they're standing by them, that step is done. Server only.
        /// </summary>
        internal static void Met(EntityPlayer player, int npcId)
        {
            if (!(GameManager.Instance.World.GetEntity(npcId) is EntityCgNpc npc) || npc.Role != NpcRole.Scientist || !npc.IsAlive()
                || (npc.position - player.position).sqrMagnitude > TalkRange * TalkRange)
            {
                return;
            }

            // Not one on their way out of a base the scientist has moved from.
            FactionBase home = Research.ScientistBase(npc.Faction);
            if (home == null || NpcSpawner.GuardedBy(npc.entityId) != home || NpcSpawner.IsLeaving(npc.entityId))
            {
                return;
            }

            PlayerRecord record = PlayerStore.Of(player);
            // The dialog refuses a Hostile player, so the server does too.
            if (record.Story != StoryStep.Summoned || record.StoryFaction != npc.Faction || Standing.RankWith(player, npc.Faction) == Rank.Hostile)
            {
                return;
            }

            Advance(player, StoryStep.MetScientist);
            Standing.Tell(player, $"{ScientistName(npc.Faction)}: \"Samples first. Bring the specials' samples to any of our quartermasters, blood moon ones most of all. "
                + "Every one moves the work along, and the other factions are racing us. And ask our quartermaster for story work: "
                + "there are people of ours held out there, and rivals whose labs could do with a visit.\"");
        }

        /// <summary>"The Duke's", "Free Traders'".</summary>
        internal static string Possessive(string name) => name == null ? "" : name.EndsWith("s") ? name + "'" : name + "'s";

        /// <summary>A faction's scientist, by name where they have one.</summary>
        internal static string ScientistName(Faction faction) => faction?.Id switch
        {
            "whiteriver" => "Dr. Amara Okafor",
            "duke" => "Dr. Victor Lang",
            "traders" => "Dr. Priya Raman",
            "bandits" => "\"Doc\" Silas Grey",
            _ => $"{Possessive(faction?.Name)} scientist",
        };

        /// <summary>
        /// Takes items out of a player's toolbelt and pack: through their own game for a remote
        /// player, which keeps its inventory and answers with how many it took (-1 here: wait for
        /// it), directly for the host's own player (or a stand-in), returning how many. Server only.
        /// </summary>
        internal static int Take(EntityPlayer player, string item, int count, StoryOp op = StoryOp.TakeItem)
        {
            ItemValue value = ItemClass.GetItem(item);
            if (value.IsEmpty() || count <= 0)
            {
                return 0;
            }

            ClientInfo client = Samples.ClientOf(player);
            if (client != null)
            {
                // Their game answers with how many it took (StoryRequest.ItemRemoved, or TollTaken).
                client.SendPackage(NetPackageManager.GetPackage<NetPackageCgStoryToClient>().Setup(op, count, item));
                return -1;
            }

            // A toll is taken whole or not at all, as the player's own game does it.
            if (op == StoryOp.TakeToll && player.bag.GetItemCount(value) + player.inventory.GetItemCount(value) < count)
            {
                return 0;
            }

            int fromPack = player.bag.DecItem(value, count);
            return fromPack < count ? fromPack + player.inventory.DecItem(value, count - fromPack) : fromPack;
        }

        /// <summary>
        /// Puts items in a player's pack: through their own game for a remote player, directly
        /// for the host's own player (or a stand-in with no client). Server only.
        /// </summary>
        internal static void Give(EntityPlayer player, string item, int count)
        {
            ItemValue value = ItemClass.GetItem(item);
            if (value.IsEmpty())
            {
                Debug.LogWarning($"[ContestedGround] No item {item} to give.");
                return;
            }

            ClientInfo client = Samples.ClientOf(player);
            if (client != null)
            {
                client.SendPackage(NetPackageManager.GetPackage<NetPackageCgStoryToClient>().Setup(StoryOp.Give, count, item));
                return;
            }

            ClientStory.AddToPack(player, new ItemStack(value, count));
        }
    }

    /// <summary>
    /// Talking to a scientist, on the player's own game: who they are, why their faction wants
    /// the cure, and what they need (Config/dialogs.xml, cgScientist_*). Opening the dialog tells
    /// the server, which counts it for the story.
    /// </summary>
    internal static class Scientist
    {
        internal static void Talk(EntityCgNpc npc, EntityPlayerLocal player)
        {
            LocalPlayerUI ui = player?.PlayerUI;
            if (ui == null)
            {
                return;
            }

            string refusal = Refusal(npc, player, ui);
            if (refusal != null)
            {
                GameManager.ShowTooltip(player, refusal, string.Empty, "ui_denied");
                return;
            }

            ui.xui.Dialog.Respondent = npc;
            ui.xui.Dialog.KeepZoomOnClose = false;
            XUiC_DialogWindowGroup.Open(ui.xui);
            StoryRequests.Send(StoryRequest.Met, npc.entityId);
        }

        private static string Refusal(EntityCgNpc npc, EntityPlayerLocal player, LocalPlayerUI ui)
        {
            string name = npc.LocalizedEntityName;
            if (!npc.IsAlive())
            {
                return $"{name} is dead.";
            }

            NPCInfo info = !string.IsNullOrEmpty(npc.npcID) && NPCInfo.npcInfoList != null && NPCInfo.npcInfoList.TryGetValue(npc.npcID, out NPCInfo found) ? found : null;
            if (info == null || !Dialog.DialogList.ContainsKey(info.DialogID ?? string.Empty))
            {
                Debug.LogWarning($"[ContestedGround] Scientist {npc.entityId} has no dialog: NPCID '{npc.npcID}', dialog '{info?.DialogID}'.");
                return $"{name} has nothing to say (Contested Ground's dialog data didn't load).";
            }

            if (ui.windowManager.IsModalWindowOpen() && ui.windowManager.GetModalWindow().Id != "radial")
            {
                return "Close the open window first.";
            }

            BaseView? here = FactionInfo.Nearest(npc.position);
            if (npc.Faction != null && here.HasValue && here.Value.Owner != npc.Faction)
            {
                return $"{name} is packing up to move to another {npc.Faction.Name} base.";
            }

            if (npc.Faction != null && Standing.RankWith(player, npc.Faction) == Rank.Hostile)
            {
                return $"{name} won't talk to you.";
            }

            return null;
        }

        /// <summary>The research line a scientist gives: how far along their faction is.</summary>
        internal static string Progress(Faction faction)
        {
            ResearchView? view = ClientResearch.Of(faction);
            if (ClientResearch.WinnerName != null)
            {
                return ClientResearch.Winner == faction ? "We've done it: the research is finished." : $"{ClientResearch.WinnerName} finished the research first. We were too slow.";
            }

            if (view == null)
            {
                return "No word on the research yet.";
            }

            if (!view.Value.Scientist)
            {
                return $"{faction.Name} has no scientist, so the research hasn't started.";
            }

            string frozen = FactionInfo.Broken(faction) ? " Everything's on hold until we hold a base again." : "";
            ResearchView? best = Factions.Active.Where(f => f != faction).Select(ClientResearch.Of).Where(v => v.HasValue && v.Value.Scientist).OrderByDescending(v => v.Value.Value).FirstOrDefault();
            // Rounded down, as the faction screen does: nobody reads 100% before someone has won.
            string race = best.HasValue ? $" {best.Value.Faction.Name} is at {Mathf.FloorToInt(best.Value.Value)}%." : "";
            return $"The cure research is {Mathf.FloorToInt(view.Value.Value)}% done.{race}{frozen}";
        }
    }

    /// <summary>
    /// The scientist's dialog options (Config/dialogs.xml), as type="ContestedGround.CgStory,
    /// ContestedGround": "research" closes the dialog and says how far the faction's research
    /// has got; "cure" asks the server to make the cure (Cure.cs). Client side.
    /// </summary>
    [Preserve]
    public class DialogActionCgStory : BaseDialogAction
    {
        public override ActionTypes ActionType => ActionTypes.AddBuff;

        public override void PerformAction(EntityPlayer player)
        {
            if (!(player is EntityPlayerLocal local) || !(local.PlayerUI?.xui?.Dialog?.Respondent is EntityCgNpc npc))
            {
                return;
            }

            switch (ID)
            {
                case "research":
                    ClientStory.TipSoon(Scientist.Progress(npc.Faction));
                    break;
                case "cure":
                    StoryRequests.Send(StoryRequest.MakeCure, npc.entityId);
                    break;
                case "vote_free":
                    StoryRequests.Send(StoryRequest.Vote, (int)EndingKind.Free);
                    break;
                case "vote_rule":
                    StoryRequests.Send(StoryRequest.Vote, (int)EndingKind.Rule);
                    break;
                case "vote_markets":
                    StoryRequests.Send(StoryRequest.Vote, (int)EndingKind.Markets);
                    break;
                case "toll":
                    StoryRequests.Send(StoryRequest.PayToll, npc.entityId);
                    break;
                case "refuse":
                    StoryRequests.Send(StoryRequest.RefuseToll, npc.entityId);
                    break;
            }
        }

        public override BaseDialogAction Clone()
        {
            DialogActionCgStory copy = new DialogActionCgStory();
            CopyValues(copy);
            return copy;
        }
    }

    /// <summary>
    /// Shows a scientist's dialog option only when it applies, as type="ContestedGround.CgStory,
    /// ContestedGround" with requirementtype="Hide": "cure" while the player's own faction's
    /// research is finished, it has the strain and nobody is making the cure. From the copy of
    /// the research the server sent; the server checks again. Client side.
    /// </summary>
    [Preserve]
    public class DialogRequirementCgStory : BaseDialogRequirement
    {
        public override bool CheckRequirement(EntityPlayer player, EntityNPC talkingTo)
        {
            if (!(talkingTo is EntityCgNpc npc) || npc.Faction == null)
            {
                return false;
            }

            // A checkpoint's guard, to a player the server says owes the toll (Ending.cs).
            if (ID == "toll")
            {
                Vector2 post = new Vector2(player.Buffs.GetCustomVar(Ending.TollXCVar), player.Buffs.GetCustomVar(Ending.TollZCVar));
                return player.Buffs.GetCustomVar(Ending.TollDueCVar) > 0f && Standing.MemberOf(player) != npc.Faction
                    && (new Vector2(npc.position.x, npc.position.z) - post).magnitude < 8f;
            }

            if (Standing.MemberOf(player) != npc.Faction)
            {
                return false;
            }

            switch (ID)
            {
                case "vote":
                    return ClientResearch.Winner == npc.Faction && ClientResearch.Ending.Kind == EndingKind.Vote;
                case "cure":
                    ResearchView? view = ClientResearch.Of(npc.Faction);
                    return ClientResearch.WinnerName == null && ClientResearch.Cure.Faction == null && view.HasValue
                        && view.Value.Value >= Research.Goal && view.Value.Strain;
                default:
                    return false;
            }
        }

        public override BaseDialogRequirement Clone()
        {
            DialogRequirementCgStory copy = new DialogRequirementCgStory { ID = ID, Value = Value, Tag = Tag, Owner = Owner, RequirementVisibilityType = RequirementVisibilityType };
            return copy;
        }
    }

    /// <summary>The story on the player's own game: tooltips after dialogs, the scientist marker, and server orders.</summary>
    internal static class ClientStory
    {
        private static string tip;
        private static float tipAt = -1f;
        private static NavObject marker;
        private static Faction markedFaction;
        private static Vector3 markedSpot;
        private static float nextMarkerCheck;

        /// <summary>Shows a tooltip once the dialog has closed: the game hides them while it's open.</summary>
        internal static void TipSoon(string text)
        {
            tip = text;
            tipAt = Time.time + 0.4f;
        }

        internal static void Update()
        {
            float now = Time.time;
            EntityPlayerLocal player = GameManager.Instance.World?.GetPrimaryPlayer();
            if (tipAt >= 0f && now >= tipAt)
            {
                tipAt = -1f;
                if (player != null)
                {
                    GameManager.ShowTooltip(player, tip);
                }
            }

            if (now >= nextMarkerCheck)
            {
                nextMarkerCheck = now + 1f;
                UpdateMarker(player);
            }
        }

        // Marks the scientist who asked for the player, until they've talked. The step is in
        // the player's cvars, which the server keeps up to date, so this just watches them.
        private static void UpdateMarker(EntityPlayerLocal player)
        {
            NavObjectManager manager = NavObjectManager.Instance;
            if (player == null || manager == null)
            {
                return;
            }

            Faction faction = Story.StepOf(player) == StoryStep.Summoned ? Story.SummonedBy(player) : null;
            ResearchView? view = ClientResearch.Of(faction);
            bool show = view.HasValue && view.Value.Scientist && view.Value.Base != 0;
            Vector3 spot = show ? view.Value.Spot : Vector3.zero;
            if (show == (marker != null) && faction == markedFaction && spot == markedSpot)
            {
                return;
            }

            ClearMarker();
            if (show)
            {
                marker = manager.RegisterNavObject("cg_scientist", spot + Vector3.up);
                if (marker != null)
                {
                    marker.name = $"{Story.ScientistName(faction)}, {Story.Possessive(faction.Name)} scientist";
                }

                markedFaction = faction;
                markedSpot = spot;
            }
        }

        private static void ClearMarker()
        {
            if (marker != null)
            {
                NavObjectManager.Instance?.UnRegisterNavObject(marker);
                marker = null;
            }

            markedFaction = null;
            markedSpot = Vector3.zero;
        }

        internal static void Clear()
        {
            ClearMarker();
            tipAt = -1f;
            ClientResearch.Clear();
        }

        /// <summary>Into the toolbelt or pack, or at the player's feet when both are full.</summary>
        internal static void AddToPack(EntityPlayer player, ItemStack stack)
        {
            string name = stack.itemValue.ItemClass?.GetLocalizedItemName() ?? "item";
            if (!player.bag.AddItem(stack) && !player.inventory.AddItem(stack))
            {
                // An hour, not vanilla's minute: it may be the only one the player gets.
                GameManager.Instance.ItemDropServer(stack, player.GetPosition() + Vector3.up, Vector3.zero, player.entityId, _lifetime: 3600f);
                if (player is EntityPlayerLocal local)
                {
                    GameManager.ShowTooltip(local, $"Your pack is full: the {name} is on the ground at your feet.");
                }
            }
        }

        /// <summary>Does what the server asked on this player's game.</summary>
        internal static void Handle(StoryOp op, int count, string item)
        {
            EntityPlayerLocal local = GameManager.Instance.World?.GetPrimaryPlayer();
            if (local == null)
            {
                return;
            }

            switch (op)
            {
                case StoryOp.Give:
                    ItemValue value = ItemClass.GetItem(item);
                    if (!value.IsEmpty() && count > 0)
                    {
                        AddToPack(local, new ItemStack(value, count));
                    }

                    break;
                case StoryOp.TakeSamples:
                    ItemValue sample = ItemClass.GetItem(SpecialZombies.SampleItem);
                    if (!sample.IsEmpty() && count > 0)
                    {
                        int fromBag = local.bag.DecItem(sample, count);
                        int fromBelt = fromBag < count ? local.inventory.DecItem(sample, count - fromBag) : 0;
                        // The server pays for what was taken.
                        StoryRequests.Send(StoryRequest.SamplesRemoved, fromBag + fromBelt);
                    }

                    break;
                case StoryOp.TakeItem:
                case StoryOp.TakeToll:
                    ItemValue taken = ItemClass.GetItem(item);
                    if (!taken.IsEmpty() && count > 0)
                    {
                        // Only take the toll whole: someone short keeps what they have.
                        int have = op == StoryOp.TakeToll ? local.bag.GetItemCount(taken) + local.inventory.GetItemCount(taken) : count;
                        int fromPack = have >= count ? local.bag.DecItem(taken, count) : 0;
                        int fromToolbelt = have >= count && fromPack < count ? local.inventory.DecItem(taken, count - fromPack) : 0;
                        // The server pays (or lets them through) for what was taken.
                        StoryRequests.Send(op == StoryOp.TakeToll ? StoryRequest.TollTaken : StoryRequest.ItemRemoved, fromPack + fromToolbelt);
                    }

                    break;
            }
        }
    }

    internal enum StoryOp : byte
    {
        // Put an item in the player's pack.
        Give,
        // Take mutant samples out of the player's inventory for a turn-in the server checked.
        TakeSamples,
        // Take an item out of the player's inventory: what a story contract had them bring home.
        TakeItem,
        // Take dukes out of the player's inventory for a checkpoint's toll (Ending.cs).
        TakeToll,
    }

    /// <summary>Server to client: something the story needs done on the player's own game.</summary>
    [Preserve]
    public class NetPackageCgStoryToClient : NetPackage
    {
        private StoryOp op;
        private int count;
        private string item = "";

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageCgStoryToClient Setup(StoryOp _op, int _count, string _item = "")
        {
            op = _op;
            count = _count;
            item = _item ?? "";
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            op = (StoryOp)_reader.ReadByte();
            count = _reader.ReadInt32();
            item = _reader.ReadString();
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter writer = _writer;
            writer.Write((byte)op);
            writer.Write(count);
            writer.Write(item);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (_world != null && !SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
            {
                ClientStory.Handle(op, count, item);
            }
        }
    }

    /// <summary>
    /// Story requests from a player's game. Kept apart from <see cref="RequestType"/> so story
    /// work doesn't renumber it.
    /// </summary>
    internal enum StoryRequest : byte
    {
        // Arg: the scientist's entity id. The player opened their dialog.
        Met,
        // Arg: how many samples the player's game took out for the handover the server asked for.
        SamplesRemoved,
        // Arg: how many of a story contract's item the player's game took out for the scientist.
        ItemRemoved,
        // Arg: the scientist's entity id. A member asked them to make the cure (Cure.cs).
        MakeCure,
        // Arg: the ending (EndingKind) a member of the winning player faction voted for at its scientist (Ending.cs).
        Vote,
        // Arg: the checkpoint guard's entity id. The player offered to pay the toll.
        PayToll,
        // Arg: the checkpoint guard's entity id. The player refused to pay.
        RefuseToll,
        // Arg: how many dukes the player's game took out for the toll.
        TollTaken,
    }

    internal static class StoryRequests
    {
        private static void Reply(EntityPlayer player, string text)
        {
            if (!string.IsNullOrEmpty(text))
            {
                Standing.Notify(player, text);
            }
        }

        /// <summary>Sends a request for the local player, or handles it directly on a host.</summary>
        internal static void Send(StoryRequest type, int arg)
        {
            ConnectionManager connections = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (connections.IsServer)
            {
                Handle(GameManager.Instance.World.GetPrimaryPlayer(), type, arg);
            }
            else
            {
                connections.SendToServer(NetPackageManager.GetPackage<NetPackageCgStoryRequest>().Setup(type, arg));
            }
        }

        internal static void Handle(EntityPlayer player, StoryRequest type, int arg)
        {
            if (player == null || !FactionServer.Running)
            {
                return;
            }

            switch (type)
            {
                case StoryRequest.Met:
                    Story.Met(player, arg);
                    break;
                case StoryRequest.SamplesRemoved:
                    Samples.Removed(player, arg);
                    break;
                case StoryRequest.ItemRemoved:
                    Contracts.ItemHandedOver(player, arg);
                    break;
                case StoryRequest.MakeCure:
                    Reply(player, Cure.Start(player, arg));
                    break;
                case StoryRequest.Vote:
                    Reply(player, Ending.Vote(player, arg));
                    break;
                case StoryRequest.PayToll:
                    Reply(player, Ending.PayToll(player, arg));
                    break;
                case StoryRequest.RefuseToll:
                    Reply(player, Ending.RefuseToll(player, arg));
                    break;
                case StoryRequest.TollTaken:
                    Reply(player, Ending.TollTaken(player, arg));
                    break;
            }
        }
    }

    /// <summary>Client to server: a <see cref="StoryRequest"/> for the sending player.</summary>
    [Preserve]
    public class NetPackageCgStoryRequest : NetPackage
    {
        private StoryRequest type;
        private int arg;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

        internal NetPackageCgStoryRequest Setup(StoryRequest _type, int _arg)
        {
            type = _type;
            arg = _arg;
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            type = (StoryRequest)_reader.ReadByte();
            arg = _reader.ReadInt32();
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter writer = _writer;
            writer.Write((byte)type);
            writer.Write(arg);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            // Only for the sender's own player.
            if (_world != null && Sender != null && _world.GetEntity(Sender.entityId) is EntityPlayer player)
            {
                StoryRequests.Handle(player, type, arg);
            }
        }
    }

    /// <summary>Admin and testing command for the story and the research race.</summary>
    [Preserve]
    public class ConsoleCmdCgStory : ConsoleCmdAbstract
    {
        public override string[] getCommands() => new[] { "cgstory" };

        public override string getDescription() => "Contested Ground: the story and the race for the cure (admin and testing).";

        public override string getHelp() =>
            "cgstory                          - every faction's research, scientist and the race\n" +
            "cgstory set <faction> <0-100>    - set a faction's research (100 wins the race)\n" +
            "cgstory add <faction> <amount>   - add research as if players brought it\n" +
            "cgstory scientist <faction>      - give a player faction its scientist\n" +
            "cgstory bloodmoon                - apply the blood moon research jump now\n" +
            "cgstory player [player]          - a player's story step\n" +
            "cgstory broadcast [player]       - send a player the lab's broadcast now\n" +
            "cgstory step <none|broadcast|summoned|met|number> [player] [faction] - set a player's story step\n" +
            "cgstory samples <count> [player] - put mutant samples in a player's pack (testing)\n" +
            "cgstory turnin [player]          - hand in a player's samples at the base they're at\n" +
            "cgstory meet [player]            - the player talks to the nearest scientist (testing)\n" +
            "cgstory offers [player]          - the contracts on offer where a player stands, numbered\n" +
            "cgstory take <n> [player]        - take offer n for a player, as the contract window would (testing)\n" +
            "cgstory drop [player]            - drop a player's story contract\n" +
            "cgstory give <type> <base> <faction> [player] - give a player a contract anywhere (testing)\n" +
            "cgstory data [player]            - the player takes the research data beside them (testing)\n" +
            "cgstory strain <faction>         - give a faction's scientist the original strain (testing)\n" +
            "cgstory cure                     - the cure being made, if any\n" +
            "cgstory cure start <faction>     - make the cure for a faction now, as its member asking would (testing)\n" +
            "cgstory cure fail|finish         - fail the cure now, or end its night as if morning came (testing)\n" +
            "Players are an entity id or a name prefix; the default is you.";

        public override void Execute(List<string> args, CommandSenderInfo sender)
        {
            if (!FactionServer.Running)
            {
                CommandUtil.Out("The faction server isn't running.");
                return;
            }

            string sub = args.Count > 0 ? args[0].ToLowerInvariant() : "";
            string Arg(int i) => args.Count > i ? args[i] : null;
            Faction FactionArg(int i) => Factions.Find(Arg(i)) is Faction f && f.Active ? f : null;
            EntityPlayer PlayerArg(int i) => CommandUtil.Player(Arg(i), sender);

            switch (sub)
            {
                case "":
                case "research":
                    CommandUtil.Out(Research.Report());
                    break;
                case "set":
                case "add":
                {
                    Faction faction = FactionArg(1);
                    if (faction == null || !float.TryParse(Arg(2), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float amount))
                    {
                        CommandUtil.Out($"Usage: cgstory {sub} <faction> <amount>");
                        return;
                    }

                    if (sub == "set")
                    {
                        Research.SetForTest(faction, amount);
                    }
                    else
                    {
                        float added = Research.AddFromPlayers(faction, amount, "added by an admin");
                        if (added == 0f)
                        {
                            CommandUtil.Out(Research.Blocked(faction) ?? "Nothing changed.");
                        }
                    }

                    CommandUtil.Out(Research.Report());
                    break;
                }

                case "scientist":
                {
                    Faction faction = FactionArg(1);
                    CommandUtil.Out(faction == null ? "Usage: cgstory scientist <faction>"
                        : Research.GrantScientist(faction) ? $"{faction.Name} has a scientist now." : $"{faction.Name} already has one.");
                    break;
                }

                case "bloodmoon":
                    Research.BloodMoonEnded();
                    CommandUtil.Out(Research.Report());
                    break;
                case "player":
                {
                    EntityPlayer player = PlayerArg(1);
                    CommandUtil.Out(player == null ? "No such player." : Describe(player));
                    break;
                }

                case "broadcast":
                {
                    EntityPlayer player = PlayerArg(1);
                    if (player == null)
                    {
                        CommandUtil.Out("No such player.");
                        return;
                    }

                    Story.Broadcast(player);
                    CommandUtil.Out(Describe(player));
                    break;
                }

                case "step":
                {
                    EntityPlayer player = PlayerArg(2);
                    StoryStep? step = ParseStep(Arg(1));
                    if (player == null || step == null)
                    {
                        CommandUtil.Out("Usage: cgstory step <none|broadcast|summoned|met|number> [player] [faction]");
                        return;
                    }

                    Story.Advance(player, step.Value, FactionArg(3));
                    CommandUtil.Out(Describe(player));
                    break;
                }

                case "samples":
                {
                    EntityPlayer player = PlayerArg(2);
                    if (player == null || !int.TryParse(Arg(1), out int count) || count <= 0)
                    {
                        CommandUtil.Out("Usage: cgstory samples <count> [player]");
                        return;
                    }

                    Story.Give(player, SpecialZombies.SampleItem, count);
                    CommandUtil.Out($"Gave {player.EntityName} {count} samples.");
                    break;
                }

                case "turnin":
                {
                    EntityPlayer player = PlayerArg(1);
                    if (player == null)
                    {
                        CommandUtil.Out("No such player.");
                        return;
                    }

                    int have = Samples.Count(player, out bool known);
                    CommandUtil.Out($"{player.EntityName} has {(known ? have.ToString() : "an unknown number of")} samples.");
                    CommandUtil.Out(Samples.TurnIn(player, FactionServer.Territory.At(player.position, 30f), 0) ?? "Handed over (see the player's messages).");
                    break;
                }

                case "meet":
                {
                    EntityPlayer player = PlayerArg(1);
                    EntityCgNpc npc = player == null ? null : GameManager.Instance.World.Entities.list.OfType<EntityCgNpc>()
                        .Where(n => n.Role == NpcRole.Scientist && n.IsAlive()).OrderBy(n => (n.position - player.position).sqrMagnitude).FirstOrDefault();
                    if (npc == null)
                    {
                        CommandUtil.Out("No player, or no scientist about.");
                        return;
                    }

                    CommandUtil.Out($"Nearest scientist: {npc.entityId} ({npc.Faction?.Name}) {(npc.position - player.position).magnitude:0.#} m away.");
                    Story.Met(player, npc.entityId);
                    CommandUtil.Out(Describe(player));
                    break;
                }

                case "offers":
                case "take":
                {
                    EntityPlayer player = PlayerArg(sub == "take" ? 2 : 1);
                    if (player == null)
                    {
                        CommandUtil.Out("No such player.");
                        return;
                    }

                    List<ContractOffer> offers = Contracts.Offers(player, out string why);
                    if (sub == "take")
                    {
                        CommandUtil.Out(!int.TryParse(Arg(1), out int n) || n < 0 || n >= offers.Count ? why ?? $"Pick an offer from 0 to {offers.Count - 1}."
                            : Contracts.Take(player, offers[n].Type, offers[n].BaseId, offers[n].Giver.Index));
                        CommandUtil.Out(Contracts.Describe(player));
                        return;
                    }

                    CommandUtil.Out(why ?? $"{offers.Count} offers for {player.EntityName}:");
                    for (int i = 0; i < offers.Count; i++)
                    {
                        CommandUtil.Out($"  {i}: {offers[i].Type} for {offers[i].Giver.Name} at {FactionServer.Territory.Find(offers[i].BaseId)?.Label ?? "a story POI"}");
                    }

                    CommandUtil.Out(Contracts.Describe(player));
                    break;
                }

                case "give":
                {
                    EntityPlayer player = PlayerArg(4);
                    FactionBase target = int.TryParse(Arg(2), out int baseId) ? FactionServer.Territory.Find(baseId) : null;
                    Faction giver = FactionArg(3);
                    if (player == null || target == null || giver == null || !System.Enum.TryParse(Arg(1), true, out ContractType type) || type == ContractType.None)
                    {
                        CommandUtil.Out("Usage: cgstory give <type> <base> <faction> [player]. Types: " + string.Join(", ", System.Enum.GetNames(typeof(ContractType)).Skip(1)));
                        return;
                    }

                    CommandUtil.Out(Contracts.GiveForTest(player, type, target, giver));
                    break;
                }

                case "drop":
                {
                    EntityPlayer player = PlayerArg(1);
                    CommandUtil.Out(player == null ? "No such player." : Contracts.Abandon(player, ContractSlot.Story));
                    break;
                }

                case "strain":
                {
                    Faction faction = FactionArg(1);
                    CommandUtil.Out(faction == null ? "Usage: cgstory strain <faction>" : Research.DeliverStrain(faction) ? $"{faction.Name} has the strain now." : $"{faction.Name} already has it.");
                    break;
                }

                case "cure":
                    CommandUtil.Out(Cure.Command(CommandUtil.Caller(sender), Arg(1)?.ToLowerInvariant(), FactionArg(2)));
                    break;
                case "data":
                {
                    EntityPlayer player = PlayerArg(1);
                    CommandUtil.Out(player == null ? "No such player." : Contracts.TakeData(player) ?? "Taken.");
                    break;
                }

                default:
                    CommandUtil.Out(getHelp());
                    break;
            }
        }

        private static StoryStep? ParseStep(string text)
        {
            switch (text?.ToLowerInvariant())
            {
                case "none":
                    return StoryStep.None;
                case "broadcast":
                    return StoryStep.Broadcast;
                case "summoned":
                    return StoryStep.Summoned;
                case "met":
                    return StoryStep.MetScientist;
                default:
                    return int.TryParse(text, out int n) ? (StoryStep)n : (StoryStep?)null;
            }
        }

        private static string Describe(EntityPlayer player)
        {
            PlayerRecord record = PlayerStore.Of(player);
            return $"{player.EntityName} ({player.entityId}): story step {record.Story} ({(int)record.Story}), faction {record.StoryFaction?.Name ?? "none"}, member of {record.Member?.Name ?? "none"}.";
        }
    }
}
