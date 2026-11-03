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
            public string SenderName;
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

            // Drop entries vanilla already removed before registering, so a recycled nav object
            // can't look shared with a stale entry.
            Prune();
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

            // Pooled nav objects keep these from their previous use; vanilla doesn't reset them.
            nav.hiddenOnMap = false;
            nav.EntityID = -1;
            // Shown when hovering the marker on the map.
            string senderName = (world.GetEntity(senderEntityId) as EntityPlayer)?.PlayerDisplayName ?? string.Empty;
            nav.name = senderName;
            bySender[senderEntityId] = new ActivePing
            {
                Nav = nav,
                ExpiresAt = Time.time + TeamPingMod.DurationSeconds,
                SenderName = senderName,
            };
            Manager.PlayInsidePlayerHead(PingSound);
        }

        internal static void Update()
        {
            Prune();
        }

        // Removes expired pings and forgets pings whose nav object vanilla already removed,
        // for example when a pinged enemy unloads.
        private static void Prune()
        {
            if (bySender.Count == 0)
            {
                return;
            }

            float now = Time.time;
            foreach (KeyValuePair<int, ActivePing> entry in bySender)
            {
                if (now >= entry.Value.ExpiresAt || !IsLivePing(entry.Value.Nav))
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

        // Vanilla hands back the existing nav object when two pings hit the same spot or enemy, so
        // a marker can be shared. Only unregister a live ping that no other active ping shares;
        // a shared marker stays and takes the remaining sender's name again.
        private static void Remove(int senderEntityId)
        {
            if (!bySender.TryGetValue(senderEntityId, out ActivePing ping))
            {
                return;
            }

            bySender.Remove(senderEntityId);
            if (!IsLivePing(ping.Nav))
            {
                return;
            }

            foreach (ActivePing other in bySender.Values)
            {
                if (other.Nav == ping.Nav)
                {
                    ping.Nav.name = other.SenderName;
                    return;
                }
            }

            NavObjectManager.Instance.UnRegisterNavObject(ping.Nav);
        }

        // True while the nav object is registered and still a ping. Vanilla removes nav objects on
        // its own (a tracked transform is destroyed) and recycles them for other markers.
        private static bool IsLivePing(NavObject nav)
        {
            if (nav == null || !NavObjectManager.HasInstance || !NavObjectManager.Instance.NavObjectList.Contains(nav))
            {
                return false;
            }

            string className = nav.NavObjectClass?.NavObjectClassName;
            return className == LocationClass || className == EnemyClass;
        }
    }
}
