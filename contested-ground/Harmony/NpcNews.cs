using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ContestedGround
{
    internal enum NewsKind
    {
        // A base changed hands: By took it from From (null if it had fallen).
        Taken,
        // A base fell: From lost it and nobody holds it.
        Fell,
        // A base lost strength or came under a raid. By is the raider, or null (zombies, a blood moon).
        Attacked,
        // A special zombie turned up near a base.
        Special,
    }

    /// <summary>Something NPCs can talk about.</summary>
    internal sealed class NewsEvent
    {
        internal int Id;
        internal NewsKind Kind;
        internal int BaseId;
        internal Faction By;
        internal Faction From;
        // Their names then: a player faction's slot can be founded again by someone else.
        internal string ByName;
        internal string FromName;
        // The special's name ("Tank") for Special.
        internal string Special;
        // When, in Time.time and in world time (for "last night", "two days ago").
        internal float At;
        internal ulong WorldTime;
        internal Vector3 Where;
    }

    /// <summary>
    /// What NPCs have heard (server only): bases that changed hands, fell or were attacked,
    /// specials seen near bases, squad mates who died, and when the next blood moon is. It
    /// watches the territory itself, by comparing each base with how it was a few seconds ago, so
    /// the war code doesn't have to report to it: it looks after every FactionServer update and
    /// round of the distant war (Harmony postfixes on both). In the distant war only changes of
    /// owner are news; its raids cost the attacking base strength too, which would read as an
    /// attack. Nothing is saved: after a restart, the news starts again.
    /// </summary>
    internal static class NpcNews
    {
        private const float PollSeconds = 5f;
        private const int Keep = 40;
        // Special sightings kept, apart from the rest, so a busy blood moon doesn't push out a
        // capture before anyone mentions it.
        private const int KeepSpecials = 10;
        // A drop in strength this big between two looks counts as an attack.
        private const float AttackDrop = 3f;
        // Attacks on one base this close together are one piece of news.
        private const float AttackMergeSeconds = 300f;

        internal static readonly List<NewsEvent> Events = new List<NewsEvent>();

        private struct Seen
        {
            internal Faction Owner;
            internal float Strength;
            internal Faction Raider;
        }

        private static readonly Dictionary<int, Seen> bases = new Dictionary<int, Seen>();
        private static readonly HashSet<int> specialsSeen = new HashSet<int>();
        private static Territory watched;
        private static float nextPoll;
        private static int nextId = 1;

        internal static void Update()
        {
            if (Time.time >= nextPoll)
            {
                Poll(attacks: true);
            }
        }

        // Compares the bases with the last look. attacks: whether a strength drop counts as one.
        private static void Poll(bool attacks)
        {
            float now = Time.time;
            if (!FactionServer.Running)
            {
                return;
            }

            nextPoll = now + PollSeconds;
            Territory territory = FactionServer.Territory;
            // A rebuilt map (cg rebuild, a new world) has new bases; start again from it.
            if (territory != watched)
            {
                Clear();
                TalkLines.Clear();
                watched = territory;
            }

            World world = GameManager.Instance.World;
            foreach (FactionBase b in territory.Bases)
            {
                Seen now2 = new Seen { Owner = b.Owner, Strength = b.Strength, Raider = b.RaidingFaction };
                if (bases.TryGetValue(b.Id, out Seen was))
                {
                    if (was.Owner != b.Owner)
                    {
                        Add(b.Owner != null ? NewsKind.Taken : NewsKind.Fell, b, b.Owner, was.Owner, world);
                    }
                    else if (attacks && b.Owner != null && (b.Strength <= was.Strength - AttackDrop || (b.RaidingFaction != null && was.Raider == null)))
                    {
                        Attacked(b, b.RaidingFaction ?? was.Raider, world);
                    }
                }

                bases[b.Id] = now2;
            }

            foreach (Entity entity in world.Entities.list)
            {
                // Seen once it's near a base, not before.
                if (entity is EntityAlive alive && alive.IsAlive() && SpecialZombies.IsSpecial(alive) && !specialsSeen.Contains(alive.entityId))
                {
                    FactionBase near = territory.Nearest(alive.position);
                    if (near != null && near.DistanceTo(alive.position) <= near.Radius + 150f)
                    {
                        specialsSeen.Add(alive.entityId);
                        NewsEvent e = Add(NewsKind.Special, near, null, near.Owner, world);
                        e.Special = SpecialZombies.NameOf(alive);
                        e.Where = alive.position;
                    }
                }
            }

            // Specials that have gone can't be told apart from new ones by id, but ids aren't reused
            // within a session, so the set only needs trimming now and then.
            if (specialsSeen.Count > 500)
            {
                specialsSeen.RemoveWhere(id => world.GetEntity(id) == null);
            }
        }

        private static void Attacked(FactionBase b, Faction by, World world)
        {
            NewsEvent last = Events.LastOrDefault(e => e.Kind == NewsKind.Attacked && e.BaseId == b.Id);
            if (last != null && Time.time - last.At < AttackMergeSeconds && last.From == b.Owner)
            {
                last.At = Time.time;
                last.WorldTime = world.worldTime;
                if (last.By == null && by != null)
                {
                    last.By = by;
                    last.ByName = by.Name;
                }

                return;
            }

            Add(NewsKind.Attacked, b, by, b.Owner, world);
        }

        private static NewsEvent Add(NewsKind kind, FactionBase b, Faction by, Faction from, World world)
        {
            NewsEvent e = new NewsEvent
            {
                Id = nextId++,
                Kind = kind,
                BaseId = b.Id,
                By = by,
                From = from,
                ByName = by?.Name,
                FromName = from?.Name,
                At = Time.time,
                WorldTime = world.worldTime,
                Where = b.Center,
            };
            Events.Add(e);
            List<NewsEvent> same = Events.Where(x => (x.Kind == NewsKind.Special) == (kind == NewsKind.Special)).ToList();
            if (same.Count > (kind == NewsKind.Special ? KeepSpecials : Keep))
            {
                Events.Remove(same[0]);
            }

            if (NpcDebug.On)
            {
                Debug.Log($"[CG-NPC] news: {kind} at base #{b.Id}, by {by?.Name ?? "-"}, from {from?.Name ?? "-"}");
            }

            return e;
        }

        internal static void Clear()
        {
            NpcVoices.ClearQueue();
            Events.Clear();
            bases.Clear();
            specialsSeen.Clear();
            watched = null;
        }

        /// <summary>
        /// Days until the next blood moon: 0 on its day, before it starts; -1 while it's on;
        /// int.MaxValue with blood moons off (the game then sets the day to 0).
        /// </summary>
        internal static int DaysToBloodMoon()
        {
            World world = GameManager.Instance.World;
            int day = GameUtils.WorldTimeToDays(world.worldTime);
            int hour = GameUtils.WorldTimeToHours(world.worldTime);
            int bloodMoonDay = GameStats.GetInt(EnumGameStats.BloodMoonDay);
            if (bloodMoonDay <= 0 && !BloodMoon.Active)
            {
                return int.MaxValue;
            }

            if (BloodMoon.Active || (day == bloodMoonDay && hour >= world.DuskHour) || (day == bloodMoonDay + 1 && hour < world.DawnHour))
            {
                return -1;
            }

            return bloodMoonDay - day;
        }

        /// <summary>Whether a blood moon starts tonight and hasn't yet.</summary>
        internal static bool BloodMoonTonight() => DaysToBloodMoon() == 0;

        /// <summary>"this morning", "last night", "yesterday", "3 days ago" for a world time.</summary>
        internal static string When(ulong worldTime)
        {
            World world = GameManager.Instance.World;
            int days = GameUtils.WorldTimeToDays(world.worldTime) - GameUtils.WorldTimeToDays(worldTime);
            int hour = GameUtils.WorldTimeToHours(worldTime);
            if (days <= 0)
            {
                return world.worldTime - worldTime < 2000 ? "just now"
                    : hour < world.DawnHour ? "last night"
                    : hour < 12 ? "this morning"
                    : hour < world.DuskHour ? "this afternoon" : "tonight";
            }

            if (days == 1)
            {
                return hour >= world.DuskHour ? "last night" : "yesterday";
            }

            return $"{days} days ago";
        }

        [HarmonyPatch(typeof(FactionServer), nameof(FactionServer.Update))]
        private static class AfterServerUpdate
        {
            private static void Postfix()
            {
                Update();
                NpcVoices.Tick();
            }
        }

        // A round of the distant war: what came before it is news as usual, and what it changed
        // only by owner.
        [HarmonyPatch(typeof(Territory), nameof(Territory.Tick))]
        private static class AroundWarTick
        {
            private static void Prefix(Territory __instance)
            {
                if (__instance == watched)
                {
                    Poll(attacks: true);
                }
            }

            private static void Postfix(Territory __instance)
            {
                if (__instance == watched)
                {
                    Poll(attacks: false);
                }
            }
        }

        // Tells the dead NPC's friends nearby, so they can say something once their fight is over.
        // Runs on the server, where NPCs aren't remote.
        [HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.OnEntityDeath))]
        private static class NpcDied
        {
            // OnEntityDeath can run more than once for a death; vanilla does nothing after the
            // first, when deathUpdateTime is still 0.
            private static void Prefix(EntityAlive __instance, out bool __state)
            {
                __state = __instance.deathUpdateTime == 0;
            }

            private static void Postfix(EntityAlive __instance, bool __state)
            {
                // Nobody mourns the turned: whoever they were died already.
                if (__state && __instance is EntityCgNpc npc && !npc.isEntityRemote && npc.Role != NpcRole.Captive && !(npc is EntityCgTurned))
                {
                    NpcVoices.MateDied(npc);
                }
            }
        }

        // A rescue that paid, by any road (the prisoner reached, or the base taken by the giver's
        // side): Complete despawns the prisoner with the contract, so they speak first. When
        // CheckRescue has just despawned them, they're still in the world until the next unload.
        [HarmonyPatch(typeof(Contracts), "Complete")]
        private static class PrisonerFreed
        {
            private static readonly System.Reflection.FieldInfo Targets = AccessTools.Field(typeof(Contracts), "targets");

            private static void Prefix(EntityPlayer player)
            {
                if (player != null && Contracts.TypeOf(player) == ContractType.Rescue && Targets?.GetValue(null) is Dictionary<int, int> targets
                    && targets.TryGetValue(player.entityId, out int id) && GameManager.Instance.World.GetEntity(id) is EntityCgNpc npc
                    && npc.Role == NpcRole.Captive && npc.IsAlive())
                {
                    NpcVoices.Freed(npc);
                }
            }
        }
    }
}
