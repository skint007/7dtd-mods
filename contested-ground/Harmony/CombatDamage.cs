using HarmonyLib;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Headshot and body-hit damage for player attackers.
    ///
    /// Config/entityclasses.xml adds passive effects to the player that read their values from
    /// two cvars. ItemActionAttack.Hit tags each hit with the body part it landed on, so the
    /// headshot cvar only applies to "head" hits and the body cvar to "upperbody" (chest and
    /// arms) and "lowerbody" (legs) hits. Before every hit, the patch below writes both cvars on
    /// the attacking player from the current settings.
    ///
    /// The cvars start with '.', so the game never sends them over the network or saves them.
    /// Every machine sets its own copy, and Gears syncs the world's settings to every client,
    /// so all machines compute the same damage.
    /// </summary>
    internal static class CombatDamage
    {
        // Vanilla headshots do 2x. Without Gears these defaults apply.
        internal const float VanillaHeadshot = 2f;
        internal static float Headshot = 3f;
        internal static float Body = 0.75f;

        private const string HeadshotCVar = ".cgHeadshotBonus";
        private const string BodyCVar = ".cgBodyBonus";

        /// <summary>Sets both settings, clamped to the ranges ModSettings.xml offers.</summary>
        internal static void Set(float headshot, float body)
        {
            Headshot = Mathf.Clamp(headshot, 1f, 5f);
            Body = Mathf.Clamp(body, 0.25f, 1f);
        }

        // Both effects are perc_add, so the cvars hold the difference from vanilla.
        // SetCustomVar skips unchanged values, so repeating this on every hit is cheap.
        private static void WriteCVars(EntityPlayer player)
        {
            player.Buffs.SetCustomVar(HeadshotCVar, Headshot - VanillaHeadshot, _netSync: false);
            player.Buffs.SetCustomVar(BodyCVar, Body - 1f, _netSync: false);
        }

        // Hit is shared by guns, melee, and projectiles, on whichever machine runs the attack.
        [HarmonyPatch(typeof(ItemActionAttack), nameof(ItemActionAttack.Hit))]
        private static class HitPatch
        {
            private static void Prefix(int _attackerEntityId)
            {
                if (GameManager.Instance.World?.GetEntity(_attackerEntityId) is EntityPlayer player)
                {
                    WriteCVars(player);
                }
            }
        }
    }
}
