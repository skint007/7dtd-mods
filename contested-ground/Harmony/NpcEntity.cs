using System.Collections.Generic;
using ContestedGround;
using CgFaction = ContestedGround.Faction;
using UnityEngine;
using UnityEngine.Scripting;

// These two classes are in the global namespace because the game finds them by name from XML:
// entity_class Class="EntityCgNpc, ContestedGround" and AITask-N value="CgFactionTarget,
// ContestedGround", which the game turns into "EAICgFactionTarget, ContestedGround".

/// <summary>
/// A faction NPC. Vanilla EntitySurvivor plus aiming at its attack target and never running
/// out of ammo or durability, the same way vanilla bandits do. Its faction comes from its
/// entity class name (cgNpc_[faction]_[role]); see <see cref="Npcs.FactionOf"/>.
/// </summary>
[Preserve]
public class EntityCgNpc : EntitySurvivor
{
    private CgFaction faction;
    private bool factionResolved;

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

    // NpcSpawner decides when our NPCs go away. Vanilla would despawn them whenever no player
    // is online, which on a server includes the moment a raid starts after everyone logs off.
    public override bool canDespawn() => false;

    public override Vector3 GetLookVector()
    {
        EntityAlive target = GetAttackTarget();
        return target != null ? target.getChestPosition() - getHeadPosition() : base.GetLookVector();
    }

    public override Ray GetLookRay()
    {
        return new Ray(getHeadPosition(), GetLookVector());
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
/// Neutral wanderers only fight zombies and animals. Anyone who hurts the NPC becomes its
/// target too; vanilla's hurt task skips attackers of the same entity type, and NPCs share
/// the player type.
/// </summary>
[Preserve]
public class EAICgFactionTarget : EAITarget
{
    private const float FindRange = 60f;
    private EntityAlive target;
    private float findTime;
    private static readonly List<Entity> nearby = new List<Entity>();

    public override void Init(EntityAlive _theEntity)
    {
        // Keep a target out to 45 m, with vanilla's grace for losing sight of it.
        Init(_theEntity, 45f, _bNeedToSee: true);
        MutexBits = 1;
    }

    public override bool CanExecute()
    {
        target = Revenge() ?? FindTarget();
        return target != null;
    }

    public override void Start()
    {
        theEntity.SetAttackTarget(target, 200);
        base.Start();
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

    // Whoever last hurt the NPC, if it's worth fighting back and can be seen.
    private EntityAlive Revenge()
    {
        EntityAlive attacker = theEntity.GetRevengeTarget();
        if (attacker == null)
        {
            return null;
        }

        theEntity.SetRevengeTarget(null);
        bool fightBack = attacker.IsAlive() && !(attacker is EntityPlayer p && p.IsIgnoredByAI()) && !Npcs.IsCaptive(attacker);
        return fightBack && check(attacker) ? attacker : null;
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
        attackTimeout = 5;
        theEntity.navigator?.clearPath();
    }

    public override void Update()
    {
        Vector3 aim = target.getChestPosition();
        theEntity.SetLookPosition(aim);
        theEntity.RotateTo(aim.x, aim.y, aim.z, 30f, 30f);
        if (--attackTimeout <= 0 && theEntity.Attack(_isReleased: false))
        {
            attackTimeout = theEntity.GetAttackTimeoutTicks();
            theEntity.Attack(_isReleased: true);
        }
    }

    public override void Reset()
    {
        theEntity.SetLookPosition(Vector3.zero);
    }
}
