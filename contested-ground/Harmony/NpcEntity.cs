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
/// Neutral wanderers only fight zombies and animals.
/// </summary>
[Preserve]
public class EAICgFactionTarget : EAITarget
{
    private EntityAlive target;
    private float findTime;
    private static readonly List<Entity> nearby = new List<Entity>();

    public override void Init(EntityAlive _theEntity)
    {
        Init(_theEntity, 25f, _bNeedToSee: true);
        MutexBits = 1;
    }

    public override bool CanExecute()
    {
        target = FindTarget();
        return target != null;
    }

    public override void Start()
    {
        theEntity.SetAttackTarget(target, 200);
        base.Start();
    }

    public override bool Continue()
    {
        if (target == null || target.IsDead())
        {
            if (theEntity.GetAttackTarget() == target)
            {
                theEntity.SetAttackTarget(null, 0);
            }

            return false;
        }

        findTime += 0.05f;
        if (findTime > 2f)
        {
            findTime = 0f;
            EntityAlive closer = FindTarget();
            if (closer != null && closer != target)
            {
                return false;
            }
        }

        if (theEntity.GetAttackTarget() != target)
        {
            return false;
        }

        if (check(target))
        {
            theEntity.SetAttackTarget(target, 600);
            return true;
        }

        return false;
    }

    private EntityAlive FindTarget()
    {
        CgFaction own = (theEntity as EntityCgNpc)?.Faction;
        float range = theEntity.GetSeeDistance();
        theEntity.world.GetEntitiesInBounds(typeof(EntityAlive), BoundsUtils.ExpandBounds(theEntity.boundingBox, range, 6f, range), nearby);
        EntityAlive best = null;
        float bestDistance = float.MaxValue;
        foreach (Entity entity in nearby)
        {
            if (entity is EntityAlive alive && alive != theEntity && alive.IsAlive() && Npcs.IsEnemy(own, alive))
            {
                float distance = theEntity.GetDistance(alive);
                if (distance < bestDistance && check(alive))
                {
                    best = alive;
                    bestDistance = distance;
                }
            }
        }

        nearby.Clear();
        return best;
    }
}
