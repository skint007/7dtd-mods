using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Scripting;
using ContestedGround;

namespace ContestedGround
{
    /// <summary>
    /// People a contract has let go of, and people it walks home. Server only, apart from the AI
    /// task, which runs where the AI does (the server too).
    ///
    /// - Freed prisoners (#123) walk out with their rescuer until they're clear of the base, then
    ///   head for the nearest base of their own side, and leave once nobody can see them, as old
    ///   quartermasters do (<see cref="NpcSpawner.Withdraws"/>).
    /// - A story contract's researcher follows the holder (<see cref="Follow"/>) and gets into
    ///   the car the holder drives, if it has a free seat (<see cref="Ride"/>).
    /// - Jailers whose prisoner got out, and a researcher who got home, leave the same way.
    ///
    /// Captives walk with the CgFollow AI task (<see cref="EAICgFollow"/>, Config/entityclasses.xml),
    /// which reads where to go from here.
    /// </summary>
    internal static class Escorts
    {
        private enum Mode
        {
            // A contract's escort: follows the leader until the contract lets go.
            Follow,
            // A freed prisoner: follows their rescuer out of the base, then heads home.
            Released,
            // Walks to a spot, if there's one, and goes once nobody can see them.
            Leave,
        }

        private sealed class Escort
        {
            internal Mode Mode;
            internal int Leader = -1;
            internal Vector3? To;
            internal FactionBase From;
            internal float Since;
        }

        // How far past a base's edge a freed prisoner walks with their rescuer before heading off.
        private const float ClearOfBase = 25f;
        // Farther than this from their rescuer, a freed prisoner heads off alone.
        private const float LostRange = 40f;
        // The longest a freed prisoner follows their rescuer.
        private const float ReleasedSeconds = 180f;
        // How close to a car a follower gets in.
        private const float BoardRange = 8f;
        // How far a freed prisoner with no base of their own to go to walks off.
        private const float AwayDistance = 80f;

        private static readonly Dictionary<int, Escort> escorts = new Dictionary<int, Escort>();

        internal static void Clear() => escorts.Clear();

        /// <summary>Whether a prisoner has been freed (or is being walked home), for their talk and voice.</summary>
        internal static bool IsFree(int entityId) => escorts.ContainsKey(entityId);

        /// <summary>The entity a follower walks after, or -1.</summary>
        internal static int LeaderOf(int entityId) => escorts.TryGetValue(entityId, out Escort e) && e.Mode != Mode.Leave ? e.Leader : -1;

        /// <summary>Where a follower with nobody to follow walks to, or null.</summary>
        internal static Vector3? DestinationOf(int entityId) => escorts.TryGetValue(entityId, out Escort e) && e.Mode == Mode.Leave ? e.To : null;

        /// <summary>Where someone is: their car's position while they ride, since a rider's own isn't kept up.</summary>
        internal static Vector3 Position(EntityAlive person) => person.AttachedToEntity != null ? person.AttachedToEntity.position : person.position;

        /// <summary>A contract's escort follows the player until the contract lets go of them.</summary>
        internal static void Follow(EntityCgNpc npc, EntityPlayer leader)
        {
            if (!escorts.TryGetValue(npc.entityId, out Escort e) || e.Mode != Mode.Follow || e.Leader != leader.entityId)
            {
                escorts[npc.entityId] = new Escort { Mode = Mode.Follow, Leader = leader.entityId, Since = Time.time };
            }
        }

        /// <summary>
        /// A freed prisoner: follows their rescuer (if any) out of the base they were held in
        /// (if any), then heads for a base of their own side and leaves unseen.
        /// </summary>
        internal static void Release(EntityCgNpc npc, EntityPlayer rescuer, FactionBase from)
        {
            Escort e = new Escort { Mode = Mode.Released, Leader = rescuer?.entityId ?? -1, From = from, Since = Time.time };
            escorts[npc.entityId] = e;
            if (rescuer == null)
            {
                HeadHome(npc, e);
            }
        }

        /// <summary>Walks to a spot and leaves once nobody can see them: a researcher who got home.</summary>
        internal static void Dismiss(EntityCgNpc npc, Vector3 to)
        {
            GetOut(npc);
            escorts[npc.entityId] = new Escort { Mode = Mode.Leave, To = to, Since = Time.time };
        }

        /// <summary>Stays where they are and leaves once nobody can see them: jailers whose prisoner got out.</summary>
        internal static void Leave(int entityId)
        {
            if (GameManager.Instance.World.GetEntity(entityId) is EntityAlive npc && npc.IsAlive())
            {
                escorts[entityId] = new Escort { Mode = Mode.Leave, Since = Time.time };
            }
        }

        /// <summary>Lets go of someone: they died, or a contract took them back.</summary>
        internal static void Forget(int entityId) => escorts.Remove(entityId);

        /// <summary>
        /// A follower gets into the car their leader drives or rides in, if it has a free
        /// passenger seat and they're close, and out again once the leader is out of it.
        /// </summary>
        internal static void Ride(EntityAlive npc, EntityPlayer leader)
        {
            EntityVehicle car = leader.AttachedToEntity as EntityVehicle;
            if (npc.AttachedToEntity is EntityVehicle riding)
            {
                if (riding != car)
                {
                    GetOut(npc);
                }

                return;
            }

            if (car == null || (car.position - npc.position).sqrMagnitude > BoardRange * BoardRange)
            {
                return;
            }

            // Never the driver's seat, even with the leader in the back.
            for (int seat = 1; seat < car.GetAttachMaxCount(); seat++)
            {
                if (car.GetAttached(seat) == null)
                {
                    npc.StartAttachToEntity(car, seat);
                    return;
                }
            }
        }

        /// <summary>
        /// Keeps riders where their car is. A rider's model goes with the car, but vanilla never
        /// moves an attached NPC's own position, so the world would keep them in the chunk they got
        /// in at and unload them with it on the drive home. Every frame. Server only.
        /// </summary>
        internal static void SyncRiders()
        {
            if (escorts.Count == 0)
            {
                return;
            }

            World world = GameManager.Instance.World;
            foreach (int id in escorts.Keys)
            {
                if (world.GetEntity(id) is EntityAlive npc && npc.AttachedToEntity is EntityVehicle car)
                {
                    npc.SetPosition(car.position, false);
                }
            }
        }

        /// <summary>Takes someone out of the car they ride in (see <see cref="KeepDriverInput"/>).</summary>
        internal static void GetOut(EntityAlive npc)
        {
            if (npc.AttachedToEntity is EntityVehicle)
            {
                npc.SendDetach();
            }
        }

        /// <summary>
        /// Vanilla's detach clears a car's movement input whenever anyone this game simulates gets
        /// out, so on a host a rider leaving (getting out, despawned, or killed in their seat) left
        /// the host's own player driving a car that didn't respond until they got out and back in.
        /// The driver keeps their input.
        /// </summary>
        [HarmonyLib.HarmonyPatch(typeof(EntityVehicle), nameof(EntityVehicle.DetachEntity))]
        private static class KeepDriverInput
        {
            private static void Postfix(EntityVehicle __instance)
            {
                if (__instance.movementInput == null && __instance.AttachedMainEntity is EntityPlayerLocal)
                {
                    __instance.movementInput = new MovementInput();
                }
            }
        }

        /// <summary>Moves freed prisoners on and lets go of those nobody can see. Server only.</summary>
        internal static void Update(float now)
        {
            World world = GameManager.Instance.World;
            foreach (KeyValuePair<int, Escort> entry in escorts.ToList())
            {
                Escort e = entry.Value;
                if (!(world.GetEntity(entry.Key) is EntityCgNpc npc) || !npc.IsAlive())
                {
                    escorts.Remove(entry.Key);
                    continue;
                }

                if (e.Mode == Mode.Follow)
                {
                    continue;
                }

                if (e.Mode == Mode.Released)
                {
                    EntityPlayer rescuer = world.GetEntity(e.Leader) as EntityPlayer;
                    bool lost = rescuer == null || !rescuer.IsAlive() || (rescuer.position - npc.position).sqrMagnitude > LostRange * LostRange;
                    bool clear = e.From == null || e.From.DistanceTo(npc.position) > e.From.Radius + ClearOfBase;
                    if (lost || clear || now - e.Since > ReleasedSeconds)
                    {
                        HeadHome(npc, e);
                    }
                }

                // Out of sight, out of the fight and out of any car: gone.
                if (npc.AttachedToEntity == null && now - e.Since > 3f && NpcSpawner.Withdraws(npc, now))
                {
                    NpcDebug.Log(npc, "leaves unseen");
                    escorts.Remove(entry.Key);
                    npc.ForceDespawn();
                }
            }
        }

        // Sends a freed prisoner toward the nearest base their side holds, or away from where
        // they were held when there's none.
        private static void HeadHome(EntityCgNpc npc, Escort e)
        {
            e.Mode = Mode.Leave;
            e.Leader = -1;
            GetOut(npc);

            Faction own = npc.Faction;
            FactionBase home = FactionServer.Territory?.Bases
                .Where(b => b.Owner != null && own != null && (b.Owner == own || own.IsAllyOf(b.Owner)) && b != e.From)
                .OrderBy(b => b.DistanceTo(npc.position)).FirstOrDefault();
            if (home != null)
            {
                e.To = home.Center;
                return;
            }

            Vector3 away = e.From != null ? npc.position - e.From.Center : npc.transform.forward;
            away.y = 0f;
            e.To = npc.position + (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward) * AwayDistance;
        }
    }
}

// The game looks AI tasks up by name outside any namespace (EAIManager), like the other
// Cg tasks in NpcEntity.cs.
/// <summary>
/// Walks a captive after whoever <see cref="Escorts"/> says they follow, or toward where it
/// says they go: walking when close, running to catch up. Nothing to do otherwise, so a
/// prisoner nobody has freed stays put. Riders sit still.
/// </summary>
[Preserve]
public class EAICgFollow : EAIBase
{
    // Close enough to the leader to stop.
    private const float Close = 3f;
    // Farther than this, run.
    private const float RunFrom = 7f;
    // A walk toward a far destination goes in legs this long.
    private const float Leg = 20f;
    private const float RepathEvery = 1f;
    private const float MaxSeconds = 30f;
    // The template's walking speed: a captive's own is 0, which keeps them in place.
    private const float WalkSpeed = 0.637f;

    private Vector3 goal;
    private float startedAt;
    private float nextPath;

    public override void Init(EntityAlive _theEntity)
    {
        base.Init(_theEntity);
        MutexBits = 1;
        executeDelay = 0.25f;
    }

    public override bool CanExecute() => theEntity.AttachedToEntity == null && Goal(out goal) && Far(goal, Close);

    public override bool Continue() => theEntity.AttachedToEntity == null && Time.time - startedAt < MaxSeconds && Goal(out Vector3 now) && Far(now, Close * 0.7f);

    public override void Start()
    {
        startedAt = Time.time;
        theEntity.moveHelper.ClearBlocked();
        Path();
    }

    public override void Update()
    {
        if (Time.time >= nextPath && Goal(out goal))
        {
            Path();
        }
    }

    public override void Reset()
    {
        GamePath.PathFinderThread.Instance.RemovePathsFor(theEntity.entityId);
        theEntity.moveHelper.Stop();
    }

    private void Path()
    {
        nextPath = Time.time + RepathEvery;
        NpcPaths.Ask(theEntity, goal);
        float speed = Far(goal, RunFrom) ? theEntity.GetMoveSpeedAggro() : Mathf.Max(theEntity.GetMoveSpeed(), WalkSpeed);
        theEntity.FindPath(NpcPaths.Aim(theEntity, goal), speed, false, this);
    }

    private bool Far(Vector3 to, float range)
    {
        Vector3 d = to - theEntity.position;
        return d.x * d.x + d.z * d.z > range * range;
    }

    // The leader, or the next leg toward the destination, on the ground.
    private bool Goal(out Vector3 to)
    {
        to = default;
        int leader = Escorts.LeaderOf(theEntity.entityId);
        if (leader >= 0)
        {
            if (!(theEntity.world.GetEntity(leader) is EntityAlive who) || !who.IsAlive())
            {
                return false;
            }

            to = Escorts.Position(who);
            return true;
        }

        if (!(Escorts.DestinationOf(theEntity.entityId) is Vector3 destination))
        {
            return false;
        }

        Vector3 d = destination - theEntity.position;
        d.y = 0f;
        if (d.magnitude > Leg)
        {
            Vector3 step = theEntity.position + d.normalized * Leg;
            int y = Npcs.StandingHeight(theEntity.world, Mathf.FloorToInt(step.x), Mathf.FloorToInt(step.z));
            to = new Vector3(step.x, y > 0 ? y : theEntity.position.y, step.z);
        }
        else
        {
            to = destination;
        }

        return true;
    }
}
