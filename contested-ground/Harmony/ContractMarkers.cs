using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// The contract's markers on the holder's game (Config/nav_objects.xml). Nav objects are
    /// local, so nobody else sees them.
    ///
    /// The waypoint (cg_contract) is the contract quest's own marker: gold on the map and compass,
    /// with a distance on screen, while the quest is tracked; grey when it isn't, as with vanilla
    /// quests. It points at the target base, or at the block a Bandit job is about.
    ///
    /// Once the officer, prisoner or other person the contract is about has spawned, the
    /// waypoint keeps only its map marker (cg_contract_area) and a target marker
    /// (cg_target_kill, _rescue, _escort) follows the person: on the compass always, and as an
    /// icon over their head only while the holder has a clear line of sight to them. Before
    /// the person is loaded on this game, the target marker sits where the server last saw them.
    /// </summary>
    internal static class ContractMarkers
    {
        internal const string WaypointClass = "cg_contract";
        internal const string AreaClass = "cg_contract_area";
        // How often the line of sight is checked, and how far an icon can show.
        private const float SightSeconds = 0.2f;
        internal const float SightRange = 150f;

        private static NavObject waypoint;
        private static NavObject target;
        private static int targetId = -1;
        private static Vector3 targetPos;
        private static TargetMark mark;
        private static float nextSight;

        /// <summary>The nav class for a target mark: cg_target_kill and so on.</summary>
        internal static string ClassOf(TargetMark m) => "cg_target_" + m.ToString().ToLowerInvariant();

        /// <summary>Points the markers at a new or changed view of the contract.</summary>
        internal static void Apply(Quest quest, ContractView view)
        {
            NavObjectManager manager = NavObjectManager.Instance;
            if (manager == null || quest == null || view == null)
            {
                return;
            }

            if (!Registered(waypoint))
            {
                waypoint = manager.RegisterNavObject(WaypointClass, view.Waypoint);
            }
            else if (waypoint.TrackedPosition != view.Waypoint)
            {
                waypoint.TrackedPosition = view.Waypoint;
            }

            if (waypoint != null)
            {
                waypoint.name = $"{quest.QuestClass.Name}: {FactionInfo.Name(view.Giver)} contract";
                // The quest switches it between active and inactive as it's tracked.
                quest.NavObject = waypoint;
                waypoint.IsActive = quest.Tracked;
            }

            targetId = view.Mark != TargetMark.None ? view.TargetId : -1;
            targetPos = view.TargetPos;
            mark = view.Mark;
            nextSight = 0f;
        }

        /// <summary>Follows the target and checks the line of sight to it. Every frame.</summary>
        internal static void Update(Quest quest)
        {
            if (quest == null)
            {
                return;
            }

            if (!Registered(waypoint))
            {
                waypoint = null;
            }

            if (!Registered(target))
            {
                target = null;
            }

            EntityPlayerLocal player = GameManager.Instance.World?.GetPrimaryPlayer();
            NavObjectManager manager = NavObjectManager.Instance;
            if (player == null || manager == null)
            {
                return;
            }

            // With a target to mark, the waypoint stays on the map only: the target's own marker
            // gives its direction, and an on-screen pointer through walls would give away more.
            bool hasTarget = targetId >= 0;
            if (waypoint != null)
            {
                string wanted = hasTarget ? AreaClass : WaypointClass;
                if (waypoint.NavObjectClassList.Count == 0 || waypoint.NavObjectClassList[0].NavObjectClassName != wanted)
                {
                    waypoint.SetupNavObjectClass(wanted);
                }
            }

            if (!hasTarget)
            {
                Remove(ref target);
                return;
            }

            string navClass = ClassOf(mark);
            EntityAlive person = player.world.GetEntity(targetId) as EntityAlive;
            if (person != null && person.IsAlive())
            {
                if (target == null || target.TrackType != NavObject.TrackTypes.Entity || target.TrackedEntity != person || target.NavObjectClassList[0].NavObjectClassName != navClass)
                {
                    Remove(ref target);
                    target = manager.RegisterNavObject(navClass, person);
                }
            }
            else
            {
                if (target == null || target.TrackType != NavObject.TrackTypes.Position || target.NavObjectClassList[0].NavObjectClassName != navClass)
                {
                    Remove(ref target);
                    target = manager.RegisterNavObject(navClass, targetPos);
                }
                else if (target.TrackedPosition != targetPos)
                {
                    target.TrackedPosition = targetPos;
                }

                person = null;
            }

            if (target == null)
            {
                return;
            }

            target.name = mark == TargetMark.Kill ? "Contract target" : "Contract: bring them home";
            if (Time.time >= nextSight)
            {
                nextSight = Time.time + SightSeconds;
                // Active shows the icon over their head; inactive keeps just the compass marker.
                target.IsActive = person != null && InSight(player, person);
            }
        }

        /// <summary>Takes the markers down, for a contract that ended.</summary>
        internal static void Clear(Quest quest)
        {
            if (quest != null && quest.NavObject == waypoint)
            {
                quest.NavObject = null;
            }

            Remove(ref waypoint);
            Remove(ref target);
            targetId = -1;
            mark = TargetMark.None;
        }

        /// <summary>Drops the references without touching the nav objects, for a world going away.</summary>
        internal static void Forget()
        {
            waypoint = null;
            target = null;
            targetId = -1;
            mark = TargetMark.None;
        }

        /// <summary>
        /// Whether nothing solid stands between the player's eyes and a person's head or chest.
        /// Glass and other see-through blocks don't block it. The same test vanilla AI uses to see
        /// someone (EntityAlive.CanEntityBeSeen), from the player, without its view cone.
        /// </summary>
        internal static bool InSight(EntityPlayerLocal player, EntityAlive person)
        {
            Vector3 from = player.getHeadPosition();
            if ((person.getHeadPosition() - from).sqrMagnitude > SightRange * SightRange)
            {
                return false;
            }

            return Clear(player.world, from, person.getHeadPosition(), person) || Clear(player.world, from, person.getChestPosition(), person);
        }

        // A ray from one point to another hits nothing on the way, or hits the person first. It
        // starts just outside the player's own collider: vanilla moves the looker's model to the
        // ignore-raycast layer instead, which would flatten the local player's own model layers.
        private static bool Clear(World world, Vector3 from, Vector3 to, EntityAlive person)
        {
            Vector3 direction = to - from;
            float distance = direction.magnitude;
            const float skip = 0.6f;
            if (distance <= skip)
            {
                return true;
            }

            from += direction / distance * skip;
            distance -= skip;
            Ray ray = new Ray(from, direction);
            if (!Voxel.Raycast(world, ray, distance, -1612492829, 64, 0f))
            {
                return true;
            }

            WorldRayHitInfo hit = Voxel.voxelRayHitInfo;
            Transform hitTransform = hit.transform;
            if (hit.tag != null && hit.tag.StartsWith("E_BP_"))
            {
                hitTransform = GameUtils.GetHitRootTransform(hit.tag, hitTransform);
            }

            return (hitTransform != null && hitTransform == person.transform) || hit.hit.distanceSq >= (distance - 0.3f) * (distance - 0.3f);
        }

        private static bool Registered(NavObject nav) => nav != null && NavObjectManager.Instance != null && NavObjectManager.Instance.NavObjectList.Contains(nav);

        private static void Remove(ref NavObject nav)
        {
            if (Registered(nav))
            {
                NavObjectManager.Instance.UnRegisterNavObject(nav);
            }

            nav = null;
        }
    }
}
