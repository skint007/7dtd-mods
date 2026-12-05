using System.Collections.Generic;
using ContestedGround;
using CgFaction = ContestedGround.Faction;
using UnityEngine;
using UnityEngine.Scripting;

// These classes are in the global namespace because the game finds them by name from XML:
// entity_class Class="EntityCgNpc, ContestedGround" and AITask-N value="CgFactionTarget,
// ContestedGround", which the game turns into "EAICgFactionTarget, ContestedGround".

/// <summary>
/// A faction NPC. Vanilla EntitySurvivor plus aiming at its attack target and never running
/// out of ammo or durability, the same way vanilla bandits do. Its faction and role come from
/// its entity class name (cgNpc_[faction]_[role]); see <see cref="Npcs.FactionOf"/>. Its body
/// and armor come from <see cref="NpcLooks"/> and are built by <see cref="EModelCgNpc"/>.
/// </summary>
[Preserve]
public class EntityCgNpc : EntitySurvivor
{
    private CgFaction faction;
    private bool factionResolved;
    private NpcLook? look;
    private NpcSkill skill;

    // Where the NPC stays and how far it roams from there (server only, set by NpcSpawner).
    // Guards hold their base; raiders and hunters run to theirs. No post: it stays put.
    internal Vector3 Post;
    internal float PostRadius;
    internal bool Rush;

    /// <summary>The NPC's faction, or null for neutral wanderers.</summary>
    internal CgFaction Faction
    {
        get
        {
            if (!factionResolved)
            {
                factionResolved = true;
                faction = Npcs.FactionFromClassName(EntityClass.list[entityClass].entityClassName);
            }

            return faction;
        }
    }

    internal NpcRole Role => Npcs.RoleFromClassName(EntityClass.list[entityClass].entityClassName);

    internal NpcLook Look => look ??= NpcLooks.For(entityId, Faction, Role);

    internal NpcSkill Skill => skill ??= NpcSkill.For(entityId, Role);

    internal void SetPost(Vector3 position, float radius, bool rush)
    {
        Post = position;
        PostRadius = radius;
        Rush = rush;
    }

    public override void CopyPropertiesFromEntityClass()
    {
        base.CopyPropertiesFromEntityClass();
        IsMale = Look.IsMale;
        if (!IsMale)
        {
            soundHurt = "player2painlg";
            soundHurtSmall = "player2painsm";
            soundDeath = "player2death";
            soundJump = "player2Jump";
        }
    }

    // Armor goes on before the model is built, so the model shows it.
    public override void InitCommon()
    {
        base.InitCommon();
        NpcLooks.Dress(this, Look);
    }

    // NpcSpawner decides when our NPCs go away. Vanilla would despawn them whenever no player
    // is online, which on a server includes the moment a raid starts after everyone logs off.
    public override bool canDespawn() => false;

    public override Vector3 GetLookVector()
    {
        EntityAlive target = GetAttackTarget();
        return target != null ? target.getChestPosition() - getHeadPosition() : base.GetLookVector();
    }

    // Guns fire along this ray. Shots at a target miss by up to the NPC's aim error, mostly by
    // less: the angle is picked evenly, so misses bunch up around the target.
    public override Ray GetLookRay()
    {
        Vector3 look = GetLookVector();
        if (GetAttackTarget() != null && inventory.holdingItemData.actionData[0] is ItemActionRanged.ItemActionDataRanged)
        {
            Vector3 side = Vector3.Cross(look, Vector3.up);
            Vector3 axis = Quaternion.AngleAxis(UnityEngine.Random.value * 360f, look) * (side.sqrMagnitude > 1e-6f ? side : Vector3.right);
            look = Quaternion.AngleAxis(UnityEngine.Random.value * Skill.AimError, axis) * look;
        }

        return new Ray(getHeadPosition(), look);
    }

    public override bool UseHoldingItem(int _actionIndex, bool _isReleased)
    {
        if (!_isReleased && inventory.holdingItemData.actionData[0] is ItemActionAttackData attack)
        {
            ItemValue item = attack.invData.itemValue;
            item.UseTimes = item.MaxUseTimes * 0.8f - 1f;
            if (attack is ItemActionRanged.ItemActionDataRanged)
            {
                item.Meta = 2;
            }
        }

        return base.UseHoldingItem(_actionIndex, _isReleased);
    }
}

/// <summary>
/// Targets the nearest enemy of the NPC's faction that it can see: zombies, hostile animals,
/// NPCs of rival factions, and players who are Hostile with the faction or belong to a rival.
/// Neutral wanderers only fight zombies and animals.
///
/// Anyone who hurts the NPC becomes its target, seen or not, and nearby friends join in.
/// Vanilla's hurt task can't do this: it skips attackers of the same entity type, and NPCs
/// share the player type.
/// </summary>
[Preserve]
public class EAICgFactionTarget : EAITarget
{
    private const float FindRange = 60f;
    private const float AlertRange = 30f;
    private EntityAlive target;
    private bool revenge;
    private float findTime;
    private static readonly List<Entity> nearby = new List<Entity>();

    public override void Init(EntityAlive _theEntity)
    {
        // Keep a target out to 60 m, with vanilla's grace for losing sight of it.
        Init(_theEntity, FindRange, _bNeedToSee: true);
        MutexBits = 1;
    }

    public override bool CanExecute()
    {
        target = Revenge();
        revenge = target != null;
        target ??= FindTarget();
        return target != null;
    }

    public override void Start()
    {
        theEntity.SetAttackTarget(target, 200);
        NpcDebug.Log(theEntity, $"targets {NpcDebug.Name(target)} {NpcDebug.Distance(theEntity, target)} away ({(revenge ? "fighting back" : "spotted")})");
        base.Start();
    }

    public override void Reset()
    {
        NpcDebug.Log(theEntity, $"drops target {NpcDebug.Name(target)} ({(target == null || !target.IsAlive() ? "dead" : theEntity.CanSee(target) ? "out of range or replaced" : "lost sight")})");
        base.Reset();
    }

    public override bool Continue()
    {
        if (target == null || theEntity.GetAttackTarget() != target || !base.Continue())
        {
            return false;
        }

        findTime += 0.05f;
        if (findTime > 2f)
        {
            findTime = 0f;
            EntityAlive switchTo = Revenge() ?? FindTarget();
            if (switchTo != null && switchTo != target && theEntity.GetDistanceSq(switchTo) < theEntity.GetDistanceSq(target) * 0.5f)
            {
                return false;
            }
        }

        theEntity.SetAttackTarget(target, 600);
        return true;
    }

    // Whoever last hurt the NPC, unless it's a friend who hit it by accident. Doesn't need to be
    // in sight: the NPC turns on them, and the approach task brings it into view. Only kinds
    // the approach task can go after (its class list in entityclasses.xml); anything else, like
    // a turret or a vulture, would leave the NPC standing still with a target it can't reach.
    private EntityAlive Revenge()
    {
        EntityAlive attacker = theEntity.GetRevengeTarget();
        if (attacker == null)
        {
            return null;
        }

        theEntity.SetRevengeTarget(null);
        CgFaction own = (theEntity as EntityCgNpc)?.Faction;
        bool friend = attacker is EntityCgNpc npc && (npc.Faction == own || (own != null && own.IsAllyOf(npc.Faction)));
        bool reachable = attacker is EntityZombie || attacker is EntityEnemyAnimal || attacker is EntityPlayer || attacker is EntityNPC;
        if (attacker == theEntity || !reachable || !attacker.IsAlive() || attacker.IsIgnoredByAI() || Npcs.IsCaptive(attacker) || friend
            || theEntity.GetDistanceSq(attacker) > FindRange * FindRange)
        {
            return null;
        }

        AlertFriends(own, attacker);
        return attacker;
    }

    // Friends nearby who aren't busy fighting take on the attacker too.
    private void AlertFriends(CgFaction own, EntityAlive attacker)
    {
        theEntity.world.GetEntitiesInBounds(typeof(EntityCgNpc), BoundsUtils.ExpandBounds(theEntity.boundingBox, AlertRange, 6f, AlertRange), nearby);
        foreach (Entity entity in nearby)
        {
            if (entity is EntityCgNpc friend && friend != theEntity && friend.IsAlive() && friend.Faction == own && !Npcs.IsCaptive(friend) && friend.GetAttackTarget() == null)
            {
                friend.SetRevengeTarget(attacker);
            }
        }

        nearby.Clear();
    }

    private EntityAlive FindTarget()
    {
        CgFaction own = (theEntity as EntityCgNpc)?.Faction;
        theEntity.world.GetEntitiesInBounds(typeof(EntityAlive), BoundsUtils.ExpandBounds(theEntity.boundingBox, FindRange, 6f, FindRange), nearby);
        nearby.RemoveAll(e => !(e is EntityAlive alive) || alive == theEntity || !alive.IsAlive() || !Npcs.IsEnemy(own, alive));
        nearby.Sort((a, b) => theEntity.GetDistanceSq(a).CompareTo(theEntity.GetDistanceSq(b)));

        // Nearest first, so the first one the NPC can see wins and sight checks stop there.
        EntityAlive found = null;
        foreach (Entity entity in nearby)
        {
            if (check((EntityAlive)entity))
            {
                found = (EntityAlive)entity;
                break;
            }
        }

        nearby.Clear();
        return found;
    }
}

/// <summary>
/// Ranged NPCs stand and shoot at a visible attack target within range, whatever the height
/// difference. Vanilla's approach task only attacks targets roughly level with the attacker,
/// which would make players on walls and roofs safe. Out of range or out of sight, the approach
/// task takes over and closes in.
/// </summary>
[Preserve]
public class EAICgShoot : EAIBase
{
    private const float Range = 40f;
    private EntityAlive target;
    private int attackTimeout;

    public override void Init(EntityAlive _theEntity)
    {
        base.Init(_theEntity);
        MutexBits = 3;
        executeDelay = 0.1f;
    }

    public override bool CanExecute()
    {
        target = theEntity.GetAttackTarget();
        return CanShoot();
    }

    public override bool Continue() => target == theEntity.GetAttackTarget() && CanShoot();

    private bool CanShoot()
    {
        return target != null && target.IsAlive()
            && theEntity.inventory.holdingItemData.actionData[0] is ItemActionRanged.ItemActionDataRanged
            && theEntity.GetDistanceSq(target) <= Range * Range
            && theEntity.CanSee(target);
    }

    public override void Start()
    {
        NpcSkill skill = ((EntityCgNpc)theEntity).Skill;
        NpcDebug.Log(theEntity, $"({skill.Name}) stands to shoot at {NpcDebug.Name(target)} {NpcDebug.Distance(theEntity, target)} away");
        attackTimeout = (int)(skill.Reaction * 20f);
        theEntity.navigator?.clearPath();
        theEntity.moveHelper?.Stop();
    }

    public override void Update()
    {
        Vector3 aim = target.getChestPosition();
        theEntity.SetLookPosition(aim);
        theEntity.RotateTo(aim.x, aim.y, aim.z, 30f, 30f);
        if (--attackTimeout <= 0 && theEntity.Attack(_isReleased: false))
        {
            attackTimeout = (int)(theEntity.GetAttackTimeoutTicks() * ((EntityCgNpc)theEntity).Skill.FireDelay);
            theEntity.Attack(_isReleased: true);
        }
    }

    public override void Reset()
    {
        theEntity.SetLookPosition(Vector3.zero);
    }
}

/// <summary>
/// Moves the NPC around its post (<see cref="EntityCgNpc.Post"/>) when it has nothing to fight:
/// guards walk between spots in their base and stop to look around; raiders and hunters run
/// to their post and search around it. Vanilla's wander only runs with a player right next to
/// the NPC, which left guards standing still.
/// </summary>
[Preserve]
public class EAICgPatrol : EAIBase
{
    private Vector3 destination;
    private bool returning;
    private float time;
    private float restUntil;

    public override void Init(EntityAlive _theEntity)
    {
        base.Init(_theEntity);
        MutexBits = 1;
        executeDelay = 0.5f;
    }

    public override bool CanExecute()
    {
        if (!(theEntity is EntityCgNpc npc) || npc.PostRadius <= 0f || !Idle())
        {
            return false;
        }

        if (Time.time < restUntil)
        {
            return false;
        }

        // Away from the post: head back to it. At the post: walk to a spot around it. Both at
        // ground height, since a base's position is the bottom of its prefab.
        Vector3 offset = npc.Post - npc.position;
        returning = offset.x * offset.x + offset.z * offset.z > npc.PostRadius * npc.PostRadius;
        Vector2 spot = returning ? Vector2.zero : UnityEngine.Random.insideUnitCircle * npc.PostRadius;
        destination = Ground(npc.Post.x + spot.x, npc.Post.z + spot.y, npc.Post.y);
        return true;
    }

    public override void Start()
    {
        time = 0f;
        bool run = returning && ((EntityCgNpc)theEntity).Rush;
        float speed = run ? theEntity.GetMoveSpeedAggro() : theEntity.GetMoveSpeed();
        theEntity.FindPath(destination, speed, false, this);
        NpcDebug.Log(theEntity, $"{(run ? "runs" : "walks")} {Vector3.Distance(theEntity.position, destination):0} m to {destination.x:0} {destination.y:0} {destination.z:0}{(returning ? " (back to its post)" : "")}, move speed {speed:0.00}");
    }

    public override bool Continue()
    {
        return Idle() && time < 30f && theEntity.moveHelper.BlockedTime <= 1f && !theEntity.navigator.noPathAndNotPlanningOne();
    }

    public override void Update()
    {
        time += 0.05f;
    }

    public override void Reset()
    {
        string why = !Idle() ? "interrupted" : time >= 30f ? "took too long" : theEntity.moveHelper.BlockedTime > 1f ? "blocked" : "arrived or no path";
        NpcDebug.Log(theEntity, $"stops walking after {time:0.0}s, {Vector3.Distance(theEntity.position, destination):0} m short: {why}");
        theEntity.moveHelper.Stop();
        // A short pause after heading back or rushing (also so an unreachable post doesn't ask for
        // a path every half second), a longer look around after a stroll.
        bool hurry = returning || ((EntityCgNpc)theEntity).Rush;
        restUntil = Time.time + (hurry ? UnityEngine.Random.Range(1f, 3f) : UnityEngine.Random.Range(4f, 12f));
    }

    private bool Idle()
    {
        return theEntity.GetAttackTarget() == null && !theEntity.sleepingOrWakingUp && theEntity.bodyDamage.CurrentStun == EnumEntityStunType.None;
    }

    // Standing height at x, z: the terrain, or the post's height if that chunk isn't loaded.
    private Vector3 Ground(float x, float z, float fallbackY)
    {
        int height = theEntity.world.GetTerrainHeight(Mathf.FloorToInt(x), Mathf.FloorToInt(z));
        return new Vector3(x, height > 0 ? height + 1 : fallbackY, z);
    }
}
