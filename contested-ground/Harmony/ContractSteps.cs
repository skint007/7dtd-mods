using System.Linq;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// What each contract type shows in the quest journal and tracker: its description,
    /// objectives, waypoint and target. Built on the server from the contract's live state
    /// every update and sent by <see cref="ContractSync"/>. A new contract type adds a case
    /// to <see cref="ViewOf"/> and a quest class to Config/quests.xml (cg_contract_ plus the
    /// type in lower case; without one the generic cg_contract class is used).
    /// </summary>
    internal static partial class Contracts
    {
        /// <summary>A player's contract in a slot as their client should show it, or null without one. Server only.</summary>
        internal static ContractView ViewOf(EntityPlayer player, ContractSlot slot = ContractSlot.Regular)
        {
            ContractType type = TypeOf(player, slot);
            FactionBase target = FactionServer.Territory?.Find(BaseOf(player, slot));
            Faction giver = GiverOf(player, slot);
            // A story POI job has no target base: its place is a story POI.
            if (IsPoiJob(type) && giver != null)
            {
                return PoiJobView(player, slot, type, giver);
            }

            if (type == ContractType.None || target == null || giver == null)
            {
                return null;
            }

            BaseView b = BaseView.Of(target);
            ContractView view = new ContractView
            {
                Serial = ContractSync.SerialOf(player, slot),
                Slot = slot,
                Type = type,
                QuestId = ContractView.QuestIdOf(type),
                Giver = giver,
                BaseId = target.Id,
                Waypoint = TargetOf(player, slot) is Vector3i spot ? spot.ToVector3CenterXZ() + Vector3.up * 0.5f : target.Center,
            };
            FactionInfo.ContractText(type, giver, b, player.position, out _, out _, out view.Reward);
            string at = FactionInfo.BaseName(b);
            string from = $"{FactionInfo.Name(giver)} contract.";
            float distance = target.DistanceTo(player.position);
            bool there = distance <= SpawnRange;
            EntityAlive person = TargetEntity(player, slot);
            switch (type)
            {
                case ContractType.Assassinate:
                    view.Description = $"{from} Kill the officer at {at}. They only show up once you're close, and walk a small part of the base. The skull over their head marks them while you can see them.";
                    view.Goto($"Go to {at}", there);
                    view.Check("Kill the officer", false);
                    Mark(view, person, TargetMark.Kill);
                    break;
                case ContractType.Rescue:
                    view.Description = $"{from} One of {FactionInfo.Name(giver)}'s people is held at {at}. Clear the guards near them, then reach them to set them free. The icon over their head marks them while you can see them.";
                    view.Goto($"Go to {at}", there);
                    int guards = person != null ? GuardsNear(person, giver) : -1;
                    view.Count("Clear the guards near the prisoner", guards > 0 ? $"{guards} left" : "", person != null && guards == 0);
                    view.Check("Reach the prisoner", false);
                    Mark(view, person, TargetMark.Rescue);
                    break;
                case ContractType.Intel:
                    view.Description = $"{from} Scout {at} from close up: stay within {IntelRange:0} m of it for {IntelSeconds:0} seconds. Leaving starts the count again.";
                    view.Goto($"Go to {at}", distance <= IntelRange);
                    scouting.TryGetValue(player.entityId, out float held);
                    view.Count($"Scout it from within {IntelRange:0} m", $"{Mathf.CeilToInt(Mathf.Max(0f, IntelSeconds - held))} s", false);
                    break;
                case ContractType.Rob:
                    view.Description = $"{from} Take anything from the supply chest at {at}. If it's empty, there's a strongbox in it. You can open that one chest while you stand at it.";
                    view.Goto($"Go to {at}", there);
                    view.Check("Take something from the supply chest", false);
                    break;
                case ContractType.Sabotage:
                    view.Description = $"{from} Destroy the marked generator near the quartermaster at {at}. It only counts while you're near the base.";
                    view.Goto($"Go to {at}", there);
                    view.Check("Destroy the marked generator", false);
                    break;
                case ContractType.RescueScientist:
                case ContractType.Researcher:
                case ContractType.StealResearch:
                case ContractType.SabotageLab:
                    StoryView(view, player, type, target, giver, person);
                    break;
                default:
                    view.Description = $"{from} Work at {at}.";
                    view.Goto($"Go to {at}", there);
                    break;
            }

            if (giver == BanditJobs.Bandits)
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
            .Count(n => n.IsAlive() && n != captive && n.Role != NpcRole.Quartermaster && n.Role != NpcRole.Scientist && n.Role != NpcRole.Cook && n.Role != NpcRole.Captive && n.Faction != null && n.Faction != giver && !giver.IsAllyOf(n.Faction)
                && (n.position - captive.position).sqrMagnitude < RescueClearRange * RescueClearRange);

        // Points the view's target marker at a spawned person.
        private static void Mark(ContractView view, EntityAlive person, TargetMark mark)
        {
            if (person == null)
            {
                return;
            }

            view.TargetId = person.entityId;
            view.TargetPos = Escorts.Position(person);
            view.Mark = mark;
        }
    }
}
