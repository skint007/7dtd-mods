using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// A new player gets a few minutes before faction NPCs shoot them on sight and before patrols
    /// and hunt squads come for them: a new world can put the spawn point right beside a hostile
    /// base. A respawn after dying gets a shorter one. Hurting a faction NPC ends it early, and
    /// NPCs always fight back against whoever hurts them. Server only; not saved.
    ///
    /// A client reports its own spawn reason, so for remote players the server only believes
    /// what it saw itself: a player it had no save for, or one whose copy it had as dead.
    /// </summary>
    internal static class SpawnGrace
    {
        private const float NewPlayerSeconds = 300f;
        private const float RespawnSeconds = 60f;

        private static readonly Dictionary<int, float> until = new Dictionary<int, float>();
        // Remote players the server added with no save of their own, until they finish spawning.
        private static readonly HashSet<int> newcomers = new HashSet<int>();
        // Remote players whose copy here was dead when they reported respawning.
        private static readonly HashSet<int> revived = new HashSet<int>();

        private static bool IsServer => SingletonMonoBehaviour<ConnectionManager>.Instance?.IsServer == true;

        internal static void OnSpawned(EntityPlayer player, RespawnType type)
        {
            bool remote = player.isEntityRemote;
            float seconds = type == RespawnType.NewGame && !remote ? NewPlayerSeconds
                : type == RespawnType.EnterMultiplayer && (!remote || newcomers.Remove(player.entityId)) ? NewPlayerSeconds
                : type == RespawnType.Died && (!remote || revived.Remove(player.entityId)) ? RespawnSeconds
                : 0f;
            if (seconds <= 0f)
            {
                return;
            }

            until[player.entityId] = Time.time + seconds;
            Debug.Log($"[ContestedGround] {player.EntityName} spawned ({type}): faction NPCs hold fire for {seconds:0} s");
            Standing.Notify(player, seconds >= 60f * 2f
                ? $"Faction fighters will leave you be for {seconds / 60f:0} minutes unless you attack them."
                : $"Faction fighters will leave you be for {seconds:0} seconds unless you attack them.");
        }

        /// <summary>Whether NPCs leave the player alone unless the player attacks first.</summary>
        internal static bool Has(EntityPlayer player) => until.TryGetValue(player.entityId, out float end) && Time.time < end;

        internal static void End(EntityPlayer player)
        {
            newcomers.Remove(player.entityId);
            if (until.Remove(player.entityId))
            {
                Debug.Log($"[ContestedGround] {player.EntityName} attacked a faction NPC: spawn grace over");
            }
        }

        internal static void Clear()
        {
            until.Clear();
            newcomers.Clear();
            revived.Clear();
        }

        /// <summary>
        /// The server creates a joining player's entity, and puts it in the world, before the
        /// client has loaded in and reported spawning. A first-timer is covered from here, so
        /// NPCs beside the spawn point can't take them while they load; spawning restarts it.
        /// </summary>
        [HarmonyPatch(typeof(EntityPlayer), nameof(EntityPlayer.Respawn))]
        private static class NewcomerOnCreate
        {
            private static void Postfix(EntityPlayer __instance, RespawnType _reason)
            {
                if (_reason == RespawnType.EnterMultiplayer && __instance.isEntityRemote && IsServer)
                {
                    newcomers.Add(__instance.entityId);
                    until[__instance.entityId] = Time.time + NewPlayerSeconds;
                }
            }
        }

        /// <summary>
        /// Grace keeps NPCs from picking the player as a target, but a shot at a zombie beside them
        /// can still land on them. Damage from faction NPCs doesn't count while it lasts. The
        /// server runs every NPC's attacks, so this is where they land, local player or remote.
        /// </summary>
        [HarmonyPatch(typeof(EntityPlayer), nameof(EntityPlayer.DamageEntity))]
        private static class NoStrayHits
        {
            private static bool Prefix(EntityPlayer __instance, DamageSource _damageSource, ref int __result)
            {
                if (until.Count == 0 || !Has(__instance)
                    || !(GameManager.Instance.World?.GetEntity(_damageSource.getEntityId()) is EntityCgNpc npc) || npc is EntityCgTurned)
                {
                    return true;
                }

                __result = 0;
                return false;
            }
        }

        /// <summary>Notes whether a remote player reporting a death respawn was dead here, before vanilla revives them.</summary>
        [HarmonyPatch(typeof(GameManager), nameof(GameManager.PlayerSpawnedInWorld))]
        private static class NoteRevived
        {
            private static void Prefix(RespawnType _respawnReason, int _entityId)
            {
                if (_respawnReason == RespawnType.Died && IsServer
                    && GameManager.Instance.World?.GetEntity(_entityId) is EntityPlayer player && player.isEntityRemote && player.IsDead())
                {
                    revived.Add(_entityId);
                }
            }
        }
    }
}
