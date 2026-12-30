using System.Linq;
using GamePath;
using HarmonyLib;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// NPC diagnostics for playtesting, written to the game log as lines starting with
    /// "[CG-NPC]": what each NPC targets, its attacks and hits, its walks, and every few
    /// seconds a snapshot of each NPC near a player (movement, AI tasks, animator). Runs where
    /// the AI runs: the host or server. Off until "cg debug"
    /// turns it on.
    /// </summary>
    internal static class NpcDebug
    {
        internal static bool On;

        private const float SnapshotSeconds = 5f;
        private const float SnapshotRange = 120f;
        private static float nextSnapshot;
        private static bool parametersLogged;

        internal static void Log(Entity npc, string text)
        {
            if (On)
            {
                Debug.Log($"[CG-NPC] {Name(npc)} {text}");
            }
        }

        /// <summary>The same for an interpolated string, which is only built when it's logged.</summary>
        internal static void Log(Entity npc, DebugText text)
        {
            if (On)
            {
                Debug.Log($"[CG-NPC] {Name(npc)} {text.ToString()}");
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
                Log(npc, $"({npc.Skill.Name}) at {npc.position.x:0} {npc.position.y:0} {npc.position.z:0}, health {npc.Health}, speed {speed:0.0} m/s, forward {npc.speedForward:0.00}, "
                    + $"ground {npc.onGround}, blocked {npc.moveHelper?.BlockedTime ?? 0f:0.0}s, path {path}, target {Name(target)} {(target != null ? Distance(npc, target) + (npc.CanSee(target) ? " seen" : " unseen") : "")}, "
                    + $"tasks [{tasks}], AI rate {npc.aiActiveScale:0.#}, {Heading(npc)}, animator {AnimatorState(npc)}");
            }

            // To compare NPC speeds against.
            foreach (EntityPlayer player in world.Players.list)
            {
                Debug.Log($"[CG-NPC] player {player.EntityName} moves at {new Vector2(player.speedForward, player.speedStrafe).magnitude:0.0} m/s");
            }
        }

        // Which way the NPC faces against where its path goes next, and its move state.
        // Facing far from the path makes the game slow it to a crawl.
        private static string Heading(EntityAlive npc)
        {
            PathEntity path = npc.navigator?.getPath();
            string next = "no path";
            if (path != null && path.HasPoints() && !path.isFinished())
            {
                Vector3 to = path.CurrentPoint.projectedLocation - npc.position;
                next = $"path point {to.magnitude:0.0} m away at bearing {Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg:0}, {path.NodeCountRemaining()} points left, path ends {Vector3.Distance(path.GetEndPos(), npc.position):0} m away";
            }

            return $"facing {npc.rotation.y:0}, {next}, move helper {(npc.moveHelper?.IsActive == true ? $"active at speed {npc.moveHelper.moveSpeed:0.00}" : "idle")}, speed modifier {npc.speedModifier:0.00}";
        }

        private static string AnimatorState(EntityAlive npc)
        {
            Animator anim = npc.emodel?.avatarController?.GetAnimator();
            if (anim == null)
            {
                return $"none ({npc.emodel?.avatarController?.GetType().Name ?? "no controller"})";
            }

            return $"{anim.runtimeAnimatorController?.name ?? "no controller"} {(anim.enabled ? "on" : "off")}, visible {npc.emodel.visible}, "
                + $"Forward {anim.GetFloat("Forward"):0.00}, IsMoving {anim.GetBool("IsMoving")}, hold type {anim.GetInteger("WeaponHoldType")}, {Held(npc)}, {Layers(npc)}";
        }

        // Which clip each animator layer plays, and the aim flag, to see what lowers the gun
        // between shots. The animator's parameters are logged once.
        internal static string Layers(EntityAlive npc)
        {
            Animator anim = npc.emodel?.avatarController?.GetAnimator();
            if (anim == null)
            {
                return "no animator";
            }

            if (!parametersLogged)
            {
                parametersLogged = true;
                Debug.Log($"[CG-NPC] animator {anim.runtimeAnimatorController?.name} parameters: {string.Join(", ", anim.parameters.Select(p => $"{p.name} ({p.type})"))}");
            }

            string layers = string.Join("; ", Enumerable.Range(0, anim.layerCount).Select(i =>
            {
                AnimatorClipInfo[] clips = anim.GetCurrentAnimatorClipInfo(i);
                AnimatorClipInfo[] next = anim.GetNextAnimatorClipInfo(i);
                string clip = clips.Length > 0 ? clips[0].clip.name : "-";
                return $"{anim.GetLayerName(i)} {anim.GetLayerWeight(i):0.#} {clip}{(next.Length > 0 ? " -> " + next[0].clip.name : "")}";
            }));
            return $"aiming {npc.AimingGun} (IsAiming {anim.GetBool("IsAiming")}), carry {anim.GetInteger("WeaponCarry")}, layers [{layers}]";
        }

        // The held item's model and what it's attached to: the hand bone when it shows.
        private static string Held(EntityAlive npc)
        {
            Transform held = npc.inventory?.GetHoldingItemTransform();
            return held == null ? "held model none" : $"held model {held.name} in {(held.parent ? held.parent.name : "nothing")}{(held.gameObject.activeInHierarchy ? "" : " (hidden)")}";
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

        // Each NPC shot or swing that connected, and the damage it carried. A miss shows as an
        // attack that fired with no line here.
        [HarmonyPatch(typeof(ItemActionAttack), nameof(ItemActionAttack.Hit))]
        private static class LogShotHits
        {
            private static void Prefix(WorldRayHitInfo hitInfo, int _attackerEntityId, float _entityDamage, bool _forceNoDamage)
            {
                Entity attacker = On ? GameManager.Instance.World?.GetEntity(_attackerEntityId) : null;
                if (attacker is EntityCgNpc && hitInfo?.tag != null)
                {
                    string what = hitInfo.tag.StartsWith("E_") ? $"{Name(ItemActionAttack.FindHitEntityNoTagCheck(hitInfo, out string part))} ({part})" : $"{hitInfo.tag} at {hitInfo.hit.blockPos}";
                    Log(attacker, $"struck {what}, {Mathf.Sqrt(hitInfo.hit.distanceSq):0.0} m away, damage {_entityDamage:0}{(_forceNoDamage ? " (no damage forced)" : "")}");
                }
            }
        }

        // Every swing an NPC starts and every round it fires, with how far its target is. Gunners
        // hold the trigger through a burst, so only pulls that used a round are logged.
        [HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.Attack))]
        private static class LogAttacks
        {
            private static void Prefix(EntityAlive __instance, out int __state) => __state = __instance.inventory?.holdingItemItemValue.Meta ?? 0;

            private static void Postfix(EntityAlive __instance, bool _isReleased, bool __result, int __state)
            {
                if (!On || _isReleased || !(__instance is EntityCgNpc))
                {
                    return;
                }

                EntityAlive target = __instance.GetAttackTarget();
                int left = __instance.inventory.holdingItemItemValue.Meta;
                if (__instance.inventory.holdingItemData.actionData[0] is ItemActionRanged.ItemActionDataRanged)
                {
                    if (left < __state)
                    {
                        Log(__instance, $"fires {__instance.inventory.holdingItem.Name} at {Name(target)} {Distance(__instance, target)}, {left} left, {Layers(__instance)}");
                    }
                }
                else
                {
                    Log(__instance, $"attacks with {__instance.inventory.holdingItem.Name} at {Name(target)} {Distance(__instance, target)}: {(__result ? "fired" : "refused")}");
                }
            }
        }
    }
}
