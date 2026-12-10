using System.Collections.Generic;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// A new player gets a few minutes before faction NPCs shoot them on sight and before patrols
    /// and hunt squads come for them: a new world can put the spawn point right beside a hostile
    /// base. A respawn after dying gets a shorter one. Hurting a faction NPC ends it early, and
    /// NPCs always fight back against whoever hurts them. Server only; not saved.
    /// </summary>
    internal static class SpawnGrace
    {
        private const float NewPlayerSeconds = 300f;
        private const float RespawnSeconds = 60f;

        private static readonly Dictionary<int, float> until = new Dictionary<int, float>();

        internal static void OnSpawned(EntityPlayer player, RespawnType type)
        {
            float seconds = type == RespawnType.NewGame || type == RespawnType.EnterMultiplayer ? NewPlayerSeconds
                : type == RespawnType.Died ? RespawnSeconds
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
            if (until.Remove(player.entityId))
            {
                Debug.Log($"[ContestedGround] {player.EntityName} attacked a faction NPC: spawn grace over");
            }
        }

        internal static void Clear() => until.Clear();
    }
}
