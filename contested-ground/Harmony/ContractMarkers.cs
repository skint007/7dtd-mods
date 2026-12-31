using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// One contract's markers on the holder's game (each of the player's two contracts has its
    /// own) (Config/nav_objects.xml). Nav objects are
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
    internal sealed class ContractMarkers
    {
        internal const string WaypointClass = "cg_contract";
        internal const string AreaClass = "cg_contract_area";
        // How often the line of sight is checked, and how far an icon can show.
        private const float SightSeconds = 0.2f;
        internal const float SightRange = 150f;

        private NavObject waypoint;
        private NavObject target;
        // What the markers were registered for. Nav objects are pooled: vanilla unregisters one
        // whose entity went away and may hand the same object to someone else in the same frame,
        // so a marker only counts as ours while it still tracks what it was made for.
        private Vector3 waypointAt;
        // Where the waypoint was last put, to know it's still ours.
        private Vector3 waypointSetAt;
        private string targetClass;
        private int targetEntity = -1;
        private Vector3 targetAt;
        private int targetId = -1;
        private Vector3 targetPos;
        private TargetMark mark;
        private float nextSight;

        /// <summary>The nav class for a target mark: cg_target_kill and so on.</summary>
        internal static string ClassOf(TargetMark m) => "cg_target_" + m.ToString().ToLowerInvariant();

        /// <summary>Points the markers at a new or changed view of the contract.</summary>
        internal void Apply(Quest quest, ContractView view)
        {
            if (quest == null || view == null)
            {
                return;
            }

            // A hair apart for the story contract: vanilla hands back the same marker for the same
            // class and spot, and two contracts can point at the same base.
            waypointAt = view.Waypoint + (view.Slot == ContractSlot.Story ? Vector3.up * 0.05f : Vector3.zero);
            targetId = view.Mark != TargetMark.None ? view.TargetId : -1;
            targetPos = view.TargetPos;
            mark = view.Mark;
            nextSight = 0f;
            PlaceWaypoint(quest);
        }

        /// <summary>Follows the target and checks the line of sight to it. Every frame.</summary>
        internal void Update(Quest quest)
        {
            if (quest == null)
            {
                return;
            }

            EntityPlayerLocal player = GameManager.Instance.World?.GetPrimaryPlayer();
            NavObjectManager manager = NavObjectManager.Instance;
            if (player == null || manager == null)
            {
                return;
            }

            PlaceWaypoint(quest);
            if (!OwnsTarget())
            {
                target = null;
            }

            bool hasTarget = targetId >= 0;
            if (!hasTarget)
            {
                Remove(ref target);
                return;
            }

            string navClass = ClassOf(mark);
            EntityAlive person = player.world.GetEntity(targetId) as EntityAlive;
            bool fresh = false;
            if (person != null && person.IsAlive())
            {
                if (target == null || targetEntity != person.entityId || targetClass != navClass)
                {
                    Remove(ref target);
                    target = manager.RegisterNavObject(navClass, person);
                    targetClass = navClass;
                    targetEntity = person.entityId;
                    fresh = true;
                }
            }
            else
            {
                if (target == null || targetEntity != -1 || targetClass != navClass)
                {
                    Remove(ref target);
                    target = manager.RegisterNavObject(navClass, targetPos);
                    targetClass = navClass;
                    targetEntity = -1;
                    fresh = true;
                }
                else if (target.TrackedPosition != targetPos)
                {
                    target.TrackedPosition = targetPos;
                }

                targetAt = targetPos;
                person = null;
            }

            if (target == null)
            {
                return;
            }

            target.name = mark == TargetMark.Kill ? "Contract target" : "Contract: bring them home";
            // A new marker comes active from the pool: check the sight before it's ever drawn.
            if (fresh || Time.time >= nextSight)
            {
                nextSight = Time.time + SightSeconds;
                // Active shows the icon over their head; inactive keeps just the compass marker.
                target.IsActive = person != null && InSight(player, person);
            }
        }

        // Makes sure the quest's waypoint exists, points where the view says, and has the right
        // class. With a target to mark, it stays on the map only (cg_contract_area): the target's
        // own marker gives its direction, and an on-screen pointer through walls would give away
        // more. A class change registers it anew: vanilla's on-screen icon list only lets go of a
        // nav object that still has on-screen settings when it's removed.
        private void PlaceWaypoint(Quest quest)
        {
            NavObjectManager manager = NavObjectManager.Instance;
            if (manager == null)
            {
                return;
            }

            string wanted = targetId >= 0 ? AreaClass : WaypointClass;
            bool owned = OwnsWaypoint();
            if (owned && waypoint.NavObjectClassList[0].NavObjectClassName != wanted)
            {
                if (quest.NavObject == waypoint)
                {
                    quest.NavObject = null;
                }

                Remove(ref waypoint);
                owned = false;
            }

            if (!owned)
            {
                if (quest.NavObject == waypoint && waypoint != null)
                {
                    quest.NavObject = null;
                }

                waypoint = manager.RegisterNavObject(wanted, waypointAt);
                if (waypoint == null)
                {
                    return;
                }

                waypointSetAt = waypointAt;

                waypoint.IsActive = quest.Tracked;
            }
            else if (waypoint.TrackedPosition != waypointAt)
            {
                waypoint.TrackedPosition = waypointAt;
                waypointSetAt = waypointAt;
            }

            waypoint.name = $"{quest.QuestClass.Name} contract";
            // The quest switches it between active and inactive as it's tracked.
            if (quest.NavObject != waypoint)
            {
                quest.NavObject = waypoint;
                waypoint.IsActive = quest.Tracked;
            }
        }

        // Whether the waypoint is still the nav object we registered: listed, one of our two
        // classes, and at a position we set.
        private bool OwnsWaypoint()
        {
            if (!Registered(waypoint) || waypoint.TrackType != NavObject.TrackTypes.Position || waypoint.TrackedPosition != waypointSetAt || waypoint.NavObjectClassList.Count == 0)
            {
                return false;
            }

            string name = waypoint.NavObjectClassList[0].NavObjectClassName;
            return name == WaypointClass || name == AreaClass;
        }

        // Whether the target marker is still the nav object we registered, on the same entity or spot.
        private bool OwnsTarget()
        {
            if (!Registered(target) || target.NavObjectClassList.Count == 0 || target.NavObjectClassList[0].NavObjectClassName != targetClass)
            {
                return false;
            }

            return targetEntity >= 0
                ? target.TrackType == NavObject.TrackTypes.Entity && target.EntityID == targetEntity
                : target.TrackType == NavObject.TrackTypes.Position && target.TrackedPosition == targetAt;
        }

        /// <summary>Takes the markers down, for a contract that ended.</summary>
        internal void Clear(Quest quest)
        {
            if (quest != null && quest.NavObject == waypoint)
            {
                quest.NavObject = null;
            }

            if (!OwnsWaypoint())
            {
                waypoint = null;
            }

            if (!OwnsTarget())
            {
                target = null;
            }

            Remove(ref waypoint);
            Remove(ref target);
            targetId = -1;
            mark = TargetMark.None;
        }

        /// <summary>Drops the references without touching the nav objects, for a world going away.</summary>
        internal void Forget()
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

            return Clear(player, from, person.getHeadPosition(), person) || Clear(player, from, person.getChestPosition(), person);
        }

        // A ray from one point to another hits nothing on the way, or hits the person first. Hits on
        // the player's own body are stepped past: vanilla moves the looker's model to the
        // ignore-raycast layer instead, which would flatten the local player's own model layers.
        private static bool Clear(EntityPlayerLocal player, Vector3 from, Vector3 to, EntityAlive person)
        {
            Vector3 direction = (to - from).normalized;
            float left = Vector3.Distance(from, to);
            for (int tries = 0; tries < 4 && left > 0.05f; tries++)
            {
                if (!Voxel.Raycast(player.world, new Ray(from, direction), left, -1612492829, 64, 0f))
                {
                    return true;
                }

                WorldRayHitInfo hit = Voxel.voxelRayHitInfo;
                Transform hitTransform = hit.transform;
                if (hit.tag != null && hit.tag.StartsWith("E_BP_"))
                {
                    hitTransform = GameUtils.GetHitRootTransform(hit.tag, hitTransform);
                }

                if (hitTransform != null && (hitTransform == person.transform || hitTransform.IsChildOf(person.transform)))
                {
                    return true;
                }

                float at = Mathf.Sqrt(hit.hit.distanceSq);
                if (hitTransform == null || !(hitTransform == player.transform || hitTransform.IsChildOf(player.transform)))
                {
                    // Something else is in the way, unless the ray had all but reached them.
                    return at >= left - 0.05f;
                }

                // The player's own body: carry on from just past it.
                float step = Mathf.Max(at, 0f) + 0.05f;
                from += direction * step;
                left -= step;
            }

            return left <= 0.05f;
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
