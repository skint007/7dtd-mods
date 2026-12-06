using HarmonyLib;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Trader compound protection that follows the war, when the world setting is on and the
    /// vanilla Trader Protection option is left at its default. A player can damage, build and
    /// place land claims in a base that has fallen, one held by a faction they're Hostile with,
    /// and one held by the faction they belong to. Everyone else's bases stay protected.
    ///
    /// Vanilla asks "is this spot in a trader area?" without saying who's asking, so the player
    /// is taken from what they're doing: using the item in their hand, a hit landing (melee
    /// swings and projectiles land after the hand action is over), picking up or placing a
    /// block, or setting off an explosion. Zombies, NPCs and everything else still see the
    /// protection.
    /// </summary>
    internal static class OutpostProtection
    {
        // Vanilla protects the compound's rectangle plus a few blocks around it.
        private const float Pad = 8f;

        [System.ThreadStatic]
        private static EntityPlayer actor;

        private static bool OpenTo(Vector3 pos) => OpenFor(actor, pos);

        /// <summary>Whether the player may damage and build at this spot of an outpost.</summary>
        internal static bool OpenFor(EntityPlayer player, Vector3 pos)
        {
            if (player == null || !Settings.FactionOutposts)
            {
                return false;
            }

            // The compound whose square (plus the strip around it) holds the spot, nearest first.
            Faction owner = null;
            float best = float.MaxValue;
            void Consider(Vector3 center, float radius, Faction o)
            {
                float dx = Mathf.Abs(center.x - pos.x);
                float dz = Mathf.Abs(center.z - pos.z);
                if (dx <= radius + Pad && dz <= radius + Pad && dx * dx + dz * dz < best)
                {
                    best = dx * dx + dz * dz;
                    owner = o;
                }
            }

            if (FactionServer.Running)
            {
                FactionServer.Territory.Bases.ForEach(b => Consider(b.Center, b.Radius, b.Owner));
            }
            else
            {
                ClientTerritory.Bases.ForEach(b => Consider(b.Center, b.Radius, b.Owner));
            }

            if (best == float.MaxValue)
            {
                return false;
            }

            return owner == null || Standing.MemberOf(player) == owner || Standing.RankWith(player, owner) == Rank.Hostile;
        }

        // Who's acting: the holder of the item being used, or whoever set off the explosion.
        // Each prefix saves the previous actor in __state and the finalizer puts it back.
        private static void Begin(Entity entity, out EntityPlayer __state)
        {
            __state = actor;
            actor = entity as EntityPlayer;
        }

        [HarmonyPatch(typeof(Hand), nameof(Hand.Execute))]
        private static class HandExecute
        {
            private static void Prefix(Hand __instance, out EntityPlayer __state) => Begin(__instance.entity, out __state);

            private static void Finalizer(EntityPlayer __state) => actor = __state;
        }

        [HarmonyPatch(typeof(Hand), nameof(Hand.OnUpdate))]
        private static class HandUpdate
        {
            private static void Prefix(Hand __instance, out EntityPlayer __state) => Begin(__instance.entity, out __state);

            private static void Finalizer(EntityPlayer __state) => actor = __state;
        }

        // Arrows and bolts hit on a later physics tick, after the bow's hand action is over.
        [HarmonyPatch(typeof(ProjectileMoveScript), nameof(ProjectileMoveScript.checkCollision))]
        private static class ProjectileHit
        {
            private static void Prefix(ProjectileMoveScript __instance, out EntityPlayer __state) => Begin(__instance.firingEntity, out __state);

            private static void Finalizer(EntityPlayer __state) => actor = __state;
        }

        // Every melee swing, bullet and arrow ends here, often after the hand action is over.
        [HarmonyPatch(typeof(ItemActionAttack), nameof(ItemActionAttack.Hit))]
        private static class AttackHit
        {
            private static void Prefix(int _attackerEntityId, out EntityPlayer __state) =>
                Begin(GameManager.Instance.World?.GetEntity(_attackerEntityId), out __state);

            private static void Finalizer(EntityPlayer __state) => actor = __state;
        }

        // Without player data these keep the player from the hand action around them.
        [HarmonyPatch(typeof(World), nameof(World.CanPickupBlockAt))]
        private static class PickupBlock
        {
            private static void Prefix(World __instance, PersistentPlayerData lpRelative, out EntityPlayer __state) =>
                Begin((lpRelative != null ? __instance.GetEntity(lpRelative.EntityId) : null) ?? actor, out __state);

            private static void Finalizer(EntityPlayer __state) => actor = __state;
        }

        [HarmonyPatch(typeof(World), nameof(World.CanPlaceBlockAt))]
        private static class PlaceBlock
        {
            private static void Prefix(World __instance, PersistentPlayerData lpRelative, out EntityPlayer __state) =>
                Begin((lpRelative != null ? __instance.GetEntity(lpRelative.EntityId) : null) ?? actor, out __state);

            private static void Finalizer(EntityPlayer __state) => actor = __state;
        }

        // Claim checks, such as taking back a workbench.
        [HarmonyPatch(typeof(World), nameof(World.IsMyLandProtectedBlock), typeof(Vector3i), typeof(PersistentPlayerData), typeof(bool))]
        private static class LandProtected
        {
            private static void Prefix(World __instance, PersistentPlayerData lpRelative, out EntityPlayer __state) =>
                Begin((lpRelative != null ? __instance.GetEntity(lpRelative.EntityId) : null) ?? actor, out __state);

            private static void Finalizer(EntityPlayer __state) => actor = __state;
        }

        [HarmonyPatch(typeof(Explosion), nameof(Explosion.AttackBlocks))]
        private static class ExplosionBlocks
        {
            private static void Prefix(int _entityThatCausedExplosion, out EntityPlayer __state) =>
                Begin(GameManager.Instance.World?.GetEntity(_entityThatCausedExplosion), out __state);

            private static void Finalizer(EntityPlayer __state) => actor = __state;
        }

        private static Vector3 Center(Vector3i pos) => new Vector3(pos.x + 0.5f, pos.y, pos.z + 0.5f);

        [HarmonyPatch(typeof(World), nameof(World.IsWithinTraderArea), typeof(Vector3i))]
        private static class InTraderArea
        {
            private static void Postfix(Vector3i _worldBlockPos, ref bool __result) => __result = __result && !OpenTo(Center(_worldBlockPos));
        }

        [HarmonyPatch(typeof(World), nameof(World.IsWithinTraderArea), typeof(Vector3i), typeof(Vector3i))]
        private static class OverlapsTraderArea
        {
            private static void Postfix(Vector3i _minPos, Vector3i _maxPos, ref bool __result) =>
                __result = __result && !OpenTo((Center(_minPos) + Center(_maxPos)) * 0.5f);
        }

        [HarmonyPatch(typeof(World), nameof(World.IsWithinTraderPlacingProtection), typeof(Vector3i))]
        private static class NearTrader
        {
            private static void Postfix(Vector3i _worldBlockPos, ref bool __result) => __result = __result && !OpenTo(Center(_worldBlockPos));
        }

        [HarmonyPatch(typeof(World), nameof(World.IsWithinTraderPlacingProtection), typeof(Bounds))]
        private static class BoundsNearTrader
        {
            private static void Postfix(Bounds _bounds, ref bool __result) => __result = __result && !OpenTo(_bounds.center);
        }
    }
}
