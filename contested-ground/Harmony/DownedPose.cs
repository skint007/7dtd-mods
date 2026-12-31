using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// How someone who's down looks: on their back, propped up on one hand with the other on their
    /// belly, and getting up again when they're picked up. Runs on every machine that draws them
    /// (<see cref="Downed"/> says who is down), for NPCs and other players' bodies; a downed player
    /// sees their own game from a crouch.
    ///
    /// The player body's own animator has the clip of getting up off your back. Being down is that
    /// clip held near its start, moved to and fro a little so they breathe, and getting up lets it
    /// run on. The free hand and the slope of the ground are put on top after the animator.
    /// </summary>
    [DefaultExecutionOrder(200)]
    internal sealed class DownedPose : MonoBehaviour
    {
        private const string ClipState = "Locomotion.GetUpBack";
        private const int ClipLayer = 5;
        // Where in the clip they lie propped up, how far it goes to and fro, and how often a second:
        // breathing, and pushing themselves along.
        private const float Held = 0.13f;
        private const float BreatheBy = 0.006f;
        private const float BreatheRate = 0.3f;
        private const float PushBy = 0.03f;
        private const float PushRate = 1.1f;
        // Seconds to drop, and to get the hands back on the weapon at the end of getting up.
        private const float FallTime = 0.5f;
        private const float RaiseTime = 0.35f;
        private const float UpSpeed = 1.35f;
        // The clip is as good as over here: they stand.
        private const float UpAt = 0.86f;
        private const float MaxTilt = 40f;
        private const int GroundMask = -538750989;

        /// <summary>Seconds the clip takes to get someone on their feet.</summary>
        internal const float GetUpTime = 2.5f * (UpAt - Held) / UpSpeed;

        private static readonly int clipHash = Animator.StringToHash(ClipState);
        private static readonly RaycastHit[] hits = new RaycastHit[8];

        private EntityAlive entity;
        private Animator animator;
        private float[] weights;
        private Transform origin;
        private Transform hips;
        private Transform belly;
        private Transform chest;
        private Transform arm;
        private Transform forearm;
        private Transform hand;
        private Transform[] bones;
        private Quaternion[] from;
        private Vector3 fromHips;
        private bool up;
        private float since;
        private float phase;
        private float push;
        private float raise;
        private float nextGround;
        private Quaternion tilt = Quaternion.identity;
        private Quaternion tiltTo = Quaternion.identity;
        private float drop;
        private float dropTo;

        /// <summary>Whether this game's assets still fit, for the self test.</summary>
        internal static bool Works()
        {
            RuntimeAnimatorController controller = DataLoader.LoadAsset<RuntimeAnimatorController>("@:Entities/Player/Common/AnimControllers/3PPlayerMaleController.controller");
            return controller != null && controller.animationClips.Any(c => c.name == "3P_Unarmed_RagdollBackToIdle");
        }

        /// <summary>Lays a body down, or gets it up again. Fine to call again with what it already is.</summary>
        internal static void Set(EntityAlive entity, bool isDown)
        {
            if (GameManager.IsDedicatedServer || entity is EntityPlayerLocal || entity.emodel == null || !(entity.emodel is EModelSDCS))
            {
                return;
            }

            DownedPose pose = entity.GetComponent<DownedPose>();
            if (isDown)
            {
                if (pose == null)
                {
                    pose = entity.gameObject.AddComponent<DownedPose>();
                    pose.entity = entity;
                    pose.LieDown();
                }
                else if (pose.up)
                {
                    pose.LieDown();
                }
            }
            else if (pose != null && !pose.up)
            {
                pose.GetUp();
            }
        }

        private void LieDown()
        {
            up = false;
            since = Time.time;
            raise = 0f;
            if (!Bind())
            {
                return;
            }

            // Knocked over just now: from where the ragdoll has them.
            Remember();
            if (entity.emodel.IsRagdollActive)
            {
                entity.emodel.DisableRagdoll(true);
                animator.enabled = true;
            }
        }

        private void GetUp()
        {
            up = true;
            since = Time.time;
            if (animator != null)
            {
                animator.Play(clipHash, ClipLayer, Held);
                animator.speed = UpSpeed;
            }
        }

        // The body's bones, again whenever the game has built it anew (a player changing clothes).
        private bool Bind()
        {
            Animator now = entity.emodel.avatarController?.GetAnimator();
            if (now == null || now.runtimeAnimatorController == null || now.layerCount <= ClipLayer)
            {
                return false;
            }

            if (now == animator && hips != null)
            {
                return true;
            }

            Transform root = now.transform.Find("Origin");
            Transform newHips = root != null ? root.Find("Hips") : null;
            if (newHips == null)
            {
                return false;
            }

            animator = now;
            origin = root;
            hips = newHips;
            belly = hips.FindInChilds("Spine1");
            chest = hips.FindInChilds("Spine3");
            arm = hips.FindInChilds("RightArm");
            forearm = hips.FindInChilds("RightForeArm");
            hand = hips.FindInChilds("RightHand");
            weights = Enumerable.Range(0, animator.layerCount).Select(animator.GetLayerWeight).ToArray();
            List<Transform> all = new List<Transform>();
            Collect(hips, all);
            bones = all.ToArray();
            from = null;
            return true;
        }

        // Skips what isn't body: the thing in the hand, and meshes.
        private static void Collect(Transform bone, List<Transform> into)
        {
            if (bone.name == "RightWeapon" || bone.name == "LeftWeapon" || bone.GetComponent<Renderer>() != null)
            {
                return;
            }

            into.Add(bone);
            foreach (Transform child in bone)
            {
                Collect(child, into);
            }
        }

        private void Remember()
        {
            from = bones.Select(b => b.localRotation).ToArray();
            fromHips = origin.InverseTransformPoint(hips.position);
        }

        // Before the animator runs.
        private void Update()
        {
            if (entity == null || entity.emodel == null || entity.IsDead())
            {
                // The ragdoll takes over from the pose they're in.
                Finish(false);
                return;
            }

            if (entity.emodel.IsRagdollActive || !Bind() || !animator.enabled)
            {
                return;
            }

            if (up)
            {
                AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(ClipLayer);
                bool over = Time.time - since > 0.2f && (state.fullPathHash != clipHash || state.normalizedTime >= UpAt);
                // A player who's already off doesn't slide along on their back.
                bool leaving = entity is EntityPlayer && Time.time - since > 0.3f && Speed() > 1f;
                if (over || leaving || raise > 0f)
                {
                    raise += Time.deltaTime / RaiseTime;
                    if (raise >= 1f)
                    {
                        Finish(true);
                        return;
                    }
                }

                Weigh(Mathf.Clamp01(raise));
                return;
            }

            push = Mathf.MoveTowards(push, Speed() > 0.1f ? 1f : 0f, Time.deltaTime * 3f);
            phase += Time.deltaTime * Mathf.Lerp(BreatheRate, PushRate, push) * 2f * Mathf.PI;
            Weigh(0f);
            animator.Play(clipHash, ClipLayer, Held + Mathf.Sin(phase) * Mathf.Lerp(BreatheBy, PushBy, push));
            Show(false);
        }

        // After the animator.
        private void LateUpdate()
        {
            if (entity == null || entity.IsDead() || entity.emodel == null || entity.emodel.IsRagdollActive || animator == null || hips == null || !animator.enabled)
            {
                return;
            }

            float age = Time.time - since;
            Level(up ? 0f : 1f);
            float reach = up ? 1f - Mathf.Clamp01(age / 0.4f) : Mathf.Clamp01(age / FallTime);
            if (reach > 0f)
            {
                HoldBelly(reach);
            }

            if (!up && age < FallTime && from != null)
            {
                // Legs give first, then they go back: the drop speeds up as it goes.
                float t = age / FallTime;
                t *= t * (3f - 2f * t);
                hips.localPosition = Vector3.Lerp(fromHips, hips.localPosition, t);
                for (int i = 0; i < bones.Length; i++)
                {
                    if (bones[i] != null)
                    {
                        bones[i].localRotation = Quaternion.Slerp(from[i], bones[i].localRotation, t);
                    }
                }
            }
        }

        // The free hand on the belly, palm in, elbow out to the side.
        private void HoldBelly(float weight)
        {
            if (belly == null || arm == null || forearm == null || hand == null)
            {
                return;
            }

            float breath = Mathf.Sin(phase) * 0.006f;
            Vector3 spot = belly.position + belly.forward * (0.19f + breath) + belly.right * 0.05f - belly.up * 0.02f;
            Vector3 shoulder = arm.position;
            float upper = Vector3.Distance(shoulder, forearm.position), lower = Vector3.Distance(forearm.position, hand.position);
            Vector3 to = spot - shoulder;
            float length = Mathf.Clamp(to.magnitude, Mathf.Abs(upper - lower) + 0.01f, upper + lower - 0.01f);
            Vector3 along = to.normalized;
            Vector3 side = Vector3.ProjectOnPlane(chest.right - chest.up * 0.6f - chest.forward * 0.4f, along).normalized;
            float cos = Mathf.Clamp((upper * upper + length * length - lower * lower) / (2f * upper * length), -1f, 1f);
            Vector3 elbow = shoulder + (along * cos + side * Mathf.Sqrt(1f - cos * cos)) * upper;

            Quaternion armTo = Quaternion.FromToRotation(forearm.position - shoulder, elbow - shoulder) * arm.rotation;
            arm.rotation = Quaternion.Slerp(arm.rotation, armTo, weight);
            Quaternion forearmTo = Quaternion.FromToRotation(hand.position - forearm.position, spot - forearm.position) * forearm.rotation;
            forearm.rotation = Quaternion.Slerp(forearm.rotation, forearmTo, weight);
            // The right hand's fingers run along its x, its palm faces along its y.
            Vector3 palm = -belly.forward;
            Vector3 fingers = Vector3.ProjectOnPlane(-belly.right - belly.up * 0.25f, palm).normalized;
            hand.rotation = Quaternion.Slerp(hand.rotation, Quaternion.LookRotation(Vector3.Cross(fingers, palm), palm), weight);
        }

        // Lies along the ground: tilted with a slope, and up or down to it.
        private void Level(float weight)
        {
            if (Time.time >= nextGround)
            {
                nextGround = Time.time + 0.4f;
                Transform body = animator.transform;
                Vector3 at = body.position;
                if (Ground(at + body.forward * 0.8f, out Vector3 feet) && Ground(at - body.forward * 0.6f, out Vector3 head)
                    && Ground(at - body.right * 0.35f, out Vector3 left) && Ground(at + body.right * 0.35f, out Vector3 right))
                {
                    Vector3 normal = Vector3.Cross(feet - head, right - left).normalized;
                    float angle = Vector3.Angle(Vector3.up, normal);
                    // A wall or a ledge beside them isn't a slope.
                    bool slope = angle <= MaxTilt;
                    tiltTo = slope ? Quaternion.FromToRotation(Vector3.up, body.InverseTransformDirection(normal)) : Quaternion.identity;
                    dropTo = slope ? Mathf.Clamp(Vector3.Lerp(head, feet, 0.43f).y - at.y, -0.4f, 0.4f) : 0f;
                }
            }

            tilt = Quaternion.Slerp(tilt, weight > 0f ? tiltTo : Quaternion.identity, Time.deltaTime * 6f);
            drop = Mathf.Lerp(drop, weight > 0f ? dropTo : 0f, Time.deltaTime * 6f);
            origin.localRotation = tilt;
            origin.localPosition = new Vector3(0f, drop, 0f);
        }

        private static bool Ground(Vector3 at, out Vector3 point)
        {
            int count = Physics.RaycastNonAlloc(at + Vector3.up * 0.9f, Vector3.down, hits, 1.9f, GroundMask);
            point = at;
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                // Not people, themselves included.
                if (hits[i].distance < best && hits[i].transform.GetComponentInParent<Entity>() == null && hits[i].transform.GetComponent<RootTransformRefEntity>() == null)
                {
                    best = hits[i].distance;
                    point = hits[i].point;
                }
            }

            return best < float.MaxValue;
        }

        private float Speed() => new Vector2(entity.speedForward, entity.speedStrafe).magnitude;

        // Only the layer with the clip counts, up to the body's usual mix at 1.
        private void Weigh(float usual)
        {
            for (int i = 0; i < weights.Length && i < animator.layerCount; i++)
            {
                if (i != ClipLayer)
                {
                    animator.SetLayerWeight(i, weights[i] * usual);
                }
            }
        }

        private void Show(bool held)
        {
            Transform item = entity.inventory?.GetHoldingItemTransform();
            if (item != null && item.gameObject.activeSelf != held)
            {
                item.gameObject.SetActive(held);
            }
        }

        private void Finish(bool alive)
        {
            if (animator != null)
            {
                animator.speed = 1f;
                if (weights != null)
                {
                    Weigh(1f);
                }
            }

            if (alive)
            {
                origin.localRotation = Quaternion.identity;
                origin.localPosition = Vector3.zero;
            }

            if (entity != null)
            {
                Show(true);
            }

            enabled = false;
            Destroy(this);
        }
    }
}
