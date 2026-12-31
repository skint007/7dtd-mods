using System.Linq;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// What a contract shows in the quest journal and tracker: its description, objectives,
    /// waypoint and target. Built on the server from the contract's live state every update and
    /// sent by <see cref="ContractSync"/>. What's particular to a type is in its kind
    /// (ContractKinds.cs). A type without its quest class in Config/quests.xml shows as the
    /// generic cg_contract.
    /// </summary>
    internal static partial class Contracts
    {
        /// <summary>A player's contract in a slot as their client should show it, or null without one. Server only.</summary>
        internal static ContractView ViewOf(EntityPlayer player, ContractSlot slot = ContractSlot.Regular)
        {
            Job job = Job.Of(player, slot);
            ContractKind kind = job.Kind;
            // A story POI job has no target base: its place is a story POI.
            if (kind == null || job.Giver == null || (kind.AtStoryPoi ? PoiOf(job.Held) == null : job.Target == null))
            {
                return null;
            }

            ContractView view = new ContractView
            {
                Serial = ContractSync.SerialOf(player, slot),
                Slot = slot,
                Type = kind.Type,
                QuestId = ContractView.QuestIdOf(kind.Type),
                Giver = job.Giver,
            };
            BaseView? b = kind.AtStoryPoi ? (BaseView?)null : BaseView.Of(job.Target);
            if (b.HasValue)
            {
                view.BaseId = job.Target.Id;
                view.Waypoint = TargetOf(player, slot) is Vector3i spot ? spot.ToVector3CenterXZ() + Vector3.up * 0.5f : job.Target.Center;
            }

            OfferText(kind.Type, job.Giver, b, player.position, out _, out _, out view.Reward);
            string work = slot == ContractSlot.Story ? "story contract" : "contract";
            kind.View(view, job, b.HasValue ? FactionInfo.BaseName(b.Value) : null, $"{FactionInfo.Name(job.Giver)} {work}.");
            if (job.Giver == BanditJobs.Bandits && !kind.AtStoryPoi)
            {
                view.Description += " Bandit work costs you standing with everyone they fight.";
            }

            return view;
        }

        /// <summary>The officer, prisoner or researcher spawned for a player's contract in a slot, or null.</summary>
        internal static EntityAlive TargetEntity(EntityPlayer player, ContractSlot slot = ContractSlot.Regular) =>
            targets.TryGetValue(Key(player, slot), out int id) && GameManager.Instance.World.GetEntity(id) is EntityAlive e && e.IsAlive() ? e : null;

        /// <summary>
        /// How many of anyone not on the giver's side (not the giver, nor an ally) are close enough
        /// to a prisoner to stop the rescue. Not just rivals: a scientist can be held at any base
        /// the giver doesn't side with (StoryOffers).
        /// </summary>
        internal static int GuardsNear(EntityAlive captive, Faction giver) => GameManager.Instance.World.Entities.list.OfType<EntityCgNpc>()
            .Count(n => n.IsAlive() && n != captive && n.Role.IsGuard() && n.Faction != null && n.Faction != giver && !giver.IsAllyOf(n.Faction)
                && (n.position - captive.position).sqrMagnitude < RescueClearRange * RescueClearRange);
    }
}
