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
        // Players whose researcher was down when last seen, so one gone with their chunk is lost.
        private static readonly HashSet<int> researcherDown = new HashSet<int>();
        // Players whose story POI job dropped the item at the objective because it couldn't be
        // restocked there (someone built over it), so it's only done once per job.
        private static readonly HashSet<int> droppedFor = new HashSet<int>();
        // A wrecked lab counts against the rival once, however many players were after it.
        private static bool wreckCounts;

        // Story work that can't pay any more: the race is won. Only the winner's strain is still wanted.
        private static bool RaceOverFor(ContractType type, Faction giver) => Research.Over && !(type == ContractType.Strain && giver == Research.Winner);

        // The story contracts a quartermaster has for a player, against the bases nearest its own.
        private static IEnumerable<ContractOffer> StoryOffers(Territory territory, EntityPlayer player, Faction giver, FactionBase here)
        {
            Faction spare = Standing.MemberOf(player);
            bool trusted = spare == giver || Standing.RankWith(player, giver) >= Rank.Friendly;
            // The race is won: nothing left to research, but the winner's cure still needs the strain.
            if (Research.Over)
            {
                if (trusted && giver == Research.Winner && Research.ScientistBase(giver) != null && !Research.HasStrain(giver) && PoiFor(ContractType.Strain, here.Center) != null)
                {
                    yield return new ContractOffer { Type = ContractType.Strain, Giver = giver };
                }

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
                if (PoiFor(ContractType.RecoverData, pos) != null)
                {
                    yield return new ContractOffer { Type = ContractType.RecoverData, Giver = giver };
                }

                if (!Research.HasStrain(giver) && PoiFor(ContractType.Strain, pos) != null)
                {
                    yield return new ContractOffer { Type = ContractType.Strain, Giver = giver };
                }
            }
        }

        /// <summary>Whether a contract type sends the player to a story POI rather than a base.</summary>
        internal static bool IsPoiJob(ContractType type) => type == ContractType.RecoverData || type == ContractType.Strain;

        // The story POI a job of this type offered from here goes to: the nearest one with an
        // objective, ground zero for the strain.
        private static StoryPoi PoiFor(ContractType type, Vector3 from) => type == ContractType.Strain
            ? (StoryPois.GroundZero?.Objective != null ? StoryPois.GroundZero : null)
            : StoryPois.All.Where(p => p.Kind != StoryPoiKind.GroundZero && p.Objective != null)
                .OrderBy(p => new Vector2(p.Center.x - from.x, p.Center.z - from.z).sqrMagnitude).FirstOrDefault();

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

        private static string DescribePoiJob(EntityPlayer player, ContractType type)
        {
            HeldContract job = PlayerStore.Of(player).Job(ContractSlot.Story);
            StoryPoi poi = PoiOf(job);
            if (poi == null)
            {
                return null;
            }

            string item = ItemName(StoryPois.DataItem(poi.Kind));
            string scientist = Story.ScientistName(job.Giver);
            FactionBase home = Research.ScientistBase(job.Giver);
            if (job.Freed)
            {
                return home != null
                    ? $"Bring the {item} to {scientist} at base #{home.Id}. It's {Mathf.RoundToInt(home.DistanceTo(player.position))} m away and marked on your map."
                    : $"Keep the {item} until {job.Giver?.Name} holds a base for its scientist.";
            }

            float distance = new Vector2(poi.Center.x - player.position.x, poi.Center.z - player.position.z).magnitude;
            return $"Get the {item} from {PlaceName(poi.Kind)} and bring it to {scientist}. It's {Mathf.RoundToInt(distance)} m away and marked on your map.";
        }

        // A story POI job: get the POI's item (the objective container is restocked whenever
        // the holder comes near, so there's always one), then bring it to the giver's scientist,
        // who takes it.
        private static void UpdatePoiJob(EntityPlayer player, ContractType type, Faction giver)
        {
            const ContractSlot slot = ContractSlot.Story;
            HeldContract job = PlayerStore.Of(player).Job(slot);
            StoryPoi poi = PoiOf(job);
            if (poi == null)
            {
                End(player, slot, ContractOutcome.CalledOff, "Your story contract was called off: the place it sent you to is gone.");
                return;
            }

            if (RaceOverFor(type, giver))
            {
                End(player, slot, ContractOutcome.CalledOff, "Your story contract was called off: the race for the cure is over.");
                return;
            }

            // Someone else brought the strain first: nobody needs a second one.
            if (type == ContractType.Strain && Research.HasStrain(giver))
            {
                End(player, slot, ContractOutcome.CalledOff, $"Your story contract was called off: {Story.ScientistName(giver)} already has the original strain.");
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

            if (!job.Freed)
            {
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

                SetTarget(player, poi.Objective, slot);
                // It counts once they have it while they're there: they went and got it.
                if (known && have > 0 && poi.Contains(player.position, 20f))
                {
                    job.Freed = true;
                    SetTarget(player, null, slot);
                    PlayerStore.Changed(player);
                    FactionBase to = Research.ScientistBase(giver);
                    Standing.Notify(player, to != null
                        ? $"You have the {ItemName(item)}. Bring it to {Story.ScientistName(giver)} at base #{to.Id}."
                        : $"You have the {ItemName(item)}. {giver.Name} holds no base for its scientist right now: keep it until it does.");
                }

                return;
            }

            if (known && have == 0)
            {
                // Dropped, stored or lost on the way: go and get it again.
                job.Freed = false;
                PlayerStore.Changed(player);
                Standing.Notify(player, $"You don't have the {ItemName(item)} any more. Get it back from {PlaceName(poi.Kind)}.");
                return;
            }

            FactionBase home = Research.ScientistBase(giver);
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

        /// <summary>
        /// A player's game says how many of a story POI job's item it took out for the handover the
        /// server asked for. Only an answer to a handover the server started counts, and it pays
        /// once the server's copy of their inventory shows the item gone (UpdatePoiJob), as with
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
            ContractType type = TypeOf(player, slot);
            Faction giver = GiverOf(player, slot);
            HeldContract job = PlayerStore.Of(player).Job(slot);
            FactionBase home = Research.ScientistBase(giver);
            if (count <= 0)
            {
                return;
            }

            if (!IsPoiJob(type) || giver == null || !job.Freed || home == null || !home.InCompound(player.position, 10f)
                || RaceOverFor(type, giver) || (type == ContractType.Strain && Research.HasStrain(giver)))
            {
                Story.Give(player, item, count);
                Standing.Notify(player, $"Nobody here needs the {ItemName(item)} now. It's back in your pack.");
                return;
            }

            Complete(player, slot, null, giver);
        }

        // The journal entry for a story POI job (ViewOf).
        private static ContractView PoiJobView(EntityPlayer player, ContractSlot slot, ContractType type, Faction giver)
        {
            HeldContract job = PlayerStore.Of(player).Job(slot);
            StoryPoi poi = PoiOf(job);
            if (poi == null)
            {
                return null;
            }

            FactionBase home = Research.ScientistBase(giver);
            string item = ItemName(StoryPois.DataItem(poi.Kind));
            string place = PlaceName(poi.Kind);
            string scientist = Story.ScientistName(giver);
            ContractView view = new ContractView
            {
                Serial = ContractSync.SerialOf(player, slot),
                Slot = slot,
                Type = type,
                QuestId = ContractView.QuestIdOf(type),
                Giver = giver,
            };
            PoiContractText(type, giver, out _, out _, out view.Reward);
            string from = $"{FactionInfo.Name(giver)} story contract.";
            view.Description = type == ContractType.Strain
                ? $"{from} The cure needs the original strain, and it's in the freezer at the core of ground zero, where the air is thickest and the specials breed. Bring it to {scientist}" + (home != null ? $" at base #{home.Id}." : ".")
                : $"{from} {scientist} needs the {item} from {place}. Get it out of the {ItemName(StoryPois.ObjectiveBlock(poi.Kind))}, then bring it to them" + (home != null ? $" at base #{home.Id}." : ".");
            view.Goto($"Go to {place}", job.Freed || poi.Contains(player.position, 20f));
            view.Check($"Get the {item}", job.Freed);
            if (job.Freed && home != null)
            {
                view.Goto($"Bring it to {scientist} at base #{home.Id}", false);
                view.Waypoint = NpcSpawner.ScientistAt(home, out Vector3 spot) ? spot : home.Center;
                view.BaseId = home.Id;
            }
            else
            {
                view.Check($"Bring it to {scientist}", false);
                view.Waypoint = TargetOf(player, slot) is Vector3i at ? at.ToVector3CenterXZ() + Vector3.up * 0.5f : poi.Center;
            }

            return view;
        }

        /// <summary>The window's and faction screen's text for a story POI job, held or on offer. Client and server.</summary>
        internal static void PoiContractText(ContractType type, Faction giver, out string title, out string job, out string reward)
        {
            int pay = Pay(type);
            if (type == ContractType.Strain)
            {
                title = "The original strain";
                job = $"Get the original strain from the freezer at the core of ground zero and bring it to {FactionInfo.Possessive(giver)} scientist. It's marked on your map.";
                reward = $"{pay} standing with {FactionInfo.Name(giver)}, and its scientist has what the cure needs.";
                return;
            }

            title = "Recover research";
            job = $"Get the research data or equipment from the nearest story site and bring it to {FactionInfo.Possessive(giver)} scientist. It's marked on your map.";
            reward = $"{pay} standing with {FactionInfo.Name(giver)}, and {Settings.RecoverDataResearch:0.#} research.";
        }

        private static string DescribeStory(EntityPlayer player, ContractType type, FactionBase target)
        {
            Faction giver = GiverOf(player, ContractSlot.Story);
            string job = type switch
            {
                ContractType.RescueScientist => $"Free the scientist held at {target.Label}",
                ContractType.Researcher => PlayerStore.Of(player).Job(ContractSlot.Story).Freed
                    ? $"Bring the researcher to {Story.Possessive(giver?.Name)} scientist" + (Research.ScientistBase(giver) is FactionBase home ? $" at base #{home.Id}" : "")
                    : $"Free the researcher held at {target.Label} and bring them to {Story.Possessive(giver?.Name)} scientist",
                ContractType.StealResearch => $"Take the research data from beside the scientist at {target.Label}",
                _ => $"Wreck the lab equipment beside the scientist at {target.Label}",
            };
            return $"{job}. It's {Mathf.RoundToInt(target.DistanceTo(player.position))} m away and marked on your map.";
        }

        private static void UpdateStory(EntityPlayer player, ContractType type, FactionBase target, Faction giver)
        {
            const ContractSlot slot = ContractSlot.Story;
            HeldContract job = PlayerStore.Of(player).Job(slot);
            float distance = target.DistanceTo(player.position);
            if (RaceOverFor(type, giver))
            {
                End(player, slot, ContractOutcome.CalledOff, "Your story contract was called off: the race for the cure is over.");
                return;
            }

            switch (type)
            {
                case ContractType.RescueScientist:
                case ContractType.Researcher:
                    if (type == ContractType.Researcher && job.Freed)
                    {
                        UpdateEscort(player, job, giver, target);
                        break;
                    }

                    // The giver's side took the base: the researcher walks out on their own, so there's
                    // nobody left to bring home. Called off at no cost, and it can be taken again.
                    if (type == ContractType.Researcher && target.Owner != null && (target.Owner == giver || giver.IsAllyOf(target.Owner)))
                    {
                        Free(player, slot, target);
                        End(player, slot, ContractOutcome.CalledOff, $"Your story contract was called off: {target.Label} is {giver.Name}'s now, and the researcher has walked out.");
                        break;
                    }

                    // A scientist can be held by anyone the giver doesn't side with (see StoryOffers), so
                    // the rescue only ends early when the giver's side takes the base.
                    bool thirdParty = type == ContractType.RescueScientist && target.Owner != null && !giver.IsRivalOf(target.Owner)
                        && target.Owner != giver && !giver.IsAllyOf(target.Owner);
                    if ((!thirdParty && BaseChanged(player, slot, target, giver)) || distance > SpawnRange)
                    {
                        break;
                    }

                    string who = type == ContractType.Researcher ? "researcher" : "scientist";
                    EntityAlive captive = EnsureTarget(player, slot, target, giver, NpcRole.Captive, $"The {who} is held somewhere in the base. Clear the guards near them.");
                    if (!CanFree(player, giver, captive))
                    {
                        break;
                    }

                    if (type == ContractType.RescueScientist)
                    {
                        Complete(player, slot, target, giver);
                    }
                    else
                    {
                        FreeResearcher(player, job, giver, (EntityCgNpc)captive);
                    }

                    break;
                case ContractType.StealResearch:
                case ContractType.SabotageLab:
                    // The lab is where the rival's scientist works: if they've moved, or the base
                    // changed hands, there's nothing there any more.
                    if (target.Owner == null || !giver.IsRivalOf(target.Owner) || Research.ScientistBase(target.Owner) != target)
                    {
                        End(player, slot, ContractOutcome.CalledOff, "Your story contract was called off: the scientist there has moved, or the base changed hands.");
                        break;
                    }

                    bool near = distance <= SpawnRange;
                    if (type == ContractType.StealResearch)
                    {
                        BanditJobs.UpdateTake(player, slot, target, near, DataBlock, true, "The research data is marked on your compass, beside their scientist.");
                    }
                    else if (BanditJobs.UpdateWreck(player, slot, target, near, LabBlock, true, "The lab equipment to wreck is marked on your compass, beside their scientist.", out bool first))
                    {
                        wreckCounts = first;
                        Complete(player, slot, target, giver);
                    }

                    break;
            }
        }

        // The researcher is out: from here on they follow the holder home.
        private static void FreeResearcher(EntityPlayer player, HeldContract job, Faction giver, EntityCgNpc researcher)
        {
            job.Freed = true;
            job.LastSeen = researcher.position;
            PlayerStore.Changed(player);
            NpcVoices.Freed(researcher);
            ReleaseJailers(Key(player, ContractSlot.Story));
            Escorts.Follow(researcher, player);
            FactionBase home = Research.ScientistBase(giver);
            Standing.Notify(player, home != null
                ? $"The researcher is free and follows you. Bring them to {Story.Possessive(giver.Name)} scientist at base #{home.Id}. They'll ride along in a car."
                : $"The researcher is free and follows you. {giver.Name} holds no base for its scientist right now: keep them safe until it does.");
        }

        // A freed researcher on the way home: back where they were last seen if they're gone
        // (the holder left them behind, or came back after leaving the game), riding along when
        // the holder drives, and done once inside the scientist's base.
        private static void UpdateEscort(EntityPlayer player, HeldContract job, Faction giver, FactionBase from)
        {
            (int, ContractSlot) key = Key(player, ContractSlot.Story);
            EntityCgNpc researcher = TargetEntity(player, ContractSlot.Story) as EntityCgNpc;
            if (researcher == null && researcherDown.Remove(player.entityId))
            {
                // Last seen bleeding out, then gone with their chunk: they'd come back whole.
                targets.Remove(key);
                Fail(player, ContractSlot.Story, "the researcher bled out.");
                return;
            }

            if (researcher == null)
            {
                targets.Remove(key);
                Vector3 seen = job.LastSeen ?? from.Center;
                if ((seen - player.position).sqrMagnitude > SpawnRange * SpawnRange || !BaseRepair.Loaded(GameManager.Instance.World, World.worldToBlockPos(seen)))
                {
                    return;
                }

                researcher = Npcs.Spawn(giver, NpcRole.Captive, seen + Vector3.up * 0.1f);
                if (researcher == null)
                {
                    return;
                }

                targets[key] = researcher.entityId;
                Standing.Notify(player, "The researcher is waiting where you left them.");
            }

            if (Downed.IsDowned(researcher.entityId))
            {
                researcherDown.Add(player.entityId);
            }
            else
            {
                researcherDown.Remove(player.entityId);
            }

            Escorts.Follow(researcher, player);
            Escorts.Ride(researcher, player);
            Vector3 at = Escorts.Position(researcher);
            if (!job.LastSeen.HasValue || (job.LastSeen.Value - at).sqrMagnitude > LastSeenStep * LastSeenStep)
            {
                job.LastSeen = at;
                PlayerStore.Dirty = true;
            }

            FactionBase home = Research.ScientistBase(giver);
            if (home == null || !home.InCompound(at))
            {
                return;
            }

            // Home: they get out of the car, go to the scientist and leave once nobody's looking.
            targets.Remove(key);
            Vector3 spot = NpcSpawner.ScientistAt(home, out Vector3 scientist) ? scientist : home.Center;
            Escorts.Dismiss(researcher, spot);
            Complete(player, ContractSlot.Story, from, giver);
        }

        private static void CompleteStory(EntityPlayer player, ContractType type, FactionBase target, Faction giver)
        {
            int pay = Pay(type);
            Faction rival = target?.Owner;
            switch (type)
            {
                case ContractType.RescueScientist:
                    if (giver.PlayerMade && Research.GrantScientist(giver))
                    {
                        Standing.Change(player, giver, pay, $"Story contract complete: the scientist is free and works for {giver.Name} now. Its cure research can start.");
                    }
                    else
                    {
                        float added = Research.AddFromPlayers(giver, Settings.ScientistRescueResearch, $"{player.EntityName} rescued a scientist");
                        Standing.Change(player, giver, pay, $"Story contract complete: the scientist is free.{ResearchNote(giver, added)}");
                    }

                    break;
                case ContractType.Researcher:
                {
                    float added = Research.AddFromPlayers(giver, Settings.ResearcherResearch, $"{player.EntityName} brought back a researcher");
                    Standing.Change(player, giver, pay, $"Story contract complete: the researcher is home.{ResearchNote(giver, added)}");
                    break;
                }

                case ContractType.StealResearch:
                {
                    // Nothing moves if the giver can't take it (no base, say): the rival keeps it.
                    bool burns = giver == BanditJobs.Bandits;
                    // No more than the giver can take, so none is lost on the way near the finish.
                    float slice = burns ? Settings.StealResearch : Mathf.Min(Settings.StealResearch, Research.Goal - Research.Get(giver));
                    float taken = rival != null && slice > 0f && (burns || Research.Blocked(giver) == null)
                        ? -Research.Add(rival, -slice, $"{player.EntityName} stole research for {giver.Name}") : 0f;
                    // The Bandits sell it on or burn it: they pay standing, not research.
                    float added = burns ? 0f : Research.AddFromPlayers(giver, taken, $"{player.EntityName} stole research from {rival?.Name}");
                    string lost = taken > 0f ? $" {rival.Name} lost {taken:0.#} research." : "";
                    Standing.Change(player, giver, pay, $"Story contract complete: the research data is taken.{lost}{ResearchNote(giver, added)}");
                    break;
                }

                case ContractType.RecoverData:
                {
                    float added = Research.AddFromPlayers(giver, Settings.RecoverDataResearch, $"{player.EntityName} recovered research from a story site");
                    Standing.Change(player, giver, pay, $"Story contract complete: {Story.ScientistName(giver)} has what you brought.{ResearchNote(giver, added)}");
                    break;
                }

                case ContractType.Strain:
                    Research.DeliverStrain(giver);
                    Standing.Change(player, giver, pay, $"Story contract complete: {Story.ScientistName(giver)} has the original strain, the last thing the cure needs.");
                    break;
                case ContractType.SabotageLab:
                {
                    float lost = rival != null && wreckCounts ? -Research.Add(rival, -Settings.LabSabotageResearch, $"{player.EntityName} wrecked its lab for {giver.Name}") : 0f;
                    Standing.Change(player, giver, pay, $"Story contract complete: the lab is wrecked.{(lost > 0f ? $" {rival.Name} lost {lost:0.#} research." : "")}");
                    break;
                }
            }

            // The player's game may save their inventory without what they handed over before our
            // next save: don't let a crash in between lose what this paid or recorded.
            FactionServer.SaveSoon();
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

            SetContract(player, slot, type, target.Id, giver, IsPoiJob(type) ? PoiFor(type, target.Center)?.Position : null);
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

            if (RaceOverFor(ContractType.StealResearch, giver))
            {
                return "The race for the cure is over: nobody needs that data now.";
            }

            // Taken: gone for everyone else after it too, who get new data on their next pass.
            BanditJobs.Consume(at.Value);

            Complete(player, slot, target, giver);
            return null;
        }

        // The journal entry for a story contract (ViewOf).
        private static void StoryView(ContractView view, EntityPlayer player, ContractType type, FactionBase target, Faction giver, EntityAlive person)
        {
            string at = FactionInfo.BaseName(BaseView.Of(target));
            string from = $"{FactionInfo.Name(giver)} story contract.";
            bool there = target.DistanceTo(player.position) <= SpawnRange;
            HeldContract job = PlayerStore.Of(player).Job(ContractSlot.Story);
            FactionBase home = Research.ScientistBase(giver);
            switch (type)
            {
                case ContractType.RescueScientist:
                {
                    string why = giver.PlayerMade && !Research.HasScientist(giver)
                        ? $"Once they're out they'll work for {FactionInfo.Name(giver)}, and its cure research can start."
                        : $"What they know adds to {FactionInfo.Possessive(giver)} cure research.";
                    view.Description = $"{from} One of the lab's scientists is held at {at}. Clear the guards near them, then reach them to set them free. {why} The icon over their head marks them while you can see them.";
                    RescueSteps(view, at, there, person, giver, "scientist");
                    Mark(view, person, TargetMark.Rescue);
                    break;
                }

                case ContractType.Researcher:
                {
                    string scientist = Story.ScientistName(giver);
                    string homeText = home != null ? $"base #{home.Id}" : "their base";
                    view.Description = $"{from} A researcher from the lab is held at {at}. Free them, then bring them to {scientist} at {homeText} alive: they follow you on foot and ride with you in a car. If they die, the contract fails.";
                    if (!job.Freed)
                    {
                        RescueSteps(view, at, there, person, giver, "researcher");
                        view.Check($"Bring them to {scientist}", false);
                        Mark(view, person, TargetMark.Rescue);
                        break;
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
                        view.Check($"Bring them home ({FactionInfo.Name(giver)} holds no base for its scientist right now)", false);
                        view.Waypoint = job.LastSeen ?? player.position;
                    }

                    if (person != null)
                    {
                        Mark(view, person, TargetMark.Escort);
                    }
                    else if (job.LastSeen is Vector3 seen)
                    {
                        // Not loaded here: the marker waits where they were last seen.
                        view.TargetId = int.MaxValue;
                        view.TargetPos = seen;
                        view.Mark = TargetMark.Escort;
                    }

                    break;
                }

                case ContractType.StealResearch:
                {
                    string pays = giver == BanditJobs.Bandits
                        ? "The Bandits pay standing for it; what they do with the data is their business."
                        : $"It moves {Settings.StealResearch:0.#} of {FactionInfo.Possessive(target.Owner)} research to {FactionInfo.Possessive(giver)}.";
                    view.Description = $"{from} {FactionInfo.Possessive(target.Owner)} scientist keeps their research data at {at}. Get to it and take it: it's marked once you're close. {pays}";
                    view.Goto($"Go to {at}", there);
                    view.Check("Take the research data", false);
                    break;
                }

                case ContractType.SabotageLab:
                    view.Description = $"{from} Wreck the lab equipment beside {FactionInfo.Possessive(target.Owner)} scientist at {at}. It's marked once you're close, and only counts while you're near the base. It sets their cure research back {Settings.LabSabotageResearch:0.#}.";
                    view.Goto($"Go to {at}", there);
                    view.Check("Wreck the lab equipment", false);
                    break;
            }
        }

        private static void RescueSteps(ContractView view, string at, bool there, EntityAlive person, Faction giver, string who)
        {
            view.Goto($"Go to {at}", there);
            int guards = person != null ? GuardsNear(person, giver) : -1;
            view.Count($"Clear the guards near the {who}", guards > 0 ? $"{guards} left" : "", person != null && guards == 0);
            view.Check($"Reach the {who}", false);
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
