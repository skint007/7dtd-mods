using System.Collections.Generic;
using ContestedGround;
using CgFaction = ContestedGround.Faction;
using UnityEngine;
using UnityEngine.Scripting;

// These classes are in the global namespace because the game finds them by name from XML:
// entity_class Class="EntityCgNpc, ContestedGround" and AITask-N value="CgFactionTarget,
// ContestedGround", which the game turns into "EAICgFactionTarget, ContestedGround".

/// <summary>
/// A faction NPC. Vanilla EntitySurvivor plus aiming at its attack target, its own gun
/// (<see cref="NpcGun"/>), and weapons that never wear out. Its faction and role come from
/// its entity class name (cgNpc_[faction]_[role]); see <see cref="Npcs.FactionOf"/>. Its body
/// and armor come from <see cref="NpcLooks"/> and are built by <see cref="EModelCgNpc"/>.
/// </summary>
[Preserve]
public class EntityCgNpc : EntitySurvivor
{
    private CgFaction faction;
    private bool factionResolved;
    private NpcRole? role;
    private NpcLook? look;
    private NpcSkill skill;
    private NpcSight sight;
    private NpcGun gun;
    private bool gunResolved;

    /// <summary>Server: the magazine has been filled once. Guns come out of the box empty.</summary>
    internal bool GunLoaded;

    // Where the NPC stays and how far it roams from there (server only, set by NpcSpawner).
    // Guards hold their base; raiders run to theirs; hunters search their way toward the
    // player. No post: it stays put.
    internal Vector3 Post;
    internal float PostRadius;
    internal bool Rush;
    internal bool Search;

    /// <summary>Server: only the target's head shows past cover, so shots go there.</summary>
    internal bool AimAtHead;

    /// <summary>Server: reloading, which needs the gun lowered out of the aim pose.</summary>
    internal bool Reloading;

    /// <summary>
    /// Server: the player a hunter knows is close, seen or not (NpcSpawner). Only while they're
    /// still an enemy; unlike someone who attacked the NPC, they're dropped once they aren't.
    /// </summary>
    internal EntityPlayer HuntTarget;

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

    internal NpcRole Role => role ??= Npcs.RoleFromClassName(EntityClass.list[entityClass].entityClassName);

    internal NpcLook Look => look ??= PickLook();

    /// <summary>What it can see and hit. Server only.</summary>
    internal NpcSight Sight => sight ??= new NpcSight(this);

    /// <summary>The look picked from the entity id. A turned body takes the one it had in life.</summary>
    internal virtual NpcLook PickLook() => NpcLooks.For(entityId, Faction, Role);

    /// <summary>What <see cref="EModelCgNpc"/> builds the body from.</summary>
    internal virtual Archetype BodyArchetype() => NpcLooks.Body(Look);

    /// <summary>Puts the armor on, before the model is built.</summary>
    internal virtual void Dress() => NpcLooks.Dress(this, Look);

    /// <summary>Whether it calls out (NpcVoices). The turned don't.</summary>
    internal virtual bool Talks => true;

    internal NpcSkill Skill => skill ??= NpcSkill.For(entityId, Role);

    /// <summary>The NPC's gun, or null if it fights with a club or not at all.</summary>
    internal NpcGun Gun
    {
        get
        {
            if (!gunResolved)
            {
                gunResolved = true;
                gun = NpcGun.For(entityId, Faction, Role);
            }

            return gun;
        }
    }

    // Sentries (server only): their base's round from tower to tower, and the point they're
    // heading for or standing watch at. See EAICgWatch.
    internal RoundPoint[] Round;
    internal int RoundIndex;

    internal void SetPost(Vector3 position, float radius, bool rush, bool search = false)
    {
        Post = position;
        PostRadius = radius;
        Rush = rush;
        Search = search;
    }

    /// <summary>Puts a sentry on its base's round, at the point it starts from (or the first).</summary>
    internal void SetRound(RoundPoint[] round, int start)
    {
        Round = round != null && round.Length > 0 ? round : null;
        RoundIndex = Mathf.Max(0, start);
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

        // The entity class's hand item stands in until the NPC's own gun is picked here.
        // Quality 2: an everyday gun with its usual magazine.
        if (Gun != null)
        {
            Hand.SetBareHandItem(ItemClass.CreateItemValue(Gun.Item, 2));
        }
    }

    // How far the NPC sees: its class's SightRange, the way EntityAlive does it for zombies.
    // EntityNPC, a trader's class, returns a fixed 80 m instead and never sets sightRange,
    // which the light check for players (CanSeeStealth) divides by. Left at 0, every
    // player failed that check at any distance in any light, so no NPC ever spotted a
    // player and only fought back once hit (#130).
    public override float GetSeeDistance()
    {
        senseScale = 1f;
        if (IsSleeping)
        {
            sightRange = sleeperSightRange;
            return sightRange;
        }

        sightRange = sightRangeBase;
        if (aiManager != null)
        {
            senseScale = 1f + EAIManager.CalcSenseScale() * aiManager.feralSense;
            sightRange = sightRangeBase * senseScale;
        }

        return sightRange;
    }

    // Armor goes on before the model is built, so the model shows it.
    public override void InitCommon()
    {
        base.InitCommon();
        Dress();
    }

    // Open unlocked doors on the way, like vanilla bandits, so gates don't shut NPCs out.
    public override void PostInit()
    {
        base.PostInit();
        if (moveHelper != null)
        {
            moveHelper.CanOpenDoors = true;
        }

        if (SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
        {
            EAICgRevive.AddTo(this);
        }
    }

    // Down (Downed.cs): no AI at all, so no moving, aiming or shooting, until they're up again and
    // on their feet.
    public override void updateTasks()
    {
        if (Downed.IsDowned(entityId) || Downed.IsGettingUp(entityId))
        {
            SetMoveForwardWithModifiers(0f, 0f, 0f, false);
            return;
        }

        base.updateTasks();
    }

    // An attack target that left the world without dying, such as a sleeper its volume put
    // away, stays the target for good: vanilla's timeout and SetAttackTarget(null) both
    // compare with Unity's ==, which calls a destroyed target null already. Tasks then kept
    // chasing it, and its sight check threw every tick. Cleared before the AI tick.
    private void DropGoneTarget()
    {
        if (isEntityRemote || ReferenceEquals(attackTarget, null) || !Npcs.Gone(attackTarget))
        {
            return;
        }

        NpcDebug.Log(this, $"forgets {NpcDebug.Name(attackTarget)}: it left the world");
        attackTarget = null;
        attackTargetTime = 0;
        world.entityDistributer.SendPacketToTrackedPlayersAndTrackedEntity(entityId, -1, NetPackageManager.GetPackage<NetPackageSetAttackTarget>().Setup(entityId, -1));
    }

    // Vanilla only equips the hand item when a toolbelt slot is picked, which NPCs never do,
    // so the weapon model was never made. Equip it, and seat it once the body has a hand.
    // Gunners keep the gun raised for as long as they have someone to fight.
    //
    // The hold poses also need the weapon's carry style (misc.xml), which a player's own
    // controller sets and sends to everyone else. Nothing sets it for NPCs, so it stayed at
    // the empty-hand style and the gun hung at the side between shots. Every machine sets it.
    public override void OnUpdateLive()
    {
        DropGoneTarget();
        base.OnUpdateLive();
        int holdType = inventory?.holdingItem?.HoldType.Value ?? 0;
        emodel?.avatarController?.UpdateInt(AvatarController.weaponCarryHash, AnimationDelayData.AnimationDelay[holdType].Carry, false);
        if (!isEntityRemote)
        {
            AimingGun = IsAlive() && GetAttackTarget() != null && !Reloading && inventory.holdingItemData.actionData[0] is ItemActionRanged.ItemActionDataRanged;
            if (AimingGun)
            {
                // The aim pose tilts the gun by the body's pitch (positive is up), so point it
                // along the line shots take: from the eyes to the chest or head. Set after the AI
                // tick, which lets the pitch drift a degree toward level every frame.
                Vector3 look = GetLookVector();
                rotation.x = Mathf.Atan2(look.y, new Vector2(look.x, look.z).magnitude) * Mathf.Rad2Deg;
            }

            if (Talks && !Downed.IsDowned(entityId))
            {
                NpcVoices.Update(this);
            }
        }

        Transform hand = emodel?.avatarController?.GetRightHandTransform();
        Transform held = inventory?.GetHoldingItemTransform();
        if (hand != null && (held == null || held.parent != hand))
        {
            inventory.ReconcileHeldItem();
        }
    }

    // Plain walk and run speeds from the entity class. Vanilla scales them with the zombie
    // speed settings, day and night, which made NPCs sprint at night.
    public override float GetMoveSpeed() => moveSpeed;

    public override float GetMoveSpeedAggro() => moveSpeedAggro;

    /// <summary>
    /// Same faction, or an ally. Neutral wanderers are friends with each other, and the turned
    /// (Turning.cs) only with each other.
    /// </summary>
    internal bool IsFriend(Entity other)
    {
        if (!(other is EntityCgNpc npc) || npc == this)
        {
            return false;
        }

        if (this is EntityCgTurned || npc is EntityCgTurned)
        {
            return this is EntityCgTurned && npc is EntityCgTurned;
        }

        return npc.Faction == Faction || (Faction != null && Faction.IsAllyOf(npc.Faction));
    }

    // No friendly fire: a gunner's misses hit whoever stands in the way.
    public override int DamageEntity(DamageSource _damageSource, int _strength, bool _criticalHit, float impulseScale = 1f)
    {
        if (IsFriend(world.GetEntity(_damageSource.getEntityId())))
        {
            return 0;
        }

        return base.DamageEntity(_damageSource, _strength, _criticalHit, impulseScale);
    }

    // Starting a fight ends a player's spawn grace with every faction. Hurting a faction's NPC (not
    // a neutral wanderer) also ends a low-level player's protection from hunt squads; only a hit
    // that took health counts, which vanilla decides in the base call (a body shot in a Headshots
    // Only world does none, nor does a hit in a downed NPC's grace, Downed.cs). Hits land here both
    // from DamageEntity and from a client's hit sent to the server, which skips DamageEntity.
    public override void ProcessDamageResponseLocal(DamageResponse _dmResponse)
    {
        // Not on the turned: they're nobody's faction, so fighting one starts no fight with one.
        EntityPlayer attacker = !isEntityRemote && !(this is EntityCgTurned) && _dmResponse.Source != null
            ? world.GetEntity(_dmResponse.Source.getEntityId()) as EntityPlayer
            : null;
        if (attacker != null)
        {
            SpawnGrace.End(attacker);
        }

        int before = Health;
        base.ProcessDamageResponseLocal(_dmResponse);
        if (attacker != null && Faction != null && Health < before)
        {
            NpcSpawner.Instigated(attacker);
            NpcSpawner.Hurt(entityId);
        }
    }

    // The player animator wants speeds in meters per second, which is what a remote player
    // sends. Vanilla's NPC version gives about a tenth of that, so the legs barely moved.
    public override void updateSpeedForwardAndStrafe(Vector3 _dist, float _partialTicks)
    {
        float sin = Mathf.Sin(-rotation.y * Mathf.Deg2Rad);
        float cos = Mathf.Cos(-rotation.y * Mathf.Deg2Rad);
        speedForward = Mathf.Lerp(speedForward, (cos * _dist.z - sin * _dist.x) * 20f, 0.5f);
        speedStrafe = Mathf.Lerp(speedStrafe, (cos * _dist.x + sin * _dist.z) * 20f, 0.5f);
        speedVertical = _dist.y;
        ReplicateSpeeds();
    }

    // The dialog heading and other vanilla UI read EntityName.
    public override string EntityName => Faction?.PlayerMade == true ? LocalizedEntityName : base.EntityName;

    // A player faction's NPCs go by the name its founder gave it, which localization can't know.
    public override string LocalizedEntityName
    {
        get
        {
            CgFaction faction = Faction;
            if (faction == null || !faction.PlayerMade)
            {
                return base.LocalizedEntityName;
            }

            return $"{faction.Name} {Role.Title()}";
        }
    }

    // At their desk, bench or stove they never jump. The game's stuck check makes a walker that
    // stops getting anywhere jump (or swing at the air), and a cook brushing the cabinet beside his
    // stove landed on top of it, where every walk back to his spot counted as there. Anywhere else
    // (walking in to a new base, or away from a lost one, whose post is wider) they may: a path can
    // need a jump up a one-block step.
    private bool AtSmallPost
    {
        get
        {
            if (!Role.IsStaff() || PostRadius <= 0f || PostRadius > 2f)
            {
                return false;
            }

            float dx = position.x - Post.x, dz = position.z - Post.z, reach = PostRadius + 3f;
            return dx * dx + dz * dz <= reach * reach;
        }
    }

    public override bool Jumping
    {
        get => base.Jumping;
        set => base.Jumping = value && !AtSmallPost;
    }

    // NpcSpawner decides when our NPCs go away. Vanilla would despawn them whenever no player
    // is online, which on a server includes the moment a raid starts after everyone logs off.
    public override bool canDespawn() => false;

    // Every NPC can be talked to: quartermasters about faction business (Quartermaster.cs),
    // scientists about the story (Story.cs), everyone else about the world and themselves
    // (NpcTalk.cs). One who won't talk (Hostile, fighting) says why in a tooltip.
    public override void InitLocalActivationCommands(System.Action<EntityActivationCommand> _addCallback)
    {
        base.InitLocalActivationCommands(_addCallback);
        _addCallback(new EntityActivationCommand("talk", "talk"));
    }

    // No talk prompt over a dead or downed NPC. Vanilla's AllowActivationCommand takes a
    // ReadOnlySpan, which a net48 build can't name, so this is a postfix on EntityAlive's
    // version (ours inherits it) instead of an override. Talking is the NPCs' only command.
    [HarmonyLib.HarmonyPatch(typeof(EntityAlive), "AllowActivationCommand")]
    private static class NoTalkWhenDead
    {
        private static void Postfix(EntityAlive __instance, ref bool __result)
        {
            // Nor over the turned: there's nobody left to talk to.
            if (__instance is EntityCgNpc && (!__instance.IsAlive() || Downed.IsDowned(__instance.entityId) || __instance is EntityCgTurned))
            {
                __result = false;
            }
        }
    }

    public override void OnEntityActivated(EntityActivationCommand _command, EntityPlayerLocal _playerFocusing)
    {
        if (_command.commandId != "talk")
        {
            return;
        }

        if (Role == NpcRole.Scientist)
        {
            ContestedGround.Scientist.Talk(this, _playerFocusing);
        }
        else if (Role == NpcRole.Quartermaster)
        {
            ContestedGround.Quartermaster.Talk(this, _playerFocusing);
        }
        else
        {
            ContestedGround.NpcTalk.Talk(this, _playerFocusing);
        }
    }

    public override Vector3 GetLookVector()
    {
        EntityAlive target = GetAttackTarget();
        return target != null ? (AimAtHead ? target.getHeadPosition() : target.getChestPosition()) - getHeadPosition() : base.GetLookVector();
    }

    // Guns fire along this ray, aimed at a spot near the target's chest: within the NPC's
    // spread out to 12 m, wider beyond. Worse while either of them is on the move.
    public override Ray GetLookRay()
    {
        Vector3 look = GetLookVector();
        EntityAlive target = GetAttackTarget();
        if (target != null && inventory.holdingItemData.actionData[0] is ItemActionRanged.ItemActionDataRanged)
        {
            // Skill.Spread is the miss radius at 12 m. Closer in it shrinks to 40% at
            // point-blank; farther out it grows with distance.
            float range = look.magnitude / 12f;
            float spread = Skill.Spread * (range < 1f ? Mathf.Lerp(0.4f, 1f, range) : range);
            if (new Vector2(speedForward, speedStrafe).sqrMagnitude > 0.25f)
            {
                spread *= 1.4f;
            }

            if (target is EntityPlayer player && new Vector2(player.speedForward, player.speedStrafe).sqrMagnitude > 9f)
            {
                spread *= 1.3f;
            }

            look += UnityEngine.Random.insideUnitSphere * spread;
        }

        return new Ray(getHeadPosition(), look);
    }

    // Weapons never wear out. Magazines do run dry; EAICgShoot reloads them.
    public override bool UseHoldingItem(int _actionIndex, bool _isReleased)
    {
        if (!_isReleased && inventory.holdingItemData.actionData[0] is ItemActionAttackData attack)
        {
            ItemValue item = attack.invData.itemValue;
            item.UseTimes = item.MaxUseTimes * 0.8f - 1f;
        }

        // Guns keep to their own fire rate. Vanilla also waits out 0.3 seconds of firing
        // animation per shot, which held an AK to about 3 rounds a second.
        if (_actionIndex == 0 && !_isReleased && inventory.holdingItemData.actionData[0] is ItemActionRanged.ItemActionDataRanged)
        {
            if (!IsAttackValid())
            {
                return false;
            }

            attackingTime = 60;
            inventory.holdingItem.Actions[0].ExecuteAction(inventory.holdingItemData.actionData[0], false);
            return true;
        }

        return base.UseHoldingItem(_actionIndex, _isReleased);
    }
}

/// <summary>
/// Vanilla's gun code asks a drone in the line of fire whether the shooter is its owner's ally,
/// passing the shooter as a player. For our NPCs that's null, which the drone dereferences.
/// Nobody is a drone's ally without being a player.
/// </summary>
[HarmonyLib.HarmonyPatch(typeof(EntityDrone), nameof(EntityDrone.isAlly))]
internal static class DroneAllyNullShooter
{
    private static bool Prefix(EntityAlive _target, ref bool __result)
    {
        if (_target == null)
        {
            __result = false;
            return false;
        }

        return true;
    }
}

/// <summary>
/// Vanilla opens a shut door on an NPC's path only when the path's next cell holds the door's tile
/// entity. A multi-block door (a fort's 7x4 roll-up gate) keeps it in one corner cell, and its other
/// cells are children, so a path through any of them found no door and NPCs stood at a shut,
/// unlocked gate. This opens the door the child cell belongs to, as vanilla would. Vanilla calls
/// the check only for entities that may open doors (EntityCgNpc.PostInit, and its own bandits).
/// </summary>
[HarmonyLib.HarmonyPatch(typeof(EntityMoveHelper), nameof(EntityMoveHelper.CheckForDoorAndOpen))]
internal static class OpenWholeDoors
{
    private static void Postfix(EntityMoveHelper __instance)
    {
        EntityAlive entity = __instance.entity;
        GamePath.PathEntity path = entity.navigator?.getPath();
        GamePath.PathPoint point = path == null || path.isFinished() ? null : path.CurrentPoint;
        if (point == null)
        {
            return;
        }

        Vector3i cell = point.GetBlockPos();
        BlockValue value = entity.world.GetBlock(cell);
        if (!value.ischild || !value.Block.HasTag(BlockTags.Door))
        {
            return;
        }

        Vector3i parent = value.Block.multiBlockPos.GetParentPos(cell, value);
        if (entity.world.GetTileEntity(parent) is TileEntityComposite te && te.TryGetSelfOrFeature(out TEFeatureDoor door) && !door.IsOpen()
            && !(te.TryGetSelfOrFeature(out TEFeatureLockable lockable) && lockable.IsLocked()))
        {
            door.SetOpen(_open: true, _animate: true);
        }
    }
}

/// <summary>
/// Targets the nearest enemy of the NPC's faction that it can see: zombies, hostile animals,
/// NPCs of rival factions, and players it shoots on sight (Standing.ShotOnSight).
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
    private string dropReason;
    private EntityAlive switchTo;
    private bool switchToRevenge;
    private static readonly List<Entity> nearby = new List<Entity>();
    private static readonly Perf.Section search = new Perf.Section("NPC target search");

    public override void Init(EntityAlive _theEntity)
    {
        // Keep a target out to 60 m, with vanilla's grace for losing sight of it.
        Init(_theEntity, FindRange, _bNeedToSee: true);
        MutexBits = 1;
    }

    public override bool CanExecute()
    {
        // A target picked while dropping the last one: Revenge() can't find it twice.
        if (switchTo != null && switchTo.IsAlive())
        {
            target = switchTo;
            revenge = switchToRevenge;
        }
        else
        {
            target = Revenge();
            revenge = target != null;
            target ??= Hunted() ?? FindTarget();
        }

        switchTo = null;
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
        NpcDebug.Log(theEntity, $"drops target {NpcDebug.Name(target)} ({(Npcs.Gone(target) ? "left the world" : !target.IsAlive() ? "dead" : dropReason ?? "lost sight or out of range")})");
        dropReason = null;
        base.Reset();
    }

    public override bool Continue()
    {
        if (Npcs.Gone(target) || !base.Continue())
        {
            return false;
        }

        if (theEntity.GetAttackTarget() != target)
        {
            dropReason = $"attack target changed to {NpcDebug.Name(theEntity.GetAttackTarget())}";
            return false;
        }

        // Standing can change mid-fight. Someone who attacked the NPC stays a target.
        if (!revenge && !Npcs.IsEnemyOf(theEntity, target))
        {
            dropReason = "no longer an enemy";
            return false;
        }

        findTime += 0.05f;
        if (findTime > 2f)
        {
            findTime = 0f;
            // Only take the attacker off the books when turning on them; otherwise they're
            // still there to fight back against once this target is done.
            EntityAlive attacker = Revenge(consume: false);
            EntityAlive other = attacker ?? FindTarget();
            if (other != null && other != target && theEntity.GetDistanceSq(other) < theEntity.GetDistanceSq(target) * 0.5f)
            {
                if (attacker != null)
                {
                    Revenge();
                }

                switchTo = other;
                switchToRevenge = attacker != null;
                dropReason = $"switching to {NpcDebug.Name(other)}";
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
    // Consuming takes the attacker off the books and calls in friends; a peek leaves both.
    private EntityAlive Revenge(bool consume = true)
    {
        EntityAlive attacker = theEntity.GetRevengeTarget();
        if (attacker == null)
        {
            return null;
        }

        CgFaction own = (theEntity as EntityCgNpc)?.Faction;
        bool friend = (theEntity as EntityCgNpc)?.IsFriend(attacker) == true;
        bool reachable = attacker is EntityZombie || attacker is EntityEnemyAnimal || attacker is EntityPlayer || attacker is EntityNPC;
        if (attacker == theEntity || !reachable || !attacker.IsAlive() || attacker.IsIgnoredByAI() || Npcs.IsCaptive(attacker) || friend
            || theEntity.GetDistanceSq(attacker) > FindRange * FindRange)
        {
            theEntity.SetRevengeTarget(null);
            return null;
        }

        if (consume)
        {
            theEntity.SetRevengeTarget(null);
            AlertFriends(own, attacker);
        }

        return attacker;
    }

    // A hunter's quarry, seen or not, while they're still an enemy and in range.
    private EntityAlive Hunted()
    {
        EntityPlayer player = (theEntity as EntityCgNpc)?.HuntTarget;
        return player != null && player.IsAlive() && !player.IsIgnoredByAI() && Npcs.IsEnemyOf(theEntity, player)
            && theEntity.GetDistanceSq(player) <= FindRange * FindRange ? player : null;
    }

    // Friends nearby who aren't busy fighting take on the attacker too.
    private void AlertFriends(CgFaction own, EntityAlive attacker)
    {
        theEntity.world.GetEntitiesInBounds(typeof(EntityCgNpc), BoundsUtils.ExpandBounds(theEntity.boundingBox, AlertRange, 6f, AlertRange), nearby);
        foreach (Entity entity in nearby)
        {
            if (entity is EntityCgNpc friend && friend != theEntity && friend.IsAlive() && friend.Faction == own && !Npcs.IsCaptive(friend) && friend.GetAttackTarget() == null
                && (friend is EntityCgTurned) == (theEntity is EntityCgTurned))
            {
                friend.SetRevengeTarget(attacker);
            }
        }

        nearby.Clear();
    }

    // Sentries keep watch all around, not just where they face: they're up on the towers and
    // catwalks to spot what comes at the walls from any side.
    private EntityAlive FindTarget()
    {
        using Perf.Scope _ = search.Measure();
        CgFaction own = (theEntity as EntityCgNpc)?.Faction;
        NpcSight lookout = (theEntity as EntityCgNpc)?.Role == NpcRole.Sentry ? ((EntityCgNpc)theEntity).Sight : null;
        theEntity.world.GetEntitiesInBounds(typeof(EntityAlive), BoundsUtils.ExpandBounds(theEntity.boundingBox, FindRange, 12f, FindRange), nearby);
        nearby.RemoveAll(e => !(e is EntityAlive alive) || alive == theEntity || !alive.IsAlive() || !Npcs.IsEnemyOf(theEntity, alive));
        nearby.Sort((a, b) => theEntity.GetDistanceSq(a).CompareTo(theEntity.GetDistanceSq(b)));

        // Nearest first, so the first one the NPC can see wins and sight checks stop there.
        EntityAlive found = null;
        foreach (Entity entity in nearby)
        {
            EntityAlive alive = (EntityAlive)entity;
            if (check(alive) || (lookout != null && !alive.IsIgnoredByAI() && lookout.EyeToEye(alive)))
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
/// Ranged NPCs shoot at a visible attack target within their gun's range, whatever the height
/// difference. Vanilla's approach task only attacks targets roughly level with the attacker,
/// which would make players on walls and roofs safe. Out of range or out of sight, the approach
/// task takes over and closes in.
///
/// They aim the gun, fire single shots or bursts at the gun's own rate (<see cref="NpcGun"/>),
/// and reload when the magazine runs dry. Meanwhile they keep facing the target and take steps:
/// closer when far, sideways at mid range, back when close. Sentries hold still. Nobody fires
/// through a friend.
/// </summary>
[Preserve]
public class EAICgShoot : EAIBase
{
    private static readonly List<Entity> nearby = new List<Entity>();
    private EntityAlive target;
    private bool firing;
    private int shotsLeft;
    private float nextPull;
    private float reloadUntil;
    private float stepYaw;
    private float stepUntil;
    private float restUntil;
    private EntityAlive lastTarget;
    private float lastAimedAt = float.MinValue;

    private EntityCgNpc Npc => (EntityCgNpc)theEntity;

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

    // Reloading behind cover is fine: keep at it rather than hand over to the approach task.
    public override bool Continue() => target == theEntity.GetAttackTarget() && ((reloadUntil > 0f && !Npcs.Gone(target) && target.IsAlive()) || CanShoot());

    private bool CanShoot()
    {
        float range = Npc.Gun?.Range ?? 40f;
        if (Npcs.Gone(target) || !target.IsAlive()
            || !(theEntity.inventory.holdingItemData.actionData[0] is ItemActionRanged.ItemActionDataRanged)
            || theEntity.GetDistanceSq(target) > range * range)
        {
            return false;
        }

        NpcSight.Shot shot = Npc.Sight.ClearShot(target);
        Npc.AimAtHead = shot != NpcSight.Shot.Chest;
        return shot != NpcSight.Shot.None;
    }

    public override void Start()
    {
        NpcSkill skill = Npc.Skill;
        NpcDebug.Log(theEntity, $"({skill.Name}) shoots at {NpcDebug.Name(target)} {NpcDebug.Distance(theEntity, target)} away");
        if (!Npc.GunLoaded)
        {
            Npc.GunLoaded = true;
            Magazine = MagazineSize;
        }

        // The full reaction time only for a new target. Back on one it just lost a clear shot at,
        // the NPC already has it in mind; waiting it out again left rookies who kept losing and
        // regaining the shot hardly firing at all.
        float reaction = target == lastTarget && Time.time - lastAimedAt < 5f ? 0.3f : skill.Reaction;
        lastTarget = target;
        firing = false;
        nextPull = Time.time + reaction;
        stepUntil = 0f;
        restUntil = Time.time + reaction;
        // A chase path still being worked out would otherwise be put in once it's done, and walk
        // the gunner into the target it's shooting at.
        GamePath.PathFinderThread.Instance?.RemovePathsFor(theEntity.entityId);
        theEntity.navigator?.clearPath();
        theEntity.moveHelper?.Stop();
    }

    // No paths while shooting; stepping aside moves the NPC directly.
    public override bool IsPathUsageBlocked(GamePath.PathEntity _path) => true;

    public override void Update()
    {
        Vector3 aim = Npc.AimAtHead ? target.getHeadPosition() : target.getChestPosition();
        theEntity.SetLookPosition(aim);
        // Turn only. Vanilla's pitch here is measured from the feet, which tilted the gun 10 to 30
        // degrees above the target; EntityCgNpc sets the pitch from the eyes.
        theEntity.RotateTo(aim.x, aim.y, aim.z, 30f, 0f);
        lastAimedAt = Time.time;
        bool friendInTheWay = FriendInLine(aim);
        if (friendInTheWay)
        {
            // Step out of the friend's way rather than wait.
            restUntil = Mathf.Min(restUntil, Time.time);
        }

        Step();
        Shoot(friendInTheWay);
    }

    public override void Reset()
    {
        Release();
        Npc.AimAtHead = false;
        theEntity.SetLookPosition(Vector3.zero);
        theEntity.SetMoveForward(0f);
    }

    private int Magazine
    {
        get => theEntity.inventory.holdingItemItemValue.Meta;
        set => theEntity.inventory.holdingItemItemValue.Meta = value;
    }

    private int MagazineSize
    {
        get
        {
            ItemActionRanged gun = (ItemActionRanged)theEntity.inventory.holdingItem.Actions[0];
            return Mathf.Max(1, (int)EffectManager.GetValue(PassiveEffects.MagazineSize, theEntity.inventory.holdingItemItemValue, gun.BulletsPerMagazine, theEntity));
        }
    }

    // Pull the trigger for a shot or a burst, then pause. The gun itself keeps to its fire
    // rate, so a pull only counts once a round has actually left the magazine.
    private void Shoot(bool friendInTheWay)
    {
        NpcGun gun = Npc.Gun ?? NpcGun.Pistol;
        float now = Time.time;
        if (reloadUntil > 0f)
        {
            // Done once the time is up and the reload animation has played out, so the NPC
            // doesn't snap back to aiming mid-animation (2 seconds' grace if it never ends).
            bool animating = theEntity.emodel.avatarController.TryGetBool(AvatarController.reloadHash, out bool reload) && reload;
            if (now >= reloadUntil && (!animating || now >= reloadUntil + 2f))
            {
                reloadUntil = 0f;
                Npc.Reloading = false;
                Magazine = MagazineSize;
                theEntity.OnReloadEnd();
            }

            return;
        }

        if (Magazine <= 0)
        {
            Release();
            reloadUntil = now + gun.ReloadSeconds * Npc.Skill.Slowness;
            // Out of the aim pose first: the reload animation fights it otherwise.
            Npc.Reloading = true;
            theEntity.AimingGun = false;
            theEntity.OnReloadStart();
            NpcDebug.Log(theEntity, $"reloads its {gun.Item}");
            return;
        }

        if (!firing)
        {
            if (now >= nextPull && !friendInTheWay)
            {
                firing = true;
                shotsLeft = UnityEngine.Random.Range(gun.BurstMin, gun.BurstMax + 1);
                NpcDebug.Log(theEntity, $"pulls the trigger, {NpcDebug.Layers(theEntity)}");
            }

            return;
        }

        if (friendInTheWay)
        {
            Release();
            nextPull = now + 0.3f;
            return;
        }

        int before = Magazine;
        theEntity.Attack(_isReleased: false);
        if (gun.BurstMax == 1)
        {
            theEntity.Attack(_isReleased: true);
        }

        shotsLeft -= before - Magazine;
        if (shotsLeft <= 0)
        {
            Release();
            nextPull = now + gun.Pause * Npc.Skill.Slowness * UnityEngine.Random.Range(0.8f, 1.3f);
        }
    }

    private void Release()
    {
        if (firing)
        {
            firing = false;
            theEntity.Attack(_isReleased: true);
        }
    }

    // The move helper is idle while shooting, so the step is set directly. Its direction is
    // relative to where the NPC faces, which the player animator shows as a strafe.
    private void Step()
    {
        if (Npc.Role.StandsStill())
        {
            return;
        }

        float now = Time.time;
        Vector3 to = target.position - theEntity.position;
        float distance = new Vector2(to.x, to.z).magnitude;
        // A step toward a target that has since come within 4 m ends here, so the next one backs off.
        bool intoTarget = distance < 4f && Mathf.Abs(Mathf.DeltaAngle(stepYaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg)) < 90f;
        if (now < stepUntil && SafeGround(Ahead(1f)) && !intoTarget)
        {
            theEntity.SetMoveForwardWithModifiers(theEntity.GetMoveSpeed() * 0.7f, 1f, Mathf.DeltaAngle(theEntity.rotation.y, stepYaw), false);
            return;
        }

        stepUntil = 0f;
        theEntity.SetMoveForward(0f);
        // Within 4 m of the target, back off now rather than after the rest.
        if (now < restUntil && distance >= 4f)
        {
            return;
        }

        float off = distance > 20f ? UnityEngine.Random.Range(-40f, 40f)
            : distance < 8f ? 180f + UnityEngine.Random.Range(-40f, 40f)
            : (UnityEngine.Random.value < 0.5f ? -90f : 90f) + UnityEngine.Random.Range(-25f, 25f);
        stepYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg + off;
        if (SafeGround(Ahead(1f)) && SafeGround(Ahead(2.5f)))
        {
            stepUntil = now + UnityEngine.Random.Range(1.5f, 3f);
            restUntil = stepUntil + UnityEngine.Random.Range(1f, 2.5f);
        }
        else
        {
            restUntil = now + 0.5f;
        }
    }

    private Vector3 Ahead(float meters) => theEntity.position + Quaternion.Euler(0f, stepYaw, 0f) * Vector3.forward * meters;

    // Room to stand, and a floor no more than one block down, so steps never go off a wall.
    // Feet on terrain often sit a hair below the top of the ground block (y 60.99 on ground
    // whose top is 61), so the feet cell is taken half a meter up; otherwise the ground itself
    // counted as blocking and NPCs never stepped at all.
    private bool SafeGround(Vector3 pos)
    {
        Vector3i feet = World.worldToBlockPos(pos + Vector3.up * 0.5f);
        return !Blocked(feet) && !Blocked(feet + new Vector3i(0, 1, 0)) && (Blocked(feet + new Vector3i(0, -1, 0)) || Blocked(feet + new Vector3i(0, -2, 0)));
    }

    private bool Blocked(Vector3i pos)
    {
        BlockValue block = theEntity.world.GetBlock(pos);
        return block.Block.IsMovementBlocked(theEntity.world, pos, block, BlockFace.None);
    }

    // A friend within arm's reach of the line from the NPC's head to where it aims.
    private bool FriendInLine(Vector3 aim)
    {
        EntityCgNpc npc = (EntityCgNpc)theEntity;
        Vector3 from = npc.getHeadPosition();
        Vector3 line = aim - from;
        Bounds area = new Bounds(from, Vector3.zero);
        area.Encapsulate(aim);
        area.Expand(2f);
        npc.world.GetEntitiesInBounds(typeof(EntityCgNpc), area, nearby);
        bool blocked = false;
        foreach (Entity entity in nearby)
        {
            if (!npc.IsFriend(entity) || !((EntityAlive)entity).IsAlive())
            {
                continue;
            }

            Vector3 toFriend = ((EntityAlive)entity).getChestPosition() - from;
            float along = Vector3.Dot(toFriend, line) / line.sqrMagnitude;
            if (along > 0f && along < 1f && (toFriend - line * along).sqrMagnitude < 0.7f * 0.7f)
            {
                blocked = true;
                break;
            }
        }

        nearby.Clear();
        return blocked;
    }
}

/// <summary>
/// Paths only exist on the 76 x 76 grids the game keeps around players and on areas AI asks for,
/// and an ask lasts 4 seconds. A walk away from players asks for an area on the way every 2
/// seconds, as vanilla's scouts do. A path only reaches the edge of the grid it was found on,
/// so a long walk also needs a fresh path as the area moves along with the NPC. Asks are timed
/// on the game clock: AI far from players updates less often, and an ask still lapses in 4 s.
/// </summary>
internal static class NpcPaths
{
    // The area asked for is centred 13 m ahead of the NPC and reaches about 29 m ahead.
    internal const int Area = 32;
    internal const float AskEvery = 2f;
    // Blocked this long on the way, an NPC steps aside (Aside) for AsideSeconds, then goes on.
    internal const float BlockedSeconds = 0.5f;
    internal const float AsideSeconds = 1f;
    // A path only ends on a node within 100 m of the point asked for, in the start's own grid: a
    // spot farther from that grid gets no path at all, not one partway. Aim no farther than this.
    private const float Reach = 60f;

    // The game merges an ask within 19 m of a player into that player's grid and drags the grid
    // toward it, which can uncover the player's surroundings. That grid already covers the spot.
    private const float PlayerMerge = 19f;

    internal static void Ask(EntityAlive npc, Vector3 to)
    {
        // Where the game centres the area (AstarManager.AddLocationLine).
        Vector3 way = to - npc.position;
        way.y = 0f;
        Vector3 centre = npc.position + way.normalized * (Area * 0.4f);
        foreach (EntityPlayer player in npc.world.Players.list)
        {
            float dx = player.position.x - centre.x, dz = player.position.z - centre.z;
            if (dx * dx + dz * dz <= PlayerMerge * PlayerMerge)
            {
                return;
            }
        }

        AstarManager.Instance?.AddLocationLine(npc.position, to, Area);
    }

    // Where to path to on the way to a spot: the spot, or a point Reach m toward it at the
    // spot's height, so the path heads for the spot's floor all the way.
    internal static Vector3 Aim(EntityAlive npc, Vector3 to)
    {
        Vector3 way = to - npc.position;
        way.y = 0f;
        if (way.sqrMagnitude <= Reach * Reach)
        {
            return to;
        }

        Vector3 aim = npc.position + way.normalized * Reach;
        aim.y = to.y;
        return aim;
    }

    /// <summary>
    /// A spot to step to for an NPC blocked on its way: 3 m to either side and a little back. The
    /// path grid only checks the middle of each cell, so a path can run along a car's body and
    /// press the NPC against it, and the same path again would too. False with no room there.
    /// </summary>
    internal static bool Aside(EntityAlive npc, Vector3 to, out Vector3 spot)
    {
        Vector3 way = to - npc.position;
        way.y = 0f;
        way.Normalize();
        float side = UnityEngine.Random.value < 0.5f ? 1f : -1f;
        int y = Mathf.FloorToInt(npc.position.y + 0.5f);
        for (int i = 0; i < 2; i++, side = -side)
        {
            spot = npc.position + new Vector3(way.z, 0f, -way.x) * (3f * side) - way;
            int height = Npcs.StandingHeight(npc.world, Mathf.FloorToInt(spot.x), Mathf.FloorToInt(spot.z), y - 1, y + 1);
            if (height > 0)
            {
                spot.y = height;
                return true;
            }
        }

        spot = default;
        return false;
    }
}

/// <summary>
/// Gunners go after a target they can't shoot: out of sight or out of range, they run toward
/// it until EAICgShoot has a clear shot again. Vanilla's approach task is made for melee and
/// counts anyone within the gun's range as already reached, so gunners stood waiting behind
/// walls.
///
/// A target within a few meters that the NPC can see is close enough: it holds there, facing
/// it, rather than run into it. Playtest logs showed the clear-shot check failing now and then
/// up close, and the chase that followed ran NPCs right into their target. A hold that goes on
/// with no shot means something sight passes and bullets don't, such as bulletproof glass, is
/// in the way, so after a few seconds the NPC goes around for a while instead.
/// </summary>
[Preserve]
public class EAICgChase : EAIBase
{
    private const float StandOff = 5f;
    private const float MaxHold = 3f;
    private const float GoAround = 6f;

    private EntityAlive target;
    private int repathTicks;
    private float nextAsk;
    private bool holding;
    private float holdUntil;
    private float noHoldUntil;
    private float asideUntil;

    public override void Init(EntityAlive _theEntity)
    {
        base.Init(_theEntity);
        MutexBits = 3;
        executeDelay = 0.2f;
    }

    public override bool CanExecute()
    {
        target = theEntity.GetAttackTarget();
        return !Npcs.Gone(target) && target.IsAlive() && theEntity.inventory.holdingItemData.actionData[0] is ItemActionRanged.ItemActionDataRanged;
    }

    // A target that left the world still counts as alive, and its sight check throws.
    public override bool Continue() => target == theEntity.GetAttackTarget() && !Npcs.Gone(target) && target.IsAlive();

    public override void Start()
    {
        repathTicks = 0;
        holding = false;
        noHoldUntil = 0f;
        asideUntil = 0f;
        theEntity.moveHelper.ClearBlocked();
        NpcDebug.Log(theEntity, $"chases {NpcDebug.Name(target)} {NpcDebug.Distance(theEntity, target)} away");
    }

    // A fresh path every 1.5 seconds as the target moves, sooner if the last one ran out, with a
    // pathing area asked for on the way, for a target away from players (see NpcPaths).
    public override void Update()
    {
        if (Time.time >= noHoldUntil && CloseAndSeen())
        {
            if (!holding)
            {
                holding = true;
                holdUntil = Time.time + MaxHold;
                GamePath.PathFinderThread.Instance.RemovePathsFor(theEntity.entityId);
                theEntity.navigator.clearPath();
                theEntity.moveHelper.Stop();
            }

            if (Time.time < holdUntil)
            {
                Vector3 at = target.getChestPosition();
                theEntity.SetLookPosition(at);
                theEntity.RotateTo(at.x, at.y, at.z, 30f, 0f);
                return;
            }

            NpcDebug.Log(theEntity, $"held {MaxHold:0} s with no shot at {NpcDebug.Name(target)}: going around");
            noHoldUntil = Time.time + GoAround;
        }

        if (holding)
        {
            // Off again: path at once.
            holding = false;
            repathTicks = 0;
        }

        if (Time.time < asideUntil)
        {
            return;
        }

        if (theEntity.moveHelper.BlockedTime > NpcPaths.BlockedSeconds)
        {
            theEntity.moveHelper.ClearBlocked();
            if (NpcPaths.Aside(theEntity, target.position, out Vector3 aside))
            {
                asideUntil = Time.time + NpcPaths.AsideSeconds;
                repathTicks = 0;
                theEntity.FindPath(aside, theEntity.GetMoveSpeedAggro(), false, this);
                return;
            }
        }

        if (theEntity.navigator.noPathAndNotPlanningOne())
        {
            repathTicks = Mathf.Min(repathTicks, 5);
        }

        if (Time.time >= nextAsk)
        {
            nextAsk = Time.time + NpcPaths.AskEvery;
            NpcPaths.Ask(theEntity, target.position);
        }

        if (--repathTicks <= 0)
        {
            repathTicks = 30;
            theEntity.FindPath(NpcPaths.Aim(theEntity, target.position), theEntity.GetMoveSpeedAggro(), false, this);
        }
    }

    public override void Reset()
    {
        theEntity.moveHelper.Stop();
        theEntity.SetLookPosition(Vector3.zero);
    }

    // Within a few meters on about the same floor, and in view. The AI's sight cache can call a
    // target right beside the NPC unseen, so a clear eye-to-eye line counts too.
    private bool CloseAndSeen()
    {
        Vector3 to = target.position - theEntity.position;
        return to.x * to.x + to.z * to.z <= StandOff * StandOff && Mathf.Abs(to.y) < 2f
            && (theEntity.CanSee(target) || ((EntityCgNpc)theEntity).Sight.EyeToEye(target));
    }
}

/// <summary>
/// Moves the NPC around its post (<see cref="EntityCgNpc.Post"/>) when it has nothing to fight:
/// guards walk between spots in their base and stop to look around; raiders run to their
/// post; hunters walk toward theirs in short, wandering legs, like a search. NPCs only run
/// when rushing or chasing a target. Vanilla's wander only runs with a player right next to
/// the NPC, which left guards standing still.
/// </summary>
[Preserve]
public class EAICgPatrol : EAIBase
{
    // Close enough to the spot to count as there: a path ends near the spot, not on it.
    private const float ArriveRange = 2f;
    // Farther than this the spot may be past the area asked for, so the path may end short of it.
    private const float Far = 20f;
    private const float RepathEvery = 3f;
    // A fresh path gets this long before running out counts: the area asked for may still be building.
    private const float PathGrace = 2f;
    private const int MaxRetries = 3;
    // Posts this small are one spot to keep to (a quartermaster's desk, a scientist's bench), not
    // a base to walk about in.
    private const float KeepToFloorRadius = 2f;

    private Vector3 destination;
    private float limit;
    private bool returning;
    // Seconds since the walk started, on the game clock: AI far from players updates less often
    // but still walks in real time.
    private float time;
    private float startedAt;
    private float restUntil;
    private float speed;
    private float pathAt;
    private Vector3 pathFrom;
    private float nextAsk;
    private int retries;
    private float asideUntil;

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

        // Away from the post: head back to it. At the post: walk to a spot around it. Both on the
        // ground (see Ground).
        Vector3 offset = npc.Post - npc.position;
        returning = offset.x * offset.x + offset.z * offset.z > npc.PostRadius * npc.PostRadius;
        if (returning && npc.Search)
        {
            // Searching: a walk of 15 to 25 m roughly toward the post, up to 35 degrees off.
            offset.y = 0f;
            Vector3 leg = Quaternion.Euler(0f, UnityEngine.Random.Range(-35f, 35f), 0f) * offset.normalized * Mathf.Min(UnityEngine.Random.Range(15f, 25f), offset.magnitude);
            return Ground(npc.position.x + leg.x, npc.position.z + leg.z, npc.position.y, out destination);
        }

        // Heading back aims near the post rather than at it: a base's middle may be a pit. No
        // floor at the spot picked: try another next time.
        Vector2 spot = UnityEngine.Random.insideUnitCircle * npc.PostRadius * (returning ? 0.3f : 1f);
        if (npc.PostRadius <= KeepToFloorRadius)
        {
            // A desk or a lab bench: step about on the post's own floor only. Ground would stand
            // them on the counter or bench beside it (its top is the first floor up from the
            // ground), and a quartermaster up on his counter steps down on the customers' side.
            // Nor into a counter's, a stove's or a crate's own cell: the game's face test lets them by,
            // and a cook sent into the counter beside his stove climbed onto it and couldn't get down.
            int y = Mathf.FloorToInt(npc.Post.y + 0.5f);
            destination = new Vector3(npc.Post.x + spot.x, y, npc.Post.z + spot.y);
            Vector3i cell = new Vector3i(Mathf.FloorToInt(destination.x), y, Mathf.FloorToInt(destination.z));
            return Npcs.StandingHeight(theEntity.world, cell.x, cell.z, y, y) == y && Npcs.Clear(theEntity.world, cell) && Npcs.Clear(theEntity.world, cell + Vector3i.up);
        }

        return Ground(npc.Post.x + spot.x, npc.Post.z + spot.y, npc.Post.y, out destination);
    }

    public override void Start()
    {
        time = 0f;
        startedAt = Time.time;
        retries = 0;
        asideUntil = 0f;
        // Stopping doesn't clear being blocked: left over from the last walk, it would end this one at once.
        theEntity.moveHelper.ClearBlocked();
        bool run = returning && ((EntityCgNpc)theEntity).Rush;
        speed = run ? theEntity.GetMoveSpeedAggro() : theEntity.GetMoveSpeed();
        // Walking covers about 2.4 m a second, less on a winding path: a walk across a big base
        // needs more than 30 seconds.
        limit = Mathf.Max(30f, Mathf.Sqrt(Left()) * 0.8f);
        Path();
        NpcDebug.Log(theEntity, $"{(run ? "runs" : "walks")} {Vector3.Distance(theEntity.position, destination):0} m to {destination.x:0} {destination.y:0} {destination.z:0}{(returning ? " (back to its post)" : "")}, move speed {speed:0.00}");
    }

    public override bool Continue()
    {
        return Idle() && time < limit && theEntity.moveHelper.BlockedTime <= 1f && !OutOfPath();
    }

    // The spot may be outside every pathing grid (see NpcPaths): keep an area asked for on the
    // way, path again every few seconds while the spot is beyond it, and again shortly after a
    // path runs out short of the spot.
    public override void Update()
    {
        time = Time.time - startedAt;
        if (Time.time >= nextAsk)
        {
            nextAsk = Time.time + NpcPaths.AskEvery;
            NpcPaths.Ask(theEntity, destination);
        }

        // Heading back, or rushing in, it doesn't stand there or try the same way again: it steps
        // aside and goes on. A stroll just ends (Continue).
        if (asideUntil > 0f)
        {
            if (Time.time < asideUntil)
            {
                return;
            }

            asideUntil = 0f;
            Path();
        }
        else if (returning && theEntity.moveHelper.BlockedTime > NpcPaths.BlockedSeconds && NpcPaths.Aside(theEntity, destination, out Vector3 aside))
        {
            theEntity.moveHelper.ClearBlocked();
            asideUntil = Time.time + NpcPaths.AsideSeconds;
            theEntity.FindPath(aside, speed, false, this);
            return;
        }

        bool noPath = theEntity.navigator.noPathAndNotPlanningOne();
        if (noPath && time - pathAt >= PathGrace && !There() && retries < MaxRetries)
        {
            // Out of path at a grid's edge after some way: path on. Out of path where the last
            // one started: that's a try.
            retries = (theEntity.position - pathFrom).sqrMagnitude > 2f * 2f ? 0 : retries + 1;
            Path();
        }
        else if (!noPath && time - pathAt >= RepathEvery && Left() > Far * Far && !GamePath.PathFinderThread.Instance.IsCalculatingPath(theEntity.entityId))
        {
            Path();
        }
    }

    public override void Reset()
    {
        string why = !Idle() ? "interrupted" : time >= limit ? "took too long" : theEntity.moveHelper.BlockedTime > 1f ? "blocked" : There() ? "arrived" : "no path";
        NpcDebug.Log(theEntity, $"stops walking after {time:0.0}s, {Vector3.Distance(theEntity.position, destination):0} m short: {why}");
        // Also drop a path still being worked out: it would otherwise arrive mid-fight and walk
        // the NPC off.
        GamePath.PathFinderThread.Instance.RemovePathsFor(theEntity.entityId);
        theEntity.moveHelper.Stop();
        // A short pause after heading back or rushing (also so an unreachable post doesn't ask for
        // a path every half second), a longer look around after a stroll.
        bool hurry = returning || ((EntityCgNpc)theEntity).Rush;
        restUntil = Time.time + (hurry ? UnityEngine.Random.Range(1f, 3f) : UnityEngine.Random.Range(4f, 12f));
    }

    private void Path()
    {
        pathAt = time;
        pathFrom = theEntity.position;
        nextAsk = Time.time + NpcPaths.AskEvery;
        NpcPaths.Ask(theEntity, destination);
        theEntity.FindPath(NpcPaths.Aim(theEntity, destination), speed, false, this);
    }

    // No path, and a fresh one either isn't needed or won't come.
    private bool OutOfPath() => theEntity.navigator.noPathAndNotPlanningOne() && time - pathAt >= PathGrace && (There() || retries >= MaxRetries);

    private float Left()
    {
        Vector3 to = destination - theEntity.position;
        return to.x * to.x + to.z * to.z;
    }

    // On the spot's floor too: not on a roof or walkway right above it, nor, for a desk or a bench,
    // on the counter beside it.
    private bool There() => Left() <= ArriveRange * ArriveRange
        && Mathf.Abs(destination.y - theEntity.position.y) < (((EntityCgNpc)theEntity).PostRadius <= KeepToFloorRadius ? 0.5f : 1.5f);

    private bool Idle()
    {
        return theEntity.GetAttackTarget() == null && !theEntity.sleepingOrWakingUp && theEntity.bodyDamage.CurrentStun == EnumEntityStunType.None;
    }

    // Where to stand at x, z: in a base, on its ground floor (not its roofs or a pit), or nowhere;
    // elsewhere, up from the terrain, else at the height given (or the chunk isn't loaded).
    private bool Ground(float x, float z, float fallbackY, out Vector3 destination)
    {
        int ix = Mathf.FloorToInt(x), iz = Mathf.FloorToInt(z);
        Vector3 spot = new Vector3(x, fallbackY, z);
        FactionBase b = FactionServer.Territory?.Bases.Find(o => o.InCompound(spot));
        int height = b != null
            ? Npcs.StandingHeight(theEntity.world, ix, iz, b.GroundY - 2, b.GroundY + 2)
            : Npcs.StandingHeight(theEntity.world, ix, iz);
        destination = new Vector3(x, height > 0 ? height : fallbackY, z);
        return height > 0 || b == null;
    }
}

/// <summary>
/// Sentries walk their base's catwalk from tower to tower (<see cref="EntityCgNpc.Round"/>). At
/// each tower they stop for 20 to 40 seconds and turn to look all around, then walk on. With a
/// target this gives way and EAICgShoot holds them where they stand to fight; afterwards they
/// carry on to the point they were heading for. A point they can't get to is skipped.
/// </summary>
[Preserve]
public class EAICgWatch : EAIBase
{
    // Close enough to a point to count as there: the path ends near it, not on it.
    private const float ArriveRange = 1.2f;
    private const float WalkSeconds = 30f;
    private const int MaxTries = 3;

    private bool watching;
    private float watchUntil;
    private float nextTurn;
    private float turnEvery;
    private float nextArea;
    private float walkTime;
    private int tries;

    public override void Init(EntityAlive _theEntity)
    {
        base.Init(_theEntity);
        MutexBits = 1;
        executeDelay = 0.5f;
    }

    private EntityCgNpc Npc => (EntityCgNpc)theEntity;

    public override bool CanExecute() => theEntity is EntityCgNpc npc && npc.Round != null && Idle();

    public override bool Continue() => Idle();

    public override void Start()
    {
        watching = false;
        tries = 0;
        Head();
    }

    public override void Update()
    {
        EntityCgNpc npc = Npc;
        float now = Time.time;
        if (watching)
        {
            // Four quarter turns spread over the stop, so the sentry looks all the way round.
            if (now >= nextTurn)
            {
                nextTurn = now + turnEvery;
                float yaw = theEntity.rotation.y + 90f + UnityEngine.Random.Range(-10f, 10f);
                theEntity.SeekYaw(yaw, 0f, 30f);
                Vector3 ahead = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                theEntity.SetLookPosition(theEntity.getHeadPosition() + ahead * 20f + Vector3.down * 2f);
            }

            if (now >= watchUntil)
            {
                watching = false;
                theEntity.SetLookPosition(Vector3.zero);
                Next();
            }

            return;
        }

        walkTime += 0.05f;
        Vector3 to = npc.Round[npc.RoundIndex].At - theEntity.position;
        // Paths only exist on grids the game keeps around players and where AI asks for one,
        // and an ask lasts 4 seconds: keep the way to the point covered while walking it.
        if (now >= nextArea)
        {
            nextArea = now + NpcPaths.AskEvery;
            NpcPaths.Ask(theEntity, npc.Round[npc.RoundIndex].At);
        }

        float flat = to.x * to.x + to.z * to.z;
        bool noPath = theEntity.navigator.noPathAndNotPlanningOne();
        // There, or the path ran out right beside a walk point. A tower stop needs the sentry on
        // its deck, not on the stairs below it.
        bool nearEnough = !npc.Round[npc.RoundIndex].Tower && noPath && flat <= 2.5f * 2.5f;
        if (Mathf.Abs(to.y) < 1.5f && (flat <= ArriveRange * ArriveRange || nearEnough))
        {
            Arrive();
        }
        // A new path gets two seconds before it's judged: being blocked lingers from the last one,
        // and the grid asked for in Head may still be building.
        else if (walkTime > WalkSeconds || (walkTime > 2f && (theEntity.moveHelper.BlockedTime > 2f || noPath)))
        {
            // Stuck or out of path: try again, then give up on that point.
            if (++tries >= MaxTries)
            {
                NpcDebug.Log(theEntity, $"can't reach round point {npc.RoundIndex} at {Where(npc.Round[npc.RoundIndex].At)}, {to.magnitude:0.0} m away: skips it");
                Next();
            }
            else
            {
                Head();
            }
        }
    }

    public override void Reset()
    {
        Halt();
        theEntity.SetLookPosition(Vector3.zero);
    }

    // Stops, and drops a path still being worked out, which would otherwise arrive later and
    // walk the sentry off mid-fight or mid-watch.
    private void Halt()
    {
        GamePath.PathFinderThread.Instance.RemovePathsFor(theEntity.entityId);
        theEntity.moveHelper.Stop();
    }

    // Walk to the point the sentry is heading for.
    private void Head()
    {
        EntityCgNpc npc = Npc;
        walkTime = 0f;
        RoundPoint point = npc.Round[npc.RoundIndex];
        NpcPaths.Ask(theEntity, point.At);
        nextArea = Time.time + NpcPaths.AskEvery;
        theEntity.FindPath(point.At, theEntity.GetMoveSpeed(), false, this);
        NpcDebug.Log(theEntity, $"walks to round point {npc.RoundIndex}/{npc.Round.Length}{(point.Tower ? " (tower)" : "")} at {Where(point.At)}, {Vector3.Distance(theEntity.position, point.At):0.0} m");
    }

    private void Arrive()
    {
        EntityCgNpc npc = Npc;
        Halt();
        if (npc.Round[npc.RoundIndex].Tower)
        {
            watching = true;
            float stop = UnityEngine.Random.Range(20f, 40f);
            watchUntil = Time.time + stop;
            turnEvery = stop / 4f;
            nextTurn = 0f;
            NpcDebug.Log(theEntity, $"keeps watch at round point {npc.RoundIndex} for {watchUntil - Time.time:0} s");
            return;
        }

        Next();
    }

    private void Next()
    {
        EntityCgNpc npc = Npc;
        npc.RoundIndex = (npc.RoundIndex + 1) % npc.Round.Length;
        tries = 0;
        Head();
    }

    private bool Idle()
    {
        return theEntity.GetAttackTarget() == null && !theEntity.sleepingOrWakingUp && theEntity.bodyDamage.CurrentStun == EnumEntityStunType.None;
    }

    private static string Where(Vector3 p) => $"{p.x:0.0} {p.y:0} {p.z:0.0}";
}
