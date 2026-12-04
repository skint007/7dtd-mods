using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Drags the local player behind the snatcher holding them. Players move themselves, so
    /// this has to run on the player's own machine: while the cgBuffSnatched buff lasts (the
    /// server adds it when a snatcher hits), the player is pulled toward a point just behind
    /// the nearest snatcher. The buff also stops the player walking or jumping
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

            EntityAlive snatcher = SpecialZombies.NearestSnatcher(world, player.position, GrabRange);
            vp_FPController controller = player.vp_FPController;
            if (snatcher == null || controller == null)
            {
                return;
            }

            Vector3 toPlayer = player.position - snatcher.position;
            toPlayer.y = 0f;
            Vector3 anchor = snatcher.position + (toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : -snatcher.GetLookVector().normalized) * HoldDistance;
            Vector3 step = Vector3.MoveTowards(player.position, anchor, PullSpeed * Time.deltaTime) - player.position;
            if (step.sqrMagnitude > 0.0001f)
            {
                // The controller's transform is in render space, offset from world space, so move it by the delta.
                controller.SetPosition(controller.Transform.position + step);
            }
        }
    }
}
