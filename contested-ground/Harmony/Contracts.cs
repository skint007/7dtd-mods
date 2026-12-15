using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContestedGround
{
    internal enum ContractType
    {
        None,
        // Kill an officer at a rival base. Weakens the base a lot.
        Assassinate,
        // Free one of your faction's people held at a rival base.
        Rescue,
        // Scout a rival base from close up. Weakens it a little.
        Intel,
        // Bandit job: take something from a rival base's supply chest.
        Rob,
        // Bandit job: destroy the marked generator in a rival base. Weakens it a little.
        Sabotage,

        // Story contracts (StoryContracts.cs), held in their own slot beside the regular one.
        // Free a scientist from the lab's team held at a rival base: a player faction's first,
        // which brings it its scientist, and a research boost for anyone else.
        RescueScientist,
        // Free a researcher held at a rival base and bring them to the giver's scientist alive.
        Researcher,
        // Take the research data from beside a rival's scientist.
        StealResearch,
        // Wreck the lab equipment beside a rival's scientist.
        SabotageLab,
        // Get the research data or equipment from a story POI (StoryPois.cs) and bring it to
        // the giver's scientist.
        RecoverData,
        // Get the original strain from ground zero's core and bring it to the giver's scientist.
        Strain,
    }

    /// <summary>
    /// Which of a player's two contracts: the regular one, or the story one beside it. A player
    /// can hold one of each.
    /// </summary>
    internal enum ContractSlot : byte
    {
        Regular,
        Story,
    }

    /// <summary>A contract a quartermaster has on offer: what to do, at which base, for whom.</summary>
    internal struct ContractOffer
    {
        internal ContractType Type;
        internal int BaseId;
        internal Faction Giver;
    }

    /// <summary>One of a player's contracts as the server keeps it (<see cref="PlayerRecord.Jobs"/>).</summary>
    internal sealed class HeldContract
    {
        internal ContractType Type;
        internal int Base;
        internal Faction Giver;
        // The block a job points at, for the map marker. Not saved: the job finds it again.
        internal Vector3i? Target;
        // Story escorts: the person was freed and walks with the holder, and where they were
        // last seen, so they're back there after the holder leaves and returns. For a story POI
        // job, Freed means the holder has what it's after and is taking it home. Saved.
        internal bool Freed;
        internal Vector3? LastSeen;
        // A story POI job's place, by the POI's corner (StoryPoi.Position). Saved.
        internal Vector3i? Poi;
        // A freed researcher was down when last seen. If they're gone when next looked for
        // (unloaded, the holder left, the server restarted), they're lost. Saved.
        internal bool Down;

        internal void Clear()
        {
            Type = ContractType.None;
            Base = 0;
            Giver = null;
            Target = null;
            Freed = false;
            LastSeen = null;
            Poi = null;
            Down = false;
        }
    }

    /// <summary>A contract that ended while its holder was away or loading in, to tell them about.</summary>
    internal struct EndedAway
    {
        internal ContractType Type;
        internal ContractOutcome Outcome;
        internal string Why;
    }

    /// <summary>
    /// Faction contracts: jobs a quartermaster hands out against a rival base. Server only,
    /// except that clients read the contract cvars for the faction screen. The quest journal,
    /// tracker and markers show what <see cref="ViewOf"/> builds (ContractSteps.cs), which
    /// <see cref="ContractSync"/> sends to the holder.
    ///
    /// A player holds up to two: a regular contract and a story contract (StoryContracts.cs),
    /// one per <see cref="ContractSlot"/>.
    ///
    /// Bandit jobs (robbing a supply chest, sabotage, springing a Bandit prisoner) also come
    /// from the dead drops at traders and from job notes, at any Bandit rank, against rival
    /// bases near the player (<see cref="BanditJobs"/>).
    ///
    /// The server keeps the contracts in <see cref="PlayerStore"/> and copies them to player cvars
    /// for the client: cgContract (type), cgContractBase (target base id) and cgContractGiver
    /// (giver faction index), and cgStoryContract, cgStoryContractBase and cgStoryContractGiver
    /// for the story slot. The officer or captive only spawns once the player is near the
    /// target, and respawns if the player leaves and comes back.
    /// </summary>
    internal static partial class Contracts
    {
        internal const string TypeCVar = "cgContract";
        internal const string BaseCVar = "cgContractBase";
        internal const string GiverCVar = "cgContractGiver";
        internal const string StoryTypeCVar = "cgStoryContract";
        internal const string StoryBaseCVar = "cgStoryContractBase";
        internal const string StoryGiverCVar = "cgStoryContractGiver";

        private const float SpawnRange = 150f;
        private const float IntelRange = 45f;
        private const float IntelSeconds = 20f;
        private const float RescueRange = 3f;
        private const float RescueClearRange = 15f;
        private const float UpdateSeconds = 2f;
        internal const float MaxTargetDistance = 4000f;
        // How many of the giver's nearest rival bases a quartermaster offers work against.
        private const int OfferBases = 2;
        // Standing a robbery or sabotage pays the Bandits: 4 jobs take a player from Hostile
        // (-60) to Neutral. And the strength a sabotage costs the base.
        internal const int BanditJobStanding = 13;
        internal const float SabotageStrength = 15f;

        internal static readonly ContractSlot[] Slots = { ContractSlot.Regular, ContractSlot.Story };

        /// <summary>The standing a finished contract of a type pays its giver.</summary>
        internal static int Pay(ContractType type) => type switch
        {
            ContractType.Assassinate => 20,
            ContractType.Rescue => 15,
            ContractType.Intel => 10,
            ContractType.RescueScientist => 25,
            ContractType.Researcher => 25,
            ContractType.StealResearch => 20,
            ContractType.SabotageLab => 20,
            ContractType.RecoverData => 20,
            ContractType.Strain => 30,
            _ => BanditJobStanding,
        };

        private static readonly ContractType[] QuartermasterTypes = { ContractType.Assassinate, ContractType.Rescue, ContractType.Intel };
        // The Bandit jobs, offered by dead drops and the Bandit quartermaster, and started by notes.
        internal static readonly ContractType[] BanditTypes = { ContractType.Rob, ContractType.Sabotage, ContractType.Rescue };
        private static readonly ContractType[] BanditQuartermasterTypes = QuartermasterTypes.Union(BanditTypes).ToArray();

        // Player entity id and slot -> spawned officer, captive or researcher entity id.
        private static readonly Dictionary<(int, ContractSlot), int> targets = new Dictionary<(int, ContractSlot), int>();
        // Player entity id and slot -> the captive's jailers.
        private static readonly Dictionary<(int, ContractSlot), List<int>> jailers = new Dictionary<(int, ContractSlot), List<int>>();
        // Player entity id -> seconds spent scouting.
        private static readonly Dictionary<int, float> scouting = new Dictionary<int, float>();
        // Player entity id -> when they were first in the world and alive, so news of contracts
        // that ended while they were away waits until the join messages are over.
        private static readonly Dictionary<int, float> arrived = new Dictionary<int, float>();
        // Player entity id -> their record, for a death to be told after they left (FailAway).
        private static readonly Dictionary<int, PlayerRecord> recordOf = new Dictionary<int, PlayerRecord>();
        private const float AwayNewsDelay = 6f;
        private static float nextUpdate;

        private static (int, ContractSlot) Key(EntityPlayer player, ContractSlot slot) => (player.entityId, slot);

        /// <summary>The slot a contract type is held in.</summary>
        internal static ContractSlot SlotOf(ContractType type) => IsStory(type) ? ContractSlot.Story : ContractSlot.Regular;

        /// <summary>Whether a contract type is a story contract.</summary>
        internal static bool IsStory(ContractType type) => type >= ContractType.RescueScientist;

        /// <summary>
        /// Whether a player is working an assassination or rescue at this base right now. Its
        /// guards stop refilling meanwhile, so clearing them is possible.
        /// </summary>
        internal static bool UnderContract(FactionBase b)
        {
            foreach (EntityPlayer player in GameManager.Instance.World.Players.list)
            {
                foreach (ContractSlot slot in Slots)
                {
                    ContractType type = TypeOf(player, slot);
                    bool atBase = type == ContractType.Assassinate || type == ContractType.Rescue || type == ContractType.RescueScientist
                        || (type == ContractType.Researcher && !PlayerStore.Of(player).Job(slot).Freed);
                    if (atBase && BaseOf(player, slot) == b.Id && b.DistanceTo(player.position) <= SpawnRange)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        internal static void Clear()
        {
            targets.Clear();
            jailers.Clear();
            scouting.Clear();
            arrived.Clear();
            handing.Clear();
            cancelled.Clear();
            droppedFor.Clear();
            recordOf.Clear();
            BanditJobs.Clear();
            DeadDrops.Clear();
            ContractSync.Clear();
            Escorts.Clear();
        }

        internal static ContractType TypeOf(EntityPlayer player, ContractSlot slot = ContractSlot.Regular) => PlayerStore.Active
            ? PlayerStore.Of(player).Job(slot).Type
            : (ContractType)Mathf.RoundToInt(player.Buffs.GetCustomVar(slot == ContractSlot.Story ? StoryTypeCVar : TypeCVar));

        internal static int BaseOf(EntityPlayer player, ContractSlot slot = ContractSlot.Regular) => PlayerStore.Active
            ? PlayerStore.Of(player).Job(slot).Base
            : Mathf.RoundToInt(player.Buffs.GetCustomVar(slot == ContractSlot.Story ? StoryBaseCVar : BaseCVar));

        internal static Faction GiverOf(EntityPlayer player, ContractSlot slot = ContractSlot.Regular) => PlayerStore.Active
            ? PlayerStore.Of(player).Job(slot).Giver
            : Factions.ByIndex(Mathf.RoundToInt(player.Buffs.GetCustomVar(slot == ContractSlot.Story ? StoryGiverCVar : GiverCVar)));

        /// <summary>
        /// The block a job points at (the supply chest to rob, the generator to wreck, the
        /// research data), once the server has found or placed it, for the map marker. Null until
        /// then. Clients only know the regular contract's.
        /// </summary>
        internal static Vector3i? TargetOf(EntityPlayer player, ContractSlot slot = ContractSlot.Regular)
        {
            if (PlayerStore.Active)
            {
                return PlayerStore.Of(player).Job(slot).Target;
            }

            int y = slot == ContractSlot.Regular ? Mathf.RoundToInt(player.Buffs.GetCustomVar(TargetYCVar)) : 0;
            return y == 0 ? (Vector3i?)null : new Vector3i(Mathf.RoundToInt(player.Buffs.GetCustomVar(TargetXCVar)), y - 1, Mathf.RoundToInt(player.Buffs.GetCustomVar(TargetZCVar)));
        }

        // The target's position for the client. Y is stored plus 1, so 0 means none.
        internal const string TargetXCVar = "cgContractTX";
        internal const string TargetYCVar = "cgContractTY";
        internal const string TargetZCVar = "cgContractTZ";

        /// <summary>Points the player's map marker at a job's target block, or back at the base. Server only.</summary>
        internal static void SetTarget(EntityPlayer player, Vector3i? pos, ContractSlot slot = ContractSlot.Regular)
        {
            HeldContract job = PlayerStore.Of(player).Job(slot);
            if (job.Target != pos)
            {
                job.Target = pos;
                PlayerStore.Push(player);
            }
        }

        // Sets a player's contract in a slot, or clears it with ContractType.None. Server only.
        private static void SetContract(EntityPlayer player, ContractSlot slot, ContractType type, int baseId, Faction giver, Vector3i? poi = null)
        {
            HeldContract job = PlayerStore.Of(player).Job(slot);
            job.Clear();
            job.Type = type;
            job.Base = baseId;
            job.Giver = type == ContractType.None ? null : giver;
            job.Poi = type == ContractType.None ? null : poi;
            PlayerStore.Changed(player);
            if (slot == ContractSlot.Regular)
            {
                // A robbery counts only what's taken from here on, even from a chest already open.
                SupplyChest.Rebase(player.entityId);
            }

            if (type != ContractType.None)
            {
                ContractSync.Begin(player, slot);
            }
        }

        /// <summary>Describes a player's contracts, or says they have none.</summary>
        internal static string Describe(EntityPlayer player)
        {
            string regular = Describe(player, ContractSlot.Regular);
            string story = Describe(player, ContractSlot.Story);
            return regular == null && story == null ? "You have no contract." : string.Join(" ", new[] { regular, story == null ? null : "Story contract: " + story }.Where(s => s != null));
        }

        /// <summary>Describes a player's contract in one slot, or null without one.</summary>
        internal static string Describe(EntityPlayer player, ContractSlot slot)
        {
            ContractType type = TypeOf(player, slot);
            if (IsPoiJob(type))
            {
                return DescribePoiJob(player, type);
            }

            FactionBase target = FactionServer.Territory?.Find(BaseOf(player, slot));
            if (type == ContractType.None || target == null)
            {
                return null;
            }

            if (IsStory(type))
            {
                return DescribeStory(player, type, target);
            }

            string job = type switch
            {
                ContractType.Assassinate => $"Kill the officer at {target.Label}",
                ContractType.Rescue => $"Free the {GiverOf(player)?.Name} prisoner held at {target.Label}",
                ContractType.Rob => $"Take something from the supply chest at {target.Label}",
                ContractType.Sabotage => $"Destroy the marked generator at {target.Label}",
                _ => $"Scout {target.Label} from within {IntelRange:0} meters for {IntelSeconds:0} seconds",
            };
            return $"{job}. It's {Mathf.RoundToInt(target.DistanceTo(player.position))} m away and marked on your map.";
        }

        /// <summary>
        /// The contracts on offer where the player stands right now, for the slots they have free.
        /// At a Bandit dead drop: the Bandit jobs against the rival bases nearest the player, at
        /// any rank. Otherwise the quartermaster of the base the player is standing in: the story
        /// contracts it has for them, then every type against each of the giver's nearest rival
        /// bases, plus the Bandit jobs at a Bandit base. Empty, with the reason in
        /// <paramref name="why"/>, when there's nothing on offer.
        /// </summary>
        internal static List<ContractOffer> Offers(EntityPlayer player, out string why)
        {
            List<ContractOffer> none = new List<ContractOffer>();
            Territory territory = FactionServer.Territory;
            if (territory == null)
            {
                why = "Contracts aren't available yet.";
                return none;
            }

            bool regularFree = TypeOf(player) == ContractType.None;
            bool storyFree = TypeOf(player, ContractSlot.Story) == ContractType.None;
            string busy = "Finish or abandon your current contract first. " + Describe(player, ContractSlot.Regular);
            if (!regularFree && !storyFree)
            {
                why = "You have a contract and a story contract already. Finish or drop one first.";
                return none;
            }

            if (DeadDrops.Near(player.position))
            {
                List<ContractOffer> jobs = regularFree ? BanditOffers(territory, player, player.position) : none;
                why = !regularFree ? busy : jobs.Count == 0 ? "The dead drop is empty: no rival base is close enough for a Bandit job." : null;
                return jobs;
            }

            FactionBase here = territory.At(player.position, 30f);
            Faction giver = here?.Owner;
            if (giver == null)
            {
                why = "Ask for contracts at a faction base.";
                return none;
            }

            if (Standing.RankWith(player, giver) < Rank.Neutral)
            {
                why = $"{giver.Name} doesn't trust you with work.";
                return none;
            }

            List<ContractOffer> offers = new List<ContractOffer>();
            if (storyFree)
            {
                offers.AddRange(StoryOffers(territory, player, giver, here));
            }

            // Measured from the base, so where the player stands in it doesn't change the list.
            if (regularFree)
            {
                offers.AddRange(OffersFrom(territory, giver, here.Center, giver == BanditJobs.Bandits ? BanditQuartermasterTypes : QuartermasterTypes, Standing.MemberOf(player)));
            }

            why = offers.Count > 0 ? null : regularFree ? $"{giver.Name} has no rival bases close enough for a job right now." : busy;
            return offers;
        }

        // The Bandit jobs against the rival bases nearest a spot. Like every offer, they leave out
        // the player's own faction: nobody is sent against their own people.
        private static List<ContractOffer> BanditOffers(Territory territory, EntityPlayer player, Vector3 pos) =>
            OffersFrom(territory, BanditJobs.Bandits, pos, BanditTypes, Standing.MemberOf(player));

        // The giver's rival bases within reach of a spot, nearest first, except those of the
        // player's own faction (spare).
        private static IEnumerable<FactionBase> RivalBases(Territory territory, Faction giver, Vector3 pos, Faction spare) => territory.Bases
            .Where(b => b.Owner != null && giver.IsRivalOf(b.Owner) && b.Owner != spare && b.DistanceTo(pos) <= MaxTargetDistance)
            .OrderBy(b => b.DistanceTo(pos));

        // Each of the types against each of the giver's nearest rival bases.
        private static List<ContractOffer> OffersFrom(Territory territory, Faction giver, Vector3 pos, ContractType[] types, Faction spare)
        {
            List<ContractOffer> offers = new List<ContractOffer>();
            foreach (FactionBase target in RivalBases(territory, giver, pos, spare).Take(OfferBases))
            {
                foreach (ContractType type in types)
                {
                    offers.Add(new ContractOffer { Type = type, BaseId = target.Id, Giver = giver });
                }
            }

            return offers;
        }

        /// <summary>
        /// Starts a Bandit job from a job note the player read: one of the Bandit jobs against a
        /// rival base near them, picked at random. The client already took the note; returns
        /// false, with the reason, when no job started, and the caller gives it back.
        /// </summary>
        internal static bool StartFromNote(EntityPlayer player, out string reply)
        {
            Territory territory = FactionServer.Territory;
            if (TypeOf(player) != ContractType.None)
            {
                reply = "Finish or abandon your current contract first. " + Describe(player, ContractSlot.Regular);
                return false;
            }

            List<ContractOffer> offers = territory != null ? BanditOffers(territory, player, player.position) : new List<ContractOffer>();
            if (offers.Count == 0)
            {
                reply = "The note names a base too far from here. Read it somewhere else.";
                return false;
            }

            ContractOffer pick = offers[Random.Range(0, offers.Count)];
            SetContract(player, ContractSlot.Regular, pick.Type, pick.BaseId, pick.Giver);
            reply = "Bandit job: " + Describe(player, ContractSlot.Regular);
            // The contract window shows the job.
            ContractPicker.SendTo(player, new List<ContractOffer>());
            return true;
        }

        /// <summary>
        /// Starts the contract a player picked from the list. The pick only names a type, a base and
        /// the giver, so it's checked against what the quartermaster would offer right now. Returns
        /// a message for the player.
        /// </summary>
        internal static string Take(EntityPlayer player, ContractType type, int baseId, int giverIndex)
        {
            List<ContractOffer> offers = Offers(player, out string why);
            if (offers.Count == 0)
            {
                return why;
            }

            // The giver too: if the base changed hands since, the same job is a different faction's.
            int pick = offers.FindIndex(o => o.Type == type && o.BaseId == baseId && o.Giver.Index == giverIndex);
            if (pick < 0)
            {
                return "That job isn't on offer any more. Ask the quartermaster again.";
            }

            Faction giver = offers[pick].Giver;
            ContractSlot slot = SlotOf(type);
            Vector3i? poi = null;
            if (IsPoiJob(type))
            {
                // The same place the offer was for: the one nearest the base they're standing in.
                poi = PoiFor(type, FactionServer.Territory.At(player.position, 30f)?.Center ?? player.position)?.Position;
                if (poi == null)
                {
                    return "That job isn't on offer any more. Ask the quartermaster again.";
                }
            }

            SetContract(player, slot, type, baseId, giver, poi);
            return slot == ContractSlot.Story
                ? $"{giver.Name} story contract: " + Describe(player, slot)
                : $"{giver.Name} contract: " + Describe(player, slot);
        }

        internal static string Abandon(EntityPlayer player, ContractSlot slot = ContractSlot.Regular)
        {
            ContractType type = TypeOf(player, slot);
            Faction giver = GiverOf(player, slot);
            if (type == ContractType.None)
            {
                return slot == ContractSlot.Story ? "You have no story contract." : "You have no contract.";
            }

            End(player, slot, ContractOutcome.Dropped);
            if (slot == ContractSlot.Story)
            {
                return "Story contract dropped. It costs you nothing, and you can take it again.";
            }

            if (FactionServer.IsBroken(giver))
            {
                return $"Contract dropped. {giver.Name} has no bases left, so it costs you nothing.";
            }

            if (giver != null)
            {
                Standing.Change(player, giver, -3, "You abandoned a contract.");
            }

            return "Contract abandoned.";
        }

        /// <summary>
        /// Ends every contract a faction gave, online players' and offline ones', at no cost: for
        /// a player faction that disbanded. Players who weren't there hear about it when they're
        /// back. Server only.
        /// </summary>
        internal static void DropGiver(Faction giver)
        {
            string why = $"{giver.Name} disbanded, so your contract with them is over.";
            string whileAway = "While you were away: " + why;
            foreach (EntityPlayer player in GameManager.Instance.World.Players.list.ToList())
            {
                foreach (ContractSlot slot in Slots)
                {
                    if (TypeOf(player, slot) != ContractType.None && GiverOf(player, slot) == giver)
                    {
                        End(player, slot, ContractOutcome.CalledOff, why);
                    }
                }
            }

            foreach (PlayerRecord record in PlayerStore.All)
            {
                foreach (HeldContract job in record.Jobs.Where(j => j.Type != ContractType.None && j.Giver == giver))
                {
                    EndAway(record, job.Type, ContractOutcome.CalledOff, whileAway);
                    job.Clear();
                }
            }
        }

        // A rescue or escort whose person died just after the holder left: it fails, and they hear
        // about it when they're back. Their record is found by the id they played under.
        private static void FailAway(int entityId, ContractSlot slot)
        {
            // Vanilla may have forgotten whose entity id it was already, so ours is kept.
            PlayerRecord record = recordOf.TryGetValue(entityId, out PlayerRecord kept) ? kept
                : PlayerStore.ById(GameManager.Instance.persistentPlayers?.GetPlayerDataFromEntityID(entityId)?.PrimaryId?.CombinedString);
            HeldContract job = record?.Job(slot);
            if (job == null || !(job.Type == ContractType.Rescue || job.Type == ContractType.RescueScientist || job.Type == ContractType.Researcher))
            {
                return;
            }

            EndAway(record, job.Type, ContractOutcome.Failed, $"While you were away: {(job.Type == ContractType.Researcher ? "the researcher" : "the prisoner")} you were after was killed, so your contract failed.");
            job.Clear();
            PlayerStore.Dirty = true;
        }

        /// <summary>
        /// Remembers that a contract ended without its holder there to see it, so they're told
        /// once they're back (<see cref="TellAway"/>). Server only.
        /// </summary>
        internal static void EndAway(PlayerRecord record, ContractType type, ContractOutcome outcome, string why)
        {
            if (record == null || type == ContractType.None)
            {
                return;
            }

            record.EndedAway.Add(new EndedAway { Type = type, Outcome = outcome, Why = why });
            PlayerStore.Dirty = true;
        }

        // A player back in the world hears how the contracts that ended while they were away
        // ended: the journal's popup for each, and the reason in chat.
        private static void TellAway(EntityPlayer player)
        {
            PlayerRecord record = PlayerStore.Of(player);
            if (record.EndedAway.Count == 0)
            {
                return;
            }

            foreach (EndedAway away in record.EndedAway)
            {
                ContractSync.EndedAway(player, away.Type, away.Outcome);
                if (!string.IsNullOrEmpty(away.Why))
                {
                    Standing.Tell(player, away.Why);
                }
            }

            record.EndedAway.Clear();
            PlayerStore.Dirty = true;
        }

        // Ends a player's contract in a slot and tells them how it ended, for the journal's popup,
        // with the reason when there is one. A player who's loading in hears it once they're in.
        private static void End(EntityPlayer player, ContractSlot slot, ContractOutcome outcome, string why = null)
        {
            ContractType type = TypeOf(player, slot);
            // Their game always hears it, so the journal entry closes. Vanilla drops messages to the
            // dead and to players still loading, though, so they get the popup and reason again later.
            ContractSync.Ended(player, slot, type, outcome);
            if (Story.InWorld(player) && player.IsAlive())
            {
                if (why != null)
                {
                    Standing.Notify(player, why);
                }
            }
            else
            {
                EndAway(PlayerStore.Of(player), type, outcome, why);
            }

            // An item on its way to the scientist goes back to them, now or when their game answers.
            if (slot == ContractSlot.Story && handing.TryGetValue(player.entityId, out Handover handover))
            {
                if (handover.Reported > 0)
                {
                    Story.Give(player, handover.Item, handover.Reported);
                }
                else if (handover.Reported < 0)
                {
                    cancelled[player.entityId] = handover.Item;
                }
            }

            bool freed = PlayerStore.Of(player).Job(slot).Freed;
            SetContract(player, slot, ContractType.None, 0, null);
            if (slot == ContractSlot.Regular)
            {
                scouting.Remove(player.entityId);
            }
            else
            {
                handing.Remove(player.entityId);
                droppedFor.Remove(player.entityId);
            }

            BanditJobs.End(player, slot);
            // The contract's officer or captive and the jailers go with it, so repeat contracts
            // don't pile NPCs up at a base that stays loaded. Someone already freed walks off instead.
            (int, ContractSlot) key = Key(player, slot);
            if (targets.TryGetValue(key, out int id))
            {
                targets.Remove(key);
                if (freed && GameManager.Instance.World.GetEntity(id) is EntityCgNpc person && person.IsAlive())
                {
                    Escorts.Release(person, null, null);
                }
                else
                {
                    Despawn(id);
                }
            }

            DespawnJailers(key);
        }

        private static void Despawn(int id)
        {
            if (GameManager.Instance.World.GetEntity(id) is EntityAlive npc && npc.IsAlive())
            {
                Escorts.Forget(id);
                Escorts.GetOut(npc);

                npc.ForceDespawn();
            }
        }

        private static void DespawnJailers((int, ContractSlot) key)
        {
            if (jailers.TryGetValue(key, out List<int> ids))
            {
                jailers.Remove(key);
                ids.ForEach(Despawn);
            }
        }

        // The jailers stay where they are once their prisoner is out, and leave once nobody can
        // see them, rather than vanishing in front of the player.
        private static void ReleaseJailers((int, ContractSlot) key)
        {
            if (jailers.TryGetValue(key, out List<int> ids))
            {
                jailers.Remove(key);
                ids.ForEach(Escorts.Leave);
            }
        }

        // Hands a freed prisoner to Escorts: they walk out with their rescuer, or toward a friendly
        // base, and leave once nobody can see them (#123). Their thanks go first.
        private static void Free(EntityPlayer player, ContractSlot slot, FactionBase from)
        {
            (int, ContractSlot) key = Key(player, slot);
            if (targets.TryGetValue(key, out int id) && GameManager.Instance.World.GetEntity(id) is EntityCgNpc captive && captive.IsAlive())
            {
                targets.Remove(key);
                NpcVoices.Freed(captive);
                Escorts.Release(captive, player, from);
            }

            ReleaseJailers(key);
        }

        // A giver that lost every base still pays for the job. The damage can't hand it the target
        // base, though (Territory.AddStrength): at 0 the base goes to its raiders or falls.
        private static void Complete(EntityPlayer player, ContractSlot slot, FactionBase target, Faction giver)
        {
            ContractType type = TypeOf(player, slot);
            if (type == ContractType.Rescue || type == ContractType.RescueScientist || type == ContractType.Researcher)
            {
                Free(player, slot, target);
            }

            End(player, slot, ContractOutcome.Completed);
            switch (type)
            {
                case ContractType.Assassinate:
                    Standing.Change(player, giver, Pay(type), "Contract complete: the officer is dead.");
                    if (target.Owner != null && giver.IsRivalOf(target.Owner))
                    {
                        FactionServer.AddStrength(target, -30f, giver);
                    }

                    break;
                case ContractType.Rescue:
                    Standing.Change(player, giver, Pay(type), "Contract complete: the prisoner is free.");
                    break;
                case ContractType.Intel:
                    Standing.Change(player, giver, Pay(type), "Contract complete: the intel is in.");
                    if (target.Owner != null && giver.IsRivalOf(target.Owner))
                    {
                        FactionServer.AddStrength(target, -15f, giver);
                    }

                    break;
                case ContractType.Rob:
                    Standing.Change(player, giver, Pay(type), "Job done: the supply chest is robbed.");
                    break;
                case ContractType.Sabotage:
                    Standing.Change(player, giver, Pay(type), "Job done: the generator is wrecked.");
                    if (target.Owner != null && giver.IsRivalOf(target.Owner))
                    {
                        FactionServer.AddStrength(target, -SabotageStrength, giver);
                    }

                    break;
                default:
                    CompleteStory(player, type, target, giver);
                    break;
            }
        }

        private static void Fail(EntityPlayer player, ContractSlot slot, string why)
        {
            Faction giver = GiverOf(player, slot);
            if (slot == ContractSlot.Story)
            {
                // Story contracts can be dropped for nothing, so failing one costs nothing either.
                End(player, slot, ContractOutcome.Failed, $"Story contract failed: {why} You can take it again.");
                return;
            }

            // A holder who can't see it now (dead, loading) hears why later with the popup.
            End(player, slot, ContractOutcome.Failed, Story.InWorld(player) && player.IsAlive() ? null : $"Contract failed: {why}");
            if (FactionServer.IsBroken(giver))
            {
                Standing.Notify(player, $"Contract over: {why} {giver.Name} has no bases left, so it costs you nothing.");
            }
            else if (giver != null)
            {
                Standing.Change(player, giver, -5, $"Contract failed: {why}");
            }
            else
            {
                Standing.Notify(player, $"Contract failed: {why}");
            }
        }

        internal static void Update()
        {
            float now = Time.time;
            Escorts.SyncRiders();
            if (now < nextUpdate)
            {
                return;
            }

            nextUpdate = now + UpdateSeconds;
            World world = GameManager.Instance.World;

            // A player who left takes their contract's NPCs with them; the contract itself is
            // kept on the server and spawns new ones when they come back.
            foreach ((int, ContractSlot) gone in targets.Keys.Concat(jailers.Keys).Distinct().Where(key => !(world.GetEntity(key.Item1) is EntityPlayer)).ToList())
            {
                if (targets.TryGetValue(gone, out int id))
                {
                    targets.Remove(gone);
                    // Left bleeding out, they'd come back whole: they're lost, as if they'd died.
                    if (Downed.IsDowned(id))
                    {
                        FailAway(gone.Item1, gone.Item2);
                    }

                    Despawn(id);
                }

                if (jailers.TryGetValue(gone, out List<int> ids))
                {
                    jailers.Remove(gone);
                    ids.ForEach(Despawn);
                }
            }

            BanditJobs.ForgetAbsent(world);
            Escorts.Update(now);
            foreach (int gone in arrived.Keys.Concat(handing.Keys).Concat(cancelled.Keys).Concat(droppedFor).Distinct().Where(id => !(world.GetEntity(id) is EntityPlayer p && Story.InWorld(p))).ToList())
            {
                arrived.Remove(gone);
                handing.Remove(gone);
                cancelled.Remove(gone);
                droppedFor.Remove(gone);
            }

            // Kept a little longer than arrived: until the left player's people are gone too (above).
            foreach (int gone in recordOf.Keys.Where(id => !(world.GetEntity(id) is EntityPlayer) && !targets.Keys.Any(k => k.Item1 == id)).ToList())
            {
                recordOf.Remove(gone);
            }

            // Jailers whose faction lost its last base leave like its other stragglers. The job
            // goes on: the prisoner is just less guarded.
            foreach (List<int> ids in jailers.Values)
            {
                ids.RemoveAll(id =>
                {
                    if (!(world.GetEntity(id) is EntityCgNpc jailer) || !FactionServer.IsBroken(jailer.Faction) || !NpcSpawner.Withdraws(jailer, now))
                    {
                        return false;
                    }

                    jailer.ForceDespawn();
                    return true;
                });
            }

            foreach (EntityPlayer player in world.Players.list.ToList())
            {
                // Not while they're loading in: what happens to their contracts is told once
                // they can see it (#128).
                if (!Story.InWorld(player))
                {
                    continue;
                }

                // Vanilla drops messages to the dead, so they hear it once they're back.
                if (!player.IsAlive())
                {
                    continue;
                }

                if (!arrived.TryGetValue(player.entityId, out float since))
                {
                    arrived[player.entityId] = since = now;
                    recordOf[player.entityId] = PlayerStore.Of(player);
                }

                if (now - since >= AwayNewsDelay)
                {
                    TellAway(player);
                }

                foreach (ContractSlot slot in Slots)
                {
                    UpdateJob(player, slot);
                }
            }

            // The journal and tracker on each holder's client follow what happened above.
            ContractSync.Update(world);
        }

        private static void UpdateJob(EntityPlayer player, ContractSlot slot)
        {
            ContractType type = TypeOf(player, slot);
            if (type == ContractType.None)
            {
                return;
            }

            World world = GameManager.Instance.World;
            FactionBase target = FactionServer.Territory.Find(BaseOf(player, slot));
            Faction giver = GiverOf(player, slot);
            if (IsPoiJob(type) && giver != null)
            {
                UpdatePoiJob(player, type, giver);
                return;
            }

            if (target == null || giver == null)
            {
                End(player, slot, ContractOutcome.CalledOff, "Your contract was called off: its target is gone.");
                return;
            }

            if (slot == ContractSlot.Story)
            {
                UpdateStory(player, type, target, giver);
                return;
            }

            if (BaseChanged(player, slot, target, giver))
            {
                return;
            }

            float distance = target.DistanceTo(player.position);
            (int, ContractSlot) key = Key(player, slot);
            switch (type)
            {
                case ContractType.Intel:
                    UpdateIntel(player, target, giver, distance);
                    break;
                case ContractType.Assassinate:
                    // The base changed hands: the old owner's officer no longer runs it. The
                    // new owner's officer takes over, and a fallen base has nobody left.
                    if (targets.TryGetValue(key, out int officerId) && world.GetEntity(officerId) is EntityCgNpc officer && officer.IsAlive() && officer.Faction != target.Owner)
                    {
                        targets.Remove(key);
                        officer.ForceDespawn();
                    }

                    if (target.Owner == null)
                    {
                        End(player, slot, ContractOutcome.CalledOff, "Your contract was called off: the target base fell.");
                    }
                    else if (distance <= SpawnRange)
                    {
                        EnsureTarget(player, slot, target, target.Owner, NpcRole.Officer, "The officer is somewhere in the base.");
                    }

                    break;
                case ContractType.Rescue:
                    if (distance <= SpawnRange)
                    {
                        EntityAlive captive = EnsureTarget(player, slot, target, giver, NpcRole.Captive, "The prisoner is held somewhere in the base. Clear the guards near them.");
                        if (CanFree(player, giver, captive))
                        {
                            Complete(player, slot, target, giver);
                        }
                    }

                    break;
                case ContractType.Rob:
                case ContractType.Sabotage:
                    // A fallen base has no supply chest to rob, nor anyone to hurt.
                    if (target.Owner == null)
                    {
                        End(player, slot, ContractOutcome.CalledOff, "Your job was called off: the target base fell.");
                    }
                    else if (type == ContractType.Rob)
                    {
                        BanditJobs.UpdateRob(player, target, distance <= SpawnRange);
                    }
                    else if (BanditJobs.UpdateWreck(player, slot, target, distance <= SpawnRange, BanditJobs.GeneratorBlock, false,
                        "The generator to destroy is marked on your compass, near the quartermaster."))
                    {
                        Complete(player, slot, target, giver);
                    }

                    break;
            }
        }

        // A fallen base can still be worked. Taken by the giver's side, the job's done; taken by
        // anyone else who isn't the giver's rival, it's called off. True when the job ended.
        private static bool BaseChanged(EntityPlayer player, ContractSlot slot, FactionBase target, Faction giver)
        {
            if (target.Owner == null || giver.IsRivalOf(target.Owner))
            {
                return false;
            }

            if (target.Owner == giver || giver.IsAllyOf(target.Owner))
            {
                Complete(player, slot, target, giver);
            }
            else
            {
                End(player, slot, ContractOutcome.CalledOff, "Your contract was called off: the target base changed hands.");
            }

            return true;
        }

        private static void UpdateIntel(EntityPlayer player, FactionBase target, Faction giver, float distance)
        {
            if (distance > IntelRange)
            {
                scouting.Remove(player.entityId);
                return;
            }

            scouting.TryGetValue(player.entityId, out float held);
            if (held == 0f)
            {
                Standing.Notify(player, $"Scouting {target.Label}. Stay within {IntelRange:0} m.");
            }

            held += UpdateSeconds;
            scouting[player.entityId] = held;
            if (held >= IntelSeconds)
            {
                Complete(player, ContractSlot.Regular, target, giver);
            }
        }

        // Spawns the officer or captive for a player's contract if it isn't there yet.
        private static EntityAlive EnsureTarget(EntityPlayer player, ContractSlot slot, FactionBase target, Faction faction, NpcRole role, string hint)
        {
            World world = GameManager.Instance.World;
            (int, ContractSlot) key = Key(player, slot);
            if (targets.TryGetValue(key, out int id) && world.GetEntity(id) is EntityAlive existing && existing.IsAlive())
            {
                return existing;
            }

            if (!Npcs.FindFloor(target, 3f, Mathf.Max(6f, target.Radius * 0.7f), out Vector3 pos))
            {
                return null;
            }

            EntityCgNpc npc = Npcs.Spawn(faction, role, pos);
            if (npc == null)
            {
                return null;
            }

            targets[key] = npc.entityId;
            Standing.Notify(player, hint);
            if (role == NpcRole.Captive)
            {
                // A couple of jailers stay next to the prisoner, who stays put. A new prisoner
                // gets new jailers; any left from the last one go.
                DespawnJailers(key);
                List<int> ids = new List<int>();
                for (int i = 0; i < 2; i++)
                {
                    EntityCgNpc jailer = Npcs.Spawn(target.Owner, NpcRole.Ranged, Npcs.Beside(pos, new Vector3(2f * (i == 0 ? 1 : -1), 0f, 1f)));
                    if (jailer != null)
                    {
                        jailer.SetPost(pos, 4f, false);
                        ids.Add(jailer.entityId);
                    }
                }

                jailers[key] = ids;
            }
            else
            {
                // The officer walks around a small part of the base.
                npc.SetPost(pos, 8f, false);
            }

            return npc;
        }

        // Whether the player has reached a captive with no guards close enough to stop them.
        private static bool CanFree(EntityPlayer player, Faction giver, EntityAlive captive)
        {
            if (captive == null || (captive.position - player.position).sqrMagnitude > RescueRange * RescueRange)
            {
                return false;
            }

            if (GuardsNear(captive, giver) > 0)
            {
                Standing.Notify(player, "Guards are still too close to the prisoner.");
                return false;
            }

            return true;
        }

        /// <summary>
        /// Completes a robbery when its holder took something out of the target base's supply
        /// chest: <paramref name="before"/> is what it held when they opened it, and
        /// <paramref name="after"/> what it holds now, by item.
        /// </summary>
        internal static void OnChestChanged(EntityPlayer player, Vector3i chest, Dictionary<string, int> before, Dictionary<string, int> after)
        {
            // Not once the base fell or changed hands: the next update calls the job off or pays it.
            if (TypeOf(player) != ContractType.Rob || !(FactionServer.Territory.Find(BaseOf(player)) is FactionBase target) || target.Chest != chest
                || target.Owner == null || !(GiverOf(player)?.IsRivalOf(target.Owner) ?? false))
            {
                return;
            }

            if (before.Any(kv => (after.TryGetValue(kv.Key, out int left) ? left : 0) < kv.Value) && GiverOf(player) is Faction giver)
            {
                Complete(player, ContractSlot.Regular, target, giver);
            }
        }

        /// <summary>
        /// Completes assassinations the holder carried out and fails rescues and escorts when the
        /// person dies. An officer killed by anyone else is replaced: EnsureTarget spawns a new one.
        /// </summary>
        internal static void OnNpcKilled(EntityAlive killed, EntityPlayer killer)
        {
            World world = GameManager.Instance.World;
            Escorts.Forget(killed.entityId);
            foreach (KeyValuePair<(int, ContractSlot), int> entry in targets.ToList())
            {
                if (entry.Value != killed.entityId)
                {
                    continue;
                }

                if (!(world.GetEntity(entry.Key.Item1) is EntityPlayer holder))
                {
                    // The holder left a moment ago, before the next update took their people away.
                    targets.Remove(entry.Key);
                    FailAway(entry.Key.Item1, entry.Key.Item2);
                    recordOf.Remove(entry.Key.Item1);
                    continue;
                }

                ContractSlot slot = entry.Key.Item2;
                targets.Remove(entry.Key);
                FactionBase target = FactionServer.Territory.Find(BaseOf(holder, slot));
                Faction giver = GiverOf(holder, slot);
                ContractType type = TypeOf(holder, slot);
                if (type == ContractType.Assassinate && target != null && giver != null)
                {
                    if (killer == holder)
                    {
                        Complete(holder, slot, target, giver);
                    }
                    else
                    {
                        Standing.Notify(holder, "Someone else got the officer. A replacement has taken over.");
                    }
                }
                else if (type == ContractType.Rescue || type == ContractType.RescueScientist)
                {
                    Fail(holder, slot, "the prisoner was killed.");
                }
                else if (type == ContractType.Researcher)
                {
                    Fail(holder, slot, "the researcher was killed.");
                }
            }
        }
    }
}
