using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// NPC diagnostics for playtesting, written to the game log as lines starting with
    /// "[CG-NPC]": what each NPC targets, its attacks and hits, its walks, and every few
    /// seconds a snapshot of each NPC near a player (movement, AI tasks, animator). Runs where
    /// the AI runs: the host or server. On by default while the NPCs are being tuned;
    /// "cg debug" turns it off and on.
    /// </summary>
    internal static class NpcDebug
    {
        internal static bool On = true;

        private const float SnapshotSeconds = 5f;
        private const float SnapshotRange = 120f;
        private static float nextSnapshot;

        internal static void Log(Entity npc, string text)
        {
            if (On)
            {
                Debug.Log($"[CG-NPC] {Name(npc)} {text}");
            }
        }

        internal static string Name(Entity entity)
        {
            switch (entity)
            {
                case null:
                    return "nobody";
                case EntityPlayer player:
                    return $"player {player.EntityName}";
                case EntityCgNpc npc:
                    return $"{npc.entityId} {EntityClass.list[npc.entityClass].entityClassName.Replace("cgNpc_", "")}";
                default:
                    return $"{EntityClass.list[entity.entityClass].entityClassName} {entity.entityId}";
            }
        }

        internal static string Distance(Entity a, Entity b) => a != null && b != null ? $"{Vector3.Distance(a.position, b.position):0} m" : "?";

        /// <summary>Server: logs a snapshot of the NPCs near players every few seconds.</summary>
        internal static void Update()
        {
            if (!On || Time.time < nextSnapshot)
            {
                return;
            }

            nextSnapshot = Time.time + SnapshotSeconds;
            World world = GameManager.Instance.World;
            foreach (EntityCgNpc npc in world.Entities.list.OfType<EntityCgNpc>().ToList())
            {
                if (!npc.IsAlive() || !world.Players.list.Any(p => (p.position - npc.position).sqrMagnitude < SnapshotRange * SnapshotRange))
                {
                    continue;
                }

                EntityAlive target = npc.GetAttackTarget();
                string tasks = npc.aiManager == null ? "" : string.Join(",", npc.aiManager.tasks.GetExecutingTasks().Select(t => t.action.GetType().Name.Replace("EAI", "")));
                float speed = new Vector2(npc.motion.x, npc.motion.z).magnitude * 20f;
                string path = npc.navigator == null ? "none" : npc.navigator.isPlanningPath() ? "planning" : npc.navigator.noPath() ? "none" : "following";
                Log(npc, $"at {npc.position.x:0} {npc.position.y:0} {npc.position.z:0}, health {npc.Health}, speed {speed:0.0} m/s, forward {npc.speedForward:0.00}, "
                    + $"ground {npc.onGround}, blocked {npc.moveHelper?.BlockedTime ?? 0f:0.0}s, path {path}, target {Name(target)} {(target != null ? Distance(npc, target) + (npc.CanSee(target) ? " seen" : " unseen") : "")}, "
                    + $"tasks [{tasks}], AI rate {npc.aiActiveScale:0.#}, animator {AnimatorState(npc)}");
            }
        }

        private static string AnimatorState(EntityAlive npc)
        {
            Animator anim = npc.emodel?.avatarController?.GetAnimator();
            if (anim == null)
            {
                return $"none ({npc.emodel?.avatarController?.GetType().Name ?? "no controller"})";
            }

            return $"{anim.runtimeAnimatorController?.name ?? "no controller"} {(anim.enabled ? "on" : "off")}, visible {npc.emodel.visible}, "
                + $"Forward {anim.GetFloat("Forward"):0.00}, IsMoving {anim.GetBool("IsMoving")}, hold type {anim.GetInteger("WeaponHoldType")}";
        }

        // Every hit by or on one of our NPCs.
        [HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.DamageEntity))]
        private static class LogHits
        {
            private static void Postfix(EntityAlive __instance, DamageSource _damageSource, int _strength, int __result)
            {
                if (!On)
                {
                    return;
                }

                Entity attacker = __instance.world?.GetEntity(_damageSource.getEntityId());
                if (__instance is EntityCgNpc || attacker is EntityCgNpc)
                {
                    Log(attacker, $"hit {Name(__instance)} for {__result} ({_strength} before armor), {Distance(attacker, __instance)} away; health now {__instance.Health}");
                }
            }
        }

        // Every attack an NPC starts, with what it's holding and how far its target is.
        [HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.Attack))]
        private static class LogAttacks
        {
            private static void Postfix(EntityAlive __instance, bool _isReleased, bool __result)
            {
                if (On && !_isReleased && __instance is EntityCgNpc)
                {
                    EntityAlive target = __instance.GetAttackTarget();
                    Log(__instance, $"attacks with {__instance.inventory.holdingItem.Name} at {Name(target)} {Distance(__instance, target)}: {(__result ? "fired" : "refused")}");
                }
            }
        }
    }
}
