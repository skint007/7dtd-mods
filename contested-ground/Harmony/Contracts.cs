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
    }

    /// <summary>A contract a quartermaster has on offer: what to do, at which base, for whom.</summary>
    internal struct ContractOffer
    {
        internal ContractType Type;
        internal int BaseId;
        internal Faction Giver;
    }

    /// <summary>
    /// Faction contracts: jobs a quartermaster hands out against a rival base. Server only,
    /// except that clients read the contract cvars for the faction screen. The quest journal,
    /// tracker and markers show what <see cref="ViewOf"/> builds (ContractSteps.cs), which
    /// <see cref="ContractSync"/> sends to the holder.
    ///
    /// Bandit jobs (robbing a supply chest, sabotage, springing a Bandit prisoner) also come
    /// from the dead drops at traders and from job notes, at any Bandit rank, against rival
    /// bases near the player (<see cref="BanditJobs"/>).
    ///
    /// The server keeps the contract in <see cref="PlayerStore"/> and copies it to player cvars
    /// for the client: cgContract (type), cgContractBase (target base id) and cgContractGiver
    /// (giver faction index). The officer
    /// or captive only spawns once the player is near the target, and respawns if the player
    /// leaves and comes back.
    /// </summary>
    internal static partial class Contracts
    {
        internal const string TypeCVar = "cgContract";
        internal const string BaseCVar = "cgContractBase";
        internal const string GiverCVar = "cgContractGiver";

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

        /// <summary>The standing a finished contract of a type pays its giver.</summary>
        internal static int Pay(ContractType type) => type switch
        {
            ContractType.Assassinate => 20,
            ContractType.Rescue => 15,
            ContractType.Intel => 10,
            _ => BanditJobStanding,
        };

        private static readonly ContractType[] QuartermasterTypes = { ContractType.Assassinate, ContractType.Rescue, ContractType.Intel };
        // The Bandit jobs, offered by dead drops and the Bandit quartermaster, and started by notes.
        internal static readonly ContractType[] BanditTypes = { ContractType.Rob, ContractType.Sabotage, ContractType.Rescue };
        private static readonly ContractType[] BanditQuartermasterTypes = QuartermasterTypes.Union(BanditTypes).ToArray();

        // Player entity id -> spawned officer or captive entity id.
        private static readonly Dictionary<int, int> targets = new Dictionary<int, int>();
        // Player entity id -> the captive's jailers.
        private static readonly Dictionary<int, List<int>> jailers = new Dictionary<int, List<int>>();
        // Player entity id -> seconds spent scouting.
        private static readonly Dictionary<int, float> scouting = new Dictionary<int, float>();
        private static float nextUpdate;

        /// <summary>
        /// Whether a player is working an assassination or rescue at this base right now. Its
        /// guards stop refilling meanwhile, so clearing them is possible.
        /// </summary>
        internal static bool UnderContract(FactionBase b)
        {
            foreach (EntityPlayer player in GameManager.Instance.World.Players.list)
            {
                ContractType type = TypeOf(player);
                if ((type == ContractType.Assassinate || type == ContractType.Rescue) && BaseOf(player) == b.Id && b.DistanceTo(player.position) <= SpawnRange)
                {
                    return true;
                }
            }

            return false;
        }

        internal static void Clear()
        {
            targets.Clear();
            jailers.Clear();
            scouting.Clear();
            BanditJobs.Clear();
            DeadDrops.Clear();
            ContractSync.Clear();
        }

        internal static ContractType TypeOf(EntityPlayer player) => PlayerStore.Active
            ? PlayerStore.Of(player).Contract
            : (ContractType)Mathf.RoundToInt(player.Buffs.GetCustomVar(TypeCVar));

        internal static int BaseOf(EntityPlayer player) => PlayerStore.Active
            ? PlayerStore.Of(player).ContractBase
            : Mathf.RoundToInt(player.Buffs.GetCustomVar(BaseCVar));

        internal static Faction GiverOf(EntityPlayer player) => PlayerStore.Active
            ? PlayerStore.Of(player).ContractGiver
            : Factions.ByIndex(Mathf.RoundToInt(player.Buffs.GetCustomVar(GiverCVar)));

        /// <summary>
        /// The block a Bandit job points at (the supply chest to rob, the generator to wreck), once
        /// the server has found or placed it, for the map marker. Null until then.
        /// </summary>
        internal static Vector3i? TargetOf(EntityPlayer player)
        {
            if (PlayerStore.Active)
            {
                return PlayerStore.Of(player).ContractTarget;
            }

            int y = Mathf.RoundToInt(player.Buffs.GetCustomVar(TargetYCVar));
            return y == 0 ? (Vector3i?)null : new Vector3i(Mathf.RoundToInt(player.Buffs.GetCustomVar(TargetXCVar)), y - 1, Mathf.RoundToInt(player.Buffs.GetCustomVar(TargetZCVar)));
        }

        // The target's position for the client. Y is stored plus 1, so 0 means none.
        internal const string TargetXCVar = "cgContractTX";
        internal const string TargetYCVar = "cgContractTY";
        internal const string TargetZCVar = "cgContractTZ";

        /// <summary>Points the player's map marker at a Bandit job's target block, or back at the base. Server only.</summary>
        internal static void SetTarget(EntityPlayer player, Vector3i? pos)
        {
            PlayerRecord record = PlayerStore.Of(player);
            if (record.ContractTarget != pos)
            {
                record.ContractTarget = pos;
                PlayerStore.Push(player);
            }
        }

        // Sets a player's contract, or clears it with ContractType.None. Server only.
        private static void SetContract(EntityPlayer player, ContractType type, int baseId, Faction giver)
        {
            PlayerRecord record = PlayerStore.Of(player);
            record.Contract = type;
            record.ContractBase = baseId;
            record.ContractGiver = giver;
            record.ContractTarget = null;
            PlayerStore.Changed(player);
            // A robbery counts only what's taken from here on, even from a chest already open.
            SupplyChest.Rebase(player.entityId);
            if (type != ContractType.None)
            {
                ContractSync.Begin(player);
            }
        }

        /// <summary>Describes a player's contract, or says they have none.</summary>
        internal static string Describe(EntityPlayer player)
        {
            ContractType type = TypeOf(player);
            FactionBase target = FactionServer.Territory?.Find(BaseOf(player));
            if (type == ContractType.None || target == null)
            {
                return "You have no contract.";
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
        /// The contracts on offer where the player stands right now. At a Bandit dead drop: the
        /// Bandit jobs against the rival bases nearest the player, at any rank. Otherwise the
        /// quartermaster of the base the player is standing in: every type against each of the
        /// giver's nearest rival bases, plus the Bandit jobs at a Bandit base. Empty, with the
        /// reason in <paramref name="why"/>, when there's nothing on offer.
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

            if (TypeOf(player) != ContractType.None)
            {
                why = "Finish or abandon your current contract first. " + Describe(player);
                return none;
            }

            if (DeadDrops.Near(player.position))
            {
                List<ContractOffer> jobs = BanditOffers(territory, player, player.position);
                why = jobs.Count == 0 ? "The dead drop is empty: no rival base is close enough for a Bandit job." : null;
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

            // Measured from the base, so where the player stands in it doesn't change the list.
            List<ContractOffer> offers = OffersFrom(territory, giver, here.Center, giver == BanditJobs.Bandits ? BanditQuartermasterTypes : QuartermasterTypes, Standing.MemberOf(player));
            why = offers.Count == 0 ? $"{giver.Name} has no rival bases close enough for a job right now." : null;
            return offers;
        }

        // The Bandit jobs against the rival bases nearest a spot. Like every offer, they leave out
        // the player's own faction: nobody is sent against their own people.
        private static List<ContractOffer> BanditOffers(Territory territory, EntityPlayer player, Vector3 pos) =>
            OffersFrom(territory, BanditJobs.Bandits, pos, BanditTypes, Standing.MemberOf(player));

        // Each of the types against each of the giver's nearest rival bases, except those of
        // the player's own faction (spare).
        private static List<ContractOffer> OffersFrom(Territory territory, Faction giver, Vector3 pos, ContractType[] types, Faction spare)
        {
            List<ContractOffer> offers = new List<ContractOffer>();
            IEnumerable<FactionBase> targets = territory.Bases
                .Where(b => b.Owner != null && giver.IsRivalOf(b.Owner) && b.Owner != spare && b.DistanceTo(pos) <= MaxTargetDistance)
                .OrderBy(b => b.DistanceTo(pos))
                .Take(OfferBases);
            foreach (FactionBase target in targets)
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
                reply = "Finish or abandon your current contract first. " + Describe(player);
                return false;
            }

            List<ContractOffer> offers = territory != null ? BanditOffers(territory, player, player.position) : new List<ContractOffer>();
            if (offers.Count == 0)
            {
                reply = "The note names a base too far from here. Read it somewhere else.";
                return false;
            }

            ContractOffer pick = offers[Random.Range(0, offers.Count)];
            SetContract(player, pick.Type, pick.BaseId, pick.Giver);
            reply = "Bandit job: " + Describe(player);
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
            SetContract(player, type, baseId, giver);
            return $"{giver.Name} contract: " + Describe(player);
        }

        internal static string Abandon(EntityPlayer player)
        {
            ContractType type = TypeOf(player);
            Faction giver = GiverOf(player);
            if (type == ContractType.None)
            {
                return "You have no contract.";
            }

            End(player, ContractOutcome.Dropped);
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
        /// a player faction that disbanded. Server only.
        /// </summary>
        internal static void DropGiver(Faction giver)
        {
            foreach (EntityPlayer player in GameManager.Instance.World.Players.list.ToList())
            {
                if (TypeOf(player) != ContractType.None && GiverOf(player) == giver)
                {
                    End(player, ContractOutcome.CalledOff);
                    Standing.Notify(player, $"{giver.Name} disbanded, so your contract with them is over.");
                }
            }

            foreach (PlayerRecord record in PlayerStore.All.Where(r => r.ContractGiver == giver))
            {
                record.Contract = ContractType.None;
                record.ContractBase = 0;
                record.ContractGiver = null;
                record.ContractTarget = null;
            }
        }

        // Ends a player's contract and tells their client how it ended, for the journal's popup.
        private static void End(EntityPlayer player, ContractOutcome outcome = ContractOutcome.CalledOff)
        {
            ContractSync.Ended(player, TypeOf(player), outcome);
            SetContract(player, ContractType.None, 0, null);
            scouting.Remove(player.entityId);
            BanditJobs.End(player);
            // The contract's officer or captive and the jailers go with it, so repeat contracts
            // don't pile NPCs up at a base that stays loaded.
            if (targets.TryGetValue(player.entityId, out int id))
            {
                targets.Remove(player.entityId);
                Despawn(id);
            }

            DespawnJailers(player);
        }

        private static void Despawn(int id)
        {
            if (GameManager.Instance.World.GetEntity(id) is EntityAlive npc && npc.IsAlive())
            {
                npc.ForceDespawn();
            }
        }

        private static void DespawnJailers(EntityPlayer player)
        {
            if (jailers.TryGetValue(player.entityId, out List<int> ids))
            {
                jailers.Remove(player.entityId);
                ids.ForEach(Despawn);
            }
        }

        // A giver that lost every base still pays for the job. The damage can't hand it the target
        // base, though (Territory.AddStrength): at 0 the base goes to its raiders or falls.
        private static void Complete(EntityPlayer player, FactionBase target, Faction giver)
        {
            ContractType type = TypeOf(player);
            End(player, ContractOutcome.Completed);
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
            }
        }

        private static void Fail(EntityPlayer player, string why)
        {
            Faction giver = GiverOf(player);
            End(player, ContractOutcome.Failed);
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
            if (now < nextUpdate)
            {
                return;
            }

            nextUpdate = now + UpdateSeconds;
            World world = GameManager.Instance.World;

            // A player who left takes their contract's NPCs with them; the contract itself is
            // kept on the server and spawns new ones when they come back.
            foreach (int gone in targets.Keys.Concat(jailers.Keys).Distinct().Where(id => !(world.GetEntity(id) is EntityPlayer)).ToList())
            {
                if (targets.TryGetValue(gone, out int id))
                {
                    targets.Remove(gone);
                    Despawn(id);
                }

                if (jailers.TryGetValue(gone, out List<int> ids))
                {
                    jailers.Remove(gone);
                    ids.ForEach(Despawn);
                }
            }

            BanditJobs.ForgetAbsent(world);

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
                ContractType type = TypeOf(player);
                if (type == ContractType.None || !player.IsAlive())
                {
                    continue;
                }

                FactionBase target = FactionServer.Territory.Find(BaseOf(player));
                Faction giver = GiverOf(player);
                if (target == null || giver == null)
                {
                    End(player);
                    continue;
                }

                // A fallen base can still be worked. Taken by the giver's side, the job's done;
                // taken by anyone else who isn't the giver's rival, it's called off.
                if (target.Owner != null && !giver.IsRivalOf(target.Owner))
                {
                    if (target.Owner == giver || giver.IsAllyOf(target.Owner))
                    {
                        Complete(player, target, giver);
                    }
                    else
                    {
                        End(player);
                        Standing.Notify(player, "Your contract was called off: the target base changed hands.");
                    }

                    continue;
                }

                float distance = target.DistanceTo(player.position);
                switch (type)
                {
                    case ContractType.Intel:
                        UpdateIntel(player, target, giver, distance);
                        break;
                    case ContractType.Assassinate:
                        // The base changed hands: the old owner's officer no longer runs it. The
                        // new owner's officer takes over, and a fallen base has nobody left.
                        if (targets.TryGetValue(player.entityId, out int officerId) && world.GetEntity(officerId) is EntityCgNpc officer && officer.IsAlive() && officer.Faction != target.Owner)
                        {
                            targets.Remove(player.entityId);
                            officer.ForceDespawn();
                        }

                        if (target.Owner == null)
                        {
                            End(player);
                            Standing.Notify(player, "Your contract was called off: the target base fell.");
                        }
                        else if (distance <= SpawnRange)
                        {
                            EnsureTarget(player, target, target.Owner, NpcRole.Officer, "The officer is somewhere in the base.");
                        }

                        break;
                    case ContractType.Rescue:
                        if (distance <= SpawnRange)
                        {
                            EntityAlive captive = EnsureTarget(player, target, giver, NpcRole.Captive, "The prisoner is held somewhere in the base. Clear the guards near them.");
                            CheckRescue(player, target, giver, captive);
                        }

                        break;
                    case ContractType.Rob:
                    case ContractType.Sabotage:
                        // A fallen base has no supply chest to rob, nor anyone to hurt.
                        if (target.Owner == null)
                        {
                            End(player);
                            Standing.Notify(player, "Your job was called off: the target base fell.");
                        }
                        else if (type == ContractType.Rob)
                        {
                            BanditJobs.UpdateRob(player, target, distance <= SpawnRange);
                        }
                        else if (BanditJobs.UpdateSabotage(player, target, distance <= SpawnRange))
                        {
                            Complete(player, target, giver);
                        }

                        break;
                }
            }

            // The journal and tracker on each holder's client follow what happened above.
            ContractSync.Update(world);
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
                Complete(player, target, giver);
            }
        }

        // Spawns the officer or captive for a player's contract if it isn't there yet.
        private static EntityAlive EnsureTarget(EntityPlayer player, FactionBase target, Faction faction, NpcRole role, string hint)
        {
            World world = GameManager.Instance.World;
            if (targets.TryGetValue(player.entityId, out int id) && world.GetEntity(id) is EntityAlive existing && existing.IsAlive())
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

            targets[player.entityId] = npc.entityId;
            Standing.Notify(player, hint);
            if (role == NpcRole.Captive)
            {
                // A couple of jailers stay next to the prisoner, who stays put. A new prisoner
                // gets new jailers; any left from the last one go.
                DespawnJailers(player);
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

                jailers[player.entityId] = ids;
            }
            else
            {
                // The officer walks around a small part of the base.
                npc.SetPost(pos, 8f, false);
            }

            return npc;
        }

        private static void CheckRescue(EntityPlayer player, FactionBase target, Faction giver, EntityAlive captive)
        {
            if (captive == null || (captive.position - player.position).sqrMagnitude > RescueRange * RescueRange)
            {
                return;
            }

            if (GuardsNear(captive, giver) > 0)
            {
                Standing.Notify(player, "Guards are still too close to the prisoner.");
                return;
            }

            captive.ForceDespawn();
            Complete(player, target, giver);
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
                Complete(player, target, giver);
            }
        }

        /// <summary>
        /// Completes assassinations the holder carried out and fails rescues when the prisoner
        /// dies. An officer killed by anyone else is replaced: EnsureTarget spawns a new one.
        /// </summary>
        internal static void OnNpcKilled(EntityAlive killed, EntityPlayer killer)
        {
            World world = GameManager.Instance.World;
            foreach (KeyValuePair<int, int> entry in targets.ToList())
            {
                if (entry.Value != killed.entityId || !(world.GetEntity(entry.Key) is EntityPlayer holder))
                {
                    continue;
                }

                targets.Remove(entry.Key);
                FactionBase target = FactionServer.Territory.Find(BaseOf(holder));
                Faction giver = GiverOf(holder);
                if (TypeOf(holder) == ContractType.Assassinate && target != null && giver != null)
                {
                    if (killer == holder)
                    {
                        Complete(holder, target, giver);
                    }
                    else
                    {
                        Standing.Notify(holder, "Someone else got the officer. A replacement has taken over.");
                    }
                }
                else if (TypeOf(holder) == ContractType.Rescue)
                {
                    Fail(holder, "the prisoner was killed.");
                }
            }
        }
    }
}
