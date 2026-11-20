using HarmonyLib;
using UnityEngine;

namespace Lean
{
    /// <summary>
    /// Leans the local player's first-person camera. Vanilla rebuilds the camera's position and
    /// rotation from scratch in every LateUpdate, so this postfix slides and rolls it on top of
    /// that each frame without the offsets adding up. The first-person arms and the gun hang
    /// under the camera and lean with it, and shots come from the camera, so you can shoot from
    /// the lean too. In third person the camera stays put and only the body leans. Also sends the
    /// lean to other players through <see cref="LeanSync"/>.
    /// </summary>
    [HarmonyPatch(typeof(vp_FPCamera), nameof(vp_FPCamera.LateUpdate))]
    internal static class LeanCamera
    {
        // How far the head slides sideways and drops at full lean, in metres.
        private const float MaxOffset = 0.3f;
        private const float MaxDrop = 0.06f;

        // How far the view rolls at full lean, in degrees.
        private const float MaxRoll = 12f;

        // Keeps the camera at least this far from walls, more when the near plane is wider than
        // that, as on ultrawide screens at a high field of view.
        private const float MinWallClearance = 0.2f;
        private const float NearPlaneMargin = 0.02f;

        // Layers vanilla's camera collision checks against.
        private const int CollisionMask = 1082195968;

        /// <summary>
        /// The local player's lean after easing and walls: -1 is a full lean left, 1 a full lean
        /// right. <see cref="LeanBody"/> tilts the player's own model by it in third person.
        /// </summary>
        internal static float Current { get; private set; }

        // The slide applied last frame, in the camera parent's space. Vanilla doesn't rebuild the
        // first-person camera's position while the controller is off, as on ladders, so the slide
        // would otherwise stay baked in until it turns back on.
        private static Vector3 appliedOffset;

        [HarmonyPostfix]
        private static void Postfix(vp_FPCamera __instance)
        {
            vp_FPController controller = __instance.FPController;
            EntityPlayerLocal player = controller != null ? controller.localPlayer : null;
            if (player == null)
            {
                return;
            }

            // Vanilla rebuilds the camera's position every frame except in first person with the
            // controller off or the camera locked. Then the camera keeps last frame's position,
            // so take last frame's slide back out.
            bool rebuilt = !player.bFirstPersonView || (controller.enabled && !__instance.Locked3rdPerson);
            if (!rebuilt && appliedOffset != Vector3.zero)
            {
                __instance.Transform.localPosition -= appliedOffset;
            }

            appliedOffset = Vector3.zero;

            // Vanilla leaves the camera alone in these cases, so there is no fresh pose to lean.
            bool canLean = controller.enabled && !__instance.Locked3rdPerson && player.AttachedToEntity == null;
            int target = canLean ? LeanInput.Target : 0;
            float current = Mathf.MoveTowards(Current, target, Time.deltaTime / Leans.LeanSeconds);

            if (canLean && current != 0f)
            {
                bool firstPerson = player.bFirstPersonView;
                float yaw = firstPerson ? __instance.m_Yaw : player.rotation.y;
                Vector3 side = Quaternion.Euler(0f, yaw, 0f) * Vector3.right * Mathf.Sign(current);

                // Stop at walls. In first person, cast from the camera itself, after vanilla has
                // lowered it under low ceilings. In third person, cast from the head. Clamping the
                // lean itself, not just the camera, keeps the body other players see out of the
                // wall too.
                Vector3 origin = firstPerson
                    ? __instance.Transform.position
                    : controller.SmoothPosition + Vector3.up * (__instance.PositionOffset.y + __instance.AimingPositionOffset.y);

                // Cast along the path a full lean moves the camera: sideways and slightly down.
                Vector3 fullMove = side * MaxOffset + Vector3.down * MaxDrop;
                float moveLength = fullMove.magnitude;
                Vector3 path = fullMove / moveLength;

                // A sphere cast ignores anything the sphere already touches where it starts, and
                // near the top of the player's capsule a ledge can sit closer than the clearance.
                // So start one clearance back along the path and subtract that back-off. An
                // angled ledge can still touch the backed-off sphere, so a ray along the path
                // backs it up: a ray starts at a point and can't begin inside anything.
                float clearance = firstPerson ? Clearance(player.playerCamera) : MinWallClearance;
                float reach = moveLength + clearance;
                float clear = reach;
                if (Physics.SphereCast(origin - path * clearance, clearance, path, out RaycastHit sphereHit, reach, CollisionMask, QueryTriggerInteraction.Ignore))
                {
                    clear = sphereHit.distance - clearance;
                }

                if (Physics.Raycast(origin, path, out RaycastHit rayHit, reach, CollisionMask, QueryTriggerInteraction.Ignore))
                {
                    clear = Mathf.Min(clear, rayHit.distance - clearance);
                }

                float limit = Mathf.Clamp01(clear / moveLength);
                current = Mathf.Clamp(current, -limit, limit);

                // In third person only the body leans. The camera stays where vanilla put it.
                if (firstPerson)
                {
                    Transform camera = __instance.Transform;
                    Vector3 offset = fullMove * Mathf.Abs(current);
                    camera.position += offset;
                    appliedOffset = camera.parent != null ? camera.parent.InverseTransformVector(offset) : offset;
                    camera.rotation = Quaternion.AngleAxis(-current * MaxRoll, camera.forward) * camera.rotation;
                }
            }

            Current = current;
            LeanSync.Update(player, current);
        }

        // How far the camera has to stay from walls so no corner of its near plane, however the
        // roll turns it, reaches into one.
        private static float Clearance(Camera camera)
        {
            if (camera == null)
            {
                return MinWallClearance;
            }

            float near = camera.nearClipPlane;
            float halfHeight = near * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfWidth = halfHeight * camera.aspect;
            float corner = Mathf.Sqrt(near * near + halfHeight * halfHeight + halfWidth * halfWidth);
            return Mathf.Max(MinWallClearance, corner + NearPlaneMargin);
        }

        /// <summary>Stands the lean up. Keeps the slide record, which the camera may still carry.</summary>
        internal static void Clear()
        {
            Current = 0f;
        }

        /// <summary>Forgets everything when the world shuts down and the camera goes away.</summary>
        internal static void Reset()
        {
            Current = 0f;
            appliedOffset = Vector3.zero;
        }
    }
}
