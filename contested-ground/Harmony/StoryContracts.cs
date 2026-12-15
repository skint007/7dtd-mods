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

        // The story contracts a quartermaster has for a player, against the bases nearest its own.
        private static IEnumerable<ContractOffer> StoryOffers(Territory territory, EntityPlayer player, Faction giver, FactionBase here)
        {
            // Nothing left to race for.
            if (Research.Over)
            {
                yield break;
            }

            Faction spare = Standing.MemberOf(player);
            bool trusted = spare == giver || Standing.RankWith(player, giver) >= Rank.Friendly;
            bool scientist = Research.HasScientist(giver);
            Vector3 pos = here.Center;
            FactionBase nearest = RivalBases(territory, giver, pos, spare).FirstOrDefault();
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
            switch (type)
            {
                case ContractType.RescueScientist:
                case ContractType.Researcher:
                    if (type == ContractType.Researcher && job.Freed)
                    {
                        UpdateEscort(player, job, giver, target);
                        break;
                    }

                    if (BaseChanged(player, slot, target, giver) || distance > SpawnRange)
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
                    else if (BanditJobs.UpdateWreck(player, slot, target, near, LabBlock, true, "The lab equipment to wreck is marked on your compass, beside their scientist."))
                    {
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
            Faction rival = target.Owner;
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
                    float taken = rival != null ? -Research.Add(rival, -Settings.StealResearch, $"{player.EntityName} stole research for {giver.Name}") : 0f;
                    // The Bandits sell it on or burn it: they pay standing, not research.
                    float added = giver == BanditJobs.Bandits ? 0f : Research.AddFromPlayers(giver, taken, $"{player.EntityName} stole research from {rival?.Name}");
                    string lost = taken > 0f ? $" {rival.Name} lost {taken:0.#} research." : "";
                    Standing.Change(player, giver, pay, $"Story contract complete: the research data is taken.{lost}{ResearchNote(giver, added)}");
                    break;
                }

                case ContractType.SabotageLab:
                {
                    float lost = rival != null ? -Research.Add(rival, -Settings.LabSabotageResearch, $"{player.EntityName} wrecked its lab for {giver.Name}") : 0f;
                    Standing.Change(player, giver, pay, $"Story contract complete: the lab is wrecked.{(lost > 0f ? $" {rival.Name} lost {lost:0.#} research." : "")}");
                    break;
                }
            }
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

            SetContract(player, slot, type, target.Id, giver);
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
            if (target == null || giver == null || target.Owner == null || !giver.IsRivalOf(target.Owner) || at == null
                || (at.Value.ToVector3Center() - player.position).sqrMagnitude > DataReach * DataReach)
            {
                return "That's not the data you're after.";
            }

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
