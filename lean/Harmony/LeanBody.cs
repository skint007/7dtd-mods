using HarmonyLib;
using UnityEngine;

namespace Lean
{
    /// <summary>
    /// Tilts players' upper bodies to match their lean: other players always, and your own in
    /// third person. Runs after the model's LateUpdate, once the animator has posed the bones for
    /// the frame and vanilla has bent the spine for crouching, so the lean adds on top of both.
    /// The hit colliders sit on these bones, so the head and chest move out from cover with the
    /// lean and can be shot there.
    /// </summary>
    [HarmonyPatch(typeof(EModelBase), nameof(EModelBase.LateUpdate))]
    internal static class LeanBody
    {
        // How far the upper body tilts at full lean, in degrees. Tuned by eye in third person.
        private const float MaxAngle = 28f;

        // Each bone takes an equal share of the tilt, so the spine bends in a curve.
        private static readonly string[] SpineBones = { "Spine", "Spine1", "Spine2" };

        [HarmonyPostfix]
        private static void Postfix(EModelBase __instance)
        {
            if (!(__instance is EModelSDCS model) || !(model.entity is EntityPlayer player))
            {
                return;
            }

            // Your own body only shows in third person. In first person it is hidden and vanilla
            // stops animating it.
            float lean;
            if (player is EntityPlayerLocal local)
            {
                if (local.bFirstPersonView)
                {
                    return;
                }

                lean = LeanCamera.Current;
            }
            else
            {
                lean = Leans.Step(player.entityId, Time.deltaTime);
            }
            if (lean == 0f || model.IsRagdollActive || player.IsDead() || player.AttachedToEntity != null)
            {
                return;
            }

            // The tilt only stays put because the animator rewrites the bones every frame. Without
            // a running animator it would add up frame after frame. While the game is paused no
            // time passes, the animator doesn't rewrite them, and last frame's tilt is still there.
            Animator animator = model.avatarController != null ? model.avatarController.GetAnimator() : null;
            if (Time.deltaTime <= 0f || animator == null || !animator.isActiveAndEnabled || model.boneCatalog == null)
            {
                return;
            }

            // Tilt around the way the player faces. A negative angle around forward tips the top of
            // the spine to the right.
            Vector3 forward = Quaternion.Euler(0f, player.rotation.y, 0f) * Vector3.forward;
            Quaternion tilt = Quaternion.AngleAxis(-lean * MaxAngle / SpineBones.Length, forward);
            foreach (string name in SpineBones)
            {
                if (model.boneCatalog.TryGetValue(name, out Transform bone) && bone != null)
                {
                    bone.rotation = tilt * bone.rotation;
                }
            }
        }
    }
}
