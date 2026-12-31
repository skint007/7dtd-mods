using System;
using ContestedGround;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Scripting;

/// <summary>
/// A faction NPC's body: the same character system (SDCS) players use, so NPCs get the full
/// third-person animation set (walking, running, aiming, shooting, swinging, reloading) and
/// wear real armor that shows. Entity classes use it with ModelType "CgNpc, ContestedGround"
/// and AvatarController AvatarSDCSController, like remote players.
///
/// Vanilla's EModelSDCS builds from a player's profile and expects an EntityPlayer, so this
/// takes the body from <see cref="NpcLooks"/> instead and skips the player-only parts. The
/// armor comes from the NPC's equipment, which <see cref="EntityCgNpc"/> fills in before the
/// model is built. Both are picked from the entity id, so every machine builds the same NPC
/// without syncing anything.
///
/// In the global namespace because the game finds it by name from XML.
/// </summary>
[Preserve]
public class EModelCgNpc : EModelSDCS
{
    private Material eyeMaterial;

    // EModelBase.SwitchModelAndView, called without going through EModelSDCS's override,
    // which sets IsMale on a player entity we don't have.
    private static readonly Action<EModelBase, bool, bool> baseSwitchModelAndView =
        AccessTools.MethodDelegate<Action<EModelBase, bool, bool>>(
            AccessTools.Method(typeof(EModelBase), nameof(EModelBase.SwitchModelAndView)), null, false);

    public override void Init(World _world, Entity _entity, EModelInstanceAssets _assets)
    {
        entity = _entity;
        assets = _assets;
        entityClass = EntityClass.list[entity.entityClass];
        archetype = (entity as EntityCgNpc)?.BodyArchetype() ?? NpcLooks.Body(default);
        ragdollChance = entityClass.RagdollOnDeathChance;
        bHasRagdoll = entityClass.HasRagdoll;
        modelTransformParent = ModelParent(transform);
        IsFPV = false;
        createModel(_world, entityClass);
        createAvatarController(entityClass);
    }

    // Player prefabs keep the body under "Graphics/Model", and vanilla code that treats the
    // NPC as an SDCS body looks there (bleeding and burning effects find their bone through
    // it). The NPC prefab has no such child, so add one.
    private static Transform ModelParent(Transform root)
    {
        return Child(Child(root, "Graphics"), "Model");
    }

    private static Transform Child(Transform parent, string name)
    {
        Transform child = parent.Find(name);
        if (!child)
        {
            child = new GameObject(name).transform;
            child.SetParent(parent, false);
        }

        return child;
    }

    public override void createModel(World _world, EntityClass _ec)
    {
        if (modelTransformParent == null)
        {
            return;
        }

        SDCSUtils.CreateVizTP(archetype, ref baseRig, ref boneCatalog, entity as EntityAlive, false);

        // The player rig comes on the local player's layer (24), which the crosshair ray skips
        // so you can't focus yourself. Every sight check and shot hides the body on layer 2 and
        // then puts it back on the root's layer, which moved the hit colliders to 24 as well:
        // nobody could focus an NPC, so quartermasters couldn't be talked to. Use the default
        // layer, like every other NPC.
        Utils.SetLayerRecursively(baseRig, 0);
        ClothSimInit();
        FixEyes();
        if (entity is EntityCgTurned)
        {
            TurnedBody.Convert(baseRig);
            // The game turns a head to look at things in one of two ways, and takes a zombie animator on
            // an NPC for the kind of model whose head bone lies on its side. With a gaze controller it
            // leaves the head to the animation.
            gazeController = baseRig.GetComponentInChildren<CharacterGazeController>(true);
        }

        playerModelTransform = baseRig.transform;
        playerModelTransform.name = modelName = "player_" + archetype.Sex + "Ragdoll";
        playerModelTransform.tag = "E_BP_Body";
        playerModelTransform.SetParent(modelTransformParent, false);
        playerModelTransform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        playerModelTransform.gameObject.GetOrAddComponent<AnimationEventBridge>();
        updateLightScript = playerModelTransform.gameObject.GetOrAddComponent<UpdateLightOnPlayers>();
        updateLightScript.IsDynamicObject = true;
        (entity as EntityAlive)?.ReassignEquipmentTransforms();
        baseRig.transform.FindInChilds("Origin").tag = "E_BP_BipedRoot";
    }

    // The eye shader turns each eye around a point given by the gaze controller, and on NPCs
    // the eyes ended up outside the head. Turn the controller off and point the eyes straight
    // ahead, which leaves them where the head mesh puts them.
    private void FixEyes()
    {
        CharacterGazeController gaze = baseRig.GetComponentInChildren<CharacterGazeController>(true);
        if (gaze == null || gaze.eyeSkinnedMeshRenderer == null)
        {
            return;
        }

        gaze.enabled = false;
        eyeMaterial = gaze.eyeSkinnedMeshRenderer.material;
        eyeMaterial.SetVector("_LeftEyeRotation", new Vector4(0f, 0f, 0f, 1f));
        eyeMaterial.SetVector("_RightEyeRotation", new Vector4(0f, 0f, 0f, 1f));
        eyeMaterial.SetVector("_LeftEyePosition", gaze.leftEyeLocalPosition);
        eyeMaterial.SetVector("_RightEyePosition", gaze.rightEyeLocalPosition);
    }

    public override void SwitchModelAndView(bool _bFPV, bool _isMale)
    {
        IsFPV = false;
        baseSwitchModelAndView(this, false, isMale);
        meshTransform = modelTransform.FindInChildren("Spine1");
    }

    // The game sets a skin texture on every non-player entity it creates. The player version
    // would look for a "body" mesh and fail on the empty texture name; the body is built
    // from SDCS parts and has no texture to swap.
    public override void SetSkinTexture(string _textureName)
    {
    }

    // NPCs come and go far more often than players, so free the body's stitched meshes,
    // materials and asset handles, which vanilla only does for UI previews.
    public new void OnDestroy()
    {
        if (eyeMaterial != null)
        {
            Destroy(eyeMaterial);
        }

        SDCSUtils.UnloadViz(baseRig);
        assets?.Release();
    }
}
