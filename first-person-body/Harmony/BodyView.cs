using System;
using System.Collections.Generic;
using UnityEngine;

namespace FirstPersonBody
{
    /// <summary>
    /// The body the local player sees in first person. Vanilla keeps the real third-person model in
    /// first person but strips its meshes and stops its animator. This builds a second, purely
    /// visual copy with vanilla's own code instead of reviving that one: the real model carries the
    /// hit colliders, and its animation events would play footsteps and weapon sounds twice.
    /// </summary>
    internal static class BodyView
    {
        // Vanilla's layer for the local player's third-person model.
        private const int LocalPlayerLayer = 24;

        internal static bool Dirty;

        private static EntityPlayerLocal player;
        private static GameObject rig;
        private static SDCSUtils.TransformCatalog bones;
        private static Animator animator;
        private static AnimatorControllerParameter[] parameters;
        private static readonly List<Mesh> cutMeshes = new List<Mesh>();
        private static float offset;
        private static bool offsetSet;
        private static float gap;

        internal static GameObject Rig => rig;

        internal static void Update()
        {
            EntityPlayerLocal local = GameManager.Instance?.World?.GetPrimaryPlayer();
            if (local != player)
            {
                Clear();
                player = local;
                Dirty = true;
            }

            bool show = ShouldShow();
            if (show && Dirty)
            {
                // Cleared first so a model that can't be built logs once, not every frame. The next
                // gear or view change tries again.
                Dirty = false;
                try
                {
                    Build();
                }
                catch (Exception e)
                {
                    Debug.LogError($"[FirstPersonBody] Could not build the body: {e}");
                    Unload();
                }
            }

            if (rig == null)
            {
                return;
            }

            if (rig.activeSelf != show)
            {
                rig.SetActive(show);
                offsetSet = false;
            }

            if (show)
            {
                CopyAnimation();
            }
        }

        private static bool ShouldShow()
        {
            // Vanilla shows its own third-person model in vehicles and after death.
            return player != null
                && player.bFirstPersonView
                && player.emodel is EModelSDCS model && model.IsFPV
                && player.IsAlive()
                && !player.IsSpectator
                && player.AttachedToEntity == null
                && !player.isAimingScoped
                && player.playerCamera != null && player.playerCamera.enabled;
        }

        private static void Build()
        {
            var model = (EModelSDCS)player.emodel;
            GameObject oldRig = rig;
            List<Mesh> oldMeshes = new List<Mesh>(cutMeshes);
            cutMeshes.Clear();
            rig = null;
            bones = null;

            // Vanilla's gear code reads this flag from the model and leaves gear off or clips it in
            // first person. This copy needs the full third-person look.
            bool fpv = model.IsFPV;
            model.IsFPV = false;
            try
            {
                SDCSUtils.CreateVizTP(model.archetype, ref rig, ref bones, player, false);
            }
            finally
            {
                model.IsFPV = fpv;
                // Unload the old copy last, so assets both use stay loaded.
                Unload(oldRig, oldMeshes);
            }

            rig.name = "FirstPersonBody";
            Strip();

            animator = rig.GetComponent<Animator>();
            animator.applyRootMotion = false;
            animator.fireEvents = false;
            animator.logWarnings = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.keepAnimatorStateOnDisable = true;
            animator.enabled = true;
            parameters = animator.parameters;

            HideArmsAndHead();
            foreach (Transform child in rig.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = LocalPlayerLayer;
            }

            var light = rig.AddComponent<UpdateLightOnPlayers>();
            light.IsDynamicObject = true;
            light.entity = player;
            offsetSet = false;
        }

        // Leaves nothing that can be hit, simulate physics, or act for the player.
        private static void Strip()
        {
            // Joints first: Unity refuses to remove a rigidbody a joint still needs.
            DestroyAll<Joint>();
            DestroyAll<Cloth>();
            DestroyAll<Collider>();
            DestroyAll<Rigidbody>();
            DestroyAll<CharacterGazeController>();
            DestroyAll<EyeLidController>();
            DestroyAll<AnimationEventBridge>();
        }

        private static void DestroyAll<T>() where T : Component
        {
            foreach (T component in rig.GetComponentsInChildren<T>(true))
            {
                UnityEngine.Object.DestroyImmediate(component);
            }
        }

        // Cuts the arms (vanilla's first-person arms stay) and the head (the camera is inside it).
        // The uncut mesh still casts the shadow, so that stays whole.
        private static void HideArmsAndHead()
        {
            var roots = new List<Transform>();
            foreach (string name in new[] { "LeftArm", "RightArm", "Neck" })
            {
                if (bones.TryGetValue(name, out Transform bone) && bone != null)
                {
                    roots.Add(bone);
                }
                else
                {
                    Debug.LogWarning($"[FirstPersonBody] No bone named {name}.");
                }
            }

            foreach (SkinnedMeshRenderer renderer in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh source = renderer.sharedMesh;
                if (source == null)
                {
                    continue;
                }

                if (!source.isReadable)
                {
                    Debug.LogWarning($"[FirstPersonBody] Can't cut {renderer.name}: its mesh isn't readable.");
                    continue;
                }

                Mesh cut = Cut(source, renderer.bones, roots, out int kept, out int total);
                if (kept == total)
                {
                    continue;
                }

                if (kept == 0)
                {
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                    continue;
                }

                AddShadow(renderer);
                cutMeshes.Add(cut);
                renderer.sharedMesh = cut;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static void AddShadow(SkinnedMeshRenderer source)
        {
            var shadowObject = new GameObject(source.name + "_shadow");
            // Under its source: vanilla destroys base parts that gear replaces at the end of this
            // frame, and their shadow has to go with them.
            shadowObject.transform.SetParent(source.transform, false);
            var shadow = shadowObject.AddComponent<SkinnedMeshRenderer>();
            shadow.sharedMesh = source.sharedMesh;
            shadow.bones = source.bones;
            shadow.rootBone = source.rootBone;
            shadow.sharedMaterials = source.sharedMaterials;
            shadow.updateWhenOffscreen = true;
            shadow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        }

        // Returns a copy without the triangles that touch a hidden vertex, or null when nothing or
        // everything is left.
        private static Mesh Cut(Mesh source, Transform[] meshBones, List<Transform> roots, out int kept, out int total)
        {
            var hiddenBone = new bool[meshBones.Length];
            for (int i = 0; i < meshBones.Length; i++)
            {
                hiddenBone[i] = meshBones[i] != null && roots.Exists(root => meshBones[i].IsChildOf(root));
            }

            BoneWeight[] weights = source.boneWeights;
            var hidden = new bool[source.vertexCount];
            for (int i = 0; i < weights.Length; i++)
            {
                BoneWeight w = weights[i];
                float share = (hiddenBone[w.boneIndex0] ? w.weight0 : 0f)
                    + (hiddenBone[w.boneIndex1] ? w.weight1 : 0f)
                    + (hiddenBone[w.boneIndex2] ? w.weight2 : 0f)
                    + (hiddenBone[w.boneIndex3] ? w.weight3 : 0f);
                hidden[i] = share > BodyTuning.CutWeight;
            }

            kept = 0;
            total = 0;
            var submeshes = new List<int>[source.subMeshCount];
            for (int s = 0; s < submeshes.Length; s++)
            {
                int[] triangles = source.GetTriangles(s);
                var left = new List<int>(triangles.Length);
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    if (!hidden[triangles[t]] && !hidden[triangles[t + 1]] && !hidden[triangles[t + 2]])
                    {
                        left.Add(triangles[t]);
                        left.Add(triangles[t + 1]);
                        left.Add(triangles[t + 2]);
                    }
                }

                submeshes[s] = left;
                kept += left.Count;
                total += triangles.Length;
            }

            if (kept == 0 || kept == total)
            {
                return null;
            }

            Mesh cut = UnityEngine.Object.Instantiate(source);
            for (int s = 0; s < submeshes.Length; s++)
            {
                cut.SetTriangles(submeshes[s], s);
            }

            return cut;
        }

        // The real model's animator is off in first person, but vanilla still sets its parameters.
        private static void CopyAnimation()
        {
            Animator source = Source();
            if (source == null || animator == null)
            {
                return;
            }

            foreach (AnimatorControllerParameter parameter in parameters)
            {
                int id = parameter.nameHash;
                switch (parameter.type)
                {
                    case AnimatorControllerParameterType.Float:
                        float value = source.GetFloat(id);
                        animator.SetFloat(id, id == AvatarController.yLookHash ? value * BodyTuning.LookBend : value);
                        break;
                    case AnimatorControllerParameterType.Int:
                        animator.SetInteger(id, source.GetInteger(id));
                        break;
                    case AnimatorControllerParameterType.Bool:
                        animator.SetBool(id, id != AvatarController.isFPVHash && source.GetBool(id));
                        break;
                }
            }

            for (int i = 1; i < animator.layerCount; i++)
            {
                animator.SetLayerWeight(i, source.GetLayerWeight(i));
            }
        }

        private static Animator Source()
        {
            return (player.emodel.avatarController as AvatarLocalPlayerController)?.CharacterBody?.Animator;
        }

        internal static bool Owns(Animator other)
        {
            return animator != null && animator == other;
        }

        internal static void SetTrigger(int id)
        {
            if (animator != null && animator.isActiveAndEnabled)
            {
                animator.SetTrigger(id);
            }
        }

        internal static void ResetTrigger(int id)
        {
            if (animator != null && animator.isActiveAndEnabled)
            {
                animator.ResetTrigger(id);
            }
        }

        // Stands the body where the player is, then slides it along the view direction so the neck
        // stays just behind the camera. Crouching and running lean the neck forward, which would
        // otherwise put the chest in front of the camera. Only along the view direction, so the body
        // stays put when the Lean mod moves the camera sideways.
        internal static void Place()
        {
            if (rig == null || !rig.activeSelf || player == null)
            {
                return;
            }

            Transform model = player.emodel.GetModelTransform();
            // Not from the camera's rotation: a hard landing can tip it past straight down, which
            // turns its yaw around.
            Quaternion yaw = Quaternion.Euler(0f, player.vp_FPCamera.Yaw, 0f);
            rig.transform.SetPositionAndRotation(model.position, yaw);

            Vector3 forward = yaw * Vector3.forward;
            float neck = Vector3.Dot(bones["Neck"].position - model.position, forward);
            float camera = Vector3.Dot(player.cameraTransform.position - model.position, forward);
            float target = camera - BodyTuning.Back - neck;
            offset = offsetSet ? Mathf.Lerp(offset, target, 1f - Mathf.Exp(-BodyTuning.Follow * Time.deltaTime)) : target;
            offsetSet = true;
            rig.transform.position += forward * offset;
            gap = camera - neck - offset;
        }

        internal static void Clear()
        {
            Unload();
            player = null;
        }

        private static void Unload()
        {
            Unload(rig, new List<Mesh>(cutMeshes));
            cutMeshes.Clear();
            rig = null;
            bones = null;
            animator = null;
            parameters = null;
        }

        private static void Unload(GameObject oldRig, List<Mesh> oldMeshes)
        {
            if (oldRig != null)
            {
                SDCSUtils.UnloadViz(oldRig);
            }

            foreach (Mesh mesh in oldMeshes)
            {
                UnityEngine.Object.Destroy(mesh);
            }
        }

        internal static string Describe()
        {
            if (rig == null)
            {
                return "no body";
            }

            var text = new System.Text.StringBuilder();
            text.AppendLine($"active {rig.activeSelf}, offset {offset:0.000}, neck {gap:0.000} behind the camera");
            foreach (SkinnedMeshRenderer r in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                text.AppendLine($"{r.transform.parent?.name}/{r.name} readable {r.sharedMesh?.isReadable} verts {r.sharedMesh?.vertexCount} shadow {r.shadowCastingMode} enabled {r.enabled}");
            }

            return text.ToString();
        }
    }
}
