using HarmonyLib;
using UnityEngine;

namespace CommonSense
{
    /// <summary>
    /// Now and then the local player yells an action movie one-liner after killing or knocking
    /// down a hostile. Male and female voices have their own lines. The quip plays on the player
    /// like a shout, so everyone nearby hears it, but its sound nodes have no noise entry, so it
    /// doesn't alert the AI or raise an alarm.
    /// </summary>
    internal static class Quips
    {
        // Sound node names in Config/sounds.xml are this plus the line name. The WAV files are
        // quip_<line>_m.wav or quip_<line>_f.wav.
        private const string SoundPrefix = "commonsense_quip_";

        internal static readonly string[] MaleLines =
        {
            "stay", "thought", "next", "pieces", "firsttime",
            "funeral", "friends", "dates", "slow", "walkitoff",
        };

        internal static readonly string[] FemaleLines =
        {
            "sweetheart", "hurt", "byebye", "moisturize", "manicure",
            "meat", "type", "rot", "mall", "callme",
        };

        // The quip waits this long after the takedown so it doesn't play over the hit and the
        // hostile's death or stagger sounds.
        private const float Delay = 0.75f;

        private static int lastMale = -1, lastFemale = -1;

        // The line waiting for its delay to pass, or null.
        private static string pendingLine;
        private static int pendingPlayerId = -1;
        private static float pendingAt;

        /// <summary>
        /// Rolls <see cref="CommonSenseMod.QuipChance"/> and, if the voice is free, queues a line to
        /// play after <see cref="Delay"/>. The voice counts as busy from now, so a shout can't start
        /// during the wait and overlap the quip.
        /// </summary>
        internal static void TryPlay(EntityPlayerLocal player)
        {
            if (player.IsDead() || Time.time < Voices.BusyUntil || UnityEngine.Random.value >= CommonSenseMod.QuipChance)
            {
                return;
            }

            bool male = player.IsMale;
            string line = male
                ? MaleLines[Voices.Pick(MaleLines.Length, ref lastMale)]
                : FemaleLines[Voices.Pick(FemaleLines.Length, ref lastFemale)];

            pendingLine = line;
            pendingPlayerId = player.entityId;
            pendingAt = Time.time + Delay;
            Voices.BusyUntil = pendingAt + Voices.Seconds("quip_" + line, male) + Shout.LineMargin;
        }

        /// <summary>Call every frame. Plays the queued line once its delay has passed.</summary>
        internal static void Update()
        {
            if (pendingLine == null || Time.time < pendingAt)
            {
                return;
            }

            string line = pendingLine;
            pendingLine = null;

            // Skip the line if the player died or left during the wait, and free the voice.
            EntityPlayerLocal player = GameManager.Instance?.World?.GetPrimaryPlayer();
            if (player == null || player.entityId != pendingPlayerId || player.IsDead())
            {
                Voices.BusyUntil = Time.time;
                return;
            }

            player.PlayOneShot(SoundPrefix + line);
        }

        /// <summary>Drops a queued line, for when the world shuts down.</summary>
        internal static void Clear()
        {
            pendingLine = null;
        }
    }

    /// <summary>
    /// Spots the local player's takedowns. The game runs this method for every hit on the
    /// attacker's machine, on a host and on a client alike. A takedown is a hit that kills a
    /// living hostile, or knocks a standing one to the ground or onto a knee. Checking the state
    /// before and after the hit means a repeat of the same hit, or a hit on a corpse, never counts.
    /// </summary>
    [HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.ProcessDamageResponseLocal))]
    internal static class TakedownPatch
    {
        private static readonly FastTags<TagGroup.Global> RobotTag = FastTags<TagGroup.Global>.Parse("perkTurrets");

        [HarmonyPrefix]
        private static void Before(EntityAlive __instance, out (bool alive, bool standing) __state)
        {
            __state = (!__instance.IsDead(), __instance.bodyDamage.CurrentStun == EnumEntityStunType.None);
        }

        [HarmonyPostfix]
        private static void After(EntityAlive __instance, DamageResponse _dmResponse, (bool alive, bool standing) __state)
        {
            // Boars are hostile animals but aren't flagged as enemies, so they can spawn in safe zones.
            bool hostile = __instance is EntityEnemy || __instance.EntityClass?.bIsEnemyEntity == true;
            if (!__state.alive || __instance is EntityPlayer || !hostile)
            {
                return;
            }

            // Turrets and traps credit their hits to their owner. Placed turrets, blade traps, and
            // dart traps flag them as trap kills. Deployed Junk Turrets, Junk Sledges, and drones
            // attack with their own item, tagged perkTurrets. Both survive the network, so skip them
            // anywhere. A Junk Turret or Junk Sledge fired by hand is the player's own kill.
            EntityPlayerLocal player = __instance.world?.GetPrimaryPlayer();
            DamageSource source = _dmResponse.Source;
            if (player == null || source == null || source.getEntityId() != player.entityId || source.bTrapKillXP)
            {
                return;
            }

            ItemClass weapon = source.AttackingItem?.ItemClass;
            if (weapon != null && weapon.HasAnyTags(RobotTag) && player.inventory?.holdingItem != weapon)
            {
                return;
            }

            EnumEntityStunType stun = __instance.bodyDamage.CurrentStun;
            bool knockedDown = __state.standing && (stun == EnumEntityStunType.Prone || stun == EnumEntityStunType.Kneel);
            if (__instance.IsDead() || knockedDown)
            {
                Quips.TryPlay(player);
            }
        }
    }
}
