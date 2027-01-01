using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// The contract types, one class each: everything a type knows is here, from what it pays and
    /// how the window words it to what counts as done. The rest of <see cref="Contracts"/> asks
    /// the kind and never names a type. The slots, starting and ending a contract, its officer or
    /// prisoner and the update loop are shared and live in Contracts.cs.
    ///
    /// A new type: a value at the end of <see cref="ContractType"/> (saves hold the numbers), a class
    /// here in <see cref="kinds"/>, and a quest class in Config/quests.xml (cg_contract_ plus the type
    /// in lower case) with its Localization line. Who offers it is in <see cref="Offers"/> or
    /// <see cref="StoryOffers"/>.
    /// </summary>
    internal static partial class Contracts
    {
        /// <summary>A contract someone holds, as the server works on it.</summary>
        private readonly struct Job
        {
            internal readonly EntityPlayer Player;
            internal readonly ContractSlot Slot;
            // The base it's about. Null for a story POI job.
            internal readonly FactionBase Target;
            internal readonly Faction Giver;
            // Someone else's job already did this one's damage: it pays, but the target isn't hurt again.
            internal readonly bool Repeat;

            internal Job(EntityPlayer player, ContractSlot slot, FactionBase target, Faction giver, bool repeat = false)
            {
                Player = player;
                Slot = slot;
                Target = target;
                Giver = giver;
                Repeat = repeat;
            }

            /// <summary>What a player holds in a slot. Its type may be None, and its base or giver gone.</summary>
            internal static Job Of(EntityPlayer player, ContractSlot slot) =>
                new Job(player, slot, FactionServer.Territory?.Find(BaseOf(player, slot)), GiverOf(player, slot));

            internal Job AsRepeat(bool repeat) => new Job(Player, Slot, Target, Giver, repeat);

            internal ContractKind Kind => KindOf(TypeOf(Player, Slot));

            internal HeldContract Held => PlayerStore.Of(Player).Job(Slot);

            internal float Distance => Target.DistanceTo(Player.position);

            /// <summary>Close enough to the target base for its officer, prisoner or generator to be there.</summary>
            internal bool Near => Distance <= SpawnRange;

            /// <summary>Whether a rival of the giver holds the target base.</summary>
            internal bool RivalHeld => Target?.Owner != null && Giver.IsRivalOf(Target.Owner);
        }

        private abstract class ContractKind
        {
            internal abstract ContractType Type { get; }

            /// <summary>The standing the finished contract pays its giver.</summary>
            internal abstract int Pay { get; }

            internal virtual ContractSlot Slot => ContractSlot.Regular;

            /// <summary>Whether it sends the player to a story POI rather than a base.</summary>
            internal virtual bool AtStoryPoi => false;

            /// <summary>
            /// What the player is called the person they're after ("the prisoner"), for a contract
            /// that fails when that person dies. Null when it doesn't.
            /// </summary>
            internal virtual string Person => null;

            /// <summary>
            /// Whether the target base's guards stop refilling while the holder works there, so
            /// clearing them is possible.
            /// </summary>
            internal virtual bool HoldsReinforcements(HeldContract held) => false;

            /// <summary>
            /// The contract window's words, on offer or held: <paramref name="where"/> is the target
            /// base <paramref name="b"/> with how far it is. Client and server. A story POI job has no base.
            /// </summary>
            internal abstract void OfferText(Faction giver, BaseView b, string where, out string title, out string job, out string reward);

            /// <summary>What to do and where, for chat. Null when its place is gone. Server only.</summary>
            internal abstract string Describe(Job job);

            /// <summary>The story POI a job offered at a spot goes to. Null when there's none, or it isn't that kind.</summary>
            internal virtual StoryPoi PoiFor(Vector3 from) => null;

            /// <summary>Moves the contract on, every couple of seconds while its holder is in the world. Server only.</summary>
            internal abstract void Update(Job job);

            /// <summary>The journal entry's description, steps, waypoint and marker. Server only.</summary>
            internal abstract void View(ContractView view, Job job, string at, string from);

            /// <summary>The contract is done and has left its slot: pays for it. Server only.</summary>
            internal abstract void Paid(Job job);

            /// <summary>Its officer died. Only for kinds without a <see cref="Person"/>. Server only.</summary>
            internal virtual void OfficerKilled(Job job, bool byHolder)
            {
            }
        }

        private static readonly Dictionary<ContractType, ContractKind> kinds = new ContractKind[]
        {
            new Assassination(), new Rescue(), new Intel(), new Robbery(), new Sabotage(), new Raid(),
            new ScientistRescue(), new ResearcherEscort(), new ResearchTheft(), new LabSabotage(), new DataRecovery(), new StrainRecovery(),
        }.ToDictionary(k => k.Type);

        // Null for None, and for a type this version doesn't know (a newer save, a stale cvar).
        private static ContractKind KindOf(ContractType type) => kinds.TryGetValue(type, out ContractKind kind) ? kind : null;

        /// <summary>The standing a finished contract of a type pays its giver.</summary>
        internal static int Pay(ContractType type) => KindOf(type)?.Pay ?? 0;

        /// <summary>The slot a contract type is held in.</summary>
        internal static ContractSlot SlotOf(ContractType type) => KindOf(type)?.Slot ?? ContractSlot.Regular;

        /// <summary>Whether a contract type sends the player to a story POI rather than a base.</summary>
        internal static bool IsPoiJob(ContractType type) => KindOf(type)?.AtStoryPoi ?? false;

        /// <summary>
        /// Describes a contract, held or on offer: its type as the title, the job with where the target
        /// base is from <paramref name="from"/>, and the reward. A story POI job needs no base. False
        /// when there's nothing to describe. Client and server.
        /// </summary>
        internal static bool OfferText(ContractType type, Faction giver, BaseView? target, Vector3 from, out string title, out string job, out string reward)
        {
            title = job = reward = "";
            ContractKind kind = KindOf(type);
            if (kind == null || giver == null || (!kind.AtStoryPoi && !target.HasValue))
            {
                return false;
            }

            BaseView b = target ?? default;
            string where = kind.AtStoryPoi ? "" : $"{FactionInfo.BaseName(b)}, {FactionInfo.Where(from, b.Center)}";
            kind.OfferText(giver, b, where, out title, out job, out reward);
            // Work for the Bandits costs standing with everyone they fight, so say so.
            if (giver == BanditJobs.Bandits && !kind.AtStoryPoi)
            {
                reward += $" Everyone else drops {Mathf.RoundToInt(kind.Pay * Factions.RivalShare)}.";
            }

            return true;
        }

        private static string Standings(int pay, Faction giver) => $"{pay} standing with {FactionInfo.Name(giver)}";

        // Regular contracts.

        private sealed class Assassination : ContractKind
        {
            private const float Damage = 30f;

            internal override ContractType Type => ContractType.Assassinate;

            internal override int Pay => 20;

            internal override bool HoldsReinforcements(HeldContract held) => true;

            internal override void OfferText(Faction giver, BaseView b, string where, out string title, out string job, out string reward)
            {
                title = "Assassination";
                job = $"Kill the officer at {where}.";
                reward = $"{Standings(Pay, giver)}, and the base loses {Damage:0} strength.";
            }

            internal override string Describe(Job job) => Marked(job, $"Kill the officer at {job.Target.Label}");

            internal override void Update(Job job)
            {
                if (BaseChanged(job))
                {
                    return;
                }

                // The base changed hands: the old owner's officer no longer runs it. The
                // new owner's officer takes over, and a fallen base has nobody left.
                (int, ContractSlot) key = Key(job.Player, job.Slot);
                if (targets.TryGetValue(key, out int id) && GameManager.Instance.World.GetEntity(id) is EntityCgNpc officer && officer.IsAlive() && officer.Faction != job.Target.Owner)
                {
                    targets.Remove(key);
                    officer.ForceDespawn();
                }

                if (job.Target.Owner == null)
                {
                    End(job.Player, job.Slot, ContractOutcome.CalledOff, "Your contract was called off: the target base fell.");
                }
                else if (job.Near)
                {
                    EnsureTarget(job, job.Target.Owner, NpcRole.Officer, "The officer is somewhere in the base.");
                }
            }

            internal override void OfficerKilled(Job job, bool byHolder)
            {
                if (byHolder)
                {
                    Complete(job);
                }
                else
                {
                    Standing.Notify(job.Player, "Someone else got the officer. A replacement has taken over.");
                }
            }

            internal override void View(ContractView view, Job job, string at, string from)
            {
                view.Description = $"{from} Kill the officer at {at}. They only show up once you're close, and walk a small part of the base. The skull over their head marks them while you can see them.";
                view.Goto($"Go to {at}", job.Near);
                view.Check("Kill the officer", false);
                Mark(view, TargetEntity(job.Player, job.Slot), TargetMark.Kill);
            }

            internal override void Paid(Job job)
            {
                Standing.Change(job.Player, job.Giver, Pay, "Contract complete: the officer is dead.");
                Weaken(job, Damage);
            }
        }

        private sealed class Rescue : ContractKind
        {
            internal override ContractType Type => ContractType.Rescue;

            internal override int Pay => 15;

            internal override string Person => "the prisoner";

            internal override bool HoldsReinforcements(HeldContract held) => true;

            internal override void OfferText(Faction giver, BaseView b, string where, out string title, out string job, out string reward)
            {
                title = "Rescue";
                job = $"Free the {FactionInfo.Name(giver)} prisoner held at {where}. Clear the guards near them first.";
                reward = $"{Standings(Pay, giver)}.";
            }

            internal override string Describe(Job job) => Marked(job, $"Free the {job.Giver?.Name} prisoner held at {job.Target.Label}");

            internal override void Update(Job job)
            {
                if (!BaseChanged(job) && job.Near && CanFree(job, EnsureTarget(job, job.Giver, NpcRole.Captive, "The prisoner is held somewhere in the base. Clear the guards near them.")))
                {
                    Complete(job);
                }
            }

            internal override void View(ContractView view, Job job, string at, string from)
            {
                view.Description = $"{from} One of {FactionInfo.Name(job.Giver)}'s people is held at {at}. Clear the guards near them, then reach them to set them free. The icon over their head marks them while you can see them.";
                EntityAlive person = TargetEntity(job.Player, job.Slot);
                RescueSteps(view, at, job, person, "prisoner");
                Mark(view, person, TargetMark.Rescue);
            }

            internal override void Paid(Job job) => Standing.Change(job.Player, job.Giver, Pay, "Contract complete: the prisoner is free.");
        }

        private sealed class Intel : ContractKind
        {
            private const float Range = 45f;
            private const float Seconds = 20f;
            private const float Damage = 15f;

            internal override ContractType Type => ContractType.Intel;

            internal override int Pay => 10;

            internal override void OfferText(Faction giver, BaseView b, string where, out string title, out string job, out string reward)
            {
                title = "Intel";
                job = $"Scout {where} from within {Range:0} m for {Seconds:0} seconds.";
                reward = $"{Standings(Pay, giver)}, and the base loses {Damage:0} strength.";
            }

            internal override string Describe(Job job) => Marked(job, $"Scout {job.Target.Label} from within {Range:0} meters for {Seconds:0} seconds");

            internal override void Update(Job job)
            {
                if (BaseChanged(job))
                {
                    return;
                }

                int player = job.Player.entityId;
                if (job.Distance > Range)
                {
                    scouting.Remove(player);
                    return;
                }

                scouting.TryGetValue(player, out float held);
                if (held == 0f)
                {
                    Standing.Notify(job.Player, $"Scouting {job.Target.Label}. Stay within {Range:0} m.");
                }

                held += UpdateSeconds;
                scouting[player] = held;
                if (held >= Seconds)
                {
                    Complete(job);
                }
            }

            internal override void View(ContractView view, Job job, string at, string from)
            {
                view.Description = $"{from} Scout {at} from close up: stay within {Range:0} m of it for {Seconds:0} seconds. Leaving starts the count again.";
                view.Goto($"Go to {at}", job.Distance <= Range);
                scouting.TryGetValue(job.Player.entityId, out float held);
                view.Count($"Scout it from within {Range:0} m", $"{Mathf.CeilToInt(Mathf.Max(0f, Seconds - held))} s", false);
            }

            internal override void Paid(Job job)
            {
                Standing.Change(job.Player, job.Giver, Pay, "Contract complete: the intel is in.");
                Weaken(job, Damage);
            }
        }

        private sealed class Robbery : ContractKind
        {
            internal override ContractType Type => ContractType.Rob;

            internal override int Pay => BanditJobStanding;

            internal override void OfferText(Faction giver, BaseView b, string where, out string title, out string job, out string reward)
            {
                title = "Robbery";
                job = $"Take anything from the supply chest at {where}. If it's empty, there's a strongbox in it.";
                reward = $"{Standings(Pay, giver)}.";
            }

            internal override string Describe(Job job) => Marked(job, $"Take something from the supply chest at {job.Target.Label}");

            // Done in OnChestChanged, when the holder takes something out.
            internal override void Update(Job job)
            {
                if (!BaseChanged(job) && !CalledOffByFall(job))
                {
                    BanditJobs.UpdateRob(job.Player, job.Target, job.Near);
                }
            }

            internal override void View(ContractView view, Job job, string at, string from)
            {
                view.Description = $"{from} Take anything from the supply chest at {at}. If it's empty, there's a strongbox in it. You can open that one chest while you stand at it.";
                view.Goto($"Go to {at}", job.Near);
                view.Check("Take something from the supply chest", false);
            }

            internal override void Paid(Job job) => Standing.Change(job.Player, job.Giver, Pay, "Job done: the supply chest is robbed.");
        }

        private sealed class Sabotage : ContractKind
        {
            private const float Damage = 15f;

            internal override ContractType Type => ContractType.Sabotage;

            internal override int Pay => BanditJobStanding;

            internal override void OfferText(Faction giver, BaseView b, string where, out string title, out string job, out string reward)
            {
                title = "Sabotage";
                job = $"Destroy the marked generator at {where}.";
                reward = $"{Standings(Pay, giver)}, and the base loses {Damage:0} strength.";
            }

            internal override string Describe(Job job) => Marked(job, $"Destroy the marked generator at {job.Target.Label}");

            internal override void Update(Job job)
            {
                if (!BaseChanged(job) && !CalledOffByFall(job) && BanditJobs.UpdateWreck(job.Player, job.Slot, job.Target, job.Near, BanditJobs.GeneratorBlock, false,
                    "The generator to destroy is marked on your compass, near the quartermaster."))
                {
                    Complete(job);
                }
            }

            internal override void View(ContractView view, Job job, string at, string from)
            {
                view.Description = $"{from} Destroy the marked generator near the quartermaster at {at}. It only counts while you're near the base.";
                view.Goto($"Go to {at}", job.Near);
                view.Check("Destroy the marked generator", false);
            }

            internal override void Paid(Job job)
            {
                Standing.Change(job.Player, job.Giver, Pay, "Job done: the generator is wrecked.");
                Weaken(job, Damage);
            }
        }

        // The squad itself is NpcSpawner's (GatherSquad). Guards keep coming here, unlike at an
        // assassination or rescue: each one that dies is what brings the base down.
        private sealed class Raid : ContractKind
        {
            // This close to one of the squad, the holder has met them.
            private const float MeetRange = 15f;

            internal override ContractType Type => ContractType.Raid;

            internal override int Pay => 30;

            internal override void OfferText(Faction giver, BaseView b, string where, out string title, out string job, out string reward)
            {
                title = "Raid";
                job = $"Take {where}, with a {FactionInfo.Name(giver)} squad that meets you in front of the gate.";
                reward = $"{Standings(Pay, giver)}, and the base is theirs.";
            }

            internal override string Describe(Job job) => Marked(job, $"Take {job.Target.Label} for {job.Giver?.Name}. Their squad meets you in front of the gate");

            internal override void Update(Job job)
            {
                if (BaseChanged(job))
                {
                    return;
                }

                FactionBase target = job.Target;
                if (target.Owner == null)
                {
                    // Brought down with nobody to take it: the zombies got the last guard, or the
                    // giver is broken. It counts if the holder's raid was on.
                    if (job.Held.Freed)
                    {
                        Complete(job);
                    }
                    else
                    {
                        End(job.Player, job.Slot, ContractOutcome.CalledOff, "Your contract was called off: the target base fell.");
                    }

                    return;
                }

                if (!AtBase(job))
                {
                    return;
                }

                // Nobody is sent to fight beside someone they'd shoot.
                bool welcome = !Npcs.IsEnemy(job.Giver, job.Player);
                bool fighting = NpcSpawner.UnderAttack(target);
                NpcSpawner.Squad? squad = NpcSpawner.SquadAt(target, job.Giver);
                if (squad == null)
                {
                    if (welcome && NpcSpawner.GatherSquad(target, job.Giver, job.Player, fighting))
                    {
                        TellRaiders(job.Giver, target, fighting ? "Your squad is here and joining the fight." : "Your squad is waiting in front of the gate. They attack once you're with them, or once the shooting starts.");
                    }
                }
                else if (welcome && squad.Value.Waiting && (fighting || squad.Value.Fighters.Any(f => (f.position - job.Player.position).sqrMagnitude <= MeetRange * MeetRange))
                    && NpcSpawner.SetOff(target, job.Giver, job.Player))
                {
                    TellRaiders(job.Giver, target, "The squad is moving in. Every guard you drop weakens the base.");
                }

                if (fighting || (squad.HasValue && !squad.Value.Waiting))
                {
                    job.Held.Freed = true;
                }
            }

            internal override void View(ContractView view, Job job, string at, string from)
            {
                FactionBase target = job.Target;
                string giver = FactionInfo.Name(job.Giver);
                bool broken = FactionServer.IsBroken(job.Giver);
                NpcSpawner.Squad? squad = NpcSpawner.SquadAt(target, job.Giver);
                bool waiting = squad.HasValue ? squad.Value.Waiting : !job.Held.Freed;
                view.Description = $"{from} Take {at} for {giver}. " + (broken ? "They have no bases left, so no squad comes: you're on your own. "
                    : "Their squad gathers in front of the gate once you're close, and attacks when you reach them or the shooting starts. If it's wiped out, another comes a few minutes later. ")
                    + "Every guard who dies costs the base strength, and at 0 it's lost.";
                view.Goto($"Go to {at}", AtBase(job));
                if (!broken)
                {
                    view.Check("Meet the squad in front of the gate", !waiting);
                    view.Count("Squad", squad.HasValue ? $"{squad.Value.Fighters.Count} left" : AtBase(job) ? "on the way" : "", false);
                }

                view.Count("Bring the base down", target.Owner != null ? $"{Mathf.CeilToInt(target.Strength)} strength" : "", target.Owner == null);
                if (!broken && waiting)
                {
                    view.Waypoint = squad?.Rally ?? target.Rally;
                }
            }

            internal override void Paid(Job job) => Standing.Change(job.Player, job.Giver, Pay, "Contract complete: the raid is won.");

            private static bool AtBase(Job job) => job.Target.Live && job.Distance <= FactionServer.LiveRange;
        }

        private static bool HoldsRaid(EntityPlayer player, Faction giver, FactionBase b) =>
            TypeOf(player) == ContractType.Raid && BaseOf(player) == b.Id && GiverOf(player) == giver;

        /// <summary>Whether anyone in the world holds a faction's raid contract at a base. Server only.</summary>
        internal static bool RaidHeld(Faction giver, FactionBase b) => GameManager.Instance.World.Players.list.Any(p => HoldsRaid(p, giver, b));

        /// <summary>Who a player is raiding a base for, by contract: their kills there count for them. Null if nobody.</summary>
        internal static Faction RaidGiver(EntityPlayer player, FactionBase b) =>
            GiverOf(player) is Faction giver && HoldsRaid(player, giver, b) && giver.IsRivalOf(b.Owner) ? giver : null;

        /// <summary>A raid contract's squad was wiped out (NpcSpawner).</summary>
        internal static void SquadLost(Faction giver, FactionBase b) =>
            TellRaiders(giver, b, $"Your squad is gone. {giver.Name} will send another in a few minutes, or you can finish it alone.");

        // Tells everyone at a base on the same raid contract.
        private static void TellRaiders(Faction giver, FactionBase b, string text)
        {
            foreach (EntityPlayer player in GameManager.Instance.World.Players.list.Where(p => HoldsRaid(p, giver, b) && b.DistanceTo(p.position) <= FactionServer.LiveRange))
            {
                Standing.Notify(player, text);
            }
        }

        // What more than one kind does.

        private static string Marked(Job job, string what) => $"{what}. It's {Mathf.RoundToInt(job.Distance)} m away and marked on your map.";

        // A fallen base has no supply chest to rob, nor anyone to hurt.
        private static bool CalledOffByFall(Job job)
        {
            if (job.Target.Owner != null)
            {
                return false;
            }

            End(job.Player, job.Slot, ContractOutcome.CalledOff, "Your job was called off: the target base fell.");
            return true;
        }

        // The damage a finished job does to its target, while a rival of the giver still holds it.
        private static void Weaken(Job job, float strength)
        {
            if (job.RivalHeld)
            {
                FactionServer.AddStrength(job.Target, -strength, job.Giver);
            }
        }

        private static void RescueSteps(ContractView view, string at, Job job, EntityAlive person, string who)
        {
            view.Goto($"Go to {at}", job.Near);
            int guards = person != null ? GuardsNear(person, job.Giver) : -1;
            view.Count($"Clear the guards near the {who}", guards > 0 ? $"{guards} left" : "", person != null && guards == 0);
            view.Check($"Reach the {who}", false);
        }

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
