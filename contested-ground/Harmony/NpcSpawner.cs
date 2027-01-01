using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Keeps NPCs only where players can see them. Server only.
    ///
    /// - Guards walk around each live base, more of them the higher its tier and the stronger it
    ///   is, sentries walk its catwalk from watch tower to watch tower, and its quartermaster
    ///   waits near the middle. The faction's scientist works beside the quartermaster at the
    ///   base Research picks for them.
    /// - Patrols of the local faction, or neutral wanderers, turn up near players in
    ///   faction territory.
    /// - Raid squads attack a live base when the war picks it as a target. A raid contract's squad
    ///   waits in front of the gate for its holder first (<see cref="GatherSquad"/>).
    /// - Hunt squads go after players who are Hostile with a faction that has a base nearby.
    /// - A faction that lost its last base sends nobody, and its people still out leave: those
    ///   in a fight finish it, the rest despawn where no player can see them.
    ///
    /// NPCs are never saved. Everything here despawns once no player is near.
    /// </summary>
    internal static class NpcSpawner
    {
        private enum Kind
        {
            Guard,
            Patrol,
            Raid,
            Hunt,
        }

        private sealed class Group
        {
            internal Kind Kind;
            internal Faction Faction;
            internal FactionBase Base;
            // The hunted player's entity id, for hunts.
            internal int Target;
            internal readonly List<int> Members = new List<int>();
            internal float Started;
            // Guards: when they last fought a player or rival NPC, and when more may arrive.
            internal float LastFight = float.MinValue;
            internal float NextReinforcement;
            // Guards: when a player last hurt one of them, maybe from too far off to be fought back.
            internal float LastHurt = float.MinValue;
            // Guards: the garrison has been full once, so a contract here may stop the top-ups.
            internal bool Manned;
            // Raids: sent at the base where the cure is being made (Cure.cs). It lasts the night,
            // and several factions' may be at it at once.
            internal bool Cure;
            // War raids: started before the quartermaster's spot loaded, so posted on the middle
            // for now (StartRaid). UpdateRaids moves them once it can.
            internal bool DeskPending;
            // Raids: a raid contract's squad. It's there as long as someone holds the contract.
            internal bool Contract;
            // Contract squads: still at the rally point, not attacking yet.
            internal bool Waiting;
            internal Vector3 Rally;
            // Contract squads: a member went without dying (its chunk unloaded), so an empty squad wasn't beaten.
            internal bool Strayed;
        }

        private const float UpdateSeconds = 3f;
        private const float PatrolCheckSeconds = 90f;
        private const float PatrolChance = 0.35f;
        private const float TerritoryRange = 900f;
        private const float DespawnRange = 180f;
        private const float PatrolSeconds = 600f;
        private const float StalePatrolRange = 60f;
        private const int MaxPatrolNpcs = 12;
        private const float RaidSeconds = 600f;
        // A contract squad gathers this far in front of the gate: past the 65 m the sentries see.
        private const float RallyMin = 75f;
        private const float RallyMax = 95f;
        // Squads keep to ground this near the fort's (or their holder's) height, not up on a cliff.
        private const float SquadRise = 12f;
        // The game only moves NPCs within about 80 m of a player, so a contract squad further than
        // this from its holder when the fight starts comes to them instead of standing at the gate.
        private const float SquadReach = 65f;
        // How long after a contract squad was wiped out the next one comes.
        private const float NextSquadSeconds = 120f;

        // A base under attack gets 1 or 2 more defenders this often, from somewhere out of
        // sight, while it has strength left and until it has this many more than its usual guards.
        private const float ReinforceSeconds = 30f;
        private const float FightMemorySeconds = 45f;
        private const int ExtraDefenders = 4;
        private const float MinReinforceStrength = 10f;

        private const float HuntCheckSeconds = 120f;
        private const float HuntRange = 1500f;
        private const float HuntSeconds = 480f;
        private const float HuntCooldownSeconds = 900f;
        private const float HuntLoseRange = 300f;
        private const float HuntEngageRange = 50f;

        // A broken faction's fighter counts as in a fight while it has a living target or
        // attacker within FightReach, and for this long after (a called-off hunter that had closed in too). Only once out of sight does it go, and never closer
        // than this to a player, even behind a wall.
        private const float DisengageSeconds = 20f;
        private const float StragglerSeenRange = 25f;
        // A target further off than this isn't a fight any more, whatever the AI still holds on to.
        private const float FightReach = 80f;

        /// <summary>
        /// Player cvar: 1-based index of the faction hunting the player, or 0. Shown on the HUD.
        /// Cleared when the player spawns, so a hunt cut short by a restart doesn't linger.
        /// </summary>
        internal const string HuntedCVar = "cgHunted";

        private static readonly List<Group> groups = new List<Group>();
        // (player entity id, faction index) -> time the faction may hunt that player again.
        private static readonly Dictionary<(int, int), float> huntCooldowns = new Dictionary<(int, int), float>();
        // Broken faction fighter entity id -> when it was last in a fight.
        private static readonly Dictionary<int, float> lastEngaged = new Dictionary<int, float>();
        // Quartermasters whose base changed hands, by entity id: the base and when. They're in a
        // patrol group now, walk out of the base, and go once out of any fight and where no
        // player can see them.
        private static readonly Dictionary<int, (FactionBase from, float since)> leaving = new Dictionary<int, (FactionBase, float)>();
        // (faction index, base id) -> when the faction may send a raid contract its next squad.
        private static readonly Dictionary<(int, int), float> nextSquads = new Dictionary<(int, int), float>();
        // The new owner's quartermaster waits this long at most for the old one to clear the desk.
        private const float LeavingDeskSeconds = 60f;
        private static float nextUpdate;
        private static float nextPatrolCheck;
        private static float nextHuntCheck;

        internal static void Clear()
        {
            groups.Clear();
            huntCooldowns.Clear();
            lastEngaged.Clear();
            leaving.Clear();
            nextSquads.Clear();
        }

        /// <summary>Despawns every NPC the spawner placed, and forgets them.</summary>
        internal static void DespawnAll()
        {
            groups.ForEach(Despawn);
            groups.Clear();
        }

        /// <summary>The base the NPC belongs to, guards and staff alike, or null.</summary>
        internal static FactionBase BaseOf(int entityId) => groups.FirstOrDefault(g => g.Kind == Kind.Guard && g.Members.Contains(entityId))?.Base;

        /// <summary>Whether a base's guards fought a player or rival NPC in the last little while.</summary>
        internal static bool Fighting(FactionBase b) =>
            groups.Any(g => g.Kind == Kind.Guard && g.Base == b && Time.time - g.LastFight < FightMemorySeconds);

        /// <summary>
        /// Whether a base is in a fight, or a player hurt one of its people in the last little while,
        /// even from further off than they fight back.
        /// </summary>
        internal static bool UnderAttack(FactionBase b) =>
            Fighting(b) || groups.Any(g => g.Kind == Kind.Guard && g.Base == b && Time.time - g.LastHurt < FightMemorySeconds);

        /// <summary>A player hurt an NPC: notes it for the base it belongs to, if any.</summary>
        internal static void Hurt(int entityId)
        {
            Group group = groups.Find(g => g.Kind == Kind.Guard && g.Members.Contains(entityId));
            if (group != null)
            {
                group.LastHurt = Time.time;
            }
        }

        /// <summary>
        /// A player spawned: a hunt ends on death and doesn't survive a restart, so neither should its
        /// HUD warning. Teleports also count as spawning, so it stays while a hunt is on.
        /// </summary>
        internal static void EndStaleHunt(EntityPlayer player)
        {
            if (!IsHunted(player.entityId))
            {
                player.Buffs.SetCustomVar(HuntedCVar, 0f);
            }
        }

        /// <summary>The player a hunter's squad is after, or -1 if it isn't hunting.</summary>
        internal static int HuntOf(int entityId) => groups.FirstOrDefault(g => g.Kind == Kind.Hunt && g.Members.Contains(entityId))?.Target ?? -1;

        internal static bool IsRaiding(int entityId) => groups.Any(g => g.Kind == Kind.Raid && !g.Waiting && g.Members.Contains(entityId));

        internal static bool IsHunted(int playerId) => groups.Any(g => g.Kind == Kind.Hunt && g.Target == playerId);

        /// <summary>Whether the NPC is walking out of a base its faction lost or moved them from.</summary>
        internal static bool IsLeaving(int entityId) => leaving.ContainsKey(entityId);

        /// <summary>Number of NPCs this spawner has alive, for the status command.</summary>
        internal static string Summary()
        {
            World world = GameManager.Instance.World;
            int Count(Kind kind) => groups.Where(g => g.Kind == kind).Sum(g => g.Members.Count(id => world.GetEntity(id) != null));
            return $"{Count(Kind.Guard)} guards, {Count(Kind.Patrol)} patrol NPCs, {Count(Kind.Raid)} raiders, {Count(Kind.Hunt)} hunters";
        }

        internal static void Update()
        {
            float now = Time.time;
            if (now < nextUpdate || !FactionServer.Running)
            {
                return;
            }

            nextUpdate = now + UpdateSeconds;
            World world = GameManager.Instance.World;
            foreach (Group group in groups)
            {
                group.Strayed |= group.Contract && group.Members.Any(id => world.GetEntity(id) == null);
                group.Members.RemoveAll(id => !(world.GetEntity(id) is EntityAlive alive) || alive.IsDead());
            }

            UpdateGuards();
            UpdateRaids(now);
            UpdateHunts(now);
            if (now >= nextPatrolCheck)
            {
                nextPatrolCheck = now + PatrolCheckSeconds;
                SpawnPatrols();
            }

            if (now >= nextHuntCheck)
            {
                nextHuntCheck = now + HuntCheckSeconds;
                SpawnHunts(now);
            }

            DespawnFarAway();
            SendOffLeaving(now);
            DisbandBroken(now);
            groups.RemoveAll(g => g.Members.Count == 0 && g.Kind != Kind.Guard);
        }

        /// <summary>Guards a live base should have: its tier plus 1 per 25 strength, none once it falls.</summary>
        internal static int GuardsFor(FactionBase b) => b.Owner == null ? 0 : b.Tier + Mathf.FloorToInt(b.Strength / 25f);

        /// <summary>Sentries on a base's watch towers: 1 plus 1 per 30 strength, one per tower at most.</summary>
        internal static int SentriesFor(FactionBase b) => b.Owner == null ? 0 : Mathf.Min(b.Posts.Length, 1 + Mathf.FloorToInt(b.Strength / 30f));

        private static void UpdateGuards()
        {
            World world = GameManager.Instance.World;
            foreach (FactionBase b in FactionServer.Territory.Bases)
            {
                Group group = groups.Find(g => g.Kind == Kind.Guard && g.Base == b);
                if (!b.Live)
                {
                    if (group != null)
                    {
                        Despawn(group);
                        groups.Remove(group);
                    }

                    continue;
                }

                if (group != null && group.Faction != b.Owner)
                {
                    // The base changed hands. The old guards stay to fight it out; new ones come for
                    // the new owner. The old quartermaster walks out of the base, freeing the desk
                    // for the new one, and goes once out of the fight and out of sight
                    // (SendOffLeaving), never in front of a player.
                    foreach (EntityCgNpc keeper in group.Members.Select(id => world.GetEntity(id) as EntityCgNpc).Where(n => n != null && n.Role.IsStaff()))
                    {
                        leaving[keeper.entityId] = (b, Time.time);
                        SendAway(keeper, b);
                    }

                    group.Kind = Kind.Patrol;
                    group = null;
                }

                if (group == null)
                {
                    if (b.Owner == null)
                    {
                        continue;
                    }

                    group = new Group { Kind = Kind.Guard, Faction = b.Owner, Base = b, Started = Time.time };
                    groups.Add(group);
                }

                List<EntityCgNpc> members = group.Members.Select(id => world.GetEntity(id) as EntityCgNpc).Where(n => n != null).ToList();
                List<EntityCgNpc> sentries = members.Where(n => n.Role == NpcRole.Sentry).ToList();
                bool quartermaster = members.Any(n => n.Role == NpcRole.Quartermaster);
                List<EntityCgNpc> scientists = members.Where(n => n.Role == NpcRole.Scientist).ToList();
                bool cook = members.Any(n => n.Role == NpcRole.Cook);
                int guards = group.Members.Count - sentries.Count - (quartermaster ? 1 : 0) - scientists.Count - (cook ? 1 : 0);
                if (guards >= GuardsFor(b))
                {
                    group.Manned = true;
                }

                // Top up slowly, one at a time, so killing guards matters. No more guards while a
                // player is working a contract here, once the base has had its garrison.
                bool contracted = group.Manned && Contracts.UnderContract(b);
                float now = Time.time;
                if (group.Members.Any(id => world.GetEntity(id) is EntityAlive m && (m.GetAttackTarget() is EntityPlayer || m.GetAttackTarget() is EntityCgNpc)))
                {
                    group.LastFight = now;
                }

                if (!contracted && now - group.LastFight < FightMemorySeconds)
                {
                    // Mid-fight, help arrives where no player can see it appear.
                    if (now >= group.NextReinforcement && b.Strength >= MinReinforceStrength && guards < GuardsFor(b) + ExtraDefenders && HiddenSpot(b, out Vector3 spot))
                    {
                        group.NextReinforcement = now + ReinforceSeconds;
                        for (int i = Random.Range(1, 3); i > 0; i--)
                        {
                            EntityCgNpc helper = Npcs.Spawn(b.Owner, Random.value < 0.6f ? NpcRole.Ranged : NpcRole.Melee, Npcs.Beside(spot, new Vector3(i, 0f, 0f)));
                            helper?.SetPost(b.Center, Mathf.Max(6f, b.Radius * 0.7f), true);
                            Add(group, helper);
                        }

                        Debug.Log($"[ContestedGround] Reinforcements for base #{b.Id} at {spot}");
                    }
                }
                else if (!contracted && guards < GuardsFor(b) && Npcs.FindFloor(b, 2f, Mathf.Max(4f, b.Radius * 0.8f), out Vector3 pos))
                {
                    NpcRole role = Random.value < 0.6f ? NpcRole.Ranged : NpcRole.Melee;
                    EntityCgNpc guard = Npcs.Spawn(b.Owner, role, pos);
                    guard?.SetPost(b.Center, Mathf.Max(6f, b.Radius * 0.7f), false);
                    Add(group, guard);
                }

                // A sentry starts on its tower and walks the round from there; its post marks the
                // tower as taken. Dead sentries and quartermasters are only replaced once the
                // fighting is over, and sentries not while a contract is being worked here. A new
                // owner's quartermaster waits for the old one to leave the desk.
                if (!quartermaster && now - group.LastFight >= FightMemorySeconds && QuartermasterSpot(b, out Vector3 desk) && !LeavingNear(desk))
                {
                    EntityCgNpc keeper = Npcs.Spawn(b.Owner, NpcRole.Quartermaster, desk);
                    keeper?.SetPost(desk, 1f, false);
                    Add(group, keeper);
                }

                UpdateScientist(b, group, scientists, now);

                // The cook, in the fort's kitchen, the same way (Kitchen.cs).
                if (!cook && now - group.LastFight >= FightMemorySeconds && Kitchen.CookSpot(b, out Vector3 stove) && !LeavingNear(stove))
                {
                    EntityCgNpc chef = Npcs.Spawn(b.Owner, NpcRole.Cook, stove);
                    chef?.SetPost(stove, 1f, false);
                    Add(group, chef);
                }

                if (!contracted && sentries.Count < SentriesFor(b) && now - group.LastFight >= FightMemorySeconds)
                {
                    foreach (Vector3 spot in b.Posts)
                    {
                        // Not on a tower that's been shot out from under it.
                        if (!sentries.Any(s => (s.Post - spot).sqrMagnitude < 4f) && Npcs.CanStand(spot))
                        {
                            EntityCgNpc sentry = Npcs.Spawn(b.Owner, NpcRole.Sentry, spot);
                            sentry?.SetPost(spot, 0f, false);
                            sentry?.SetRound(b.Route, System.Array.FindIndex(b.Route, w => w.Tower && w.At == spot));
                            Add(group, sentry);
                            break;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Where a base's quartermaster stands: the fort's desk when its prefab has one, else the
        /// ground-floor spot nearest the middle; the same one every time, so players find them where
        /// they left them.
        /// </summary>
        internal static bool QuartermasterSpot(FactionBase b, out Vector3 spot)
        {
            World world = GameManager.Instance.World;
            // A fort with a desk says where (behind a counter, say), turned like the placement.
            if (BasePrefab.Find(b.Prefab)?.Desk is Vector3 desk)
            {
                spot = BasePrefab.ToWorld(desk, b.Position, b.Size, b.Rotation);
                return world.IsChunkAreaLoaded(Mathf.FloorToInt(spot.x), 0, Mathf.FloorToInt(spot.z));
            }

            Vector3 c = b.Center;
            int cx = Mathf.FloorToInt(c.x), cz = Mathf.FloorToInt(c.z);
            int reach = Mathf.Max(4, Mathf.FloorToInt(b.Radius * 0.5f));
            for (int r = 0; r <= reach; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        // Only the ring at this distance; nearer ones were tried already.
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r)
                        {
                            continue;
                        }

                        // Wait for the whole search to load, so it always picks the same spot.
                        if (!world.IsChunkAreaLoaded(cx + dx, 0, cz + dz))
                        {
                            spot = default;
                            return false;
                        }

                        int y = Npcs.StandingHeight(world, cx + dx, cz + dz, b.GroundY - 2, b.GroundY + 2);
                        if (y > 0)
                        {
                            spot = new Vector3(cx + dx + 0.5f, y, cz + dz + 0.5f);
                            return true;
                        }
                    }
                }
            }

            spot = default;
            return false;
        }

        // The faction's scientist stands beside the quartermaster at the base Research picks for
        // them. One whose faction moved them to another base walks out like an old quartermaster.
        // A dead one comes back once the fighting is over.
        private static void UpdateScientist(FactionBase b, Group group, List<EntityCgNpc> scientists, float now)
        {
            bool home = Research.ScientistBase(b.Owner) == b;
            foreach (EntityCgNpc scientist in scientists.Where(s => !home && !leaving.ContainsKey(s.entityId)))
            {
                leaving[scientist.entityId] = (b, now);
                SendAway(scientist, b);
            }

            // This base is home again before they got away: back to work, once their spot can be
            // found (its chunks may not be loaded yet).
            foreach (EntityCgNpc scientist in scientists.Where(s => home && leaving.ContainsKey(s.entityId)))
            {
                if (ScientistSpot(b, out Vector3 post))
                {
                    leaving.Remove(scientist.entityId);
                    scientist.SetPost(post, 1f, false);
                }
            }

            // The new one waits while the old one is still about (at their old base, which sends
            // them off on its own turn here, or on their way out), so there aren't two at once.
            // One that can't get away holds them up for a minute at most.
            World world = GameManager.Instance.World;
            bool oldOneOut = world.Entities.list.OfType<EntityCgNpc>().Any(old => old.Role == NpcRole.Scientist && old.Faction == b.Owner && old.IsAlive()
                && !group.Members.Contains(old.entityId) && (!leaving.TryGetValue(old.entityId, out (FactionBase from, float since) left) || now - left.since < LeavingDeskSeconds));
            if (home && scientists.Count == 0 && !oldOneOut && now - group.LastFight >= FightMemorySeconds && ScientistSpot(b, out Vector3 spot) && !LeavingNear(spot))
            {
                EntityCgNpc scientist = Npcs.Spawn(b.Owner, NpcRole.Scientist, spot);
                scientist?.SetPost(spot, 1f, false);
                Add(group, scientist);
            }
        }

        /// <summary>A base's own quartermaster, scientist or cook, alive and not on the way out, or null.</summary>
        internal static EntityCgNpc StaffOf(FactionBase b, NpcRole role)
        {
            World world = GameManager.Instance.World;
            Group group = groups.Find(g => g.Kind == Kind.Guard && g.Base == b);
            return group?.Members.Select(id => world.GetEntity(id) as EntityCgNpc)
                .FirstOrDefault(n => n != null && n.Role == role && n.IsAlive() && !leaving.ContainsKey(n.entityId));
        }

        /// <summary>
        /// Where the scientist at a base stands now: the post of the one there, or where one
        /// would be put. False when neither is known yet.
        /// </summary>
        internal static bool ScientistAt(FactionBase b, out Vector3 spot)
        {
            World world = GameManager.Instance.World;
            Group group = groups.Find(g => g.Kind == Kind.Guard && g.Base == b);
            EntityCgNpc here = group?.Members.Select(id => world.GetEntity(id) as EntityCgNpc)
                .FirstOrDefault(n => n != null && n.Role == NpcRole.Scientist && n.IsAlive() && !leaving.ContainsKey(n.entityId));
            if (here != null)
            {
                spot = here.Post;
                return true;
            }

            return ScientistSpot(b, out spot);
        }

        /// <summary>
        /// Where a base's scientist stands: the ground-floor spot nearest the middle that's at
        /// least 3 m from the quartermaster's, the same one every time.
        /// </summary>
        internal static bool ScientistSpot(FactionBase b, out Vector3 spot)
        {
            spot = default;
            if (!QuartermasterSpot(b, out Vector3 desk))
            {
                return false;
            }

            World world = GameManager.Instance.World;
            int cx = Mathf.FloorToInt(desk.x), cz = Mathf.FloorToInt(desk.z);
            int reach = Mathf.Max(6, Mathf.FloorToInt(b.Radius * 0.5f));
            for (int r = 3; r <= reach; r++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    for (int dz = -r; dz <= r; dz++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r)
                        {
                            continue;
                        }

                        if (!world.IsChunkAreaLoaded(cx + dx, 0, cz + dz))
                        {
                            return false;
                        }

                        // On the ground floor, as the desk is.
                        int y = Npcs.StandingHeight(world, cx + dx, cz + dz, b.GroundY - 2, b.GroundY + 2);
                        if (y > 0 && b.InCompound(new Vector3(cx + dx + 0.5f, 0f, cz + dz + 0.5f)))
                        {
                            spot = new Vector3(cx + dx + 0.5f, y, cz + dz + 0.5f);
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        // Ground no player can see for reinforcements to come from: inside the walls first, so
        // walls and shut gates don't keep them out, outside if everything inside is in view.
        private static bool HiddenSpot(FactionBase b, out Vector3 spot)
        {
            for (int tries = 0; tries < 12; tries++)
            {
                bool inside = tries < 6;
                bool found = inside
                    ? Npcs.FindFloor(b, 2f, Mathf.Max(4f, b.Radius * 0.8f), out spot)
                    : Npcs.FindGround(b.Center, b.Radius + 20f, b.Radius + 45f, out spot);
                if (found && !Seen(spot, inside ? 15f : 35f))
                {
                    return true;
                }
            }

            spot = default;
            return false;
        }

        // A player is closer than nearest, or within 150 m with a clear line to the spot.
        private static bool Seen(Vector3 spot, float nearest)
        {
            World world = GameManager.Instance.World;
            Vector3 eye = spot + Vector3.up * 1.5f;
            return world.Players.list.Any(p =>
            {
                Vector3 look = eye - p.getHeadPosition();
                return look.sqrMagnitude < nearest * nearest || (look.sqrMagnitude < 150f * 150f
                    && !Voxel.Raycast(world, new Ray(p.getHeadPosition(), look), look.magnitude - 0.5f, -1612492829, 64, 0f));
            });
        }

        private static void SpawnPatrols()
        {
            World world = GameManager.Instance.World;
            int patrolNpcs = groups.Where(g => g.Kind == Kind.Patrol).Sum(g => g.Members.Count);
            foreach (EntityPlayer player in world.Players.list.ToList())
            {
                if (patrolNpcs >= MaxPatrolNpcs * Settings.Patrols || !player.IsAlive() || SpawnGrace.Has(player) || Random.value >= PatrolChance * Settings.Patrols)
                {
                    continue;
                }

                FactionBase nearest = FactionServer.Territory.Nearest(player.position);
                if (nearest == null || nearest.Live || nearest.DistanceTo(player.position) > TerritoryRange)
                {
                    continue;
                }

                // Mostly the faction holding the area, sometimes neutral wanderers.
                Faction faction = nearest.Owner != null && Random.value < 0.7f ? nearest.Owner : null;
                if (!Npcs.FindGround(player.position, 50f, 75f, out Vector3 pos))
                {
                    continue;
                }

                // They walk over to where the player was and look around there.
                Group group = new Group { Kind = Kind.Patrol, Faction = faction, Started = Time.time };
                int size = Random.Range(2, 4);
                for (int i = 0; i < size; i++)
                {
                    EntityCgNpc npc = Npcs.Spawn(faction, i == 0 ? NpcRole.Ranged : (Random.value < 0.5f ? NpcRole.Ranged : NpcRole.Melee), pos + new Vector3(i, 0f, i % 2));
                    npc?.SetPost(player.position, 20f, false);
                    Add(group, npc);
                }

                groups.Add(group);
                patrolNpcs += group.Members.Count;
            }
        }

        /// <summary>
        /// A patrol of <paramref name="faction"/> at <paramref name="pos"/> that walks over to
        /// <paramref name="post"/> and looks around there, like the ones that turn up near
        /// players: the road patrols of Whiteriver's ending (Ending.cs). Returns how many came.
        /// </summary>
        internal static int SpawnPatrol(Faction faction, Vector3 pos, Vector3 post, int size)
        {
            Group group = new Group { Kind = Kind.Patrol, Faction = faction, Started = Time.time };
            for (int i = 0; i < size; i++)
            {
                EntityCgNpc npc = Npcs.Spawn(faction, i == 0 ? NpcRole.Ranged : (Random.value < 0.5f ? NpcRole.Ranged : NpcRole.Melee), pos + new Vector3(i, 0f, i % 2));
                npc?.SetPost(post, 20f, false);
                Add(group, npc);
            }

            if (group.Members.Count > 0)
            {
                groups.Add(group);
            }

            return group.Members.Count;
        }

        /// <summary>Patrol NPCs a faction has out.</summary>
        internal static int PatrolNpcsOf(Faction faction) => groups.Where(g => g.Kind == Kind.Patrol && g.Faction == faction).Sum(g => g.Members.Count);

        /// <summary>
        /// Sends a squad of <paramref name="attacker"/> at a live base. Their kills of its guards
        /// cost it strength, and if it drops to 0 while they're attacking, they take it. Returns
        /// why it couldn't, or null once the raid is on.
        /// </summary>
        internal static string StartRaid(FactionBase target, Faction attacker)
        {
            if (!target.Live)
            {
                return $"Base #{target.Id} isn't live: raids only happen where a player is within {FactionServer.LiveRange:0} m.";
            }

            if (target.Owner == null)
            {
                return $"Base #{target.Id} has fallen, so there's nobody to raid. Give it to a faction first with cg capture.";
            }

            if (target.Owner == attacker)
            {
                return $"{attacker.Name} already holds base #{target.Id}.";
            }

            if (target.RaidingFaction != null)
            {
                return $"{target.RaidingFaction.Name} is already raiding base #{target.Id}.";
            }

            if (FactionServer.IsBroken(attacker))
            {
                return $"{attacker.Name} has no bases left, so nobody to send.";
            }

            // Posted on the quartermaster's spot, the ground floor nearest the middle: a raider
            // away from its post heads for a spot near it with floor to stand on, and a base's
            // middle may have none (a fort whose middle is a courtyard or a roof), which left raiders
            // standing at its walls.
            // The spot needs the base loaded; until it is, the middle, and UpdateRaids moves them.
            bool desk = QuartermasterSpot(target, out Vector3 spot);
            string why = SpawnRaid(target, attacker, 3 + Mathf.FloorToInt(Random.value * 3), false, desk ? spot : target.Center, Mathf.Max(5f, target.Radius * 0.6f), !desk);
            if (why == null)
            {
                AnnounceRaid(target, attacker);
            }

            return why;
        }

        private static void AnnounceRaid(FactionBase target, Faction attacker) => Standing.Announce($"{attacker.Name} fighters are attacking {target.Label}!");

        /// <summary>A raid contract's squad as its contract sees it.</summary>
        internal readonly struct Squad
        {
            internal readonly List<EntityAlive> Fighters;
            // Still at the rally point, not attacking yet.
            internal readonly bool Waiting;
            internal readonly Vector3 Rally;

            internal Squad(List<EntityAlive> fighters, bool waiting, Vector3 rally)
            {
                Fighters = fighters;
                Waiting = waiting;
                Rally = rally;
            }
        }

        private static Group SquadGroup(FactionBase target, Faction giver) => groups.Find(g => g.Kind == Kind.Raid && g.Contract && g.Base == target && g.Faction == giver);

        /// <summary>The squad a faction has out for its raid contract at a base, or null.</summary>
        internal static Squad? SquadAt(FactionBase target, Faction giver)
        {
            Group group = SquadGroup(target, giver);
            return group == null ? (Squad?)null
                : new Squad(group.Members.Select(id => GameManager.Instance.World.GetEntity(id) as EntityAlive).Where(e => e != null && e.IsAlive()).ToList(), group.Waiting, group.Rally);
        }

        /// <summary>Fighters in a raid contract's squad: 5 at a tier 1 base to 9 at a tier 5.</summary>
        internal static int SquadSize(FactionBase target) => 4 + target.Tier;

        /// <summary>
        /// Sends the squad of a raid contract: it gathers in front of the base's gate, out of its
        /// sentries' sight, until <see cref="SetOff"/>. Everyone with the same contract shares it. With
        /// the base in a fight already it comes in closer, within reach of <paramref name="holder"/>,
        /// and attacks at once. False when none came: one is out, the last was wiped out a moment
        /// ago, the faction is broken, or the ground isn't loaded yet.
        /// </summary>
        internal static bool GatherSquad(FactionBase target, Faction giver, EntityPlayer holder, bool fighting)
        {
            if (!target.Live || SquadGroup(target, giver) != null || FactionServer.IsBroken(giver)
                || (nextSquads.TryGetValue((giver.Index, target.Id), out float next) && Time.time < next))
            {
                return false;
            }

            if (!(fighting ? FightSpot(target, holder, out Vector3 pos) : RallySpot(target, out pos)))
            {
                return false;
            }

            Group group = new Group { Kind = Kind.Raid, Faction = giver, Base = target, Started = Time.time, Contract = true, Waiting = true, Rally = pos };
            SpawnRaiders(group, SquadSize(target), pos);
            if (group.Members.Count == 0)
            {
                return false;
            }

            groups.Add(group);
            Debug.Log($"[ContestedGround] {giver.Name} contract squad for base #{target.Id}: {group.Members.Count} fighters at {pos}");
            if (fighting)
            {
                SetOff(target, giver, holder);
            }

            return true;
        }

        private static bool RallySpot(FactionBase target, out Vector3 pos)
        {
            if (Npcs.FindBeforeGate(target, RallyMin, RallyMax, 35f, 20, out pos, SquadRise))
            {
                return true;
            }

            // No such ground there, rather than not loaded yet: any height, then any side, will do.
            Vector3 front = target.Rally;
            return GameManager.Instance.World.IsChunkAreaLoaded(Mathf.FloorToInt(front.x), 0, Mathf.FloorToInt(front.z))
                && (Npcs.FindBeforeGate(target, RallyMin, RallyMax, 35f, 20, out pos) || Npcs.FindGround(target.Center, target.Radius + RallyMin, target.Radius + RallyMax, out pos));
        }

        // Where a squad joins a fight that's on: in front of the gate like any raid if that's within
        // the holder's reach, else on ground near the holder that no player sees, or behind their back.
        private static bool FightSpot(FactionBase target, EntityPlayer holder, out Vector3 pos)
        {
            if (Npcs.FindBeforeGate(target, 35f, 55f, 35f, 20, out pos, SquadRise) && InReach(pos, holder))
            {
                return true;
            }

            Vector3 ahead = Quaternion.Euler(0f, holder.rotation.y, 0f) * Vector3.forward;
            for (int tries = 0; tries < 8; tries++)
            {
                // Any height once there's nothing level.
                if (Npcs.FindGround(holder.position, 25f, 50f, out pos) && !target.InCompound(pos, 5f) && (tries >= 6 || Mathf.Abs(pos.y - holder.position.y) <= SquadRise)
                    && (Vector3.Dot(pos - holder.position, ahead) < 0f || !Seen(pos, 20f)))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool InReach(Vector3 pos, EntityPlayer holder) => (pos - holder.position).sqrMagnitude <= SquadReach * SquadReach;

        /// <summary>
        /// Sends a waiting contract squad into the base. One out of <paramref name="holder"/>'s
        /// reach, who opened fire from another side, is swapped for one near them first. Does
        /// nothing yet when there's no spot for that: the caller tries again.
        /// </summary>
        internal static bool SetOff(FactionBase target, Faction giver, EntityPlayer holder)
        {
            Group group = SquadGroup(target, giver);
            if (group == null || !group.Waiting)
            {
                return false;
            }

            World world = GameManager.Instance.World;
            if (!group.Members.Any(id => world.GetEntity(id) is EntityAlive e && InReach(e.position, holder)))
            {
                if (!FightSpot(target, holder, out Vector3 near))
                {
                    return false;
                }

                int size = group.Members.Count;
                Despawn(group);
                SpawnRaiders(group, size, near);
                Debug.Log($"[ContestedGround] {giver.Name} contract squad for base #{target.Id} joins its holder at {near}");
            }

            group.Waiting = false;
            // At the middle until the quartermaster's spot loads, as in StartRaid.
            bool desk = QuartermasterSpot(target, out Vector3 spot);
            group.DeskPending = !desk;
            PostRaiders(group, desk ? spot : target.Center);
            target.RaidingFaction ??= giver;
            FactionServer.Changed();
            AnnounceRaid(target, giver);
            return true;
        }

        private static void PostRaiders(Group group, Vector3 post)
        {
            float radius = Mathf.Max(5f, group.Base.Radius * 0.6f);
            foreach (int id in group.Members)
            {
                (GameManager.Instance.World.GetEntity(id) as EntityCgNpc)?.SetPost(post, radius, true);
            }
        }

        // Two gunners to each fighter with a club, each on the ground where they stand: one put into a
        // slope falls out of the world. Without a post they stay where they are.
        private static void SpawnRaiders(Group group, int size, Vector3 pos)
        {
            for (int i = 0; i < size; i++)
            {
                Add(group, Npcs.Spawn(group.Faction, i % 3 == 2 ? NpcRole.Melee : NpcRole.Ranged, Npcs.Beside(pos, new Vector3(i % 3, 0f, i / 3))));
            }
        }

        /// <summary>
        /// Sends a wave of <paramref name="attacker"/> at the base where the cure is being made
        /// (Cure.cs). Unlike a war raid, several factions can be at it at once and it lasts the
        /// night. Returns why it couldn't, or null.
        /// </summary>
        internal static string StartCureRaid(FactionBase target, Faction attacker, int size)
        {
            if (!target.Live)
            {
                return $"Base #{target.Id} isn't live.";
            }

            if (target.Owner == null || target.Owner == attacker || attacker.IsAllyOf(target.Owner))
            {
                return $"{attacker.Name} has no reason to attack base #{target.Id}.";
            }

            if (FactionServer.IsBroken(attacker))
            {
                return $"{attacker.Name} has no bases left, so nobody to send.";
            }

            // They go for the scientist: the cure is what they're after, and the spot is on the
            // ground floor, which a base's middle may not have.
            return ScientistAt(target, out Vector3 scientist)
                ? SpawnRaid(target, attacker, size, true, scientist, 10f)
                : SpawnRaid(target, attacker, size, true, target.Center, Mathf.Max(5f, target.Radius * 0.6f));
        }

        /// <summary>Raiders a faction has alive at the cure's base.</summary>
        internal static int CureRaiders(Faction attacker) => groups.Where(g => g.Kind == Kind.Raid && g.Cure && g.Faction == attacker).Sum(g => g.Members.Count);

        /// <summary>The cure's night is over: its raiders are a raid no longer (UpdateRaids).</summary>
        internal static void EndCureRaids()
        {
            foreach (Group group in groups.Where(g => g.Kind == Kind.Raid && g.Cure))
            {
                EndRaid(group, quietly: true);
            }
        }

        /// <summary>
        /// Spawns a raid squad outside <paramref name="target"/>, posted on <paramref name="post"/>: in
        /// front of the gate, the way in, or on any side if there's nowhere to put them there (the
        /// ground isn't loaded, or players are all over it).
        /// </summary>
        private static string SpawnRaid(FactionBase target, Faction attacker, int size, bool cure, Vector3 post, float radius, bool deskPending = false)
        {
            if (!Npcs.FindBeforeGate(target, 35f, 55f, 35f, 20, out Vector3 pos) &&
                !Npcs.FindGround(target.Center, target.Radius + 35f, target.Radius + 55f, out pos))
            {
                return "No loaded ground near the base to spawn the raiders on.";
            }

            Group group = new Group { Kind = Kind.Raid, Faction = attacker, Base = target, Started = Time.time, Cure = cure, DeskPending = deskPending };
            SpawnRaiders(group, size, pos);
            foreach (int id in group.Members)
            {
                (GameManager.Instance.World.GetEntity(id) as EntityCgNpc)?.SetPost(post, radius, true);
            }

            if (group.Members.Count == 0)
            {
                return "The raiders failed to spawn.";
            }

            groups.Add(group);
            // Who takes the base if it drops to 0 with nobody else credited. On the cure's night,
            // the first wave's faction until its raids are over.
            if (target.RaidingFaction == null || !cure)
            {
                target.RaidingFaction = attacker;
            }

            FactionServer.Changed();
            Debug.Log($"[ContestedGround] {attacker.Name} {(cure ? "cure " : "")}raid on base #{target.Id}: {group.Members.Count} fighters at {pos}");
            return null;
        }

        private static void UpdateRaids(float now)
        {
            foreach (Group group in groups.Where(g => g.Kind == Kind.Raid).ToList())
            {
                // Over once nobody the raiders could take it from holds it, or their own side has
                // no base left to take it for.
                Faction owner = group.Base.Owner;
                bool timeUp = group.Cure ? !(Research.Race.Night && Research.Race.MakerBaseId == group.Base.Id)
                    : group.Contract ? !Contracts.RaidHeld(group.Faction, group.Base)
                    : now - group.Started > RaidSeconds;
                // A cure raid whose base stops being live is despawned with it (DespawnFarAway),
                // not left out as a patrol the cap doesn't count.
                bool over = group.Members.Count == 0 || timeUp || owner == null || owner == group.Faction || group.Faction.IsAllyOf(owner) || (!group.Base.Live && !group.Cure)
                    || FactionServer.IsBroken(group.Faction);
                if (over)
                {
                    if (group.Contract && group.Members.Count == 0 && !group.Strayed)
                    {
                        nextSquads[(group.Faction.Index, group.Base.Id)] = now + NextSquadSeconds;
                        Contracts.SquadLost(group.Faction, group.Base);
                    }

                    EndRaid(group, quietly: group.Cure || group.Waiting || group.Strayed);
                }
                else if (group.DeskPending && QuartermasterSpot(group.Base, out Vector3 desk))
                {
                    group.DeskPending = false;
                    PostRaiders(group, desk);
                }
            }
        }

        private static void EndRaid(Group group, bool quietly)
        {
            // The cure's waves come and go all night: the base stays raided while another is on.
            if (group.Base.RaidingFaction == group.Faction && !groups.Any(g => g != group && g.Kind == Kind.Raid && !g.Waiting && g.Base == group.Base && g.Faction == group.Faction && g.Members.Count > 0))
            {
                Group other = groups.FirstOrDefault(g => g != group && g.Kind == Kind.Raid && !g.Waiting && g.Base == group.Base && g.Members.Count > 0);
                group.Base.RaidingFaction = other?.Faction;
                FactionServer.Changed();
                if (!quietly && group.Members.Count == 0 && group.Base.Owner != group.Faction)
                {
                    Standing.Announce($"The attack by {group.Faction.Name} on {group.Base.Label} was beaten back.");
                }
            }

            // The cure's raiders were posted on the scientist: once its night is over they walk out
            // of the base, then stay around as a patrol until players leave.
            if (group.Cure)
            {
                World world = GameManager.Instance.World;
                foreach (int id in group.Members)
                {
                    if (world.GetEntity(id) is EntityCgNpc raider)
                    {
                        raider.HuntTarget = null;
                        SendAway(raider, group.Base);
                    }
                }
            }

            // Survivors stay around as a patrol until players leave.
            group.Kind = Kind.Patrol;
            group.Cure = group.Contract = group.Waiting = false;
        }

        /// <summary>Below this level, hunt squads leave a player alone unless they hurt a faction NPC first.</summary>
        internal const int MinHuntLevel = 5;

        /// <summary>Whether hunt squads may go after the player: from level 5, or once they've hurt a faction NPC.</summary>
        internal static bool Huntable(EntityPlayer player) =>
            player.Progression == null || player.Progression.Level >= MinHuntLevel || PlayerStore.Of(player).Instigated;

        /// <summary>
        /// The player hurt a faction NPC. That ends their protection from hunt squads below level 5
        /// for good, with every faction: it's saved, so relogging or a restart doesn't reset it.
        /// Recorded at any level, since a Permadeath death puts a player back to level 1 while
        /// their faction record stays.
        /// </summary>
        internal static void Instigated(EntityPlayer player)
        {
            if (!PlayerStore.Active)
            {
                return;
            }

            PlayerRecord record = PlayerStore.Of(player);
            if (record.Instigated)
            {
                return;
            }

            record.Instigated = true;
            WorldSave.Later();
            Debug.Log($"[ContestedGround] {player.EntityName} attacked a faction NPC: hunt squads may come for them before level {MinHuntLevel}");
        }

        private static void SpawnHunts(float now)
        {
            if (Settings.Hunts <= 0f)
            {
                return;
            }

            foreach (EntityPlayer player in GameManager.Instance.World.Players.list.ToList())
            {
                // Not while a hunt is on, nor while survivors of the last one are still around.
                if (!player.IsAlive() || player.IsIgnoredByAI() || SpawnGrace.Has(player) || !Huntable(player) || groups.Any(g => g.Target == player.entityId && g.Members.Count > 0))
                {
                    continue;
                }

                foreach (Faction faction in Factions.All)
                {
                    int standing = Standing.Get(player, faction);
                    if (Factions.RankOf(standing) != Rank.Hostile
                        || (huntCooldowns.TryGetValue((player.entityId, faction.Index), out float allowed) && now < allowed))
                    {
                        continue;
                    }

                    FactionBase home = FactionServer.Territory.Bases
                        .Where(b => b.Owner == faction)
                        .OrderBy(b => b.DistanceTo(player.position))
                        .FirstOrDefault();
                    if (home == null || home.DistanceTo(player.position) > HuntRange)
                    {
                        continue;
                    }

                    // From 5% a check at -50 to 35% at -100. Bandits start at -60, about 11%:
                    // roughly one squad per 20 minutes near their land.
                    float chance = (0.05f + 0.3f * Mathf.InverseLerp(-50f, -100f, standing)) * Settings.Hunts;
                    if (Random.value < chance && StartHunt(player, faction, home) == null)
                    {
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Sends a squad of <paramref name="faction"/> after <paramref name="player"/>, coming from
        /// the direction of <paramref name="from"/>. Returns why it couldn't, or null once it's on.
        /// </summary>
        internal static string StartHunt(EntityPlayer player, Faction faction, FactionBase from)
        {
            if (FactionServer.IsBroken(faction))
            {
                return $"{faction.Name} has no bases left, so nobody to send.";
            }

            Vector3 toward = from.Center - player.position;
            toward.y = 0f;
            if (toward.sqrMagnitude < 1f)
            {
                Vector2 random = Random.insideUnitCircle.normalized;
                toward = new Vector3(random.x, 0f, random.y);
            }

            if (!Npcs.FindGround(player.position + toward.normalized * 70f, 0f, 20f, out Vector3 pos))
            {
                return "No loaded ground near the player to spawn the hunters on.";
            }

            Group group = new Group { Kind = Kind.Hunt, Faction = faction, Target = player.entityId, Started = Time.time };
            int size = 2 + Random.Range(0, 3);
            for (int i = 0; i < size; i++)
            {
                EntityCgNpc hunter = Npcs.Spawn(faction, i == 0 || Random.value < 0.6f ? NpcRole.Ranged : NpcRole.Melee, pos + new Vector3(i % 2, 0f, i / 2));
                hunter?.SetPost(player.position, 8f, false, true);
                Add(group, hunter);
            }

            if (group.Members.Count == 0)
            {
                return "The hunters failed to spawn.";
            }

            groups.Add(group);
            huntCooldowns[(player.entityId, faction.Index)] = Time.time + HuntCooldownSeconds;
            player.Buffs.SetCustomVar(HuntedCVar, faction.Index);
            Debug.Log($"[ContestedGround] {faction.Name} hunt after {player.EntityName}: {group.Members.Count} fighters at {pos}");
            Standing.Notify(player, $"{faction.Name} sent a squad to hunt you down.");
            return null;
        }

        private static void UpdateHunts(float now)
        {
            World world = GameManager.Instance.World;
            foreach (Group group in groups.Where(g => g.Kind == Kind.Hunt).ToList())
            {
                EntityPlayer player = world.GetEntity(group.Target) as EntityPlayer;
                bool lost = player != null && group.Members.All(id => !(world.GetEntity(id) is Entity npc) || (npc.position - player.position).sqrMagnitude > HuntLoseRange * HuntLoseRange);
                bool broken = FactionServer.IsBroken(group.Faction);
                bool over = group.Members.Count == 0 || player == null || !player.IsAlive() || lost
                    || now - group.Started > HuntSeconds || Standing.RankWith(player, group.Faction) != Rank.Hostile || broken;
                if (!over)
                {
                    // Keep them searching toward the player. Close in, they know where the player
                    // is and go for them, seen or not.
                    foreach (int id in group.Members)
                    {
                        if (world.GetEntity(id) is EntityCgNpc hunter)
                        {
                            hunter.SetPost(player.position, 8f, false, true);
                            hunter.HuntTarget = (hunter.position - player.position).sqrMagnitude < HuntEngageRange * HuntEngageRange ? player : null;
                        }
                    }

                    continue;
                }

                if (player != null)
                {
                    if (Mathf.RoundToInt(player.Buffs.GetCustomVar(HuntedCVar)) == group.Faction.Index)
                    {
                        player.Buffs.SetCustomVar(HuntedCVar, 0f);
                    }

                    if (group.Members.Count == 0 && player.IsAlive())
                    {
                        Standing.Notify(player, $"You fought off the hunters {group.Faction.Name} sent.");
                    }
                    else if (broken && player.IsAlive())
                    {
                        Standing.Notify(player, $"The hunters {group.Faction.Name} sent are breaking off: {group.Faction.Name} lost their last base.");
                    }
                }

                // Called off: they stop closing in on the player they knew was near, and fight
                // only what's already on them.
                if (broken)
                {
                    foreach (int id in group.Members)
                    {
                        if (world.GetEntity(id) is EntityCgNpc hunter)
                        {
                            // Still closing in gets the same grace as a fight that just ended.
                            if (hunter.HuntTarget != null)
                            {
                                lastEngaged[id] = now;
                            }

                            hunter.HuntTarget = null;
                        }
                    }
                }

                // Survivors stay around as a patrol until players leave.
                group.Kind = Kind.Patrol;
            }
        }

        private static void DespawnFarAway()
        {
            World world = GameManager.Instance.World;
            List<EntityPlayer> players = world.Players.list;
            foreach (Group group in groups.Where(g => g.Kind != Kind.Guard && g.Kind != Kind.Hunt))
            {
                // A raid lasts as long as its base is live, wherever the players stand.
                if (group.Kind == Kind.Raid)
                {
                    if (!group.Base.Live)
                    {
                        Despawn(group);
                    }

                    continue;
                }

                // Patrols (left-over raiders and hunters among them) that have been around a while
                // go once nobody is close, so they don't pile up around a player who stays put.
                // A broken faction's people near players are DisbandBroken's: they finish their fight.
                // Leaving quartermasters are SendOffLeaving's.
                bool stale = Time.time - group.Started > PatrolSeconds && !FactionServer.IsBroken(group.Faction);
                float range = stale ? StalePatrolRange : DespawnRange;
                foreach (int id in group.Members.ToList())
                {
                    // Not while down: that one bleeds out (and costs whoever downed it) or gets up.
                    if (!leaving.ContainsKey(id) && world.GetEntity(id) is EntityAlive npc && !Downed.IsDowned(npc)
                        && !players.Any(p => (p.position - npc.position).sqrMagnitude < range * range))
                    {
                        npc.ForceDespawn();
                        group.Members.Remove(id);
                    }
                }
            }
        }

        /// <summary>
        /// Quartermasters of a base that changed hands go once they're out of any fight and no
        /// player can see them, like a broken faction's stragglers.
        /// </summary>
        private static void SendOffLeaving(float now)
        {
            World world = GameManager.Instance.World;
            foreach (KeyValuePair<int, (FactionBase from, float since)> entry in leaving.ToList())
            {
                int id = entry.Key;
                if (!(world.GetEntity(id) is EntityCgNpc npc) || npc.IsDead())
                {
                    leaving.Remove(id);
                }
                else if (Withdraws(npc, now))
                {
                    npc.ForceDespawn();
                    leaving.Remove(id);
                    lastEngaged.Remove(id);
                    groups.ForEach(g => g.Members.Remove(id));
                }
                else if (entry.Value.from.InCompound(npc.Post, 2f))
                {
                    // No ground outside the base was found (or loaded) yet: try again.
                    SendAway(npc, entry.Value.from);
                }
            }
        }

        // Posts a leaving quartermaster on open ground outside their old base.
        private static void SendAway(EntityCgNpc keeper, FactionBase b)
        {
            // The search is a ring, the compound a rectangle: its corners reach into the ring.
            for (int tries = 0; tries < 6; tries++)
            {
                if (Npcs.FindGround(b.Center, b.Radius + 15f, b.Radius + 30f, out Vector3 away) && !b.InCompound(away, 5f))
                {
                    keeper.SetPost(away, 3f, false);
                    return;
                }
            }
        }

        // Whether an old quartermaster still stands at this desk, for a little while after leaving
        // started. One that can't get away doesn't keep the new owner's from coming for long.
        private static bool LeavingNear(Vector3 desk)
        {
            World world = GameManager.Instance.World;
            float now = Time.time;
            return leaving.Any(entry => now - entry.Value.since < LeavingDeskSeconds
                && world.GetEntity(entry.Key) is EntityAlive npc && (npc.position - desk).sqrMagnitude < 9f);
        }

        /// <summary>
        /// A faction with no base left pulls its people out. Its guards became patrols when their
        /// base fell, and its raids and hunts end, so they're all patrols here. Anyone fighting
        /// keeps their side and finishes the fight; the rest, and the fighters once they've
        /// disengaged, despawn where no player can see them.
        /// </summary>
        private static void DisbandBroken(float now)
        {
            World world = GameManager.Instance.World;
            foreach (Group group in groups.Where(g => g.Faction != null && FactionServer.IsBroken(g.Faction)))
            {
                int left = 0;
                foreach (int id in group.Members.ToList())
                {
                    if (!(world.GetEntity(id) is EntityAlive npc) || !Withdraws(npc, now))
                    {
                        continue;
                    }

                    npc.ForceDespawn();
                    group.Members.Remove(id);
                    lastEngaged.Remove(id);
                    left++;
                }

                if (left > 0)
                {
                    Debug.Log($"[ContestedGround] {left} {group.Faction.Name} fighters left unseen ({group.Members.Count} still fighting): no bases left");
                }
            }

            if (lastEngaged.Count > 0)
            {
                foreach (int id in lastEngaged.Keys.Where(id => !(world.GetEntity(id) is EntityAlive alive) || alive.IsDead()).ToList())
                {
                    lastEngaged.Remove(id);
                }
            }
        }

        /// <summary>
        /// Whether a broken faction's NPC should go now: not in a fight (a living target or
        /// attacker within reach) nor out of one for less than <see cref="DisengageSeconds"/>,
        /// and where no player can see it. The caller despawns it.
        /// </summary>
        internal static bool Withdraws(EntityAlive npc, float now)
        {
            bool Near(EntityAlive other) => other != null && other.IsAlive() && (other.position - npc.position).sqrMagnitude < FightReach * FightReach;
            if (Near(npc.GetAttackTarget()) || Near(npc.GetRevengeTarget()))
            {
                lastEngaged[npc.entityId] = now;
                return false;
            }

            return !(lastEngaged.TryGetValue(npc.entityId, out float last) && now - last < DisengageSeconds) && !Seen(npc.position, StragglerSeenRange);
        }

        private static void Add(Group group, EntityAlive npc)
        {
            if (npc != null)
            {
                group.Members.Add(npc.entityId);
            }
        }

        private static void Despawn(Group group)
        {
            World world = GameManager.Instance.World;
            foreach (int id in group.Members)
            {
                (world.GetEntity(id) as EntityAlive)?.ForceDespawn();
            }

            group.Members.Clear();
        }

        /// <summary>
        /// Vanilla runs full AI only for the 20 entities nearest each player and the rest at a
        /// tenth, so with a garrison and a horde about, raiders out at the walls barely move.
        /// Raiders always run full AI, so the attack comes. Raid squads are a handful of NPCs.
        /// </summary>
        [HarmonyLib.HarmonyPatch(typeof(World), nameof(World.EntityActivityUpdate))]
        private static class RaidersAwake
        {
            private static void Postfix(World __instance)
            {
                foreach (Group group in groups)
                {
                    if (group.Kind != Kind.Raid)
                    {
                        continue;
                    }

                    foreach (int id in group.Members)
                    {
                        if (__instance.GetEntity(id) is EntityAlive raider)
                        {
                            raider.aiActiveScale = 1f;
                        }
                    }
                }
            }
        }
    }
}
