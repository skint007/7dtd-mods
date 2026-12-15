using ContestedGround;
using UnityEngine;
using UnityEngine.Scripting;

/// <summary>
/// A hurt NPC bandages itself once it's out of a fight: below <see cref="Settings.NpcBandageBelow"/>
/// of its health, with no target and nothing hurting it for <see cref="Settings.NpcBandageQuiet"/>
/// seconds, it stops, takes a bandage in hand, and gets <see cref="Settings.NpcBandageHeal"/> of its
/// health back when it's done. Each NPC carries <see cref="Settings.NpcBandages"/> and gets no more,
/// so hit and run still wears guards down. Prisoners and quartermasters don't bandage.
///
/// Runs on the server. Remote clients see it through vanilla's own sync, the same way they see a
/// player use one: the bandage goes in the hand slot (NetPackageHoldingItem), the use animation is
/// the player body's UseItem trigger (the avatar sends its parameters), the sound is broadcast, and health
/// goes out as a stat change. A hit, a target or a revenge target stops it before the end, and the
/// bandage isn't used up.
///
/// Each NPC has its own copy of this task, so the bandage count lives here. NPCs are never saved
/// (NpcSpawner), so it doesn't need to be.
///
/// In entityclasses.xml it comes ahead of CgPatrol and CgWatch, which share its mutex bit: a task
/// only cuts in on tasks listed after it, and sentries never stop watching otherwise. It comes after
/// the fighting tasks, so the game doesn't ask it anything while those run: the fight's end is
/// taken from <see cref="StillFighting"/> instead.
/// </summary>
[Preserve]
public class EAICgBandage : EAIBase
{
    private const string Item = "medicalBandage";
    private const string Sound = "player_bandage";
    // The bandage's Delay is 2.5 s. The use animation starts after a moment in hand, so clients get
    // the hand change before the animation, and the heal lands as it ends.
    private const float UseAt = 0.5f;
    private const float Seconds = 3.2f;

    private int left = -1;
    private int lastHealth = -1;
    private float quietSince;
    private float startedAt;
    private bool used;
    private bool healed;
    private int startHealth;
    // The hand slot the bandage went into, or -1 if the NPC is bandaging without one in hand.
    private int slot = -1;

    /// <summary>
    /// CgFactionTarget sets the attack target again on every tick it keeps one, so the fight is
    /// over when this stops being called. Hits that start a fight count too: the target task turns
    /// on whoever made them.
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.SetAttackTarget))]
    private static class StillFighting
    {
        private static void Postfix(EntityAlive __instance, EntityAlive _attackTarget)
        {
            if (_attackTarget != null && __instance is EntityCgNpc && !__instance.isEntityRemote)
            {
                EAICgBandage task = __instance.aiManager?.tasks?.GetTask<EAICgBandage>();
                if (task != null)
                {
                    task.quietSince = Time.time;
                }
            }
        }
    }

    public override void Init(EntityAlive _theEntity)
    {
        base.Init(_theEntity);
        MutexBits = 1;
        executeDelay = 0.5f;
        quietSince = Time.time;
    }

    public override bool CanExecute()
    {
        if (!(theEntity is EntityCgNpc npc) || theEntity.isEntityRemote || npc.Role == NpcRole.Captive || npc.Role == NpcRole.Quartermaster)
        {
            return false;
        }

        if (left < 0)
        {
            left = Settings.NpcBandages;
        }

        float now = Time.time;
        int health = theEntity.Health;
        if (health < lastHealth || InFight())
        {
            quietSince = now;
        }

        lastHealth = health;
        // Not mid-jump: stopping then keeps the forward move (EntityMoveHelper.StopMove), and it
        // would walk on through the bandage.
        // Npc.Reloading isn't checked: it only happens with a target, and it stays set when the
        // target dies mid-reload (CgShoot clears it only while shooting).
        return left > 0 && theEntity.IsAlive() && !theEntity.Jumping && Calm()
            && health < theEntity.GetMaxHealth() * Settings.NpcBandageBelow
            && now - quietSince >= Settings.NpcBandageQuiet;
    }

    public override bool Continue()
    {
        if (theEntity.Health < lastHealth || InFight())
        {
            quietSince = Time.time;
            return false;
        }

        return !healed && theEntity.IsAlive() && Calm();
    }

    public override void Start()
    {
        startedAt = Time.time;
        used = false;
        healed = false;
        startHealth = theEntity.Health;
        Halt();
        TakeBandage();
        NpcDebug.Log(theEntity, $"starts to bandage itself at {startHealth}/{theEntity.GetMaxHealth()} health, {Left()}{(slot < 0 ? " (none in hand)" : "")}");
    }

    public override void Update()
    {
        float time = Time.time - startedAt;
        if (!used && time >= UseAt)
        {
            used = true;
            // What a player's body does for a held item's primary action. The NPC controller's own
            // StartAnimationUse sets an ItemUse bool the player animator doesn't have; the clients'
            // animators pick the bandage's use animation from the hold type of what's in hand.
            AvatarController avatar = theEntity.emodel?.avatarController;
            if (avatar != null)
            {
                avatar.SetMeleeAttackSpeed(1f);
                avatar.UpdateInt(AvatarController.itemActionIndexHash, 0);
                avatar.TriggerEvent(AvatarController.useItemHash);
            }

            theEntity.PlayOneShot(Sound);
        }

        if (time >= Seconds)
        {
            int max = theEntity.GetMaxHealth();
            int heal = Mathf.Max(1, Mathf.RoundToInt(max * Settings.NpcBandageHeal));
            theEntity.Health = Mathf.Min(max, theEntity.Health + heal);
            lastHealth = theEntity.Health;
            left--;
            healed = true;
            NpcDebug.Log(theEntity, $"bandages itself: health {startHealth} -> {theEntity.Health} of {max}, {Left()}");
        }
    }

    public override void Reset()
    {
        if (!healed)
        {
            NpcDebug.Log(theEntity, $"stops bandaging after {Time.time - startedAt:0.0}s: {(InFight() ? "back in a fight" : !theEntity.IsAlive() ? "dead" : theEntity.Health < lastHealth ? "hurt" : "interrupted")}, bandage kept");
        }

        PutBandageAway();
    }

    // Hold still: a path still being worked out would otherwise walk it off mid-bandage.
    public override bool IsPathUsageBlocked(GamePath.PathEntity _path) => true;

    private void Halt()
    {
        GamePath.PathFinderThread.Instance.RemovePathsFor(theEntity.entityId);
        theEntity.moveHelper?.Stop();
    }

    // The bandage goes in the selected hand slot, which NPCs leave empty (their weapon is the bare
    // hand item), and the server sends the change to every client, as it would for a player.
    private void TakeBandage()
    {
        slot = -1;
        ItemValue bandage = ItemClass.GetItem(Item);
        int idx = theEntity.inventory.holdingItemIdx;
        if (bandage == null || bandage.IsEmpty() || !theEntity.inventory.GetItem(idx).IsEmpty())
        {
            return;
        }

        theEntity.inventory.SetItem(idx, new ItemStack(bandage, 1));
        theEntity.ForceHoldingWeaponUpdate();
        slot = idx;
    }

    // Back to the weapon: emptying the slot leaves the bare hand item in hand again.
    private void PutBandageAway()
    {
        if (slot < 0)
        {
            return;
        }

        ItemStack held = theEntity.inventory.GetItem(slot);
        if (!held.IsEmpty() && held.itemValue.ItemClass?.Name == Item)
        {
            theEntity.inventory.SetItem(slot, ItemStack.Empty);
            theEntity.ForceHoldingWeaponUpdate();
        }

        slot = -1;
    }

    private string Left() => left == 1 ? "1 bandage left" : $"{left} bandages left";

    private bool InFight() => theEntity.GetAttackTarget() != null || theEntity.GetRevengeTarget() != null;

    private bool Calm() => !theEntity.sleepingOrWakingUp && theEntity.bodyDamage.CurrentStun == EnumEntityStunType.None;
}
