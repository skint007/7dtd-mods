using InControl;
using UnityEngine;

namespace TeamPing
{
    /// <summary>
    /// Reads the ping key for the local player, raycasts from the crosshair, shows the ping
    /// locally, and hands it to the server for relay to party members.
    /// </summary>
    internal static class PingInput
    {
        internal const float MaxRange = 300f;
        internal const float Cooldown = 0.5f;

        // Same layer and hit masks vanilla guns use, so a ping lands where a bullet would.
        private const int RaycastLayerMask = -538751005;
        private const int RaycastHitMask = 8;

        private static float nextPingTime;

        internal static void Update()
        {
            PlayerAction ping = TeamPingMod.Actions?.Ping;
            if (ping == null || !ping.WasPressed || Time.time < nextPingTime)
            {
                return;
            }

            World world = GameManager.Instance.World;
            EntityPlayerLocal player = world?.GetPrimaryPlayer();
            if (player == null || player.IsDead() || IsUiBlocking(player) || VanillaUsesSameClick(player))
            {
                return;
            }

            // Like vanilla guns, move the player's own model off the raycast layers while casting
            // so a third-person look ray can't hit the player's body.
            int modelLayer = player.GetModelLayer();
            player.SetModelLayer(2);
            bool didHit;
            try
            {
                didHit = Voxel.Raycast(world, player.GetLookRay(), MaxRange, RaycastLayerMask, RaycastHitMask, 0f);
            }
            finally
            {
                player.SetModelLayer(modelLayer);
            }

            if (!didHit)
            {
                return;
            }

            WorldRayHitInfo hit = Voxel.voxelRayHitInfo;
            int targetEntityId = -1;
            Vector3 position = hit.hit.pos;
            if (ItemActionAttack.FindHitEntity(hit) is EntityEnemy enemy && !enemy.IsDead())
            {
                targetEntityId = enemy.entityId;
                position = enemy.position;
            }

            nextPingTime = Time.time + Cooldown;
            Pings.Show(player.entityId, position, targetEntityId);

            if (SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
            {
                PingRelay.Relay(world, player.entityId, position, targetEntityId);
            }
            else
            {
                SingletonMonoBehaviour<ConnectionManager>.Instance.SendToServer(
                    NetPackageManager.GetPackage<NetPackageTeamPing>().Setup(player.entityId, position, targetEntityId));
            }
        }

        // Chat, console, inventory, map, and menus all own the mouse while they are open.
        private static bool IsUiBlocking(EntityPlayerLocal player)
        {
            GUIWindowManager windows = LocalPlayerUI.GetUIForPlayer(player)?.windowManager;
            return windows == null || windows.IsInputActive() || windows.IsCursorWindowOpen() || windows.IsModalWindowOpen();
        }

        // Vanilla's "Flip Camera" action (middle mouse by default) swaps the shoulder in third
        // person and cycles 4x/8x scope zoom while aiming. Skip the ping when it does either.
        private static bool VanillaUsesSameClick(EntityPlayerLocal player)
        {
            // IsPressed also covers InControl updating on a different frame than this hook.
            var cameraFunction = player.playerInput.CameraFunction;
            if (!cameraFunction.WasPressed && !cameraFunction.IsPressed)
            {
                return false;
            }

            if (!player.bFirstPersonView)
            {
                return true;
            }

            if (!player.AimingGun || player.inventory?.holdingItemData == null)
            {
                return false;
            }

            foreach (ItemActionData actionData in player.inventory.holdingItemData.actionData)
            {
                if (actionData is ItemActionZoom.ItemActionDataZoom zoom && zoom.MaxZoomIn != zoom.MaxZoomOut)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
