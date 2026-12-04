using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Keeps NPCs only where players can see them. Server only.
    ///
    /// - Guards stand at each live base, more of them the stronger the base is.
    /// - Patrols of the local faction, or neutral wanderers, turn up near players in
    ///   faction territory.
    /// - Raid squads attack a live base when the war picks it as a target.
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
        }

        private sealed class Group
        {
            internal Kind Kind;
            internal Faction Faction;
            internal FactionBase Base;
            internal readonly List<int> Members = new List<int>();
            internal float Started;
        }

        private const float UpdateSeconds = 3f;
        private const float PatrolCheckSeconds = 90f;
        private const float PatrolChance = 0.35f;
        private const float TerritoryRange = 900f;
        private const float DespawnRange = 180f;
        private const int MaxPatrolNpcs = 12;
        private const float RaidSeconds = 600f;

        private static readonly List<Group> groups = new List<Group>();
        private static float nextUpdate;
        private static float nextPatrolCheck;

        internal static void Clear()
        {
            groups.Clear();
        }

        /// <summary>Number of NPCs this spawner has alive, for the status command.</summary>
        internal static string Summary()
        {
            World world = GameManager.Instance.World;
            int Count(Kind kind) => groups.Where(g => g.Kind == kind).Sum(g => g.Members.Count(id => world.GetEntity(id) != null));
            return $"{Count(Kind.Guard)} guards, {Count(Kind.Patrol)} patrol NPCs, {Count(Kind.Raid)} raiders";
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
                group.Members.RemoveAll(id => !(world.GetEntity(id) is EntityAlive alive) || alive.IsDead());
            }

            UpdateGuards();
            UpdateRaids(now);
            if (now >= nextPatrolCheck)
            {
                nextPatrolCheck = now + PatrolCheckSeconds;
                SpawnPatrols();
            }

            DespawnFarAway();
            groups.RemoveAll(g => g.Members.Count == 0 && g.Kind != Kind.Guard);
        }

        /// <summary>Guards a live base should have: 2 plus 1 per 25 strength, none once it falls.</summary>
        internal static int GuardsFor(FactionBase b) => b.Owner == null ? 0 : 2 + Mathf.FloorToInt(b.Strength / 25f);

        private static void UpdateGuards()
        {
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
                    // The base changed hands. The old guards stay to fight it out; new ones come for the new owner.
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

                // Top up slowly, one at a time, so killing guards matters. No reinforcements while a
                // player is working a contract here.
                if (group.Members.Count < GuardsFor(b) && !Contracts.UnderContract(b) && Npcs.FindGround(b.Center, 2f, Mathf.Max(4f, b.Radius * 0.8f), out Vector3 pos))
                {
                    NpcRole role = Random.value < 0.6f ? NpcRole.Ranged : NpcRole.Melee;
                    Add(group, Npcs.Spawn(b.Owner, role, pos));
                }
            }
        }

        private static void SpawnPatrols()
        {
            World world = GameManager.Instance.World;
            int patrolNpcs = groups.Where(g => g.Kind == Kind.Patrol).Sum(g => g.Members.Count);
            foreach (EntityPlayer player in world.Players.list.ToList())
            {
                if (patrolNpcs >= MaxPatrolNpcs * Settings.Patrols || !player.IsAlive() || Random.value >= PatrolChance * Settings.Patrols)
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

                Group group = new Group { Kind = Kind.Patrol, Faction = faction, Started = Time.time };
                int size = Random.Range(2, 4);
                for (int i = 0; i < size; i++)
                {
                    Add(group, Npcs.Spawn(faction, i == 0 ? NpcRole.Ranged : (Random.value < 0.5f ? NpcRole.Ranged : NpcRole.Melee), pos + new Vector3(i, 0f, i % 2)));
                }

                foreach (int id in group.Members)
                {
                    (world.GetEntity(id) as EntityAlive)?.SetInvestigatePosition(player.position, 1200, isAlert: false);
                }

                groups.Add(group);
                patrolNpcs += group.Members.Count;
            }
        }

        /// <summary>
        /// Sends a squad of <paramref name="attacker"/> at a live base. Their kills of its guards
        /// cost it strength, and if it drops to 0 while they're attacking, they take it.
        /// </summary>
        internal static bool StartRaid(FactionBase target, Faction attacker)
        {
            if (target.RaidingFaction != null || !Npcs.FindGround(target.Center, 60f, 80f, out Vector3 pos))
            {
                return false;
            }

            Group group = new Group { Kind = Kind.Raid, Faction = attacker, Base = target, Started = Time.time };
            int size = 3 + Mathf.FloorToInt(Random.value * 3);
            for (int i = 0; i < size; i++)
            {
                Add(group, Npcs.Spawn(attacker, i % 3 == 2 ? NpcRole.Melee : NpcRole.Ranged, pos + new Vector3(i % 3, 0f, i / 3)));
            }

            if (group.Members.Count == 0)
            {
                return false;
            }

            groups.Add(group);
            target.RaidingFaction = attacker;
            Debug.Log($"[ContestedGround] {attacker.Name} raid on base #{target.Id}: {group.Members.Count} fighters at {pos}");
            Standing.Announce($"{attacker.Name} fighters are attacking {target.Label}!");
            return true;
        }

        private static void UpdateRaids(float now)
        {
            World world = GameManager.Instance.World;
            foreach (Group group in groups.Where(g => g.Kind == Kind.Raid).ToList())
            {
                bool over = group.Members.Count == 0 || now - group.Started > RaidSeconds || group.Base.Owner == group.Faction || !group.Base.Live;
                if (over)
                {
                    if (group.Base.RaidingFaction == group.Faction)
                    {
                        group.Base.RaidingFaction = null;
                        if (group.Members.Count == 0 && group.Base.Owner != group.Faction)
                        {
                            Standing.Announce($"The {group.Faction.Name} attack on {group.Base.Label} was beaten back.");
                        }
                    }

                    // Survivors stay around as a patrol until players leave.
                    group.Kind = Kind.Patrol;
                    continue;
                }

                // Keep them heading for the base; seeing a target overrides this, which is what we want.
                foreach (int id in group.Members)
                {
                    if (world.GetEntity(id) is EntityAlive npc && npc.GetAttackTarget() == null)
                    {
                        npc.SetInvestigatePosition(group.Base.Center, 600, isAlert: true);
                    }
                }
            }
        }

        private static void DespawnFarAway()
        {
            World world = GameManager.Instance.World;
            List<EntityPlayer> players = world.Players.list;
            foreach (Group group in groups.Where(g => g.Kind != Kind.Guard))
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

                foreach (int id in group.Members.ToList())
                {
                    if (world.GetEntity(id) is EntityAlive npc && !players.Any(p => (p.position - npc.position).sqrMagnitude < DespawnRange * DespawnRange))
                    {
                        npc.ForceDespawn();
                        group.Members.Remove(id);
                    }
                }
            }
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
    }
}
