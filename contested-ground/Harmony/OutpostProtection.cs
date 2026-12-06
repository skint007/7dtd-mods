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
    /// is taken from what they're doing: using the item in their hand, or setting off an
    /// explosion. Zombies, NPCs and everything else still see the protection.
    /// </summary>
    internal static class OutpostProtection
    {
        private const float Margin = 35f;

        [System.ThreadStatic]
        private static EntityPlayer actor;

        private static bool OpenTo(Vector3 pos)
        {
            EntityPlayer player = actor;
            if (player == null || !Settings.FactionOutposts)
            {
                return false;
            }

            // Bases are looked up as circles but vanilla protects the prefab's rectangle and a
            // strip around it. The margin covers the corners; bases are far enough apart that the
            // nearest one is still the right one.
            Faction owner;
            if (FactionServer.Running)
            {
                FactionBase b = FactionServer.Territory.At(pos, Margin);
                if (b == null)
                {
                    return false;
                }

                owner = b.Owner;
            }
            else
            {
                BaseView? b = ClientTerritory.At(pos, Margin);
                if (b == null)
                {
                    return false;
                }

                owner = b.Value.Owner;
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
