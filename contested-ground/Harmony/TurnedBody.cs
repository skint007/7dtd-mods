using System.Collections.Generic;
using System.Linq;
using ContestedGround;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// Makes a turned body move like a zombie. It keeps the body it had in life, which is built on
    /// the player's skeleton, and zombie animations are made for any human skeleton Unity has been
    /// told how to read. So this tells it (<see cref="Avatar"/>), and gives the body the zombies'
    /// own animator: their walks, swings, flinches and falls.
    /// </summary>
    internal static class TurnedBody
    {
        private const string Rig = "@:Entities/Player/Common/BaseRigs/baseRigPrefab.prefab";
        private const string Controller = "@:Entities/Zombies/Common/Controllers/ZController.controller";

        // Unity's name for each bone, and the player skeleton's.
        private static readonly string[] bones =
        {
            "Hips", "Hips", "Spine", "Spine", "Chest", "Spine1", "UpperChest", "Spine3", "Neck", "Neck", "Head", "Head", "Jaw", "Jaw",
            "LeftUpperLeg", "LeftUpLeg", "LeftLowerLeg", "LeftLeg", "LeftFoot", "LeftFoot", "LeftToes", "LeftToeBase",
            "RightUpperLeg", "RightUpLeg", "RightLowerLeg", "RightLeg", "RightFoot", "RightFoot", "RightToes", "RightToeBase",
            "LeftShoulder", "LeftShoulder", "LeftUpperArm", "LeftArm", "LeftLowerArm", "LeftForeArm", "LeftHand", "LeftHand",
            "RightShoulder", "RightShoulder", "RightUpperArm", "RightArm", "RightLowerArm", "RightForeArm", "RightHand", "RightHand",
        };

        /// <summary>A way of walking: the zombie animator's number for it, and its walking and running clips.</summary>
        internal sealed class Gait
        {
            internal readonly int Type;
            private readonly string walk;
            private readonly string run;
            private float walkSpeed;
            private float runSpeed;

            internal Gait(int type, string walk, string run)
            {
                Type = type;
                this.walk = walk;
                this.run = run;
            }

            /// <summary>
            /// What to tell the animator so the feet keep up with a body moving at
            /// <paramref name="speed"/> meters a second: where between standing, walking and running,
            /// and how fast to play it.
            /// </summary>
            internal void At(float speed, Animator animator, out float forward, out float rate)
            {
                if (walkSpeed <= 0f)
                {
                    walkSpeed = ClipSpeed(animator, walk, 0.7f);
                    runSpeed = Mathf.Max(ClipSpeed(animator, run, 4f), walkSpeed + 0.5f);
                }

                Mix(speed, walkSpeed, runSpeed, out forward, out rate);
            }

            internal bool InClips(AnimationClip[] clips) => clips.Any(c => c.name == walk) && clips.Any(c => c.name == run);

            private static float ClipSpeed(Animator animator, string clip, float otherwise)
            {
                float speed = animator.runtimeAnimatorController.animationClips.Where(c => c.name == clip).Select(c => c.averageSpeed.z).DefaultIfEmpty(0f).Max();
                return speed > 0.2f ? speed * animator.humanScale : otherwise;
            }
        }

        // The animator stands at a Forward of 0, walks at 0.02 and runs at 0.34 (ZController's walks).
        private const float WalkForward = 0.02f;
        private const float RunForward = 0.34f;

        /// <summary>The zombies' walks that need no body of their own: not the crawler's or the spider's.</summary>
        internal static readonly Gait[] Gaits =
        {
            new Gait(1, "walkForwardFat", "runForwardFat"),
            new Gait(2, "walkForwardFit", "runForwardFit"),
            new Gait(3, "walkForwardA", "runForwardA"),
            new Gait(5, "walkForwardB", "runForwardC"),
            new Gait(6, "walkForwardC", "runForwardB"),
            new Gait(7, "walkForward", "runForwardA"),
        };

        private static Avatar avatar;

        /// <summary>The walk a body gets. By its entity id, so every machine picks the same one.</summary>
        internal static Gait GaitFor(int entityId) => Gaits[new System.Random(entityId * 7919 + 17).Next(Gaits.Length)];

        internal static void Mix(float speed, float walkSpeed, float runSpeed, out float forward, out float rate)
        {
            if (speed < walkSpeed)
            {
                // Slower than the walk: shorter steps down to half pace, then toward standing.
                rate = Mathf.Clamp(speed / walkSpeed, 0.6f, 1f);
                forward = WalkForward * Mathf.Clamp01(speed / (walkSpeed * 0.5f));
                return;
            }

            forward = Mathf.Lerp(WalkForward, RunForward, (speed - walkSpeed) / (runSpeed - walkSpeed));
            rate = Mathf.Clamp(speed / runSpeed, 1f, 1.5f);
        }

        /// <summary>Gives a freshly built body the zombies' animator. False if it couldn't, and the body is as it was.</summary>
        internal static bool Convert(GameObject rig)
        {
            Animator animator = rig != null ? rig.GetComponent<Animator>() : null;
            RuntimeAnimatorController controller = DataLoader.LoadAsset<RuntimeAnimatorController>(Controller);
            if (animator == null || controller == null)
            {
                return false;
            }

            if (avatar == null)
            {
                avatar = Build(rig);
            }

            if (avatar == null)
            {
                return false;
            }

            animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            // Bodies move by code (NpcMotion.cs), not by their animation.
            animator.applyRootMotion = false;
            return true;
        }

        /// <summary>Whether this game's assets still fit, for the self test.</summary>
        internal static bool Works()
        {
            GameObject rig = Object.Instantiate(DataLoader.LoadAsset<GameObject>(Rig));
            bool works = Convert(rig) && rig.GetComponent<Animator>().isHuman
                && Gaits.All(g => g.InClips(rig.GetComponent<Animator>().runtimeAnimatorController.animationClips));
            Object.Destroy(rig);
            return works;
        }

        // Unity wants the skeleton standing with its arms out, which is how the game's own prefab of it is.
        private static Avatar Build(GameObject rig)
        {
            Transform source = DataLoader.LoadAsset<GameObject>(Rig)?.transform;
            if (source == null)
            {
                return null;
            }

            List<HumanBone> human = new List<HumanBone>();
            HashSet<string> names = new HashSet<string>();
            for (int i = 0; i < bones.Length; i += 2)
            {
                names.Add(bones[i + 1]);
                human.Add(new HumanBone { humanName = bones[i], boneName = bones[i + 1], limit = new HumanLimit { useDefaultValues = true } });
            }

            List<SkeletonBone> skeleton = new List<SkeletonBone> { new SkeletonBone { name = rig.name, rotation = Quaternion.identity, scale = Vector3.one } };
            foreach (Transform child in source)
            {
                Add(child, names, skeleton);
            }

            Avatar built = AvatarBuilder.BuildHumanAvatar(rig, new HumanDescription
            {
                human = human.ToArray(),
                skeleton = skeleton.ToArray(),
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f,
            });
            if (built == null || !built.isValid || !built.isHuman)
            {
                Debug.LogWarning("[ContestedGround] The player skeleton can't take zombie animations: the turned walk like people.");
                return null;
            }

            built.name = "cgTurned";
            return built;
        }

        // The bones named, and what joins them.
        private static bool Add(Transform bone, HashSet<string> names, List<SkeletonBone> into)
        {
            int at = into.Count;
            into.Add(new SkeletonBone { name = bone.name, position = bone.localPosition, rotation = bone.localRotation, scale = bone.localScale });
            bool wanted = names.Contains(bone.name);
            foreach (Transform child in bone)
            {
                wanted |= Add(child, names, into);
            }

            if (!wanted)
            {
                into.RemoveRange(at, into.Count - at);
            }

            return wanted;
        }
    }
}

/// <summary>
/// Runs a turned body's zombie animator: vanilla's zombie controller, with the feet matched to how
/// fast the body really goes, and without the parts only zombie models have (limbs that come off).
/// If the body couldn't take the animator (<see cref="TurnedBody.Convert"/>), it stays on the player's,
/// which ignores what it doesn't know. In the global namespace because the game finds it by name from XML.
/// </summary>
[Preserve]
public class AvatarCgTurnedController : AvatarZombieController
{
    // A swing lands when its animation says so, or after this long where nothing plays it.
    private const float SwingSeconds = 1.1f;

    // Positions move on in steps, 20 a second, so a speed is taken over a few of them.
    private const float MeasureOver = 0.2f;

    private Vector3 measuredAt;
    private float measuring;
    private float measured;
    private float speed;

    public override void Update()
    {
        base.Update();
        if (entity == null || anim == null || !anim.isHuman || !anim.enabled)
        {
            return;
        }

        // Measured, not taken from the entity: the server and each client fill its speeds differently.
        measuring += Time.deltaTime;
        if (measuring >= MeasureOver)
        {
            Vector3 moved = entity.position - measuredAt;
            moved.y = 0f;
            // Not a step but a teleport, or the first look.
            measured = moved.sqrMagnitude < 9f ? moved.magnitude / measuring : 0f;
            measuredAt = entity.position;
            measuring = 0f;
        }

        speed = Mathf.MoveTowards(speed, measured, Time.deltaTime * 4f);

        int walk = entity.GetWalkType();
        TurnedBody.Gait gait = System.Array.Find(TurnedBody.Gaits, g => g.Type == walk);
        if (gait != null)
        {
            gait.At(speed, anim, out float forward, out float rate);
            _setFloat(AvatarController.forwardHash, forward, false);
            // Only the walk is slowed or sped up, not a swing or a flinch over it.
            anim.speed = IsAnimationAttackPlaying() || IsAnimationHitRunning() ? 1f : rate;
        }
        else
        {
            // Bent under a low ceiling.
            _setFloat(AvatarController.forwardHash, speed * 0.08f, false);
            anim.speed = 1f;
        }
    }

    public override void StartAnimationAttack()
    {
        base.StartAnimationAttack();
        attackPlayingTime = Mathf.Min(attackPlayingTime, SwingSeconds);
    }

    // Moved by code, not by the animation, so nothing it plays holds the body still.
    public override bool IsAnimationWithMotionRunning() => true;

    // Vanilla's also lights up the zombie model's own material, which this body doesn't have.
    public override void Electrocute(bool enabled) => StartAnimationElectrocute(enabled ? 0.6f : 0f);

    // A player's body has no parts to come off, and none to crawl on.
    public override void RemoveLimb(BodyDamage _bodyDamage, bool restoreState)
    {
    }

    public override void TurnIntoCrawler()
    {
    }
}
