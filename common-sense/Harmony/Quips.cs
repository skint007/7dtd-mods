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

        private static int lastMale = -1, lastFemale = -1;

        /// <summary>Rolls <see cref="CommonSenseMod.QuipChance"/> and, if the voice is free, plays a line.</summary>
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

            Voices.BusyUntil = Time.time + Voices.Seconds("quip_" + line, male) + Shout.LineMargin;
            player.PlayOneShot(SoundPrefix + line);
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
