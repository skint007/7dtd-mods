using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Drags the local player behind the snatcher holding them. Players move themselves, so
    /// this has to run on the player's own machine: while the cgBuffSnatched buff lasts (the
    /// server adds it when a snatcher hits), the player is pushed toward a point just behind
    /// the nearest snatcher. The push goes through the player controller's external force, so
    /// walls still stop the player. The buff also stops the player walking or jumping away
    /// (Config/buffs.xml). Killing or losing the snatcher ends the drag.
    /// </summary>
    internal static class SnatchDrag
    {
        // How fast the player is pulled, in meters per second. A little above zombie sprint.
        private const float PullSpeed = 7f;
        private const float HoldDistance = 1.1f;
        private const float GrabRange = 5f;

        internal static void Update()
        {
            World world = GameManager.Instance.World;
            EntityPlayerLocal player = world?.GetPrimaryPlayer();
            if (player == null || !player.IsAlive() || !player.Buffs.HasBuff(SpecialZombies.SnatchedBuff))
            {
                return;
            }

            // Killed or lost: the player is free to move again straight away.
            EntityAlive snatcher = SpecialZombies.NearestSnatcher(world, player.position, GrabRange);
            if (snatcher == null)
            {
                player.Buffs.RemoveBuff(SpecialZombies.SnatchedBuff);
                return;
            }

            vp_FPController controller = player.vp_FPController;
            if (controller == null)
            {
                return;
            }

            Vector3 toPlayer = player.position - snatcher.position;
            toPlayer.y = 0f;
            Vector3 anchor = snatcher.position + (toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : -snatcher.GetLookVector().normalized) * HoldDistance;
            Vector3 pull = anchor - player.position;
            pull.y = 0f;

            // The controller adds its external force to each physics step's movement, which is
            // in meters per 1/60 second, and damps it afterwards. Setting it every frame keeps a
            // steady pull while the buff lasts.
            controller.m_ExternalForce = Vector3.ClampMagnitude(pull, PullSpeed / 60f);
        }
    }
}
