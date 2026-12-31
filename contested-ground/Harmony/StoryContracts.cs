using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// Story contracts: the research race's work, held in the story slot beside a player's
    /// regular contract (<see cref="ContractSlot.Story"/>). They pay standing like any contract
    /// and move the research meters (Research.cs). Dropping one costs nothing, and it can be
    /// taken again. Server only, apart from <see cref="BlockCgResearchData"/>.
    ///
    /// - Rescue a scientist held at a rival base: a player faction's first story contract, which
    ///   brings it its scientist (<see cref="Research.GrantScientist"/>), and a research boost
    ///   for an NPC faction.
    /// - Bring back a researcher held at a rival base: they follow the holder, ride along in a
    ///   car (<see cref="Escorts"/>), and the job's done when they reach the giver's scientist's
    ///   base alive.
    /// - Steal research: take the data the server puts beside a rival's scientist. The rival's
    ///   meter drops and the giver's goes up as much; the Bandits offer it too, from Neutral,
    ///   and pay only standing for it.
    /// - Sabotage a lab: wreck the equipment the server puts beside a rival's scientist, which
    ///   sets the rival's meter back.
    ///
    /// The quartermaster offers them in the contract window with the regular work: the rescue
    /// while the giver's faction has no scientist (or always, for an NPC faction), the rest once
    /// it has one. Story work needs Friendly or membership, except the Bandits' theft.
    /// </summary>
    internal static partial class Contracts
    {
        internal const string DataBlock = "cgResearchData";
        internal const string LabBlock = "cgLabEquipment";
        // How close a player must be to take the research data.
        private const float DataReach = 4f;
        // How far a freed researcher's last-seen spot must move before it's saved again.
        private const float LastSeenStep = 4f;
        // How long a player's game has to say it handed a story POI job's item over.
        private const float HandoverSeconds = 60f;
        // A story POI job's item on its way out of the player's inventory to their scientist.
        private sealed class Handover
        {
            internal string Item;
            internal float Until;
            // How many the server's copy of their inventory held when it asked.
            internal int Before;
            // How many their game says it took, or -1 before it answers.
            internal int Reported = -1;
        }

        // Player entity id -> their handover under way.
        private static readonly Dictionary<int, Handover> handing = new Dictionary<int, Handover>();
        // Player entity id -> the item of a handover whose job ended before their game answered:
        // whatever it took goes back to them.
        private static readonly Dictionary<int, string> cancelled = new Dictionary<int, string>();
        // Players whose story POI job dropped the item at the objective because it couldn't be
        // restocked there (someone built over it), so it's only done once per job.
        private static readonly HashSet<int> droppedFor = new HashSet<int>();
        // The story contracts a quartermaster has for a player, against the bases nearest its own.
        private static IEnumerable<ContractOffer> StoryOffers(Territory territory, EntityPlayer player, Faction giver, FactionBase here)
        {
            Faction spare = Standing.MemberOf(player);
            bool trusted = spare == giver || Standing.RankWith(player, giver) >= Rank.Friendly;
            // The race is won: nothing left to research, and the cure is made.
            if (Research.Over)
            {
                yield break;
            }

            bool scientist = Research.HasScientist(giver);
            Vector3 pos = here.Center;
            // At any distance: a player faction's research can't start without this one, so the
            // nearest rival base anywhere will do, not just one within the usual 4 km.
            FactionBase nearest = territory.Bases.Where(b => b.Owner != null && giver.IsRivalOf(b.Owner) && b.Owner != spare)
                .OrderBy(b => b.DistanceTo(pos)).FirstOrDefault();
            // A player faction's only rivals are the Bandits. If they hold nothing, its first rescue
            // is from a fallen base, else from any base it and its allies don't hold.
            FactionBase anyHeld = !scientist && giver.PlayerMade && nearest == null
                ? territory.Bases.Where(b => b.Owner != giver && !(b.Owner != null && giver.IsAllyOf(b.Owner)) && b.Owner != spare)
                    .OrderBy(b => b.Owner != null).ThenBy(b => b.DistanceTo(pos)).FirstOrDefault()
                : null;
            if (trusted && anyHeld != null)
            {
                yield return new ContractOffer { Type = ContractType.RescueScientist, BaseId = anyHeld.Id, Giver = giver };
            }

            if (trusted && nearest != null)
            {
                // A player faction's first: it has no scientist yet. NPC factions always have one
                // and take another of the lab's people for what they know.
                if (!scientist || !giver.PlayerMade)
                {
                    yield return new ContractOffer { Type = ContractType.RescueScientist, BaseId = nearest.Id, Giver = giver };
                }

                if (scientist && Research.ScientistBase(giver) != null)
                {
                    yield return new ContractOffer { Type = ContractType.Researcher, BaseId = nearest.Id, Giver = giver };
                }
            }

            if (!scientist)
            {
                yield break;
            }

            // The rivals' labs: where their scientists work.
            List<FactionBase> labs = Factions.Active.Where(f => f != spare && giver.IsRivalOf(f)).Select(Research.ScientistBase)
                .Where(b => b != null && b.DistanceTo(pos) <= MaxTargetDistance).OrderBy(b => b.DistanceTo(pos)).ToList();
            FactionBase steal = labs.FirstOrDefault(b => Research.Get(b.Owner) >= 1f);
            if (steal != null && (trusted || giver == BanditJobs.Bandits))
            {
                yield return new ContractOffer { Type = ContractType.StealResearch, BaseId = steal.Id, Giver = giver };
            }

            if (trusted && labs.Count > 0)
            {
                yield return new ContractOffer { Type = ContractType.SabotageLab, BaseId = labs[0].Id, Giver = giver };
            }

            // The story POIs: data or equipment from the nearest field clinic, air monitoring
            // station or evacuation site, and the strain from ground zero once per faction. Their
            // scientist needs a base to bring it to.
            if (trusted && Research.ScientistBase(giver) != null)
            {
                if (KindOf(ContractType.RecoverData).PoiFor(pos) != null)
                {
                    yield return new ContractOffer { Type = ContractType.RecoverData, Giver = giver };
                }

                if (!Research.HasStrain(giver) && KindOf(ContractType.Strain).PoiFor(pos) != null)
                {
                    yield return new ContractOffer { Type = ContractType.Strain, Giver = giver };
                }
            }
        }

        private static StoryPoi PoiOf(HeldContract job) => job.Poi is Vector3i at ? StoryPois.All.FirstOrDefault(p => p.Position == at) : null;

        /// <summary>A story POI by kind, as players know it: "the field clinic".</summary>
        internal static string PlaceName(StoryPoiKind kind) => kind switch
        {
            StoryPoiKind.Clinic => "the field clinic",
            StoryPoiKind.AirStation => "the air monitoring station",
            StoryPoiKind.Evac => "the evacuation site",
            _ => "ground zero",
        };

        private static string ItemName(string item) => ItemClass.GetItemClass(item)?.GetLocalizedItemName() ?? item;

        /// <summary>
        /// A player's game says how many of a story POI job's item it took out for the handover the
        /// server asked for. Only an answer to a handover the server started counts, and it pays
        /// once the server's copy of their inventory shows the item gone (<see cref="PoiRecovery"/>), as with
        /// samples. Server only.
        /// </summary>
        internal static void ItemHandedOver(EntityPlayer player, int count)
        {
            if (!handing.TryGetValue(player.entityId, out Handover handover) || handover.Reported >= 0)
            {
                if (count > 0 && cancelled.TryGetValue(player.entityId, out string item))
                {
                    cancelled.Remove(player.entityId);
                    Story.Give(player, item, Mathf.Min(count, 1));
                }

                return;
            }

            handover.Reported = Mathf.Clamp(count, 0, 1);
            if (handover.Reported == 0)
            {
                handing.Remove(player.entityId);
                HeldContract job = PlayerStore.Of(player).Job(ContractSlot.Story);
                job.Freed = false;
                PlayerStore.Changed(player);
                Standing.Notify(player, "You don't have it any more. Go back and get another.");
            }
        }

        // The scientist has the item in hand: pays, if the job still wants it. If it doesn't any
        // more (the scientist moved, the race was won, or someone else brought the strain first),
        // the player gets it back.
        private static void Settle(EntityPlayer player, string item, int count)
        {
            const ContractSlot slot = ContractSlot.Story;
            handing.Remove(player.entityId);
            if (count <= 0)
            {
                return;
            }

            Job job = Job.Of(player, slot);
            FactionBase home = Research.ScientistBase(job.Giver);
            if (!(job.Kind is PoiRecovery kind) || job.Giver == null || !job.Held.Freed || home == null || !home.InCompound(player.position, 10f)
                || Research.Over || kind.Unwanted(job.Giver) != null)
            {
                Story.Give(player, item, count);
                Standing.Notify(player, $"Nobody here needs the {ItemName(item)} now. It's back in your pack.");
                return;
            }

            Complete(new Job(player, slot, null, job.Giver));
        }

        /// <summary>
        /// Gives a player a contract wherever they are, for testing: no quartermaster, standing or
        /// distance check. Returns what they have now. Server only.
        /// </summary>
        internal static string GiveForTest(EntityPlayer player, ContractType type, FactionBase target, Faction giver)
        {
            ContractSlot slot = SlotOf(type);
            if (TypeOf(player, slot) != ContractType.None)
            {
                End(player, slot, ContractOutcome.Dropped);
            }

            SetContract(player, slot, type, target.Id, giver, KindOf(type)?.PoiFor(target.Center)?.Position);
            return Describe(player);
        }

        private static string ResearchNote(Faction giver, float added) => added > 0f ? $" {giver.Name} research +{added:0.#}." : "";

        /// <summary>
        /// A player asks to take the research data beside them: completes their theft if it's the
        /// data their story contract placed or found and they're standing at it. Returns a reply
        /// for the player, or null when it worked. Server only.
        /// </summary>
        internal static string TakeData(EntityPlayer player)
        {
            const ContractSlot slot = ContractSlot.Story;
            if (TypeOf(player, slot) != ContractType.StealResearch)
            {
                return "You aren't after anyone's research data.";
            }

            FactionBase target = FactionServer.Territory.Find(BaseOf(player, slot));
            Faction giver = GiverOf(player, slot);
            Vector3i? at = BanditJobs.PlacedFor(player, slot);
            if (target == null || giver == null || target.Owner == null || !giver.IsRivalOf(target.Owner) || Research.ScientistBase(target.Owner) != target || at == null
                || (at.Value.ToVector3Center() - player.position).sqrMagnitude > DataReach * DataReach
                || GameManager.Instance.World.GetBlock(at.Value).Block?.GetBlockName() != DataBlock)
            {
                return "That's not the data you're after.";
            }

            if (Research.Over)
            {
                return "The race for the cure is over: nobody needs that data now.";
            }

            // Taken: gone for everyone else after it too, who get new data on their next pass.
            BanditJobs.Consume(at.Value);

            Complete(new Job(player, slot, target, giver));
            return null;
        }

        // The kinds (ContractKinds.cs).

        private abstract class StoryKind : ContractKind
        {
            internal override ContractSlot Slot => ContractSlot.Story;

            // Story work can't pay any more once the race is won. The winner made the cure with its
            // strain, or won off-screen with nobody to make it (Cure.cs), so nobody needs one now.
            internal sealed override void Update(Job job)
            {
                if (Research.Over)
                {
                    CallOff(job, "the race for the cure is over.");
                    return;
                }

                Work(job);
            }

            internal sealed override void Paid(Job job)
            {
                Reward(job);
                // The player's game may save their inventory without what they handed over before our
                // next save: don't let a crash in between lose what this paid or recorded.
                FactionServer.SaveSoon();
            }

            /// <summary>What <see cref="ContractKind.Update"/> does while the race is on.</summary>
            protected abstract void Work(Job job);

            /// <summary>What <see cref="ContractKind.Paid"/> does, before it's saved.</summary>
            protected abstract void Reward(Job job);

            protected static void CallOff(Job job, string why) => End(job.Player, job.Slot, ContractOutcome.CalledOff, "Your story contract was called off: " + why);

            protected void Pays(Job job, string how) => Standing.Change(job.Player, job.Giver, Pay, "Story contract complete: " + how);

            // Pays with research on top of the standing.
            protected void PaysResearch(Job job, float amount, string what, string how) =>
                Pays(job, how + ResearchNote(job.Giver, Research.AddFromPlayers(job.Giver, amount, $"{job.Player.EntityName} {what}")));
        }

        private sealed class ScientistRescue : StoryKind
        {
            internal override ContractType Type => ContractType.RescueScientist;

            internal override int Pay => 25;

            internal override string Person => "the prisoner";

            internal override bool HoldsReinforcements(HeldContract held) => true;

            internal override void OfferText(Faction giver, BaseView b, string where, out string title, out string job, out string reward)
            {
                title = "Rescue a scientist";
                job = $"Free the scientist held at {where}. Clear the guards near them first.";
                reward = giver.PlayerMade && !(ClientResearch.Of(giver)?.Scientist ?? false)
                    ? $"{Standings(Pay, giver)}, and they work for {FactionInfo.Name(giver)}: its cure research starts."
                    : $"{Standings(Pay, giver)}, and {Settings.ScientistRescueResearch:0.#} research.";
            }

            internal override string Describe(Job job) => Marked(job, $"Free the scientist held at {job.Target.Label}");

            protected override void Work(Job job)
            {
                // A scientist can be held by anyone the giver doesn't side with (see StoryOffers), so
                // the rescue only ends early when the giver's side takes the base.
                Faction owner = job.Target.Owner;
                bool thirdParty = owner != null && !job.Giver.IsRivalOf(owner) && owner != job.Giver && !job.Giver.IsAllyOf(owner);
                if ((thirdParty || !BaseChanged(job)) && job.Near
                    && CanFree(job, EnsureTarget(job, job.Giver, NpcRole.Captive, "The scientist is held somewhere in the base. Clear the guards near them.")))
                {
                    Complete(job);
                }
            }

            internal override void View(ContractView view, Job job, string at, string from)
            {
                string why = job.Giver.PlayerMade && !Research.HasScientist(job.Giver)
                    ? $"Once they're out they'll work for {FactionInfo.Name(job.Giver)}, and its cure research can start."
                    : $"What they know adds to {FactionInfo.Possessive(job.Giver)} cure research.";
                view.Description = $"{from} One of the lab's scientists is held at {at}. Clear the guards near them, then reach them to set them free. {why} The icon over their head marks them while you can see them.";
                EntityAlive person = TargetEntity(job.Player, job.Slot);
                RescueSteps(view, at, job, person, "scientist");
                Mark(view, person, TargetMark.Rescue);
            }

            protected override void Reward(Job job)
            {
                if (job.Giver.PlayerMade && Research.GrantScientist(job.Giver))
                {
                    Pays(job, $"the scientist is free and works for {job.Giver.Name} now. Its cure research can start.");
                }
                else
                {
                    PaysResearch(job, Settings.ScientistRescueResearch, "rescued a scientist", "the scientist is free.");
                }
            }
        }

        private sealed class ResearcherEscort : StoryKind
        {
            internal override ContractType Type => ContractType.Researcher;

            internal override int Pay => 25;

            internal override string Person => "the researcher";

            internal override bool HoldsReinforcements(HeldContract held) => !held.Freed;

            internal override void OfferText(Faction giver, BaseView b, string where, out string title, out string job, out string reward)
            {
                title = "Bring back a researcher";
                job = $"Free the researcher held at {where} and bring them to {FactionInfo.Possessive(giver)} scientist alive.";
                reward = $"{Standings(Pay, giver)}, and {Settings.ResearcherResearch:0.#} research.";
            }

            internal override string Describe(Job job)
            {
                string scientist = $"{Story.Possessive(job.Giver?.Name)} scientist";
                return Marked(job, job.Held.Freed
                    ? $"Bring the researcher to {scientist}" + (Research.ScientistBase(job.Giver) is FactionBase home ? $" at base #{home.Id}" : "")
                    : $"Free the researcher held at {job.Target.Label} and bring them to {scientist}");
            }

            protected override void Work(Job job)
            {
                if (job.Held.Freed)
                {
                    Escort(job);
                    return;
                }

                // The giver's side took the base: the researcher walks out on their own, so there's
                // nobody left to bring home. Called off at no cost, and it can be taken again.
                Faction owner = job.Target.Owner;
                if (owner != null && (owner == job.Giver || job.Giver.IsAllyOf(owner)))
                {
                    Free(job.Player, job.Slot, job.Target);
                    CallOff(job, $"{job.Target.Label} is {job.Giver.Name}'s now, and the researcher has walked out.");
                    return;
                }

                if (BaseChanged(job) || !job.Near)
                {
                    return;
                }

                EntityAlive captive = EnsureTarget(job, job.Giver, NpcRole.Captive, "The researcher is held somewhere in the base. Clear the guards near them.");
                if (CanFree(job, captive))
                {
                    LeadOut(job, (EntityCgNpc)captive);
                }
            }

            // The researcher is out: from here on they follow the holder home.
            private static void LeadOut(Job job, EntityCgNpc researcher)
            {
                job.Held.Freed = true;
                job.Held.LastSeen = researcher.position;
                PlayerStore.Changed(job.Player);
                NpcVoices.Freed(researcher);
                ReleaseJailers(Key(job.Player, job.Slot));
                Escorts.Follow(researcher, job.Player);
                FactionBase home = Research.ScientistBase(job.Giver);
                Standing.Notify(job.Player, home != null
                    ? $"The researcher is free and follows you. Bring them to {Story.Possessive(job.Giver.Name)} scientist at base #{home.Id}. They'll ride along in a car."
                    : $"The researcher is free and follows you. {job.Giver.Name} holds no base for its scientist right now: keep them safe until it does.");
            }

            // A freed researcher on the way home: back where they were last seen if they're gone
            // (the holder left them behind, or came back after leaving the game), riding along when
            // the holder drives, and done once inside the scientist's base.
            private static void Escort(Job job)
            {
                EntityPlayer player = job.Player;
                HeldContract held = job.Held;
                (int, ContractSlot) key = Key(player, job.Slot);
                EntityCgNpc researcher = TargetEntity(player, job.Slot) as EntityCgNpc;
                if (researcher == null && held.Down)
                {
                    // Last seen bleeding out, then gone with their chunk: they'd come back whole.
                    targets.Remove(key);
                    Fail(player, job.Slot, "the researcher bled out.");
                    return;
                }

                if (researcher == null)
                {
                    targets.Remove(key);
                    Vector3 seen = held.LastSeen ?? job.Target.Center;
                    if ((seen - player.position).sqrMagnitude > SpawnRange * SpawnRange || !BaseRepair.Loaded(GameManager.Instance.World, World.worldToBlockPos(seen)))
                    {
                        return;
                    }

                    researcher = Npcs.Spawn(job.Giver, NpcRole.Captive, seen + Vector3.up * 0.1f);
                    if (researcher == null)
                    {
                        return;
                    }

                    targets[key] = researcher.entityId;
                    Standing.Notify(player, "The researcher is waiting where you left them.");
                }

                bool down = Downed.IsDowned(researcher.entityId);
                if (down != held.Down)
                {
                    held.Down = down;
                    PlayerStore.Dirty = true;
                }

                Escorts.Follow(researcher, player);
                Escorts.Ride(researcher, player);
                Vector3 at = Escorts.Position(researcher);
                if (!held.LastSeen.HasValue || (held.LastSeen.Value - at).sqrMagnitude > LastSeenStep * LastSeenStep)
                {
                    held.LastSeen = at;
                    PlayerStore.Dirty = true;
                }

                FactionBase home = Research.ScientistBase(job.Giver);
                if (home == null || !home.InCompound(at))
                {
                    return;
                }

                // Home: they get out of the car, go to the scientist and leave once nobody's looking.
                targets.Remove(key);
                Vector3 spot = NpcSpawner.ScientistAt(home, out Vector3 scientist) ? scientist : home.Center;
                Escorts.Dismiss(researcher, spot);
                Complete(job);
            }

            internal override void View(ContractView view, Job job, string at, string from)
            {
                HeldContract held = job.Held;
                FactionBase home = Research.ScientistBase(job.Giver);
                EntityAlive person = TargetEntity(job.Player, job.Slot);
                string scientist = Story.ScientistName(job.Giver);
                string homeText = home != null ? $"base #{home.Id}" : "their base";
                view.Description = $"{from} A researcher from the lab is held at {at}. Free them, then bring them to {scientist} at {homeText} alive: they follow you on foot and ride with you in a car. If they die, the contract fails.";
                if (!held.Freed)
                {
                    RescueSteps(view, at, job, person, "researcher");
                    view.Check($"Bring them to {scientist}", false);
                    Mark(view, person, TargetMark.Rescue);
                    return;
                }

                view.Check("Free the researcher", true);
                if (home != null)
                {
                    view.Goto($"Bring them to {scientist} at base #{home.Id}", false);
                    view.Waypoint = NpcSpawner.ScientistAt(home, out Vector3 spot) ? spot : home.Center;
                    view.BaseId = home.Id;
                }
                else
                {
                    view.Check($"Bring them home ({FactionInfo.Name(job.Giver)} holds no base for its scientist right now)", false);
                    view.Waypoint = held.LastSeen ?? job.Player.position;
                }

                if (person != null)
                {
                    Mark(view, person, TargetMark.Escort);
                }
                else if (held.LastSeen is Vector3 seen)
                {
                    // Not loaded here: the marker waits where they were last seen.
                    view.TargetId = int.MaxValue;
                    view.TargetPos = seen;
                    view.Mark = TargetMark.Escort;
                }
            }

            protected override void Reward(Job job) => PaysResearch(job, Settings.ResearcherResearch, "brought back a researcher", "the researcher is home.");
        }

        // Work at a rival's lab: the block the server puts beside its scientist.
        private abstract class LabJob : StoryKind
        {
            protected sealed override void Work(Job job)
            {
                // The lab is where the rival's scientist works: if they've moved, or the base
                // changed hands, there's nothing there any more.
                if (!job.RivalHeld || Research.ScientistBase(job.Target.Owner) != job.Target)
                {
                    CallOff(job, "the scientist there has moved, or the base changed hands.");
                    return;
                }

                AtLab(job);
            }

            protected abstract void AtLab(Job job);
        }

        // Done in TakeData, when the holder takes it.
        private sealed class ResearchTheft : LabJob
        {
            internal override ContractType Type => ContractType.StealResearch;

            internal override int Pay => 20;

            internal override void OfferText(Faction giver, BaseView b, string where, out string title, out string job, out string reward)
            {
                title = "Steal research";
                job = $"Take the research data from beside {FactionInfo.Possessive(b.Owner)} scientist at {where}.";
                reward = giver == BanditJobs.Bandits
                    ? $"{Standings(Pay, giver)}. {FactionInfo.Name(b.Owner)} loses up to {Settings.StealResearch:0.#} research."
                    : $"{Standings(Pay, giver)}, and up to {Settings.StealResearch:0.#} of {FactionInfo.Possessive(b.Owner)} research.";
            }

            internal override string Describe(Job job) => Marked(job, $"Take the research data from beside the scientist at {job.Target.Label}");

            protected override void AtLab(Job job) =>
                BanditJobs.UpdateTake(job.Player, job.Slot, job.Target, job.Near, DataBlock, true, "The research data is marked on your compass, beside their scientist.");

            internal override void View(ContractView view, Job job, string at, string from)
            {
                string theirs = FactionInfo.Possessive(job.Target.Owner);
                string pays = job.Giver == BanditJobs.Bandits
                    ? "The Bandits pay standing for it; what they do with the data is their business."
                    : $"It moves {Settings.StealResearch:0.#} of {theirs} research to {FactionInfo.Possessive(job.Giver)}.";
                view.Description = $"{from} {theirs} scientist keeps their research data at {at}. Get to it and take it: it's marked once you're close. {pays}";
                view.Goto($"Go to {at}", job.Near);
                view.Check("Take the research data", false);
            }

            protected override void Reward(Job job)
            {
                Faction giver = job.Giver, rival = job.Target?.Owner;
                string thief = job.Player.EntityName;
                // Nothing moves if the giver can't take it (no base, say): the rival keeps it.
                bool burns = giver == BanditJobs.Bandits;
                // No more than the giver can take, so none is lost on the way near the finish.
                float slice = burns ? Settings.StealResearch : Mathf.Min(Settings.StealResearch, Research.Goal - Research.Get(giver));
                float taken = rival != null && slice > 0f && (burns || Research.Blocked(giver) == null)
                    ? -Research.Add(rival, -slice, $"{thief} stole research for {giver.Name}") : 0f;
                // The Bandits sell it on or burn it: they pay standing, not research.
                float added = burns ? 0f : Research.AddFromPlayers(giver, taken, $"{thief} stole research from {rival?.Name}");
                string lost = taken > 0f ? $" {rival.Name} lost {taken:0.#} research." : "";
                Pays(job, $"the research data is taken.{lost}{ResearchNote(giver, added)}");
            }
        }

        private sealed class LabSabotage : LabJob
        {
            internal override ContractType Type => ContractType.SabotageLab;

            internal override int Pay => 20;

            internal override void OfferText(Faction giver, BaseView b, string where, out string title, out string job, out string reward)
            {
                title = "Sabotage a lab";
                job = $"Wreck the lab equipment beside {FactionInfo.Possessive(b.Owner)} scientist at {where}.";
                reward = $"{Standings(Pay, giver)}, and {FactionInfo.Name(b.Owner)} loses {Settings.LabSabotageResearch:0.#} research.";
            }

            internal override string Describe(Job job) => Marked(job, $"Wreck the lab equipment beside the scientist at {job.Target.Label}");

            // A wrecked lab counts against the rival once, however many players were after it.
            protected override void AtLab(Job job)
            {
                if (BanditJobs.UpdateWreck(job.Player, job.Slot, job.Target, job.Near, LabBlock, true, "The lab equipment to wreck is marked on your compass, beside their scientist.", out bool first))
                {
                    Complete(job.AsRepeat(!first));
                }
            }

            internal override void View(ContractView view, Job job, string at, string from)
            {
                view.Description = $"{from} Wreck the lab equipment beside {FactionInfo.Possessive(job.Target.Owner)} scientist at {at}. It's marked once you're close, and only counts while you're near the base. It sets their cure research back {Settings.LabSabotageResearch:0.#}.";
                view.Goto($"Go to {at}", job.Near);
                view.Check("Wreck the lab equipment", false);
            }

            protected override void Reward(Job job)
            {
                Faction rival = job.Target?.Owner;
                float lost = rival != null && !job.Repeat ? -Research.Add(rival, -Settings.LabSabotageResearch, $"{job.Player.EntityName} wrecked its lab for {job.Giver.Name}") : 0f;
                Pays(job, $"the lab is wrecked.{(lost > 0f ? $" {rival.Name} lost {lost:0.#} research." : "")}");
            }
        }

        // Get a story POI's item (the objective container is restocked whenever the holder comes
        // near, so there's always one), then bring it to the giver's scientist, who takes it.
        private abstract class PoiRecovery : StoryKind
        {
            internal sealed override bool AtStoryPoi => true;

            /// <summary>Why the giver has no use for another one, or null when it does.</summary>
            internal virtual string Unwanted(Faction giver) => null;

            /// <summary>The journal's opening: what's needed and where it is. The place to bring it follows.</summary>
            protected abstract string Brief(string scientist, string item, string place, string container);

            internal sealed override string Describe(Job job)
            {
                StoryPoi poi = PoiOf(job.Held);
                if (poi == null)
                {
                    return null;
                }

                EntityPlayer player = job.Player;
                string item = ItemName(StoryPois.DataItem(poi.Kind));
                string scientist = Story.ScientistName(job.Giver);
                FactionBase home = Research.ScientistBase(job.Giver);
                if (job.Held.Freed)
                {
                    return home != null
                        ? $"Bring the {item} to {scientist} at base #{home.Id}. It's {Mathf.RoundToInt(home.DistanceTo(player.position))} m away and marked on your map."
                        : $"Keep the {item} until {job.Giver?.Name} holds a base for its scientist.";
                }

                float distance = new Vector2(poi.Center.x - player.position.x, poi.Center.z - player.position.z).magnitude;
                return $"Get the {item} from {PlaceName(poi.Kind)} and bring it to {scientist}. It's {Mathf.RoundToInt(distance)} m away and marked on your map.";
            }

            protected sealed override void Work(Job job)
            {
                EntityPlayer player = job.Player;
                HeldContract held = job.Held;
                StoryPoi poi = PoiOf(held);
                if (poi == null)
                {
                    CallOff(job, "the place it sent you to is gone.");
                    return;
                }

                // Someone else brought it first: nobody needs a second one.
                if (Unwanted(job.Giver) is string why)
                {
                    CallOff(job, why);
                    return;
                }

                string item = StoryPois.DataItem(poi.Kind);
                int have = Samples.CountItem(player, item, out bool known);
                if (handing.TryGetValue(player.entityId, out Handover handover))
                {
                    // Paid once their game said it took the item and the server's copy of their
                    // inventory shows it gone. A game that never answers isn't paid.
                    if (handover.Reported > 0 && known && have < handover.Before)
                    {
                        Settle(player, handover.Item, handover.Reported);
                    }
                    else if (Time.time >= handover.Until)
                    {
                        handing.Remove(player.entityId);
                    }

                    return;
                }

                if (!held.Freed)
                {
                    Fetch(job, poi, item, have, known);
                    return;
                }

                if (known && have == 0)
                {
                    // Dropped, stored or lost on the way: go and get it again.
                    held.Freed = false;
                    PlayerStore.Changed(player);
                    Standing.Notify(player, $"You don't have the {ItemName(item)} any more. Get it back from {PlaceName(poi.Kind)}.");
                    return;
                }

                FactionBase home = Research.ScientistBase(job.Giver);
                if (known && home != null && home.InCompound(player.position))
                {
                    // The scientist takes it. The player's game takes it out of their inventory, which
                    // is theirs, and the job pays once it says it did (ItemHandedOver).
                    int taken = Story.Take(player, item, 1);
                    if (taken < 0)
                    {
                        handing[player.entityId] = new Handover { Item = item, Until = Time.time + HandoverSeconds, Before = have };
                    }
                    else
                    {
                        Settle(player, item, taken);
                    }
                }
            }

            private static void Fetch(Job job, StoryPoi poi, string item, int have, bool known)
            {
                EntityPlayer player = job.Player;
                if (!poi.Contains(player.position, 40f))
                {
                    return;
                }

                // The objective can't be put back (someone built over its spot, under a claim):
                // the item is left at the spot instead, once per job, so there's still one to get.
                if (!StoryPois.Restock(poi) && poi.Objective is Vector3i spot && poi.Contains(player.position, 20f) && known && have == 0
                    && BaseRepair.Loaded(GameManager.Instance.World, spot) && droppedFor.Add(player.entityId))
                {
                    GameManager.Instance.ItemDropServer(new ItemStack(ItemClass.GetItem(item), 1), spot.ToVector3Center() + Vector3.up, Vector3.zero, -1, _lifetime: 3600f);
                    Standing.Notify(player, $"The {ItemName(StoryPois.ObjectiveBlock(poi.Kind))} is gone, but the {ItemName(item)} is lying where it stood.");
                }

                SetTarget(player, poi.Objective, job.Slot);
                // It counts once they have it while they're there: they went and got it.
                if (known && have > 0 && poi.Contains(player.position, 20f))
                {
                    job.Held.Freed = true;
                    SetTarget(player, null, job.Slot);
                    PlayerStore.Changed(player);
                    FactionBase to = Research.ScientistBase(job.Giver);
                    Standing.Notify(player, to != null
                        ? $"You have the {ItemName(item)}. Bring it to {Story.ScientistName(job.Giver)} at base #{to.Id}."
                        : $"You have the {ItemName(item)}. {job.Giver.Name} holds no base for its scientist right now: keep it until it does.");
                }
            }

            internal sealed override void View(ContractView view, Job job, string at, string from)
            {
                HeldContract held = job.Held;
                StoryPoi poi = PoiOf(held);
                FactionBase home = Research.ScientistBase(job.Giver);
                string item = ItemName(StoryPois.DataItem(poi.Kind));
                string place = PlaceName(poi.Kind);
                string scientist = Story.ScientistName(job.Giver);
                view.Description = $"{from} {Brief(scientist, item, place, ItemName(StoryPois.ObjectiveBlock(poi.Kind)))}" + (home != null ? $" at base #{home.Id}." : ".");
                view.Goto($"Go to {place}", held.Freed || poi.Contains(job.Player.position, 20f));
                view.Check($"Get the {item}", held.Freed);
                if (held.Freed && home != null)
                {
                    view.Goto($"Bring it to {scientist} at base #{home.Id}", false);
                    view.Waypoint = NpcSpawner.ScientistAt(home, out Vector3 spot) ? spot : home.Center;
                    view.BaseId = home.Id;
                }
                else
                {
                    view.Check($"Bring it to {scientist}", false);
                    view.Waypoint = TargetOf(job.Player, job.Slot) is Vector3i target ? target.ToVector3CenterXZ() + Vector3.up * 0.5f : poi.Center;
                }
            }
        }

        // From the nearest field clinic, air monitoring station or evacuation site.
        private sealed class DataRecovery : PoiRecovery
        {
            internal override ContractType Type => ContractType.RecoverData;

            internal override int Pay => 20;

            internal override StoryPoi PoiFor(Vector3 from) => StoryPois.All.Where(p => p.Kind != StoryPoiKind.GroundZero && p.Objective != null)
                .OrderBy(p => new Vector2(p.Center.x - from.x, p.Center.z - from.z).sqrMagnitude).FirstOrDefault();

            internal override void OfferText(Faction giver, BaseView b, string where, out string title, out string job, out string reward)
            {
                title = "Recover research";
                job = $"Get the research data or equipment from the nearest story site and bring it to {FactionInfo.Possessive(giver)} scientist. It's marked on your map.";
                reward = $"{Standings(Pay, giver)}, and {Settings.RecoverDataResearch:0.#} research.";
            }

            protected override string Brief(string scientist, string item, string place, string container) =>
                $"{scientist} needs the {item} from {place}. Get it out of the {container}, then bring it to them";

            protected override void Reward(Job job) =>
                PaysResearch(job, Settings.RecoverDataResearch, "recovered research from a story site", $"{Story.ScientistName(job.Giver)} has what you brought.");
        }

        // From ground zero, once per faction.
        private sealed class StrainRecovery : PoiRecovery
        {
            internal override ContractType Type => ContractType.Strain;

            internal override int Pay => 30;

            internal override StoryPoi PoiFor(Vector3 from) => StoryPois.GroundZero?.Objective != null ? StoryPois.GroundZero : null;

            internal override string Unwanted(Faction giver) => Research.HasStrain(giver) ? $"{Story.ScientistName(giver)} already has the original strain." : null;

            internal override void OfferText(Faction giver, BaseView b, string where, out string title, out string job, out string reward)
            {
                title = "The original strain";
                job = $"Get the original strain from the freezer at the core of ground zero and bring it to {FactionInfo.Possessive(giver)} scientist. It's marked on your map.";
                reward = $"{Standings(Pay, giver)}, and its scientist has what the cure needs.";
            }

            protected override string Brief(string scientist, string item, string place, string container) =>
                $"The cure needs the original strain, and it's in the freezer at the core of ground zero, where the air is thickest and the specials breed. Bring it to {scientist}";

            protected override void Reward(Job job)
            {
                Research.DeliverStrain(job.Giver);
                Pays(job, $"{Story.ScientistName(job.Giver)} has the original strain, the last thing the cure needs.");
            }
        }
    }

    /// <summary>
    /// A lab's research data (Config/blocks.xml cgResearchData), which the server puts beside a
    /// rival's scientist for a player stealing it. Taking it asks the server, which checks the
    /// player's story contract. Client side.
    /// </summary>
    [Preserve]
    public class BlockCgResearchData : Block
    {
        private readonly BlockActivationCommand[] commands = { new BlockActivationCommand("take", "hand", _enabled: true) };

        public override bool HasBlockActivationCommands(WorldBase _world, BlockValue _blockValue, Vector3i _blockPos, EntityAlive _entityFocusing) => true;

        public override BlockActivationCommand[] GetBlockActivationCommands(WorldBase _world, BlockValue _blockValue, Vector3i _blockPos, EntityAlive _entityFocusing) => commands;

        public override string GetActivationText(WorldBase _world, BlockValue _blockValue, Vector3i _blockPos, EntityAlive _entityFocusing)
        {
            PlayerActionsLocal input = (_entityFocusing as EntityPlayerLocal)?.playerInput;
            string key = input != null ? input.Activate.GetBindingXuiMarkupString() + input.PermanentActions.Activate.GetBindingXuiMarkupString() : "";
            return $"{key} Take the research data";
        }

        public override bool OnBlockActivated(string _commandName, WorldBase _world, Vector3i _blockPos, BlockValue _blockValue, EntityPlayerLocal _player)
        {
            Requests.Send(RequestType.TakeData);
            return true;
        }
    }
}
