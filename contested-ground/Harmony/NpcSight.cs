using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// What one NPC can see and hit right now. Each look costs a raycast and two walks through the
    /// NPC's whole model (it's put on another layer, so it doesn't see itself), and gunners ask every
    /// AI tick, so an answer is good for up to <see cref="AnswerSeconds"/>: that long at most
    /// before an NPC notices someone ducked behind cover. A new target is always looked at afresh.
    /// Server only.
    ///
    /// The game's own sight cache (EntityAlive.CanSee) isn't used for this: it keeps a target "seen"
    /// for a second and a half after it ducked, can call one right beside the NPC unseen, and only
    /// looks where the NPC faces.
    /// </summary>
    internal sealed class NpcSight
    {
        internal const float AnswerSeconds = 0.2f;
        // What bullets hit (ItemActionRanged): sight passes some blocks bullets don't.
        private const int BulletMask = -538751005;

        internal enum Shot
        {
            None,
            // Only the head shows past cover.
            Head,
            Chest,
        }

        private static readonly Perf.Section looking = new Perf.Section("NPC sight, a fresh look");

        private readonly EntityCgNpc npc;
        private readonly BriefAnswer<Shot> shot = new BriefAnswer<Shot>(AnswerSeconds);
        private readonly BriefAnswer<bool> eyes = new BriefAnswer<bool>(AnswerSeconds);

        internal NpcSight(EntityCgNpc npc)
        {
            this.npc = npc;
        }

        /// <summary>
        /// What a bullet from the NPC can reach of a target: its chest, or else its head. Vanilla's
        /// eye-to-eye check passes over a waist-high wall that stops every chest shot. Friends in
        /// the way don't count: the shooter steps around them.
        /// </summary>
        internal Shot ClearShot(EntityAlive target)
        {
            float now = Time.time;
            if (shot.Known(target.entityId, now, out Shot known))
            {
                return known;
            }

            using Perf.Scope _ = looking.Measure();
            Vector3 from = npc.getHeadPosition();
            int layer = npc.GetModelLayer();
            npc.SetModelLayer(2);
            Shot found = Reaches(from, target.getChestPosition(), target) ? Shot.Chest : Reaches(from, target.getHeadPosition(), target) ? Shot.Head : Shot.None;
            npc.SetModelLayer(layer);
            return shot.Keep(target.entityId, now, found);
        }

        /// <summary>Whether there's a clear line between the NPC's eyes and someone else's, whichever way it faces.</summary>
        internal bool EyeToEye(EntityAlive other)
        {
            float now = Time.time;
            if (eyes.Known(other.entityId, now, out bool known))
            {
                return known;
            }

            using Perf.Scope _ = looking.Measure();
            return eyes.Keep(other.entityId, now, npc.CanEntityBeSeen(other, false));
        }

        // Nothing between the NPC's eyes and the spot but the target itself or a friend.
        private bool Reaches(Vector3 from, Vector3 spot, EntityAlive target)
        {
            Vector3 line = spot - from;
            if (!Voxel.Raycast(npc.world, new Ray(from - line.normalized * 0.1f, line), line.magnitude + 0.5f, BulletMask, 8, 0f))
            {
                return false;
            }

            WorldRayHitInfo hit = Voxel.voxelRayHitInfo;
            Transform root = hit.tag.StartsWith("E_BP_") ? GameUtils.GetHitRootTransform(hit.tag, hit.transform) : hit.transform;
            return root != null && (root == target.transform || npc.IsFriend(root.GetComponent<EntityCgNpc>()));
        }
    }

    /// <summary>
    /// The last answer to a question about someone, good for a moment. It says nothing about anyone
    /// else.
    /// </summary>
    internal sealed class BriefAnswer<T>
    {
        private readonly float seconds;
        private int about = -1;
        private float askedAt;
        private T answer;

        internal BriefAnswer(float seconds)
        {
            this.seconds = seconds;
        }

        internal bool Known(int who, float now, out T known)
        {
            known = answer;
            return who == about && now >= askedAt && now - askedAt < seconds;
        }

        internal T Keep(int who, float now, T found)
        {
            about = who;
            askedAt = now;
            answer = found;
            return found;
        }
    }
}
