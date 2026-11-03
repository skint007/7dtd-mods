using System.Collections.Generic;
using Audio;
using UnityEngine;

namespace TeamPing
{
    /// <summary>
    /// Client-side display of active pings. Each player has at most one ping; a new ping from the
    /// same player replaces the old one. Vanilla nav objects draw the marker in the world, on the
    /// compass, and on the map.
    /// </summary>
    internal static class Pings
    {
        private const string LocationClass = "teamping_location";
        private const string EnemyClass = "teamping_enemy";
        private const string PingSound = "ui_waypoint_add";

        private struct ActivePing
        {
            public NavObject Nav;
            public float ExpiresAt;
        }

        private static readonly Dictionary<int, ActivePing> bySender = new Dictionary<int, ActivePing>();
        private static readonly List<int> expired = new List<int>();

        /// <summary>Shows a ping from <paramref name="senderEntityId"/>. Follows the target entity when this client has it loaded.</summary>
        internal static void Show(int senderEntityId, Vector3 position, int targetEntityId)
        {
            World world = GameManager.Instance.World;
            if (world?.GetPrimaryPlayer() == null)
            {
                return;
            }

            Remove(senderEntityId);

            // Enemies track the head transform rather than the entity. Every zombie already owns a
            // vanilla entity nav object that is usually inactive, and registering by entity would
            // return that object instead of drawing a ping. Transform tracking also shows the
            // marker on sleepers, which entity tracking hides until they wake.
            NavObject nav = targetEntityId != -1 && world.GetEntity(targetEntityId) is EntityEnemy target && target.IsAlive() && target.emodel != null
                ? NavObjectManager.Instance.RegisterNavObject(EnemyClass, target.emodel.GetHeadTransform())
                : NavObjectManager.Instance.RegisterNavObject(LocationClass, position);
            if (nav == null)
            {
                return;
            }

            // Shown when hovering the marker on the map.
            nav.name = (world.GetEntity(senderEntityId) as EntityPlayer)?.PlayerDisplayName ?? string.Empty;
            bySender[senderEntityId] = new ActivePing { Nav = nav, ExpiresAt = Time.time + TeamPingMod.DurationSeconds };
            Manager.PlayInsidePlayerHead(PingSound);
        }

        internal static void Update()
        {
            if (bySender.Count == 0)
            {
                return;
            }

            float now = Time.time;
            foreach (KeyValuePair<int, ActivePing> entry in bySender)
            {
                if (now >= entry.Value.ExpiresAt)
                {
                    expired.Add(entry.Key);
                }
            }

            foreach (int sender in expired)
            {
                Remove(sender);
            }

            expired.Clear();
        }

        internal static void Clear()
        {
            bySender.Clear();
        }

        private static void Remove(int senderEntityId)
        {
            if (!bySender.TryGetValue(senderEntityId, out ActivePing ping))
            {
                return;
            }

            bySender.Remove(senderEntityId);
            if (IsSafeToUnregister(ping.Nav))
            {
                NavObjectManager.Instance.UnRegisterNavObject(ping.Nav);
            }
        }

        // Vanilla hands back the existing nav object when two pings hit the same spot or entity,
        // and recycles nav objects once a tracked entity unloads. Only remove a nav object that
        // is still live, still a ping, and not shared with another active ping.
        private static bool IsSafeToUnregister(NavObject nav)
        {
            if (nav == null || !NavObjectManager.HasInstance || !NavObjectManager.Instance.NavObjectList.Contains(nav))
            {
                return false;
            }

            string className = nav.NavObjectClass?.NavObjectClassName;
            if (className != LocationClass && className != EnemyClass)
            {
                return false;
            }

            foreach (ActivePing other in bySender.Values)
            {
                if (other.Nav == nav)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
