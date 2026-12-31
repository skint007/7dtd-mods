using System.Collections.Generic;
using System.IO;
using System.Linq;
using GamePath;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// Downed instead of killed (DESIGN.md, Story). A killing blow that isn't a headshot leaves a
    /// player or faction NPC down at 1 health instead: they can't fight, zombies and NPCs leave
    /// them be, and they bleed out on a timer unless someone picks them up. Any hit from someone
    /// while down kills, and a headshot still counts as one.
    ///
    /// The rule sits in one patch on <see cref="EntityAlive.ProcessDamageResponseLocal"/>, which
    /// every hit goes through on every machine that applies it: the server for NPCs, the player's
    /// own game for its player, and each client's copy of an entity it sees hit. Each machine
    /// turns the same killing blow into a downing one, so no copy shows a death the server
    /// didn't have.
    ///
    /// The server decides who is down, who picks them up, and who bleeds out. It keeps a downed
    /// player's timer and tells their game when they're up again or have bled out; that game
    /// applies it, since vanilla leaves a player's health to their own game. A player's game
    /// says when it took a downing blow the server didn't see (falls, bleeding, health it had
    /// lower than the server's copy), and the server takes that on trust like vanilla does.
    /// </summary>
    internal static class Downed
    {
        // Gears world settings (Combat), with the defaults that apply without Gears.
        internal static float PlayerBleedOut = 60f;
        internal static float NpcBleedOut = 30f;
        internal static float PickUpSeconds = 5f;
        internal static float SelfReviveSeconds = 10f;

        /// <summary>NPCs only pick someone up with no enemy of theirs this close to them.</summary>
        internal const float SafeRange = 15f;
        /// <summary>How close a helper has to be, and how far they may drift while helping.</summary>
        internal const float Reach = 2.5f;
        private const float ReachSlack = 1f;
        /// <summary>Health someone picked up gets back, as a share of their most.</summary>
        internal const float RevivedHealth = 0.25f;
        /// <summary>How far NPCs look for someone of theirs to pick up.</summary>
        internal const float LookRange = 30f;
        private const float SnapshotEvery = 2f;
        // Blows in the first moments down don't finish anyone (FinishCounts).
        private const float FinishGrace = 1.5f;

        internal const string BuffName = "cgBuffDowned";
        internal const string LeftCVar = ".cgDownedLeft";
        /// <summary>Set by the first aid kit's use while downed (Config/items.xml).</summary>
        internal const string FirstAidCVar = ".cgFirstAid";
        internal const string FirstAidKit = "medicalFirstAidKit";

        internal static void Set(float playerBleedOut, float npcBleedOut, float pickUp, float selfRevive)
        {
            PlayerBleedOut = Mathf.Clamp(playerBleedOut, 10f, 300f);
            NpcBleedOut = Mathf.Clamp(npcBleedOut, 5f, 300f);
            PickUpSeconds = Mathf.Clamp(pickUp, 1f, 30f);
            SelfReviveSeconds = Mathf.Clamp(selfRevive, 1f, 60f);
        }

        private sealed class State
        {
            internal int Downer;
            internal float Since;
            internal float Until;
            internal float SelfReviveAt;
            internal bool IsPlayer;
        }

        private sealed class Help
        {
            internal int Target;
            internal float DoneAt;
        }

        // Server: NPCs picked up just now, with when they're on their feet (DownedPose).
        private static readonly Dictionary<int, float> gettingUp = new Dictionary<int, float>();
        // Every machine: the helpers clients were last told of.
        private static readonly HashSet<int> helpers = new HashSet<int>();
        // Server: who is down, who is picking up whom (keyed by helper), who downed whom (kept
        // until the death it pays for), and players who logged off while down.
        private static readonly Dictionary<int, State> down = new Dictionary<int, State>();
        private static readonly Dictionary<int, Help> helping = new Dictionary<int, Help>();
        private static readonly Dictionary<int, int> credit = new Dictionary<int, int>();
        // Player id to seconds they had left when they logged off while down.
        private static readonly Dictionary<int, float> leftDowned = new Dictionary<int, float>();
        // And seconds left on a first aid kit they'd already used, if any.
        private static readonly Dictionary<int, float> leftReviving = new Dictionary<int, float>();
        // Players told they bled out whose death the server hasn't seen yet.
        private static readonly HashSet<int> owedDeath = new HashSet<int>();
        private static float nextSnapshot;
        private static bool lastSnapshotEmpty = true;

        // Clients (not the host): who the server says is down, with when they bleed out on this
        // machine's clock, and whether the local player has the downed effects on.
        private static readonly Dictionary<int, float> heard = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> heardSince = new Dictionary<int, float>();
        private static bool localDown;
        private static bool canClimbBefore = true;
        private static int helpingId = -1;
        private static float nextHelpSend;
        private static int promptedFor = -1;

        private static readonly List<Entity> nearby = new List<Entity>();

        private static bool IsServer => SingletonMonoBehaviour<ConnectionManager>.Instance?.IsServer == true;

        /// <summary>Players and faction NPCs go down. Zombies, animals and vanilla NPCs just die.</summary>
        internal static bool Applies(EntityAlive entity) => entity is EntityPlayer || (entity is EntityCgNpc && !(entity is EntityCgTurned));

        /// <summary>
        /// Whether a killing blow downs instead of killing: while the dead rise. The cure turns
        /// both off (<see cref="Turning.Enabled"/>).
        /// </summary>
        internal static bool Enabled => Turning.Enabled;

        internal static bool IsHeadshot(DamageResponse response) => (response.HitBodyPart & EnumBodyPartHit.Head) != EnumBodyPartHit.None;

        /// <summary>Whether an entity is down, as far as this machine knows.</summary>
        internal static bool IsDowned(int entityId)
        {
            if (IsServer)
            {
                return down.ContainsKey(entityId);
            }

            return heard.ContainsKey(entityId) || (localDown && entityId == GameManager.Instance.World?.GetPrimaryPlayerId());
        }

        /// <summary>Server: an NPC picked up a moment ago is still getting to its feet, so it does nothing else.</summary>
        internal static bool IsGettingUp(int entityId)
        {
            if (!gettingUp.TryGetValue(entityId, out float until))
            {
                return false;
            }

            if (Time.time < until)
            {
                return true;
            }

            gettingUp.Remove(entityId);
            return false;
        }

        internal static bool IsDowned(Entity entity) => entity != null && IsDowned(entity.entityId);

        /// <summary>Seconds until an entity bleeds out, as far as this machine knows.</summary>
        internal static float SecondsLeft(int entityId)
        {
            float until = IsServer
                ? (down.TryGetValue(entityId, out State state) ? state.Until : 0f)
                : (heard.TryGetValue(entityId, out float heardUntil) ? heardUntil : 0f);
            return Mathf.Max(0f, until - Time.time);
        }

        internal static void Clear()
        {
            down.Clear();
            helping.Clear();
            credit.Clear();
            leftDowned.Clear();
            leftReviving.Clear();
            owedDeath.Clear();
            heard.Clear();
            heardSince.Clear();
            gettingUp.Clear();
            helpers.Clear();
            PlayerHands.Clear();
            EAICgRevive.OnTheWay.Clear();
            localDown = false;
            helpingId = -1;
            promptedFor = -1;
            lastSnapshotEmpty = true;
        }

        // ---- The rule, on every machine ----

        /// <summary>
        /// Before a hit is applied: a killing blow that isn't a headshot leaves the target on 1
        /// health and says so (true). On someone already down, a hit from anyone kills and
        /// everything else (bleeding, falls, hunger) does nothing.
        /// </summary>
        private static bool Downs(EntityAlive entity, ref DamageResponse response)
        {
            if (!Applies(entity) || entity.IsDead() || response.Source == null)
            {
                return false;
            }

            // A player's own game that took a downing blow the server hasn't heard of yet: the
            // server treats them as up, so a headshot kills them there and must here too.
            if (entity is EntityPlayerLocal && localDown && !IsServer && !heard.ContainsKey(entity.entityId)
                && IsHeadshot(response) && (response.Fatal || response.Strength >= entity.Health)
                && response.Source.damageType != EnumDamageTypes.Suicide)
            {
                response.Fatal = true;
                return false;
            }

            if (IsDowned(entity.entityId))
            {
                if (Finishes(entity, response) && FinishCounts(entity, response))
                {
                    response.Fatal = true;
                    if (IsServer && entity is EntityPlayer player && response.Source.damageType != EnumDamageTypes.Suicide)
                    {
                        Debug.Log($"[ContestedGround] {NameOf(player)} is finished off by {NpcDebug.Name(entity.world.GetEntity(response.Source.getEntityId()))}{(IsHeadshot(response) ? " (headshot)" : "")}");
                        Forget(player.entityId, player);
                        if (!IsHeadshot(response))
                        {
                            Turning.OnPlayerDied(player);
                        }

                        if (player.isEntityRemote)
                        {
                            // Their game leaves finishing them to the server: tell it.
                            owedDeath.Add(player.entityId);
                            SendEnd(player, DownedEnd.BledOut, response.Source.getEntityId());
                        }
                    }
                }
                else
                {
                    response.Strength = 0;
                    response.Fatal = false;
                    response.Stun = EnumEntityStunType.None;
                    response.PainHit = false;
                    // Thirst and the like take health straight off the stat, and vanilla kills
                    // anyone it finds at 0 here: keep them at 1 until the bleed-out says otherwise.
                    if (entity.Health < 1)
                    {
                        entity.Health = 1;
                    }
                }

                return false;
            }

            if (!Enabled || response.Source.damageType == EnumDamageTypes.Suicide || IsHeadshot(response)
                || !(response.Fatal || response.Strength >= entity.Health) || HeadshotOnlyIgnores(entity, response))
            {
                return false;
            }

            response.Fatal = false;
            response.Strength = Mathf.Max(0, entity.Health - 1);
            response.Stun = EnumEntityStunType.None;
            response.Dismember = false;
            // Health already at 0 (thirst takes it straight off the stat): vanilla would kill
            // them for that alone before this blow even counts.
            if (entity.Health < 1)
            {
                entity.Health = 1;
            }

            return true;
        }

        // A blow that lands in the first moments down was most likely already on its way, like a
        // zombie's next swing or the rest of a burst: it doesn't finish them. The server decides
        // for players, whose own game waits to hear it (DownedEnd). Clients go by when they heard.
        private static bool FinishCounts(EntityAlive entity, DamageResponse response)
        {
            // Once the cure is out a body shot just kills, including on someone already down.
            if (response.Source.damageType == EnumDamageTypes.Suicide || !Enabled)
            {
                return true;
            }

            if (IsServer)
            {
                return down.TryGetValue(entity.entityId, out State state) && Time.time - state.Since >= FinishGrace;
            }

            if (entity is EntityPlayerLocal)
            {
                return false;
            }

            return heardSince.TryGetValue(entity.entityId, out float since) && Time.time - since >= FinishGrace;
        }

        // Vanilla's Headshots Only and Headshot Finisher settings (and the perk effect) stop a body
        // hit from killing an enemy after this runs: such a hit doesn't down anyone either
        // (EntityAlive.ProcessDamageResponseLocal).
        private static bool HeadshotOnlyIgnores(EntityAlive entity, DamageResponse response)
        {
            if (entity is EntityPlayer || !entity.EntityClass.bIsEnemyEntity || entity.HasAnyTags(EntityAlive.noheadTag) || IsHeadshot(response))
            {
                return false;
            }

            EntityAlive attacker = entity.world.GetEntity(response.Source.getEntityId()) as EntityAlive;
            // Headshot Finisher keeps them standing at 1 health instead, until a headshot.
            return ((EntityAlive.IsHeadshotOnly || EntityAlive.IsHeadshotFinisher) && attacker is EntityPlayer)
                || EffectManager.GetValue(PassiveEffects.HeadShotOnly, null, 0f, attacker) > 0f;
        }

        // A blow from someone, or the bleed-out itself. Not a buff's damage over time.
        private static bool Finishes(EntityAlive entity, DamageResponse response)
        {
            if (response.Source.damageType == EnumDamageTypes.Suicide)
            {
                return true;
            }

            int from = response.Source.getEntityId();
            // Players and NPCs only: zombies and animals leave the downed be, and one that
            // still lands a blow (a vulture picks players without asking the AI) doesn't count.
            Entity attacker = entity.world.GetEntity(from);
            return response.Source.BuffClass == null && from != -1 && from != entity.entityId && (attacker is EntityPlayer || (attacker is EntityCgNpc && !(attacker is EntityCgTurned)));
        }

        [HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.ProcessDamageResponseLocal))]
        private static class DamagePatch
        {
            private static void Prefix(EntityAlive __instance, ref DamageResponse _dmResponse, out bool __state)
            {
                __state = Downs(__instance, ref _dmResponse);
            }

            private static void Postfix(EntityAlive __instance, DamageResponse _dmResponse, bool __state)
            {
                if (__state)
                {
                    if (__instance.Health < 1)
                    {
                        __instance.Health = 1;
                    }

                    OnDowningHit(__instance, _dmResponse.Source.getEntityId());
                }
                else if (!__instance.IsDead() && __instance.Health < 1 && IsDowned(__instance.entityId))
                {
                    __instance.Health = 1;
                }
            }
        }

        private static void OnDowningHit(EntityAlive entity, int from)
        {
            if (IsServer)
            {
                Enter(entity, from);
            }
            else if (entity is EntityPlayerLocal player)
            {
                LocalEnter(player);
                Send(DownedRequest.Down, from);
            }
            else
            {
                // Until the server's list comes: a second blow from here finishes them.
                heard[entity.entityId] = Time.time + NpcBleedOut;
                heardSince[entity.entityId] = Time.time;
            }
        }

        // ---- Server ----

        private static void Enter(EntityAlive entity, int downer)
        {
            int id = entity.entityId;
            if (down.ContainsKey(id) || !entity.IsAlive())
            {
                return;
            }

            bool isPlayer = entity is EntityPlayer;
            down[id] = new State
            {
                Downer = downer,
                Since = Time.time,
                Until = Time.time + (isPlayer ? PlayerBleedOut : NpcBleedOut),
                IsPlayer = isPlayer,
            };
            credit[id] = downer;
            helping.Remove(id);

            // Out of the fight: nothing picks them as a target (IgnoredPatch), and whatever had
            // them drops them.
            DropAsTarget(entity);
            if (entity is EntityCgNpc npc)
            {
                npc.SetAttackTarget(null, 0);
                npc.SetRevengeTarget(null);
                PathFinderThread.Instance?.RemovePathsFor(id);
                npc.moveHelper?.Stop();
                npc.Crouching = false;
                npc.Reloading = false;
            }

            if (entity is EntityPlayerLocal local)
            {
                LocalEnter(local);
            }

            DownedPose.Set(entity, true);
            // The NPC that put them down calls it, the way it would a kill.
            if (entity.world.GetEntity(downer) is EntityCgNpc caller && caller.Talks && caller.IsAlive() && !IsDowned(caller.entityId))
            {
                NpcVoices.Say(caller, "fight_got");
            }

            NpcDebug.Log(entity, $"is down ({NpcDebug.Name(entity.world.GetEntity(downer))}), bleeds out in {SecondsLeft(id):0} s");
            SendSnapshot();
        }

        private static void DropAsTarget(EntityAlive entity)
        {
            entity.world.GetEntitiesInBounds(typeof(EntityAlive), BoundsUtils.ExpandBounds(entity.boundingBox, 100f, 50f, 100f), nearby);
            foreach (Entity other in nearby)
            {
                if (other is EntityAlive alive && alive != entity)
                {
                    if (alive.GetAttackTarget() == entity)
                    {
                        alive.SetAttackTarget(null, 0);
                    }

                    if (alive.GetRevengeTarget() == entity)
                    {
                        alive.SetRevengeTarget(null);
                    }
                }
            }

            nearby.Clear();
        }

        /// <summary>Server, every frame: bleed-outs, self-revives, pick-ups, and the list for clients.</summary>
        internal static void Update()
        {
            World world = GameManager.Instance.World;
            if (world == null)
            {
                return;
            }

            float now = Time.time;
            if (down.Count > 0)
            {
                foreach (int id in down.Keys.ToList())
                {
                    if (!down.TryGetValue(id, out State state))
                    {
                        continue;
                    }

                    EntityAlive entity = world.GetEntity(id) as EntityAlive;
                    if (entity == null || Npcs.Gone(entity) || entity.IsDead())
                    {
                        // A player who logs off while down is still down when they come back.
                        if (state.IsPlayer && (entity == null || !entity.IsDead()))
                        {
                            leftDowned[id] = Mathf.Max(1f, state.Until - now);
                            if (state.SelfReviveAt > 0f)
                            {
                                leftReviving[id] = Mathf.Max(0f, state.SelfReviveAt - now);
                            }
                        }

                        if (entity == null || Npcs.Gone(entity))
                        {
                            credit.Remove(id);
                        }

                        Forget(id, entity);
                    }
                    else if (state.SelfReviveAt > 0f && now >= state.SelfReviveAt)
                    {
                        Revive(entity, entity);
                    }
                    else if (now >= state.Until)
                    {
                        BleedOut(entity, state);
                    }
                }
            }

            if (helping.Count > 0)
            {
                foreach (int helperId in helping.Keys.ToList())
                {
                    // A pick-up finished earlier in this loop takes the other helpers off too.
                    if (!helping.TryGetValue(helperId, out Help help))
                    {
                        continue;
                    }

                    EntityAlive helper = world.GetEntity(helperId) as EntityAlive;
                    EntityAlive target = world.GetEntity(help.Target) as EntityAlive;
                    if (!CanHelp(helper, target, Reach + ReachSlack))
                    {
                        helping.Remove(helperId);
                    }
                    else if (now >= help.DoneAt)
                    {
                        helping.Remove(helperId);
                        Revive(target, helper);
                    }
                }
            }

            // Clients play the bandaging of their own player from this list, so it goes out at once.
            if (!helpers.SetEquals(helping.Keys))
            {
                helpers.Clear();
                helpers.UnionWith(helping.Keys);
                SendSnapshot();
            }

            if (now >= nextSnapshot)
            {
                nextSnapshot = now + SnapshotEvery;
                if (down.Count > 0 || !lastSnapshotEmpty)
                {
                    SendSnapshot();
                }
            }
        }

        // Takes someone off the downed list, alive or not.
        private static void Forget(int id, EntityAlive entity)
        {
            if (!down.TryGetValue(id, out State state))
            {
                return;
            }

            down.Remove(id);
            foreach (int helperId in helping.Where(h => h.Value.Target == id).Select(h => h.Key).ToList())
            {
                helping.Remove(helperId);
            }

            if (entity != null && !Npcs.Gone(entity))
            {
                if (entity.IsAlive())
                {
                    DownedPose.Set(entity, false);
                }

                if (entity is EntityPlayerLocal local)
                {
                    LocalLeave(local);
                }
            }

            SendSnapshot();
        }

        private static void BleedOut(EntityAlive entity, State state)
        {
            Forget(entity.entityId, entity);
            NpcDebug.Log(entity, "bled out");
            if (entity is EntityPlayer player)
            {
                // Before the death: the body takes its look from the player as they were.
                Turning.OnPlayerDied(player);
                if (player is EntityPlayerLocal local)
                {
                    LocalBleedOut(local);
                }
                else
                {
                    // Until their game applies it: one that drops first gets it again on return.
                    owedDeath.Add(player.entityId);
                    SendEnd(player, DownedEnd.BledOut);
                }
            }
            else
            {
                // From whoever downed them, so the kill and its XP are theirs.
                Entity downer = state.Downer != -1 && state.Downer != entity.entityId ? entity.world.GetEntity(state.Downer) : null;
                DamageSource source = downer is EntityAlive
                    ? new DamageSourceEntity(EnumDamageSource.Internal, EnumDamageTypes.Suicide, downer.entityId)
                    : new DamageSource(EnumDamageSource.Internal, EnumDamageTypes.Suicide);
                entity.DamageEntity(source, 99999, false);
                if (entity.IsAlive())
                {
                    // Whoever downed them is a friend now (their faction changed sides): no
                    // friendly fire, so it has to be without them.
                    entity.DamageEntity(new DamageSource(EnumDamageSource.Internal, EnumDamageTypes.Suicide), 99999, false);
                }
                else if (downer is EntityPlayer downerPlayer && downerPlayer.isEntityRemote)
                {
                    // Vanilla sends a hit to everyone but whoever dealt it, whose game is taken to
                    // have shown it already. This one it never saw: tell it they died.
                    SingletonMonoBehaviour<ConnectionManager>.Instance.Clients.ForEntityId(downerPlayer.entityId)?.SendPackage(
                        NetPackageManager.GetPackage<NetPackageDamageEntity>().Setup(entity.entityId, DamageResponse.New(source, true)));
                }
            }
        }

        private static void Revive(EntityAlive entity, EntityAlive helper)
        {
            credit.Remove(entity.entityId);
            Forget(entity.entityId, entity);
            NpcDebug.Log(entity, $"picked up by {NpcDebug.Name(helper)}");
            if (entity is EntityPlayerLocal local)
            {
                LocalRevive(local);
            }
            else if (entity is EntityPlayer player)
            {
                SendEnd(player, DownedEnd.Revived);
            }
            else
            {
                entity.Health = Mathf.Max(entity.Health, Mathf.RoundToInt(entity.GetMaxHealth() * RevivedHealth));
                gettingUp[entity.entityId] = Time.time + DownedPose.GetUpTime;
            }

            if (helper is EntityPlayer helperPlayer && helper != entity)
            {
                Standing.Notify(helperPlayer, $"You picked up {NameOf(entity)}.");
            }

            if (entity is EntityPlayer downedPlayer)
            {
                Standing.Notify(downedPlayer, helper == entity ? "You patched yourself up." : $"{NameOf(helper)} picked you up.");
            }
        }

        /// <summary>
        /// Who a kill pays: whoever downed the one who died, if anyone did, whoever finished
        /// them off or nobody. Picking someone up and downing them again can't be farmed: only
        /// the death pays. A fall, bleeding or anything without someone behind it leaves the
        /// kill to whoever finished them.
        /// </summary>
        internal static EntityAlive CreditFor(EntityAlive killed, EntityAlive killer)
        {
            if (killed == null || !credit.TryGetValue(killed.entityId, out int downer))
            {
                return killer;
            }

            credit.Remove(killed.entityId);
            // Someone who downed them and has since left the world (logged off) can't be paid,
            // so the kill goes to whoever finished them rather than to nobody.
            EntityAlive downedBy = downer != -1 && downer != killed.entityId ? killed.world.GetEntity(downer) as EntityAlive : null;
            return downedBy ?? killer;
        }

        /// <summary>Whether <paramref name="helper"/> is close enough and willing to pick up <paramref name="target"/>.</summary>
        private static bool CanHelp(EntityAlive helper, EntityAlive target, float range)
        {
            return helper != null && target != null && helper != target && !Npcs.Gone(helper) && !Npcs.Gone(target)
                && helper.IsAlive() && !down.ContainsKey(helper.entityId) && target.IsAlive() && down.ContainsKey(target.entityId)
                && (helper.position - target.position).sqrMagnitude <= range * range && Helps(helper, target)
                && ClearLine(helper.world, helper.getHeadPosition(), target.position + Vector3.up * 0.5f);
        }

        // Nothing solid between a helper and who they pick up: no doing it through a wall or a
        // shut door.
        private static bool ClearLine(World world, Vector3 from, Vector3 to)
        {
            // The game's own colliders: a plate floor or a table is no wall, a shut door or
            // iron bars are. Anyone's body in the way doesn't count.
            Vector3 way = to - from;
            float distance = way.magnitude;
            if (distance < 0.5f)
            {
                return true;
            }

            // Blocks you can see through (bars, glass) stop it too.
            Ray ray = new Ray(from + way / distance * 0.4f, way);
            if (Voxel.Raycast(world, ray, distance - 0.4f, true, false) && !Voxel.voxelRayHitInfo.tag.StartsWith("E_"))
            {
                return false;
            }

            // A ray slips between iron bars: any cell on the way that blocks walking and stands
            // most of a block tall is a wall too. A plate floor or step is neither.
            int steps = Mathf.CeilToInt(distance / 0.25f);
            Vector3i last = new Vector3i(int.MinValue, 0, 0);
            for (int i = 1; i < steps; i++)
            {
                Vector3i cell = World.worldToBlockPos(from + way * ((float)i / steps));
                if (cell == last)
                {
                    continue;
                }

                last = cell;
                BlockValue block = world.GetBlock(cell);
                if (!block.isair && block.Block.IsMovementBlocked(world, cell, block, BlockFace.None))
                {
                    Bounds[] bounds = block.Block.shape.GetBounds(block);
                    if (bounds == null || bounds.Length == 0 || bounds[0].size.y >= 0.9f)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Who picks up whom. Any player picks up another player. A player picks up an NPC whose
        /// faction wouldn't shoot them on sight, or any neutral. An NPC picks up its own side and
        /// allies, and players in its faction, an allied one, or Friendly with it.
        /// </summary>
        internal static bool Helps(EntityAlive helper, EntityAlive target)
        {
            switch (helper)
            {
                case EntityPlayer player when target is EntityPlayer:
                    return true;
                case EntityPlayer player when target is EntityCgNpc npc:
                    return npc.Faction == null || !Standing.ShotOnSight(player, npc.Faction);
                case EntityCgNpc npc when target is EntityCgNpc other:
                    return npc.IsFriend(other);
                case EntityCgNpc npc when target is EntityPlayer player:
                    if (npc.Faction == null)
                    {
                        return false;
                    }

                    Faction member = Standing.MemberOf(player);
                    return member == npc.Faction || npc.Faction.IsAllyOf(member) || Standing.RankWith(player, npc.Faction) >= Rank.Friendly;
                default:
                    return false;
            }
        }

        /// <summary>Server: starts a pick-up, which takes <see cref="PickUpSeconds"/> while the helper stays close.</summary>
        internal static void StartHelp(EntityAlive helper, EntityAlive target)
        {
            if (helper == null || (helping.TryGetValue(helper.entityId, out Help current) && current.Target == target?.entityId))
            {
                return;
            }

            // A helper turning to someone else lets go of whoever they were picking up.
            helping.Remove(helper.entityId);

            if (!CanHelp(helper, target, Reach + ReachSlack))
            {
                if (helper is EntityPlayer player && target != null && down.ContainsKey(target.entityId) && !Helps(helper, target))
                {
                    Standing.Notify(player, $"{NameOf(target)} won't take your help.");
                }

                return;
            }

            helping[helper.entityId] = new Help { Target = target.entityId, DoneAt = Time.time + PickUpSeconds };
            if (helper is EntityPlayer helperPlayer)
            {
                Standing.Notify(helperPlayer, $"Picking up {NameOf(target)}...");
            }
        }

        internal static void StopHelp(int helperId) => helping.Remove(helperId);

        /// <summary>Server, for the test command: picks someone up at once.</summary>
        internal static void ForceRevive(EntityAlive entity)
        {
            if (entity != null && down.ContainsKey(entity.entityId))
            {
                Revive(entity, null);
            }
        }

        /// <summary>Server: one line per downed entity, for the test command.</summary>
        internal static string Report()
        {
            World world = GameManager.Instance.World;
            if (down.Count == 0)
            {
                return "Nobody is down.";
            }

            return string.Join("\n", down.Select(d =>
            {
                EntityAlive entity = world.GetEntity(d.Key) as EntityAlive;
                string help = string.Join(", ", helping.Where(h => h.Value.Target == d.Key).Select(h => $"{NpcDebug.Name(world.GetEntity(h.Key))} {Mathf.Max(0f, h.Value.DoneAt - Time.time):0.0}s"));
                return $"{NpcDebug.Name(entity)}: health {entity?.Health}, bleeds out in {SecondsLeft(d.Key):0.0}s, downed by {NpcDebug.Name(world.GetEntity(d.Value.Downer))}"
                    + (d.Value.SelfReviveAt > 0f ? $", patching up in {d.Value.SelfReviveAt - Time.time:0.0}s" : "")
                    + (help.Length > 0 ? $", picked up by {help}" : "")
                    + (EAICgRevive.OnTheWay.TryGetValue(d.Key, out int npc) ? $", {NpcDebug.Name(world.GetEntity(npc))} on the way" : "");
            }));
        }

        /// <summary>Whether this helper is picking someone up right now.</summary>
        internal static bool IsHelping(int helperId) => helping.ContainsKey(helperId);

        /// <summary>
        /// Server: the nearest downed one <paramref name="npc"/> would pick up, with no enemy of its
        /// own near them and nobody else already on the way. Null if there's none.
        /// </summary>
        internal static EntityAlive FindPatient(EntityCgNpc npc, float range, Dictionary<int, float> skip = null)
        {
            if (down.Count == 0)
            {
                return null;
            }

            EntityAlive best = null;
            float bestDistance = range * range;
            foreach (int id in down.Keys)
            {
                if (!(npc.world.GetEntity(id) is EntityAlive target) || Npcs.Gone(target) || !target.IsAlive())
                {
                    continue;
                }

                float distance = (target.position - npc.position).sqrMagnitude;
                if (distance < bestDistance && Helps(npc, target) && !EnemyNear(npc, target.position)
                    && !Claimed(target.entityId, npc.entityId) && !(skip != null && skip.TryGetValue(target.entityId, out float until) && Time.time < until))
                {
                    best = target;
                    bestDistance = distance;
                }
            }

            return best;
        }

        // Someone else is already picking them up, or an NPC is on the way to.
        private static bool Claimed(int targetId, int except)
        {
            if (helping.Any(h => h.Key != except && h.Value.Target == targetId))
            {
                return true;
            }

            // Only while that NPC is still up and about: one killed on the way never resets its task.
            return EAICgRevive.OnTheWay.TryGetValue(targetId, out int helper) && helper != except
                && GameManager.Instance.World.GetEntity(helper) is EntityAlive npc && !Npcs.Gone(npc) && npc.IsAlive() && !down.ContainsKey(helper);
        }

        /// <summary>Whether any enemy of <paramref name="npc"/> that's up and about is within <see cref="SafeRange"/> of a spot.</summary>
        internal static bool EnemyNear(EntityCgNpc npc, Vector3 spot)
        {
            World world = npc.world;
            world.GetEntitiesInBounds(typeof(EntityAlive), new Bounds(spot, new Vector3(SafeRange * 2f, SafeRange * 2f, SafeRange * 2f)), nearby);
            bool found = false;
            foreach (Entity entity in nearby)
            {
                if (entity is EntityAlive alive && alive != npc && alive.IsAlive() && !IsDowned(alive.entityId)
                    && (alive.position - spot).sqrMagnitude <= SafeRange * SafeRange && Npcs.IsEnemy(npc.Faction, alive))
                {
                    found = true;
                    break;
                }
            }

            nearby.Clear();
            return found;
        }

        /// <summary>Server: what a player's game asks for.</summary>
        internal static void Handle(EntityPlayer player, DownedRequest request, int arg)
        {
            if (player == null)
            {
                return;
            }

            int id = player.entityId;
            switch (request)
            {
                case DownedRequest.Down:
                    if (!down.ContainsKey(id) && player.IsAlive())
                    {
                        if (Enabled)
                        {
                            Enter(player, arg);
                        }
                        else
                        {
                            SendEnd(player, DownedEnd.BledOut);
                        }
                    }

                    break;
                case DownedRequest.Died:
                    Forget(id, player);
                    if (player.IsAlive() && player.isEntityRemote)
                    {
                        // The blow that killed them here never killed this copy: catch up.
                        // As a hit, so everyone who sees them gets the death too.
                        player.ProcessDamageResponse(DamageResponse.New(new DamageSource(EnumDamageSource.Internal, EnumDamageTypes.Suicide), true));
                    }

                    break;
                case DownedRequest.HelpStart:
                    StartHelp(player, player.world.GetEntity(arg) as EntityAlive);
                    break;
                case DownedRequest.HelpStop:
                    StopHelp(id);
                    break;
                case DownedRequest.SelfRevive:
                    if (down.TryGetValue(id, out State state) && state.IsPlayer && state.SelfReviveAt <= 0f)
                    {
                        // The kit stops the bleeding: they won't bleed out while it works.
                        state.SelfReviveAt = Time.time + SelfReviveSeconds;
                        state.Until = Mathf.Max(state.Until, state.SelfReviveAt + 1f);
                        Standing.Notify(player, $"The kit stops the bleeding. Back on your feet in {SelfReviveSeconds:0} seconds.");
                        SendSnapshot();
                    }

                    break;
            }
        }

        /// <summary>Server: a player spawning back in after logging off while down goes down again.</summary>
        internal static void OnPlayerSpawned(EntityPlayer player, RespawnType reason)
        {
            if (player != null && owedDeath.Remove(player.entityId) && reason != RespawnType.Died && player.IsAlive())
            {
                // Bled out, but the word never reached their game before they left.
                owedDeath.Add(player.entityId);
                Turning.ExpectPackAgain(player);
                SendEnd(player, DownedEnd.BledOut);
                return;
            }

            if (player == null || !leftDowned.TryGetValue(player.entityId, out float left))
            {
                return;
            }

            bool wasReviving = leftReviving.TryGetValue(player.entityId, out float reviving);
            leftDowned.Remove(player.entityId);
            leftReviving.Remove(player.entityId);
            if (reason != RespawnType.Died && player.IsAlive() && Enabled)
            {
                // With the time they had left, so logging off doesn't buy a fresh minute.
                Enter(player, -1);
                if (down.TryGetValue(player.entityId, out State state))
                {
                    state.Until = Time.time + left;
                    if (wasReviving)
                    {
                        // The kit they used before they dropped still gets them up.
                        state.SelfReviveAt = Time.time + reviving;
                    }

                    SendSnapshot();
                }

                Standing.Notify(player, "You're still down.");
            }
        }

        private static void SendEnd(EntityPlayer player, DownedEnd end, int killer = -1)
        {
            SingletonMonoBehaviour<ConnectionManager>.Instance.Clients.ForEntityId(player.entityId)?.SendPackage(NetPackageManager.GetPackage<NetPackageCgDownedEnd>().Setup(end, killer));
        }

        private static void SendSnapshot()
        {
            lastSnapshotEmpty = down.Count == 0;
            SendSettings(null);
        }

        /// <summary>Server: who is down and whether anyone goes down at all, to one client or (null) all.</summary>
        internal static void SendSettings(ClientInfo client)
        {
            ConnectionManager connections = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (connections == null || connections.IsSinglePlayer)
            {
                return;
            }

            float now = Time.time;
            List<DownedEntry> list = down.Select(d => new DownedEntry { Id = d.Key, Left = Mathf.Max(0f, d.Value.Until - now), DownFor = now - d.Value.Since }).ToList();
            NetPackageCgDowned package = NetPackageManager.GetPackage<NetPackageCgDowned>().Setup(list, helping.Keys, Enabled);
            if (client != null)
            {
                client.SendPackage(package);
            }
            else
            {
                connections.SendPackage(package, _onlyClientsAttachedToAnEntity: true);
            }
        }

        // ---- Clients ----

        private static void Send(DownedRequest request, int arg = 0)
        {
            ConnectionManager connections = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (connections.IsServer)
            {
                Handle(GameManager.Instance.World.GetPrimaryPlayer(), request, arg);
            }
            else
            {
                connections.SendToServer(NetPackageManager.GetPackage<NetPackageCgDownedRequest>().Setup(request, arg));
            }
        }

        /// <summary>Client: the server's list of who is down.</summary>
        internal static void Heard(List<DownedEntry> list, List<int> helperIds, bool enabled)
        {
            World world = GameManager.Instance.World;
            if (world == null || IsServer)
            {
                return;
            }

            Turning.Heard(enabled);
            helpers.Clear();
            helpers.UnionWith(helperIds);

            HashSet<int> before = new HashSet<int>(heard.Keys);
            heard.Clear();
            float now = Time.time;
            foreach (DownedEntry entry in list)
            {
                heard[entry.Id] = now + entry.Left;
                // When they went down on the server's clock, so someone who joins late doesn't
                // start the finishing grace again.
                heardSince[entry.Id] = now - entry.DownFor;
            }

            foreach (int id in heardSince.Keys.Where(id => !heard.ContainsKey(id)).ToList())
            {
                heardSince.Remove(id);
            }

            EntityPlayerLocal player = world.GetPrimaryPlayer();
            foreach (int id in heard.Keys)
            {
                EntityAlive entity = world.GetEntity(id) as EntityAlive;
                if (entity == player && player != null && player.IsAlive())
                {
                    LocalEnter(player);
                }
                else if (entity != null)
                {
                    // Again each time: someone who comes into view later gets put down too.
                    DownedPose.Set(entity, true);
                }
            }

            foreach (int id in before.Where(id => !heard.ContainsKey(id)))
            {
                if (world.GetEntity(id) is EntityAlive entity && !(entity is EntityPlayerLocal))
                {
                    DownedPose.Set(entity, false);
                }
            }
        }

        /// <summary>Client: the server's word that the local player is up again or bled out.</summary>
        internal static void Ended(DownedEnd end, int killer)
        {
            EntityPlayerLocal player = GameManager.Instance.World?.GetPrimaryPlayer();
            if (player == null)
            {
                return;
            }

            heard.Remove(player.entityId);
            heardSince.Remove(player.entityId);
            if (end == DownedEnd.Revived)
            {
                LocalRevive(player);
            }
            else
            {
                LocalBleedOut(player, killer);
            }
        }

        private static void LocalEnter(EntityPlayerLocal player)
        {
            if (localDown)
            {
                return;
            }

            localDown = true;
            helpingId = -1;
            PlayerHands.PutAway(player);
            // No climbing ladders while down (vanilla climbs at its own speed, past the buff's).
            canClimbBefore = player.bCanClimbLadders;
            player.bCanClimbLadders = false;
            Debug.Log($"[ContestedGround] {NameOf(player)} is down");
            CancelHeld(player);
            if (player.AttachedToEntity != null)
            {
                player.Detach();
            }

            player.Buffs.SetCustomVar(FirstAidCVar, 0f, _netSync: false);
            player.Buffs.SetCustomVar(LeftCVar, SecondsLeft(player.entityId), _netSync: false);
            player.Buffs.AddBuff(BuffName);
            GameManager.ShowTooltip(player, "You're down and bleeding out. A friend can pick you up, or use a first aid kit.");
        }

        // Stops whatever the held item was doing without finishing it: releasing would fire a
        // drawn bow.
        private static void CancelHeld(EntityPlayerLocal player)
        {
            Inventory inventory = player.inventory;
            ItemAction[] actions = inventory?.holdingItem?.Actions;
            if (actions == null || inventory.holdingItemData == null)
            {
                return;
            }

            for (int i = 0; i < actions.Length && i < inventory.holdingItemData.actionData.Count; i++)
            {
                ItemActionData data = inventory.holdingItemData.actionData[i];
                if (actions[i] != null && data != null)
                {
                    actions[i].CancelAction(data);
                    // Melee swings and bursts don't cancel: they go on from the holding update.
                    if (data is ItemActionDynamicMelee.ItemActionDynamicMeleeData melee)
                    {
                        melee.Attacking = false;
                        melee.HasFinished = true;
                    }
                    else if (data is ItemActionThrowAway.MyInventoryData throwing)
                    {
                        // A throw released just before going down launches from the holding update.
                        throwing.m_bActivated = false;
                        throwing.m_bReleased = false;
                        throwing.m_bCanceled = true;
                    }
                    else if (actions[i] is ItemActionRanged ranged && data is ItemActionRanged.ItemActionDataRanged shooting)
                    {
                        ranged.ResetBurstShot(shooting);
                        shooting.bPressed = false;
                        shooting.bReleased = true;
                        shooting.state = ItemActionFiringState.Off;
                    }
                }
            }
        }

        private static void LocalLeave(EntityPlayerLocal player)
        {
            if (!localDown)
            {
                return;
            }

            localDown = false;
            player.bCanClimbLadders = canClimbBefore;
            // Whatever was held stays stopped: a burst left over from going down doesn't go on.
            CancelHeld(player);
            player.Buffs.RemoveBuff(BuffName);
            player.CrouchingLocked = false;
        }

        private static void LocalRevive(EntityPlayerLocal player)
        {
            LocalLeave(player);
            if (player.IsAlive())
            {
                player.Health = Mathf.Max(player.Health, Mathf.RoundToInt(player.GetMaxHealth() * RevivedHealth));
            }
        }

        private static void LocalBleedOut(EntityPlayerLocal player, int killer = -1)
        {
            LocalLeave(player);
            if (player.IsAlive() && killer != -1 && killer != player.entityId && player.world.GetEntity(killer) is EntityAlive)
            {
                // Whoever finished them off, so the death names them.
                player.DamageEntity(new DamageSourceEntity(EnumDamageSource.Internal, EnumDamageTypes.Suicide, killer), 99999, false);
            }

            if (player.IsAlive())
            {
                // Friendly fire rules can refuse a blow from someone: then without them.
                player.DamageEntity(new DamageSource(EnumDamageSource.Internal, EnumDamageTypes.Suicide), 99999, false);
            }

            if (player.IsAlive())
            {
                // Damage resistance (Pack Mule's roll, say) can swallow the whole blow: apply the
                // death itself, and tell the server, which doesn't see this one.
                player.ProcessDamageResponse(DamageResponse.New(new DamageSource(EnumDamageSource.Internal, EnumDamageTypes.Suicide), true));
                if (!IsServer)
                {
                    Send(DownedRequest.Died);
                }
            }
        }

        /// <summary>Client, every frame: the downed player's effects, and picking someone up.</summary>
        internal static void ClientUpdate()
        {
            EntityPlayerLocal player = GameManager.Instance.World?.GetPrimaryPlayer();
            if (player == null)
            {
                return;
            }

            if (localDown)
            {
                if (player.IsDead())
                {
                    Debug.Log($"[ContestedGround] {NameOf(player)} died while down");
                    LocalLeave(player);
                    if (!IsServer)
                    {
                        Send(DownedRequest.Died);
                    }

                    return;
                }

                // Crawling: kept crouched, at 1 health so any blow finishes them.
                player.CrouchingLocked = true;
                if (player.AttachedToEntity != null)
                {
                    // No getting into a vehicle (or onto anything else) while down.
                    player.Detach();
                }

                if (player.Health != 1)
                {
                    player.Health = 1;
                }

                if (player.Buffs.HasBuff(SpecialZombies.SnatchedBuff))
                {
                    // Nobody drags off a body that's down: a snatcher's downing grab lets go.
                    player.Buffs.RemoveBuff(SpecialZombies.SnatchedBuff);
                }

                player.Buffs.SetCustomVar(LeftCVar, SecondsLeft(player.entityId), _netSync: false);
                if (!player.Buffs.HasBuff(BuffName))
                {
                    // Removed by something else (another client can): it's what slows them.
                    player.Buffs.AddBuff(BuffName);
                }

                if (player.Buffs.GetCustomVar(FirstAidCVar) > 0f)
                {
                    player.Buffs.SetCustomVar(FirstAidCVar, 0f, _netSync: false);
                    Send(DownedRequest.SelfRevive);
                }

                return;
            }

            if (player.Buffs.HasBuff(BuffName) && !IsDowned(player.entityId))
            {
                // Left over from a save.
                player.Buffs.RemoveBuff(BuffName);
            }

            // A kit used while up sets it too (Config/items.xml): only a use while down counts.
            if (player.Buffs.GetCustomVar(FirstAidCVar) > 0f)
            {
                player.Buffs.SetCustomVar(FirstAidCVar, 0f, _netSync: false);
            }

            UpdateHelping(player);
            // Once the server has them at it: it may say no (too far, or not theirs to help).
            PlayerHands.Update(player, helpingId != -1 && (IsServer ? helping.ContainsKey(player.entityId) : helpers.Contains(player.entityId)));
        }

        // Holding Activate while looking at someone down nearby picks them up.
        private static void UpdateHelping(EntityPlayerLocal player)
        {
            EntityAlive target = player.IsAlive() ? DownedInFront(player) : null;
            if (target != null && target.entityId != promptedFor)
            {
                promptedFor = target.entityId;
                GameManager.ShowTooltip(player, $"{NameOf(target)} is down. Hold [action:local:Activate] to pick them up.");
            }
            else if (target == null)
            {
                promptedFor = -1;
            }

            // Keyboard interact is bound in the permanent action set, a pad's in the other.
            PlayerActionsLocal input = player.playerInput;
            bool held = target != null && input != null && (input.Activate.IsPressed || input.PermanentActions.Activate.IsPressed);
            if (held)
            {
                // Again every second while held: the server drops a pick-up the moment the line
                // between them breaks, and this picks it up again once it's clear (it ignores a
                // repeat of one that's running).
                if (helpingId != target.entityId || Time.time >= nextHelpSend)
                {
                    helpingId = target.entityId;
                    nextHelpSend = Time.time + 1f;
                    Send(DownedRequest.HelpStart, target.entityId);
                }
            }
            else if (helpingId != -1)
            {
                helpingId = -1;
                Send(DownedRequest.HelpStop);
            }
        }

        private static EntityAlive DownedInFront(EntityPlayerLocal player)
        {
            IEnumerable<int> ids = IsServer ? down.Keys : heard.Keys;
            Ray look = player.GetLookRay();
            EntityAlive best = null;
            float bestAngle = 30f;
            foreach (int id in ids)
            {
                if (id == player.entityId || !(player.world.GetEntity(id) is EntityAlive entity) || !entity.IsAlive())
                {
                    continue;
                }

                Vector3 to = entity.getChestPosition() - look.origin;
                if ((entity.position - player.position).sqrMagnitude > Reach * Reach)
                {
                    continue;
                }

                float angle = Vector3.Angle(look.direction, to);
                if (angle < bestAngle)
                {
                    best = entity;
                    bestAngle = angle;
                }
            }

            return best;
        }

        internal static string NameOf(EntityAlive entity)
        {
            return entity switch
            {
                EntityPlayer player => player.PlayerDisplayName ?? player.EntityName,
                EntityCgNpc npc => npc.LocalizedEntityName,
                null => "someone",
                _ => entity.LocalizedEntityName,
            };
        }

        /// <summary>
        /// Zombies and NPCs pass over anyone down: vanilla and our targeting both skip whoever
        /// is ignored by AI. Not the field: a player's game sends its spectator flag, which
        /// resets it, with every stats update.
        /// </summary>
        [HarmonyPatch(typeof(Entity), nameof(Entity.IsIgnoredByAI))]
        private static class IgnoredPatch
        {
            private static void Postfix(Entity __instance, ref bool __result)
            {
                if (!__result && (down.Count > 0 || heard.Count > 0) && IsDowned(__instance.entityId))
                {
                    __result = true;
                }
            }
        }

        /// <summary>
        /// A downed NPC the spawner tidies away (its base fell, its patrol left players behind)
        /// bleeds out there and then instead, so whoever downed it still answers for it.
        /// </summary>
        [HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.ForceDespawn))]
        private static class BleedOutInsteadOfDespawn
        {
            private static bool Prefix(EntityAlive __instance)
            {
                // Not a prisoner: a Rescue contract despawns the one it frees.
                if (!IsServer || !(__instance is EntityCgNpc) || Npcs.IsCaptive(__instance) || !__instance.IsAlive()
                    || !down.TryGetValue(__instance.entityId, out State state))
                {
                    return true;
                }

                BleedOut(__instance, state);
                return false;
            }
        }

        /// <summary>
        /// A downed NPC that leaves the world with its chunk (everyone rode off) won't be back to
        /// bleed out: the kill counts now, for whoever downed it.
        /// </summary>
        [HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.OnEntityUnload))]
        private static class UnloadedWhileDown
        {
            private static void Prefix(EntityAlive __instance)
            {
                if (IsServer && __instance is EntityCgNpc && !__instance.IsDespawned && __instance.IsAlive() && down.ContainsKey(__instance.entityId))
                {
                    down.Remove(__instance.entityId);
                    KillRewards.OnKilled(__instance, null);
                    // A scientist making the cure who bleeds out this way is lost all the same.
                    Cure.OnKilled(__instance);
                }
            }
        }

        /// <summary>
        /// What's already under way when they go down stops too: a burst's remaining rounds and a
        /// melee swing land from the holding update, not from a trigger press.
        /// </summary>
        [HarmonyPatch]
        private static class NoHoldingUpdatesWhileDown
        {
            [HarmonyPrefix]
            [HarmonyPatch(typeof(ItemActionRanged), nameof(ItemActionRanged.OnHoldingUpdate))]
            private static bool Ranged(ItemActionData _actionData) => !Stopped(_actionData);

            [HarmonyPrefix]
            [HarmonyPatch(typeof(ItemActionDynamicMelee), nameof(ItemActionDynamicMelee.OnHoldingUpdate))]
            private static bool Melee(ItemActionData _actionData) => !Stopped(_actionData);

            [HarmonyPrefix]
            [HarmonyPatch(typeof(ItemActionThrowAway), nameof(ItemActionThrowAway.OnHoldingUpdate))]
            private static bool Throw(ItemActionData _actionData) => !Stopped(_actionData);

            [HarmonyPrefix]
            [HarmonyPatch(typeof(ItemActionMelee), nameof(ItemActionMelee.OnHoldingUpdate))]
            private static bool NpcMelee(ItemActionData _actionData) => !Stopped(_actionData);

            // The local player while down, and a downed NPC (its club swing lands from here even
            // with its AI stopped).
            private static bool Stopped(ItemActionData data)
            {
                EntityAlive holder = data?.invData?.holdingEntity;
                return (localDown && holder is EntityPlayerLocal) || (holder is EntityCgNpc && IsDowned(holder.entityId));
            }
        }

        /// <summary>
        /// A downed player can't fight. Using a first aid kit on themselves is all they can do. Nor does
        /// one picking someone up use the bandage in their hands on themselves.
        /// </summary>
        [HarmonyPatch(typeof(Inventory), nameof(Inventory.Execute))]
        private static class NoWeaponsWhileDown
        {
            private static bool Prefix(Inventory __instance, int _actionIdx)
            {
                if (!(__instance.entity is EntityPlayerLocal))
                {
                    return true;
                }

                if (!localDown)
                {
                    return !PlayerHands.Busy;
                }

                return _actionIdx == 0 && __instance.holdingItem?.Name == FirstAidKit;
            }
        }
    }

    /// <summary>
    /// NPCs pick up their own people, allies, and friendly players who are down nearby, once no
    /// enemy of theirs is within <see cref="Downed.SafeRange"/> of them: walk over, kneel, get out a
    /// bandage, and spend <see cref="Downed.PickUpSeconds"/> on them. A fight breaking out, or an enemy coming
    /// close, calls it off. Fighters, gunners and officers do it; sentries stay on their towers,
    /// quartermasters at their post, and prisoners can't. Added to each NPC by
    /// <see cref="EntityCgNpc"/> rather than in entityclasses.xml, so every class gets it.
    /// </summary>
    [Preserve]
    public class EAICgRevive : EAIBase
    {
        // Long enough to walk 30 m, short enough that another NPC can try before a 30 s bleed-out.
        private const float GiveUpAfter = 15f;
        private const float RepathEvery = 2f;
        // Close to them but blocked this long: someone else can try.
        private const float StuckGiveUp = 6f;

        /// <summary>Server: downed entity id to the NPC on its way to pick them up.</summary>
        internal static readonly Dictionary<int, int> OnTheWay = new Dictionary<int, int>();

        private EntityAlive patient;
        private float startedAt;
        private float pathAt;
        private float closeSince = -1f;
        private NpcHands hands;
        private readonly Dictionary<int, float> couldNotReach = new Dictionary<int, float>();

        internal static void AddTo(EntityCgNpc npc)
        {
            if (npc.aiManager == null || npc is EntityCgTurned || !npc.Role.PicksUpOthers())
            {
                return;
            }

            EAICgRevive task = new EAICgRevive();
            task.Init(npc);
            // Ahead of everything: it only starts with no target, and gives way as soon as there is one.
            npc.aiManager.tasks.AddTask(0, task);
        }

        public override void Init(EntityAlive _theEntity)
        {
            base.Init(_theEntity);
            MutexBits = 1;
            executeDelay = 1f;
            hands = new NpcHands(_theEntity);
        }

        public override bool CanExecute()
        {
            if (!(theEntity is EntityCgNpc npc) || !Free(npc))
            {
                return false;
            }

            patient = Downed.FindPatient(npc, Downed.LookRange, couldNotReach);
            return patient != null;
        }

        public override void Start()
        {
            startedAt = Time.time;
            pathAt = float.MinValue;
            closeSince = -1f;
            OnTheWay[patient.entityId] = theEntity.entityId;
            theEntity.moveHelper.ClearBlocked();
            NpcDebug.Log(theEntity, $"goes to pick up {NpcDebug.Name(patient)} {NpcDebug.Distance(theEntity, patient)} away");
        }

        public override bool Continue()
        {
            return theEntity is EntityCgNpc npc && Free(npc) && patient != null && !Npcs.Gone(patient) && patient.IsAlive()
                && Downed.IsDowned(patient) && (Time.time - startedAt < GiveUpAfter || Downed.IsHelping(theEntity.entityId))
                && !Downed.EnemyNear(npc, patient.position)
                && (closeSince < 0f || Time.time - closeSince < StuckGiveUp || Downed.IsHelping(theEntity.entityId));
        }

        public override void Update()
        {
            Vector3 to = patient.position - theEntity.position;
            to.y = 0f;
            theEntity.SetLookPosition(patient.getChestPosition());
            if (to.sqrMagnitude > (Downed.Reach - 0.7f) * (Downed.Reach - 0.7f))
            {
                // Walking round to them: being stuck only counts while close and blocked.
                closeSince = -1f;
                theEntity.Crouching = false;
                if (Time.time - pathAt >= RepathEvery && !PathFinderThread.Instance.IsCalculatingPath(theEntity.entityId))
                {
                    pathAt = Time.time;
                    NpcPaths.Ask(theEntity, patient.position);
                    theEntity.FindPath(NpcPaths.Aim(theEntity, patient.position), theEntity.GetMoveSpeedAggro(), false, this);
                }

                return;
            }

            if (Downed.IsHelping(theEntity.entityId))
            {
                hands.Update();
                return;
            }

            Downed.StartHelp(theEntity, patient);
            if (Downed.IsHelping(theEntity.entityId))
            {
                PathFinderThread.Instance.RemovePathsFor(theEntity.entityId);
                theEntity.moveHelper.Stop();
                theEntity.Crouching = true;
                theEntity.RotateTo(patient, 360f, 360f);
                hands.Take();
                return;
            }

            // Close but can't reach them (a wall between): keep walking the path round, and
            // give up after a while so someone else can.
            if (closeSince < 0f)
            {
                closeSince = Time.time;
            }

            if (Time.time - pathAt >= RepathEvery && !PathFinderThread.Instance.IsCalculatingPath(theEntity.entityId))
            {
                pathAt = Time.time;
                theEntity.FindPath(patient.position, theEntity.GetMoveSpeed(), false, this);
            }
        }

        public override void Reset()
        {
            if (patient != null && OnTheWay.TryGetValue(patient.entityId, out int helper) && helper == theEntity.entityId)
            {
                OnTheWay.Remove(patient.entityId);
            }

            // One it gave up on (couldn't get to) it leaves to others for a while, so it tries
            // someone else down nearby instead of walking back to the same wall.
            if (patient != null && Downed.IsDowned(patient) && !Downed.IsHelping(theEntity.entityId)
                && (closeSince >= 0f || Time.time - startedAt >= GiveUpAfter))
            {
                couldNotReach[patient.entityId] = Time.time + 20f;
            }

            NpcDebug.Log(theEntity, $"stops picking up {NpcDebug.Name(patient)} ({(patient == null || !Downed.IsDowned(patient) ? "they're up or gone" : "interrupted")})");
            Downed.StopHelp(theEntity.entityId);
            PathFinderThread.Instance.RemovePathsFor(theEntity.entityId);
            theEntity.moveHelper.Stop();
            hands.PutAway();
            theEntity.Crouching = false;
            patient = null;
        }

        private static bool Free(EntityCgNpc npc)
        {
            return npc.IsAlive() && !Downed.IsDowned(npc) && npc.GetAttackTarget() == null && !npc.sleepingOrWakingUp
                && npc.bodyDamage.CurrentStun == EnumEntityStunType.None;
        }
    }

    internal enum DownedRequest : byte
    {
        // The player's game took a downing blow. Arg: who from.
        Down,
        // The player died while down.
        Died,
        // Holding Activate on someone down. Arg: their entity id.
        HelpStart,
        HelpStop,
        // Used a first aid kit while down.
        SelfRevive,
    }

    /// <summary>One downed entity in the server's list: seconds left, and seconds down so far.</summary>
    internal struct DownedEntry
    {
        internal int Id;
        internal float Left;
        internal float DownFor;
    }

    internal enum DownedEnd : byte
    {
        Revived,
        BledOut,
    }

    /// <summary>Server to clients: everyone who is down, with seconds until they bleed out, and who is picking someone up.</summary>
    [Preserve]
    public class NetPackageCgDowned : NetPackage
    {
        private readonly List<DownedEntry> list = new List<DownedEntry>();
        private readonly List<int> helpers = new List<int>();
        private bool enabled;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageCgDowned Setup(List<DownedEntry> _list, IEnumerable<int> _helpers, bool _enabled)
        {
            enabled = _enabled;
            helpers.Clear();
            helpers.AddRange(_helpers);
            list.Clear();
            list.AddRange(_list);
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            list.Clear();
            enabled = _reader.ReadBoolean();
            int count = _reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                list.Add(new DownedEntry { Id = _reader.ReadInt32(), Left = _reader.ReadSingle(), DownFor = _reader.ReadSingle() });
            }

            helpers.Clear();
            count = _reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                helpers.Add(_reader.ReadInt32());
            }
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter writer = _writer;
            writer.Write(enabled);
            writer.Write(list.Count);
            foreach (DownedEntry entry in list)
            {
                writer.Write(entry.Id);
                writer.Write(entry.Left);
                writer.Write(entry.DownFor);
            }

            writer.Write(helpers.Count);
            foreach (int id in helpers)
            {
                writer.Write(id);
            }
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (_world != null)
            {
                Downed.Heard(list, helpers, enabled);
            }
        }
    }

    /// <summary>Server to one client: its player is up again, or bled out.</summary>
    [Preserve]
    public class NetPackageCgDownedEnd : NetPackage
    {
        private DownedEnd end;
        private int killer;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToClient;

        internal NetPackageCgDownedEnd Setup(DownedEnd _end, int _killer)
        {
            end = _end;
            killer = _killer;
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            end = (DownedEnd)_reader.ReadByte();
            killer = _reader.ReadInt32();
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter writer = _writer;
            writer.Write((byte)end);
            writer.Write(killer);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            if (_world != null)
            {
                Downed.Ended(end, killer);
            }
        }
    }

    /// <summary>Client to server: a <see cref="DownedRequest"/> for the sending player.</summary>
    [Preserve]
    public class NetPackageCgDownedRequest : NetPackage
    {
        private DownedRequest request;
        private int arg;

        public override NetPackageDirection PackageDirection => NetPackageDirection.ToServer;

        internal NetPackageCgDownedRequest Setup(DownedRequest _request, int _arg)
        {
            request = _request;
            arg = _arg;
            return this;
        }

        public override void read(PooledBinaryReader _reader)
        {
            request = (DownedRequest)_reader.ReadByte();
            arg = _reader.ReadInt32();
        }

        public override void write(PooledBinaryWriter _writer)
        {
            base.write(_writer);
            BinaryWriter writer = _writer;
            writer.Write((byte)request);
            writer.Write(arg);
        }

        public override void ProcessPackage(World _world, GameManager _callbacks)
        {
            // Only trust the sender's own player.
            if (_world != null && Sender != null && _world.GetEntity(Sender.entityId) is EntityPlayer player)
            {
                Downed.Handle(player, request, arg);
            }
        }
    }

    /// <summary>
    /// Admin and testing command: who is down, and putting someone down or up by hand.
    /// </summary>
    [Preserve]
    public class ConsoleCmdCgDowned : ConsoleCmdAbstract
    {
        public override int DefaultPermissionLevel => 0;

        public override string[] getCommands() => new[] { "cgdowned" };

        public override string getDescription() => "Contested Ground: downed players and NPCs.";

        public override string getHelp() =>
            "cgdowned                          - who is down, and for how long\n" +
            "cgdowned hit <id> <damage> [head|body] [from id] - hits an entity as a blow from someone would\n" +
            "cgdowned up <id>                  - picks someone up\n" +
            "cgdowned help <helper id> <id>    - starts a pick-up, as holding Activate would\n" +
            "cgdowned turning [on|off]         - who is rising or carrying a pack; turns rising and downing on or off (the cure's switch)";

        public override void Execute(List<string> args, CommandSenderInfo sender)
        {
            World world = GameManager.Instance.World;
            if (world == null || !SingletonMonoBehaviour<ConnectionManager>.Instance.IsServer)
            {
                CommandUtil.Out("Run this on the server in a game.");
                return;
            }

            string sub = args.Count > 0 ? args[0].ToLowerInvariant() : "";
            EntityAlive Get(int index) => args.Count > index && int.TryParse(args[index], out int id) ? world.GetEntity(id) as EntityAlive : null;
            switch (sub)
            {
                case "hit":
                {
                    EntityAlive target = Get(1);
                    if (target == null || args.Count < 3 || !int.TryParse(args[2], out int damage))
                    {
                        CommandUtil.Out("cgdowned hit <id> <damage> [head|body] [from id]");
                        return;
                    }

                    int from = args.Count > 4 && int.TryParse(args[4], out int f) ? f : -1;
                    DamageResponse response = DamageResponse.New(new DamageSourceEntity(EnumDamageSource.External, EnumDamageTypes.Piercing, from), false);
                    response.Strength = damage;
                    response.HitBodyPart = args.Count > 3 && args[3].ToLowerInvariant() == "head" ? EnumBodyPartHit.Head : EnumBodyPartHit.Torso;
                    response.Fatal = damage >= target.Health;
                    int before = target.Health;
                    target.ProcessDamageResponse(response);
                    CommandUtil.Out($"{NpcDebug.Name(target)}: health {before} -> {target.Health}, {(target.IsDead() ? "dead" : Downed.IsDowned(target) ? "down" : "up")}");
                    return;
                }
                case "up":
                {
                    EntityAlive target = Get(1);
                    if (target == null || !Downed.IsDowned(target))
                    {
                        CommandUtil.Out("Nobody down with that id.");
                        return;
                    }

                    Downed.ForceRevive(target);
                    CommandUtil.Out($"{NpcDebug.Name(target)} is up, health {target.Health}.");
                    return;
                }
                case "help":
                {
                    EntityAlive helper = Get(1), target = Get(2);
                    Downed.StartHelp(helper, target);
                    CommandUtil.Out(helper != null && Downed.IsHelping(helper.entityId) ? $"{NpcDebug.Name(helper)} is picking up {NpcDebug.Name(target)}." : "They can't pick them up.");
                    return;
                }
                case "turning":
                    if (args.Count > 1)
                    {
                        Turning.SetEnabled(args[1].ToLowerInvariant() != "off");
                    }

                    CommandUtil.Out(Turning.Report());
                    return;
                default:
                    CommandUtil.Out(Downed.Report());
                    return;
            }
        }
    }
}
