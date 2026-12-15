using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// Shows the player's contract as a vanilla quest: an entry in the quest journal, tracked on
    /// the HUD with its objectives, a waypoint, and the vanilla popups when it starts, completes,
    /// fails or is dropped. The quest only displays what the server sends
    /// (<see cref="ContractView"/>): its objectives have no hooks of their own and never finish
    /// it, it pays nothing, and it isn't saved with the character, so a client can't use it to
    /// grant itself anything. Abandoning it from the journal asks the server, like the contract
    /// window does. Client (and host) only.
    /// </summary>
    internal static class ContractJournal
    {
        // Quest data variables: the contract's serial marks a quest as ours.
        internal const string SerialVar = "cgContract";
        private const string DescriptionVar = "cgDescription";
        private const string RewardVar = "cgReward";
        // The quest class for contract types without one of their own.
        internal const string GenericQuest = "cg_contract";

        private static Quest quest;
        private static ContractView view;
        // A view that came before the local player existed, applied once it does.
        private static ContractView pending;
        private static bool pendingNew;

        /// <summary>Whether a quest is a contract's.</summary>
        internal static bool Owns(Quest q) => q != null && q.DataVariables.ContainsKey(SerialVar);

        /// <summary>Whether the journal shows the player's contract right now.</summary>
        internal static bool Shown => quest != null && quest.Active;

        /// <summary>The contract the journal shows, or null.</summary>
        internal static ContractView Current => Shown ? view : null;

        /// <summary>Shows a contract from the server, as new (with the started popup) or as an update.</summary>
        internal static void Apply(ContractView next, bool isNew)
        {
            EntityPlayerLocal player = GameManager.Instance.World?.GetPrimaryPlayer();
            if (player?.QuestJournal == null)
            {
                pending = next;
                pendingNew |= isNew;
                return;
            }

            QuestJournal journal = player.QuestJournal;
            string questId = QuestClass.GetQuest(next.QuestId) != null ? next.QuestId : GenericQuest;
            // Another contract, or the old entry went away: start over without a popup.
            if (quest != null && (view == null || view.Serial != next.Serial || quest.ID != questId || !quest.Active || !journal.quests.Contains(quest)))
            {
                Drop(journal);
            }

            view = next;
            if (quest == null)
            {
                Quest q = QuestClass.CreateQuest(questId);
                if (q == null)
                {
                    Debug.LogWarning($"[ContestedGround] No quest class {questId} for the contract journal.");
                    return;
                }

                q.DataVariables[SerialVar] = next.Serial.ToString();
                Fill(q, next);
                q.Position = next.Waypoint;
                quest = q;
                journal.AddQuest(q, Quest.QuestSource.QuestSystem, notify: isNew);
                // A contract just taken is what the player wants to follow, so it's tracked even
                // over a challenge. One they had already (they joined, or the host loaded the
                // save) is tracked only if nothing else is, as vanilla does for new quests.
                if (isNew || NothingTracked(player))
                {
                    journal.TrackedQuest = q;
                    journal.RefreshTracked();
                }
            }
            else
            {
                Fill(quest, next);
                journal.RefreshQuest(quest);
            }

            ContractMarkers.Apply(quest, view);
        }

        /// <summary>
        /// Ends the contract the journal shows, with the vanilla popup for how it ended. A contract
        /// that ended before it ever reached the journal (the target base changed hands while the
        /// player was away) still gets its popup, from the quest class the server names.
        /// </summary>
        internal static void End(int serial, ContractOutcome outcome, string questId)
        {
            EntityPlayerLocal player = GameManager.Instance.World?.GetPrimaryPlayer();
            if (pending != null && pending.Serial == serial)
            {
                pending = null;
                pendingNew = false;
            }

            if (player == null)
            {
                return;
            }

            if (player.QuestJournal == null || quest == null || view == null || view.Serial != serial || !quest.Active)
            {
                if ((quest == null || view == null || view.Serial != serial) && QuestClass.GetQuest(questId ?? "") is QuestClass shown)
                {
                    bool good = outcome == ContractOutcome.Completed;
                    GameManager.ShowTooltip(player, $"{shown.Category} {Ending(outcome)}: {shown.Name}", string.Empty, good ? "quest_subtask_complete" : "quest_failed");
                }

                return;
            }

            Quest q = quest;
            ContractMarkers.Clear(q);
            quest = null;
            view = null;
            switch (outcome)
            {
                case ContractOutcome.Completed:
                    foreach (BaseObjective objective in q.Objectives)
                    {
                        objective.ObjectiveState = BaseObjective.ObjectiveStates.Complete;
                    }

                    q.CloseQuest(Quest.QuestState.Completed);
                    break;
                case ContractOutcome.Failed:
                    q.CloseQuest(Quest.QuestState.Failed);
                    break;
                default:
                    // Vanilla's own drop says "failed"; a dropped or called-off contract isn't one.
                    QuestClass qc = q.QuestClass;
                    GameManager.ShowTooltip(player, $"{qc.Category} {Ending(outcome)}: {qc.Name}", string.Empty, "quest_failed");
                    Remove(player.QuestJournal, q);
                    break;
            }
        }

        /// <summary>Applies a view that came early, and keeps the markers up to date. Every frame.</summary>
        internal static void Update()
        {
            if (pending != null && GameManager.Instance.World?.GetPrimaryPlayer()?.QuestJournal != null)
            {
                ContractView next = pending;
                bool isNew = pendingNew;
                pending = null;
                pendingNew = false;
                Apply(next, isNew);
            }

            ContractMarkers.Update(Shown ? quest : null);
        }

        /// <summary>Forgets everything, for a world shutting down.</summary>
        internal static void Reset()
        {
            ContractMarkers.Forget();
            quest = null;
            view = null;
            pending = null;
            pendingNew = false;
        }

        // The word a popup uses for how a contract ended, like vanilla's "Quest completed".
        private static string Ending(ContractOutcome outcome) => outcome switch
        {
            ContractOutcome.Completed => Localization.Get("completed"),
            ContractOutcome.Failed => Localization.Get("failed"),
            ContractOutcome.Dropped => "abandoned",
            _ => "called off",
        };

        // Removes the shown quest without a popup.
        private static void Drop(QuestJournal journal)
        {
            ContractMarkers.Clear(quest);
            Remove(journal, quest);
            quest = null;
            view = null;
        }

        // Takes a quest out of the journal, and off the HUD tracker: vanilla's forced removal
        // leaves a tracked quest on the tracker.
        private static void Remove(QuestJournal journal, Quest q)
        {
            if (journal.TrackedQuest == q)
            {
                journal.TrackedQuest = null;
            }

            q.Tracked = false;
            if (journal.quests.Contains(q))
            {
                journal.ForceRemoveQuest(q);
            }
        }

        // Copies a view's text and steps into the quest. Steps keep their objective while the
        // list keeps its shape, so the tracker just redraws them.
        private static void Fill(Quest q, ContractView v)
        {
            q.DataVariables[DescriptionVar] = v.Description ?? "";
            q.DataVariables[RewardVar] = v.Reward ?? "";
            bool same = q.Objectives.Count == v.Steps.Count;
            for (int i = 0; same && i < v.Steps.Count; i++)
            {
                same = q.Objectives[i] is ObjectiveCgStep step && step.Kind == v.Steps[i].Kind;
            }

            if (!same)
            {
                foreach (BaseObjective old in q.Objectives)
                {
                    old.HandleRemoveHooks();
                }

                q.Objectives.Clear();
                foreach (ContractStep s in v.Steps)
                {
                    q.Objectives.Add(new ObjectiveCgStep { OwnerQuest = q, Kind = s.Kind });
                }
            }

            for (int i = 0; i < v.Steps.Count; i++)
            {
                ((ObjectiveCgStep)q.Objectives[i]).Set(v.Steps[i]);
            }

            q.Position = v.Waypoint;
        }

        // No quest, challenge or recipe is tracked on the HUD.
        private static bool NothingTracked(EntityPlayerLocal player)
        {
            XUi xui = LocalPlayerUI.GetUIForPlayer(player)?.xui;
            return player.QuestJournal.TrackedQuest == null && (xui == null || (xui.QuestTracker?.TrackedChallenge == null && xui.Recipes?.TrackedRecipe == null));
        }

        internal static string DescriptionOf(Quest q) => q.DataVariables.TryGetValue(DescriptionVar, out string text) ? text : null;

        internal static string RewardOf(Quest q) => q.DataVariables.TryGetValue(RewardVar, out string text) ? text : null;

        /// <summary>
        /// Contract quests aren't saved with the character: the server sends them again when the
        /// player joins, and a save without the mod shouldn't hold them.
        /// </summary>
        [HarmonyPatch(typeof(QuestJournal), nameof(QuestJournal.Write))]
        private static class NotSaved
        {
            private static void Prefix(QuestJournal __instance, out List<KeyValuePair<int, Quest>> __state)
            {
                __state = null;
                for (int i = __instance.quests.Count - 1; i >= 0; i--)
                {
                    if (Owns(__instance.quests[i]))
                    {
                        (__state ??= new List<KeyValuePair<int, Quest>>()).Add(new KeyValuePair<int, Quest>(i, __instance.quests[i]));
                        __instance.quests.RemoveAt(i);
                    }
                }
            }

            private static System.Exception Finalizer(QuestJournal __instance, List<KeyValuePair<int, Quest>> __state, System.Exception __exception)
            {
                if (__state != null)
                {
                    // Taken out from the back, so put back from the front.
                    for (int i = __state.Count - 1; i >= 0; i--)
                    {
                        __instance.quests.Insert(Mathf.Min(__state[i].Key, __instance.quests.Count), __state[i].Value);
                    }
                }

                return __exception;
            }
        }

        /// <summary>The journal's remove button on a contract abandons it on the server.</summary>
        [HarmonyPatch(typeof(XUiC_QuestListWindow), nameof(XUiC_QuestListWindow.questRemoveBtn_OnPress))]
        private static class RemoveAbandons
        {
            private static bool Prefix(XUiC_QuestListWindow __instance)
            {
                Quest q = __instance.questList?.SelectedEntry?.Quest;
                if (!Owns(q) || !q.Active)
                {
                    return true;
                }

                Requests.Send(RequestType.AbandonContract);
                // As vanilla's remove does: the entry is about to go.
                __instance.questList.SelectedEntry = null;
                return false;
            }
        }

        /// <summary>The journal's description of a contract is the one the server wrote.</summary>
        [HarmonyPatch(typeof(Quest), nameof(Quest.GetParsedText))]
        private static class Description
        {
            private static void Postfix(Quest __instance, string text, ref string __result)
            {
                if (Owns(__instance) && text == __instance.QuestClass?.Description && DescriptionOf(__instance) is string description)
                {
                    __result = description;
                }
            }
        }

        /// <summary>The journal's reward line for a contract: the standing it pays, which only the server gives.</summary>
        [HarmonyPatch(typeof(XUiM_Quest), nameof(XUiM_Quest.GetQuestRewards))]
        private static class Reward
        {
            private static void Postfix(Quest _quest, bool _isChosen, ref string __result)
            {
                if (!_isChosen && Owns(_quest) && RewardOf(_quest) is string reward)
                {
                    __result = reward;
                }
            }
        }
    }

    /// <summary>
    /// One contract step in the quest journal and tracker. It only shows what the server sent
    /// (<see cref="ContractStep"/>); nothing on the client completes it.
    /// </summary>
    [Preserve]
    public class ObjectiveCgStep : BaseObjective
    {
        internal StepKind Kind;
        private string text = "";
        private string status = "";

        public override ObjectiveValueTypes ObjectiveValueType => Kind switch
        {
            StepKind.Check => ObjectiveValueTypes.Boolean,
            StepKind.Goto => ObjectiveValueTypes.Distance,
            _ => ObjectiveValueTypes.Number,
        };

        // A walk shows the distance as the player moves.
        public override bool UpdateUI => Kind == StepKind.Goto;

        public override string StatusText
        {
            get
            {
                if (Complete || OwnerQuest == null || !OwnerQuest.Active)
                {
                    return "";
                }

                if (Kind == StepKind.Goto)
                {
                    EntityPlayerLocal player = OwnerQuest.OwnerJournal?.OwnerPlayer;
                    if (player == null)
                    {
                        return "";
                    }

                    Vector3 to = OwnerQuest.Position;
                    return ValueDisplayFormatters.Distance(Vector2.Distance(new Vector2(player.position.x, player.position.z), new Vector2(to.x, to.z)));
                }

                return status;
            }
        }

        internal void Set(ContractStep step)
        {
            Kind = step.Kind;
            text = step.Text ?? "";
            status = step.Status ?? "";
            ObjectiveState = step.Done ? ObjectiveStates.Complete : ObjectiveStates.InProgress;
            Description = text;
            // Raises ValueChanged, so the tracker's line redraws.
            CurrentValue = (byte)(step.Done ? 1 : 0);
        }

        public override void SetupDisplay()
        {
            Description = text;
        }

        public override BaseObjective Clone()
        {
            ObjectiveCgStep copy = new ObjectiveCgStep { Kind = Kind, text = text, status = status };
            CopyValues(copy);
            copy.ObjectiveState = ObjectiveState;
            return copy;
        }

        public override void InternalToParametersDictionary(ref Dictionary<string, object> parameters)
        {
            parameters["cg_step"] = text;
        }
    }
}
