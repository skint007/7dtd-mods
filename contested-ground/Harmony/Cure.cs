using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// Making the cure: Act 3's last night. Server (or host) only, apart from <see cref="CureView"/>.
    ///
    /// A faction with players (members, or a player faction) that finished its research and has
    /// the original strain makes the cure: a member asks its scientist ("Make the cure"), which
    /// sets off a blood moon tonight. Vanilla's own: <see cref="AIDirectorBloodMoonComponent.SetForToday"/>,
    /// what the game's "horde night" event uses, keeping the scheduled one after it. That night:
    /// - the horde is bigger than any blood moon's (<see cref="Settings.CureHorde"/>, everywhere:
    ///   the cloud is at its worst), and the scientist's base draws more specials
    ///   (<see cref="Settings.CureSpecials"/>);
    /// - every other active faction that isn't an ally sends raid squads at the base all night
    ///   (<see cref="Settings.CureRaids"/>), and its members are told, so they can join in. A base
    ///   nobody is near can't be fought for live, so it loses strength to them as numbers.
    /// Holding the base until the red sky clears finishes the cure: the faction wins the race
    /// (<see cref="CureRace.Dawn"/>). If the base falls or the scientist dies that night, the
    /// strain is lost (it's back at ground zero) and the research is kept, so they can fetch it and
    /// try again. A server restart mid-night carries on: the night is vanilla's, saved with the
    /// world, and the cure's state is saved here; if the night didn't come back (a crash before
    /// the world saved), it's called off with the strain kept.
    /// </summary>
    internal static class Cure
    {
        private const float UpdateSeconds = 1f;
        // Raid waves from each attacking faction: this often, this big, at most this many alive,
        // all times Settings.CureRaids.
        private const float WaveSeconds = 150f;
        private const int WaveSize = 5;
        private const int MaxAlivePerFaction = 8;
        // How close a member must be to the scientist they ask.
        private const float AskRange = 8f;

        // Per attacking faction: since when its waves can't be spawned (no loaded ground near
        // the base), so the base loses strength to it as numbers instead.
        private static readonly Dictionary<Faction, float> cantSpawnSince = new Dictionary<Faction, float>();
        private const float CantSpawnSeconds = 45f;
        private static readonly Dictionary<Faction, float> nextWave = new Dictionary<Faction, float>();
        private static readonly HashSet<Faction> announced = new HashSet<Faction>();
        private static float nextUpdate;

        private static CureRace Race => Research.Race;

        /// <summary>Whether two factions fight each other tonight because of the cure (Npcs.IsEnemy).</summary>
        internal static bool AtWar(Faction a, Faction b) => Race.AtWar(a, b);

        /// <summary>
        /// A member asked their faction's scientist to make the cure. Returns the answer for
        /// the player. Server only.
        /// </summary>
        internal static string Start(EntityPlayer player, int npcId)
        {
            World world = GameManager.Instance.World;
            if (!(world.GetEntity(npcId) is EntityCgNpc npc) || npc.Role != NpcRole.Scientist || !npc.IsAlive() || (npc.position - player.position).magnitude > AskRange)
            {
                return "Talk to the scientist to make the cure.";
            }

            if (!player.IsAlive() || Downed.IsDowned(player))
            {
                return "You can't do that now.";
            }

            if (Downed.IsDowned(npc))
            {
                return $"{npc.LocalizedEntityName} is down and bleeding.";
            }

            if (NpcSpawner.IsLeaving(npc.entityId))
            {
                return $"{npc.LocalizedEntityName} is packing up to move. Ask again at their new base.";
            }

            Faction f = npc.Faction;
            if (f == null || Standing.MemberOf(player) != f)
            {
                return $"Only {f?.Name ?? "their faction"}'s own people can ask that.";
            }

            FactionBase b = Research.ScientistBase(f);
            if (b == null || !b.InCompound(npc.position, 5f))
            {
                return $"{npc.LocalizedEntityName} is packing up to move. Ask again at their new base.";
            }

            return Begin(f, player.EntityName);
        }

        // Starts the cure, or says why not.
        private static string Begin(Faction f, string who) =>
            Race.StartCure(f, who) ?? $"{Story.ScientistName(f)} starts on the cure. The blood moon comes {WhenDark()}: hold the base until morning.";

        /// <summary>When tonight's red sky comes, for messages: "now", "at dusk (22:00)".</summary>
        internal static string WhenDark()
        {
            int dusk = GameUtils.CalcDuskDawnHours(GameStats.GetInt(EnumGameStats.DayLightLength)).duskHour;
            return GameUtils.WorldTimeToHours(GameManager.Instance.World.worldTime) >= dusk ? "now" : $"at dusk ({dusk}:00)";
        }

        /// <summary>Tells a member of an attacking faction where the cure is being made.</summary>
        internal static void WarnRival(EntityPlayer p, Faction maker, FactionBase b)
        {
            Faction member = Standing.MemberOf(p);
            if (member == null || !CureRace.Attacks(member, maker))
            {
                return;
            }

            string fighters = FactionServer.IsBroken(member) ? $"{member.Name} has no base to send fighters from, but you can go yourself" : $"{member.Name} will send fighters at it all night";
            Standing.Notify(p, $"{maker.Name} is making the cure at base #{b.Id} tonight.");
            Standing.Tell(p, $"{maker.Name} is making the cure at {b.Label} tonight. {fighters}: take the base or kill their scientist, and the cure is lost.");
        }

        /// <summary>A player spawned: tells them about a cure being made, if it's theirs or they're against it. Server only.</summary>
        internal static void Spawned(EntityPlayer player)
        {
            FactionBase b = Race.MakerBase;
            Faction faction = Race.Maker;
            if (b == null)
            {
                return;
            }

            if (Standing.MemberOf(player) == faction)
            {
                Standing.Tell(player, $"{faction.Name} is making the cure at {b.Label}{(Race.Night ? " right now" : " tonight")}. Hold it until morning and keep {Story.ScientistName(faction)} alive.");
            }
            else
            {
                WarnRival(player, faction, b);
            }
        }

        /// <summary>An entity died: the cure fails if it was the scientist making it. Server only.</summary>
        internal static void OnKilled(EntityAlive killed)
        {
            if (killed is EntityCgNpc npc && IsMaker(npc))
            {
                Race.ScientistLost($"{Story.ScientistName(Race.Maker)} was killed");
            }
        }

        // The scientist at the cure's base: not an old one still walking out of a base they left.
        private static bool IsMaker(EntityCgNpc npc) => Race.Maker != null && npc.Role == NpcRole.Scientist && npc.Faction == Race.Maker
            && !NpcSpawner.IsLeaving(npc.entityId) && Race.MakerBase?.InCompound(npc.position, 10f) == true;

        /// <summary>
        /// The world is shutting down. NPCs aren't saved, so a scientist bleeding out on the
        /// cure's night would come back whole: they count as lost now. Server only.
        /// </summary>
        internal static void ShuttingDown()
        {
            if (Race.Maker != null && GameManager.Instance.World.Entities.list.OfType<EntityCgNpc>().Any(n => IsMaker(n) && n.IsAlive() && Downed.IsDowned(n)))
            {
                Race.ScientistLost($"{Story.ScientistName(Race.Maker)} bled out", shutdown: true);
            }
        }

        /// <summary>The cure's red sky is up: every attacking faction's first wave is on its way.</summary>
        internal static void NightFell(bool resumed)
        {
            nextWave.Clear();
            float now = Time.time;
            // After a restart the raiders already out are gone: the next waves come at once.
            foreach (Faction a in Race.Attackers())
            {
                nextWave[a] = resumed ? now : now + Random.Range(15f, 45f);
            }
        }

        /// <summary>No cure is being made any more: its raids are over.</summary>
        internal static void CallOffRaids()
        {
            Clear();
            NpcSpawner.EndCureRaids();
        }

        internal static void Update()
        {
            float now = Time.time;
            if (now < nextUpdate)
            {
                return;
            }

            nextUpdate = now + UpdateSeconds;
            if (Race.CheckCure() is FactionBase b)
            {
                Attack(b, now);
            }
        }

        // Raid waves from every attacking faction while the base is live; losses as numbers while it isn't.
        private static void Attack(FactionBase b, float now)
        {
            Faction faction = Race.Maker;
            float drain = Race.TakeDrain();
            List<Faction> attackers = Race.Attackers().ToList();
            if (attackers.Count == 0 || Settings.CureRaids <= 0f)
            {
                return;
            }

            // Not live, or live with its compound not loaded (a player at the edge of the live
            // range): raiders couldn't get at it, so it loses strength as numbers.
            World world = GameManager.Instance.World;
            if (!b.Live || !world.IsChunkAreaLoaded(Mathf.FloorToInt(b.Center.x), 0, Mathf.FloorToInt(b.Center.z)))
            {
                Faction taker = attackers[Random.Range(0, attackers.Count)];
                FactionServer.AddStrength(b, -drain * attackers.Count, taker);
                return;
            }

            // Live, but a faction whose waves can't find loaded ground near the base (its players
            // are about, just not close enough) attacks it as numbers.
            List<Faction> absent = attackers.Where(a => cantSpawnSince.TryGetValue(a, out float since) && now - since >= CantSpawnSeconds && NpcSpawner.CureRaiders(a) == 0).ToList();
            if (absent.Count > 0 && drain > 0f)
            {
                FactionServer.AddStrength(b, -drain * absent.Count, absent[Random.Range(0, absent.Count)]);
                if (b.Owner != faction)
                {
                    return;
                }
            }

            foreach (Faction a in attackers)
            {
                if (!nextWave.TryGetValue(a, out float due))
                {
                    nextWave[a] = due = now + Random.Range(15f, 45f);
                }

                // Up to the cap: a wave tops the faction's raiders up, never past it.
                int room = Mathf.RoundToInt(MaxAlivePerFaction * Settings.CureRaids) - NpcSpawner.CureRaiders(a);
                if (now < due || room <= 0)
                {
                    continue;
                }

                nextWave[a] = now + WaveSeconds / Mathf.Max(0.25f, Settings.CureRaids);
                int size = Mathf.Min(room, Mathf.Max(1, Mathf.RoundToInt(WaveSize * Settings.CureRaids)));
                string why = NpcSpawner.StartCureRaid(b, a, size);
                if (why != null)
                {
                    Debug.Log($"[ContestedGround] No cure raid from {a.Name} yet: {why}");
                    nextWave[a] = now + 15f;
                    if (!cantSpawnSince.ContainsKey(a))
                    {
                        cantSpawnSince[a] = now;
                    }
                }
                else
                {
                    cantSpawnSince.Remove(a);
                    if (announced.Add(a))
                    {
                        Standing.Announce($"{a.Name} fighters are attacking {b.Label} to stop the cure!");
                    }
                }
            }
        }

        /// <summary>What clients are told about the cure.</summary>
        internal static CureView View() => new CureView { Faction = Race.Maker, Base = Race.MakerBaseId, Night = Race.Night };

        internal static void Clear()
        {
            nextWave.Clear();
            announced.Clear();
            cantSpawnSince.Clear();
        }

        internal static string Report()
        {
            if (Race.Maker == null)
            {
                return "No cure being made.";
            }

            FactionBase b = Race.MakerBase;
            return $"{Race.Maker.Name} is making the cure at base #{Race.MakerBaseId} ({(Race.Night ? "the night is on" : $"waiting for the blood moon of day {Race.CureDay}")}), started by {Race.Starter}. "
                + $"Base strength {b?.Strength ?? 0f:0}, live {b?.Live == true}. Attackers: {string.Join(", ", Race.Attackers().Select(a => $"{a.Name} ({NpcSpawner.CureRaiders(a)} raiders)"))}.";
        }

        /// <summary>For testing: starts the cure for a faction without its scientist, or ends it.</summary>
        internal static string Command(EntityPlayer caller, string sub, Faction f)
        {
            switch (sub)
            {
                case "start":
                    return f == null ? "Usage: cgstory cure start <faction>" : Begin(f, caller?.EntityName ?? "an admin");

                case "fail":
                    return Race.FailForTest("an admin called it") ? "Failed." : "No cure being made.";
                case "finish":
                    if (!Race.Night)
                    {
                        return "The cure's night isn't on.";
                    }

                    Race.Dawn(admin: true);
                    return "Finished as if morning came (if the base held).";
                default:
                    return Report();
            }
        }

        /// <summary>
        /// Scales the blood moon horde: each spawn group sends more (the cure's night) or fewer
        /// (Ending.cs) than vanilla's for the party's gamestage. The party's alive cap stays.
        /// </summary>
        [HarmonyPatch(typeof(AIDirectorGameStagePartySpawner), nameof(AIDirectorGameStagePartySpawner.SetupGroup))]
        private static class ScaleBloodMoonHorde
        {
            private static void Postfix(AIDirectorGameStagePartySpawner __instance)
            {
                if (__instance.spawnGroup == null || __instance.def?.name != "BloodMoonHorde" || !(SingletonMonoBehaviour<ConnectionManager>.Instance?.IsServer ?? false))
                {
                    return;
                }

                float scale = Race.HordeScale();
                if (Mathf.Approximately(scale, 1f))
                {
                    return;
                }

                int before = __instance.numToSpawn;
                // At a 0% floor a group sends nobody.
                __instance.numToSpawn = Mathf.Max(scale > 0f ? 1 : 0, Mathf.RoundToInt(before * scale));
                Debug.Log($"[ContestedGround] Blood moon horde group {__instance.spawnGroup.groupName}: {before} -> {__instance.numToSpawn} (x{scale:0.##})");
            }
        }

        // How many of a party's horde may be alive at once, scaled like the horde: vanilla caps it
        // (the spawn group's maxAlive and the party's 30), and a cap that binds would keep a
        // bigger or smaller quota from showing. Read for the party's spawner only.
        [HarmonyPatch(typeof(AIDirectorGameStagePartySpawner), nameof(AIDirectorGameStagePartySpawner.maxAlive), MethodType.Getter)]
        private static class ScaleHordeAlive
        {
            private static void Postfix(AIDirectorGameStagePartySpawner __instance, ref int __result)
            {
                if (__result > 0 && __instance.def?.name == "BloodMoonHorde" && (SingletonMonoBehaviour<ConnectionManager>.Instance?.IsServer ?? false))
                {
                    float scale = Race.HordeScale();
                    __result = Mathf.Max(scale > 0f ? 1 : 0, Mathf.RoundToInt(__result * scale));
                }
            }
        }

        [HarmonyPatch(typeof(AIDirectorBloodMoonParty), nameof(AIDirectorBloodMoonParty.InitParty))]
        private static class ScalePartyAlive
        {
            private static void Postfix(AIDirectorBloodMoonParty __instance)
            {
                float scale = Race.HordeScale();
                if (!Mathf.Approximately(scale, 1f))
                {
                    __instance.enemyActiveMax = Mathf.Max(scale > 0f ? 1 : 0, Mathf.RoundToInt(__instance.enemyActiveMax * scale));
                }
            }
        }
    }

    /// <summary>What a client knows about the cure being made.</summary>
    internal struct CureView
    {
        internal Faction Faction;
        internal int Base;
        // The red sky is up.
        internal bool Night;
    }
}
