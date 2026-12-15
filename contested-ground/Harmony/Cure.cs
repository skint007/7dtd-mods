using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;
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
    /// (<see cref="Research.FinishCure"/>). If the base falls or the scientist dies that night, the
    /// strain is lost (it's back at ground zero) and the research is kept, so they can fetch it and
    /// try again. A server restart mid-night carries on: the night is vanilla's, saved with the
    /// world, and the cure's state is saved here; if the night didn't come back (a crash before
    /// the world saved), it's called off with the strain kept.
    /// </summary>
    internal static class Cure
    {
        private enum Phase
        {
            None,
            // Started; the red sky comes at dusk (or now, after dusk).
            Waiting,
            // The red sky is up: hold until it clears.
            Night,
        }

        private const float UpdateSeconds = 1f;
        // Raid waves from each attacking faction: this often, this big, at most this many alive,
        // all times Settings.CureRaids.
        private const float WaveSeconds = 150f;
        private const int WaveSize = 5;
        private const int MaxAlivePerFaction = 8;
        // Strength a base nobody is near loses each game hour of the night, per attacking faction:
        // on the game clock, so a paused server (nobody on) doesn't wear it down.
        private const float UndefendedDrainPerHour = 15f;
        // How close a member must be to the scientist they ask.
        private const float AskRange = 8f;

        private static Phase phase;
        private static Faction faction;
        private static int baseId;
        // The game day whose night is the cure's.
        private static int day;
        private static string starter;
        // The blood moon day vanilla had planned before the cure took tonight: vanilla keeps it
        // only in memory (bmDayNextOverride), so it's saved here and put back after a restart.
        private static int nextMoonDay;
        // The blood moon day the cure forced, kept with nextMoonDay until vanilla has moved past
        // it, whether the cure is still on or not.
        private static int moonDay;
        // Per attacking faction: since when its waves can't be spawned (no loaded ground near
        // the base), so the base loses strength to it as numbers instead.
        private static readonly Dictionary<Faction, float> cantSpawnSince = new Dictionary<Faction, float>();
        private const float CantSpawnSeconds = 45f;
        // World time the undefended base last lost strength.
        private static ulong lastDrain;
        // Read from a save with the night under way: it goes on rather than begins.
        private static bool resumed;
        private static readonly Dictionary<Faction, float> nextWave = new Dictionary<Faction, float>();
        private static readonly HashSet<Faction> announced = new HashSet<Faction>();
        private static float nextUpdate;

        /// <summary>The faction making the cure, or null.</summary>
        internal static Faction Faction => phase != Phase.None ? faction : null;

        /// <summary>Whether the faction is making the cure (today or tonight).</summary>
        internal static bool Making(Faction f) => f != null && phase != Phase.None && faction == f;

        /// <summary>Whether tonight is the cure's night and it's on, at this base if one is given.</summary>
        internal static bool Tonight(FactionBase b = null) => phase == Phase.Night && (b == null || b.Id == baseId);

        /// <summary>The base the cure is being made at, or null.</summary>
        internal static FactionBase Base => phase != Phase.None ? FactionServer.Territory?.Find(baseId) : null;

        /// <summary>
        /// Whether reaching the goal doesn't win for this faction yet: it has players, who have
        /// to make the cure. A player faction always has (its founder at least).
        /// </summary>
        internal static bool MustMake(Faction f)
        {
            if (f == null || !f.Active)
            {
                return false;
            }

            if (f.PlayerMade)
            {
                return true;
            }

            if (PlayerStore.Active)
            {
                return PlayerStore.All.Any(r => r.Member == f);
            }

            return GameManager.Instance.World.Players.list.Any(p => Standing.MemberOf(p) == f);
        }

        /// <summary>Why the faction can't make the cure now, or null if it can. Server only.</summary>
        internal static string NotReady(Faction f)
        {
            if (Research.Over)
            {
                return $"{Research.WinnerName} has already finished the cure research.";
            }

            if (phase != Phase.None)
            {
                return faction == f ? "The cure is already being made: hold the base tonight." : $"{faction.Name} is making the cure tonight. Only one can be made at a time.";
            }

            if (!Research.Finished(f))
            {
                return $"The cure research isn't finished: {Mathf.FloorToInt(Research.Get(f))}%.";
            }

            if (!Research.HasStrain(f))
            {
                return "The cure needs the original strain from ground zero first. Ask a quartermaster for the job.";
            }

            if (Research.ScientistBase(f) == null)
            {
                return $"{f.Name} holds no base for the scientist to work in.";
            }

            if (RedSky())
            {
                return "Not during a blood moon. Wait for morning.";
            }

            return null;
        }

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

            string why = NotReady(f);
            if (why != null)
            {
                return why;
            }

            return Begin(f, b, player.EntityName);
        }

        // Sets tonight's blood moon and starts the cure.
        private static string Begin(Faction f, FactionBase b, string who)
        {
            World world = GameManager.Instance.World;
            AIDirectorBloodMoonComponent moon = world.aiDirector?.BloodMoonComponent;
            if (moon == null)
            {
                return "The game has no blood moons here.";
            }

            int today = GameUtils.WorldTimeToDays(world.worldTime);
            // Already a blood moon day: the cure's night is that one. Otherwise tonight is, and the
            // one that was due comes as planned.
            bool forced = moon.SetForToday(_keepNextDay: true);
            // A retry the same day finds tonight already set: keep what the first try saved.
            if (forced)
            {
                nextMoonDay = moon.bmDayNextOverride;
                moonDay = today;
            }
            else if (moonDay != today)
            {
                nextMoonDay = 0;
                moonDay = 0;
            }
            phase = Phase.Waiting;
            faction = f;
            baseId = b.Id;
            day = today;
            starter = who;
            nextWave.Clear();
            announced.Clear();
            // Now: vanilla's blood moon day has changed, and a save of the world without the cure
            // would bring the red sky back after a crash with no cure under it.
            FactionServer.SaveNow();
            Research.Broadcast();

            (int dusk, int _) = DuskDawn();
            int hour = GameUtils.WorldTimeToHours(world.worldTime);
            string when = hour >= dusk ? "now" : $"at dusk ({dusk}:00)";
            Debug.Log($"[ContestedGround] {who} started the cure for {f.Name} at base #{b.Id}; blood moon day {today}{(forced ? " (set by the cure)" : " (already due)")}");
            Standing.Announce($"[{f.Color}]{f.Name}[-] is making the cure at {b.Label}. The sky goes red {when}, the worst cloud yet, and every rival will come for the base.");
            foreach (EntityPlayer p in world.Players.list)
            {
                Faction member = Standing.MemberOf(p);
                if (member == f)
                {
                    Standing.Notify(p, $"The cure: hold base #{b.Id} until morning.");
                    Standing.Tell(p, $"{who} asked {Story.ScientistName(f)} to make the cure. The blood moon comes {when}. Hold {b.Label} until morning and keep the scientist alive. Lose either and the strain is lost.");
                }
                else
                {
                    WarnRival(p, f, b);
                }
            }

            return $"{Story.ScientistName(f)} starts on the cure. The blood moon comes {when}: hold the base until morning.";
        }

        // Tells a member of an attacking faction where the cure is being made.
        private static void WarnRival(EntityPlayer p, Faction maker, FactionBase b)
        {
            Faction member = Standing.MemberOf(p);
            if (member == null || !Attacks(member, maker))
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
            FactionBase b = Base;
            if (phase == Phase.None || b == null)
            {
                return;
            }

            if (Standing.MemberOf(player) == faction)
            {
                Standing.Tell(player, $"{faction.Name} is making the cure at {b.Label}{(phase == Phase.Night ? " right now" : " tonight")}. Hold it until morning and keep {Story.ScientistName(faction)} alive.");
            }
            else
            {
                WarnRival(player, faction, b);
            }
        }

        // Whether a faction sends raids at the cure: every other faction that isn't an ally.
        private static bool Attacks(Faction attacker, Faction maker) => attacker != maker && attacker.Active && !attacker.IsAllyOf(maker);

        /// <summary>
        /// Whether two factions fight each other tonight because of the cure: its maker and every
        /// faction attacking it, whatever the faction table says (a player faction has no rivals
        /// there). Their NPCs fight each other and each other's members (Npcs.IsEnemy).
        /// </summary>
        internal static bool AtWar(Faction a, Faction b)
        {
            if (phase != Phase.Night || a == null || b == null || faction == null)
            {
                return false;
            }

            return (a == faction && Attacks(b, faction)) || (b == faction && Attacks(a, faction));
        }

        private static IEnumerable<Faction> Attackers() => Factions.Active.Where(a => Attacks(a, faction) && !FactionServer.IsBroken(a));

        private static (int dusk, int dawn) DuskDawn() => GameUtils.CalcDuskDawnHours(GameStats.GetInt(EnumGameStats.DayLightLength));

        // The cure's night has gone by without its red sky.
        private static bool NightPassed()
        {
            (int days, int hours, int _) = GameUtils.WorldTimeToElements(GameManager.Instance.World.worldTime);
            int dawn = DuskDawn().dawn;
            return days > day + 1 || (days == day + 1 && hours >= dawn);
        }

        /// <summary>The red sky came up. From BloodMoon.Update. Server only.</summary>
        internal static void SkyRed()
        {
            // Only the cure's own night: after a crash vanilla may reload an earlier red sky.
            if (phase != Phase.Waiting || Research.Over || GameStats.GetInt(EnumGameStats.BloodMoonDay) != day)
            {
                return;
            }

            FactionBase b = Base;
            if (b == null || b.Owner != faction)
            {
                return;
            }

            phase = Phase.Night;
            lastDrain = GameManager.Instance.World.worldTime;
            nextWave.Clear();
            float now = Time.time;
            // After a restart the raiders already out are gone: the next waves come at once.
            foreach (Faction a in Attackers())
            {
                nextWave[a] = resumed ? now : now + Random.Range(15f, 45f);
            }

            FactionServer.SaveSoon();
            Research.Broadcast();
            Debug.Log($"[ContestedGround] The cure's night has {(resumed ? "gone on" : "begun")} at base #{b.Id}: horde x{Settings.CureHorde:0.##}, specials x{Settings.CureSpecials:0.##}, attackers {string.Join(", ", Attackers().Select(a => a.Name))}");
            Standing.Announce(resumed ? $"The cure's night goes on at {b.Label}. {faction.Name} has to hold it until morning."
                : $"The sky over {b.Label} is the reddest yet. {faction.Name} has to hold it until morning to finish the cure.");
            resumed = false;
        }

        /// <summary>
        /// The red sky cleared: the cure is finished if the base held. From BloodMoon.Update,
        /// after the night's losses and before the blood moon's research jump. Server only.
        /// </summary>
        internal static void Dawn(bool admin = false)
        {
            if (phase != Phase.Night)
            {
                return;
            }

            // Someone won the race off-screen in the last seconds of the night, or would have on
            // the next check (a faction at 100 whose last member just left).
            Research.CheckFull();
            if (Research.Over)
            {
                CallOff($"{Research.WinnerName} finished the cure research first");
                return;
            }

            // The red sky went before morning (the clock was set back): no cure, strain kept.
            if (!admin && !NightPassed())
            {
                CallOff("the night ended early (the clock was changed)");
                return;
            }

            FactionBase b = Base;
            if (b == null || b.Owner != faction)
            {
                Fail(Lost(b));
                return;
            }

            Faction maker = faction;
            End();
            Debug.Log($"[ContestedGround] {maker.Name} held base #{b.Id} until morning: the cure is made");
            // The Bandits hold theirs to ransom, or burn it (Ending.cs): it doesn't go into the air.
            Standing.Announce(maker.Id == "bandits"
                ? $"[{maker.Color}]{maker.Name}[-] held {b.Label} until morning. The cure is made, and it's in Bandit hands."
                : $"[{maker.Color}]{maker.Name}[-] held {b.Label} until morning. The cure is made, and it's going into the air the way the virus came.");
            Research.FinishCure(maker);
            // Now, not in a few seconds: vanilla may save the morning before a crash, and a cure
            // read back as unfinished after its night would be called off.
            FactionServer.SaveNow();
        }

        /// <summary>
        /// An entity died: the cure fails if it was the scientist making it, under the cure's red
        /// sky. Vanilla's sky is what counts: entities die in the frames before this mod sees it
        /// change. Server only.
        /// </summary>
        internal static void OnKilled(EntityAlive killed)
        {
            // The one at the cure's base: not an old one still walking out of a base they left.
            if (phase != Phase.None && CureSky() && !Research.Over && killed is EntityCgNpc npc && npc.Role == NpcRole.Scientist && npc.Faction == faction
                && !NpcSpawner.IsLeaving(npc.entityId) && Base?.InCompound(npc.position, 10f) == true)
            {
                Fail($"{Story.ScientistName(faction)} was killed");
            }
        }

        /// <summary>
        /// The world is shutting down. NPCs aren't saved, so a scientist bleeding out on the
        /// cure's night would come back whole: they count as lost now. Server only.
        /// </summary>
        internal static void ShuttingDown()
        {
            if (phase == Phase.None || faction == null)
            {
                return;
            }

            FactionBase b = Base;
            bool bleeding = b != null && GameManager.Instance.World.Entities.list.OfType<EntityCgNpc>()
                .Any(n => n.Role == NpcRole.Scientist && n.Faction == faction && n.IsAlive() && Downed.IsDowned(n) && !NpcSpawner.IsLeaving(n.entityId) && b.InCompound(n.position, 10f));
            if (bleeding && CureSky())
            {
                // No block changes while the world shuts down: a strain job's holder restocks it.
                Fail($"{Story.ScientistName(faction)} bled out", restock: false);
            }
        }

        /// <summary>
        /// A base was captured or fell (FactionServer's report). The cure's base changing hands
        /// ends the cure even if its makers take it straight back. Server only.
        /// </summary>
        internal static void BaseLost(FactionBase b, Faction previousOwner)
        {
            if (phase == Phase.None || b == null || b.Id != baseId || previousOwner != faction)
            {
                return;
            }

            string why = Lost(b);
            if (phase == Phase.Night || CureSky())
            {
                Fail(why);
            }
            else
            {
                CallOff(why);
            }
        }

        // How the base was lost, for the messages.
        private static string Lost(FactionBase b) => b == null ? "the base is gone" : b.Owner == null ? $"base #{b.Id} fell" : $"{b.Owner.Name} took base #{b.Id}";

        // The base fell or the scientist died on the night: the strain is lost.
        private static void Fail(string why, bool restock = true)
        {
            Faction maker = faction;
            FactionBase b = Base;
            End();
            Research.LoseStrain(maker);
            FactionServer.SaveNow();
            // Back where it came from, for the next one to fetch. Not loaded now, it's put back
            // when a strain job's holder comes near (StoryContracts).
            if (restock)
            {
                StoryPois.Restock(StoryPois.GroundZero);
            }
            Debug.Log($"[ContestedGround] The cure failed for {maker.Name}: {why}");
            Standing.Announce($"[{maker.Color}]{maker.Name}[-] failed to make the cure: {why}. The strain is lost, back at ground zero.");
            foreach (EntityPlayer p in GameManager.Instance.World.Players.list)
            {
                if (Standing.MemberOf(p) == maker)
                {
                    Standing.Notify(p, "The cure failed. The strain is lost.");
                    Standing.Tell(p, $"The cure failed: {why}. The research is kept. Fetch the strain from ground zero again (a quartermaster has the job), then try again.");
                }
            }
        }

        // Called off without a fight: the strain is kept.
        private static void CallOff(string why)
        {
            Faction maker = faction;
            End();
            Debug.Log($"[ContestedGround] The cure for {maker?.Name} was called off: {why}");
            if (maker != null && maker.Active && !Research.Over)
            {
                Standing.Announce($"[{maker.Color}]{maker.Name}[-] has stopped making the cure: {why}.");
            }
        }

        private static void End()
        {
            phase = Phase.None;
            faction = null;
            baseId = 0;
            starter = null;
            nextWave.Clear();
            announced.Clear();
            cantSpawnSince.Clear();
            NpcSpawner.EndCureRaids();
            FactionServer.SaveSoon();
            Research.Broadcast();
        }

        internal static void Update()
        {
            float now = Time.time;
            if (now < nextUpdate)
            {
                return;
            }

            nextUpdate = now + UpdateSeconds;
            KeepPlannedMoon();
            if (phase == Phase.None)
            {
                return;
            }

            if (Research.Over)
            {
                CallOff($"{Research.WinnerName} finished the cure research first");
                return;
            }

            if (faction == null || !faction.Active)
            {
                CallOff("the faction is gone");
                return;
            }

            // Its last member left: an NPC faction with nobody to make the cure wins off-screen
            // (Research.CheckFull) once this is called off.
            if (!MustMake(faction))
            {
                CallOff("it has nobody left to make it");
                return;
            }


            FactionBase b = Base;
            if (b == null || b.Owner != faction)
            {
                string fell = Lost(b);
                if (phase == Phase.Night)
                {
                    Fail(fell);
                }
                else
                {
                    CallOff(fell);
                }

                return;
            }

            bool red = RedSky();
            if (phase == Phase.Waiting)
            {
                // A crash before the world saved the night it set: no red sky came.
                if (!red && NightPassed())
                {
                    CallOff("the blood moon never came (the server restarted)");
                }

                return;
            }

            Attack(b, now);
        }

        // Raid waves from every attacking faction while the base is live; losses as numbers while it isn't.
        private static void Attack(FactionBase b, float now)
        {
            // The clock moves on whether or not anyone is attacking: time with no attackers
            // doesn't build up into one big loss later.
            ulong time = GameManager.Instance.World.worldTime;
            ulong elapsed = time > lastDrain ? time - lastDrain : 0;
            lastDrain = time;
            List<Faction> attackers = Attackers().ToList();
            if (attackers.Count == 0 || Settings.CureRaids <= 0f)
            {
                return;
            }

            float drain = UndefendedDrainPerHour * Settings.CureRaids * elapsed / 1000f;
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

        // Puts back vanilla's planned blood moon day after a restart lost it (see nextMoonDay),
        // until vanilla has moved past the cure's forced night.
        private static void KeepPlannedMoon()
        {
            AIDirectorBloodMoonComponent moon = GameManager.Instance.World.aiDirector?.BloodMoonComponent;
            if (moon == null || moonDay <= 0)
            {
                return;
            }

            if (GameStats.GetInt(EnumGameStats.BloodMoonDay) != moonDay && !moon.BloodMoonActive)
            {
                moonDay = 0;
                nextMoonDay = 0;
                FactionServer.SaveSoon();
                return;
            }

            if (nextMoonDay > moonDay && moon.bmDayNextOverride == 0)
            {
                moon.bmDayNextOverride = nextMoonDay;
                Debug.Log($"[ContestedGround] Put back the blood moon planned for day {nextMoonDay}");
            }
        }

        /// <summary>How many specials this base draws tonight, as a multiple: more at the cure's base.</summary>
        internal static float SpecialScale(FactionBase b) => Tonight(b) ? Mathf.Max(1f, Settings.CureSpecials) : 1f;

        /// <summary>How big blood moon hordes are tonight, as a multiple of vanilla's.</summary>
        internal static float HordeScale() => phase == Phase.Night || (phase == Phase.Waiting && CureSky()) ? Mathf.Max(1f, Settings.CureHorde) : 1f;

        // Vanilla's blood moon is up. Its parties start in the frame it does, before SkyRed runs.
        private static bool RedSky() => GameManager.Instance.World?.aiDirector?.BloodMoonComponent?.BloodMoonActive == true;

        // The cure's own red sky, not an earlier blood moon vanilla reloaded after a crash.
        private static bool CureSky() => RedSky() && GameStats.GetInt(EnumGameStats.BloodMoonDay) == day;

        /// <summary>What clients are told about the cure.</summary>
        internal static CureView View() => new CureView { Faction = Faction, Base = phase != Phase.None ? baseId : 0, Night = phase == Phase.Night };

        internal static void Clear()
        {
            phase = Phase.None;
            faction = null;
            baseId = 0;
            day = 0;
            starter = null;
            resumed = false;
            nextMoonDay = 0;
            moonDay = 0;
            lastDrain = 0;
            nextWave.Clear();
            announced.Clear();
            cantSpawnSince.Clear();
        }

        internal static void Read(XmlElement root)
        {
            Clear();
            if (root["CureMoon"] is XmlElement m)
            {
                moonDay = int.TryParse(m.GetAttribute("day"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int md) ? md : 0;
                nextMoonDay = int.TryParse(m.GetAttribute("next"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int mn) ? mn : 0;
            }

            if (!(root["Cure"] is XmlElement e))
            {
                return;
            }

            Faction f = Factions.ById(e.GetAttribute("faction"));
            if (f == null || !f.Active)
            {
                return;
            }

            faction = f;
            baseId = int.TryParse(e.GetAttribute("base"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int b) ? b : 0;
            day = int.TryParse(e.GetAttribute("day"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int d) ? d : 0;
            starter = e.GetAttribute("by");
            // A night under way when the server stopped carries on when the red sky is back up.
            phase = Phase.Waiting;
            resumed = e.GetAttribute("phase") == "night";
            Debug.Log($"[ContestedGround] {f.Name} is making the cure at base #{baseId} (blood moon day {day}{(e.GetAttribute("phase") == "night" ? ", the night was under way" : "")})");
        }

        internal static void Write(XmlDocument doc, XmlElement root)
        {
            // The blood moon vanilla had planned, which it only keeps in memory: put back after a
            // restart before the forced night is over.
            if (moonDay > 0 && nextMoonDay > 0)
            {
                XmlElement m = doc.CreateElement("CureMoon");
                m.SetAttribute("day", moonDay.ToString(CultureInfo.InvariantCulture));
                m.SetAttribute("next", nextMoonDay.ToString(CultureInfo.InvariantCulture));
                root.AppendChild(m);
            }

            if (phase == Phase.None || faction == null)
            {
                return;
            }

            XmlElement e = doc.CreateElement("Cure");
            e.SetAttribute("faction", faction.Id);
            e.SetAttribute("base", baseId.ToString(CultureInfo.InvariantCulture));
            e.SetAttribute("day", day.ToString(CultureInfo.InvariantCulture));
            e.SetAttribute("phase", phase == Phase.Night ? "night" : "waiting");
            if (!string.IsNullOrEmpty(starter))
            {
                e.SetAttribute("by", starter);
            }

            root.AppendChild(e);
        }

        internal static string Report()
        {
            if (phase == Phase.None)
            {
                return "No cure being made.";
            }

            FactionBase b = Base;
            return $"{faction.Name} is making the cure at base #{baseId} ({(phase == Phase.Night ? "the night is on" : $"waiting for the blood moon of day {day}")}), started by {starter}. "
                + $"Base strength {b?.Strength ?? 0f:0}, live {b?.Live == true}. Attackers: {string.Join(", ", Attackers().Select(a => $"{a.Name} ({NpcSpawner.CureRaiders(a)} raiders)"))}.";
        }

        /// <summary>For testing: starts the cure for a faction without its scientist, or ends it.</summary>
        internal static string Command(EntityPlayer caller, string sub, Faction f)
        {
            switch (sub)
            {
                case "start":
                {
                    if (f == null)
                    {
                        return "Usage: cgstory cure start <faction>";
                    }

                    string why = NotReady(f);
                    return why ?? Begin(f, Research.ScientistBase(f), caller?.EntityName ?? "an admin");
                }

                case "fail":
                    if (phase == Phase.None)
                    {
                        return "No cure being made.";
                    }

                    Fail("an admin called it");
                    return "Failed.";
                case "finish":
                    if (phase != Phase.Night)
                    {
                        return "The cure's night isn't on.";
                    }

                    Dawn(admin: true);
                    return "Finished as if morning came (if the base held).";
                default:
                    return Report();
            }
        }

        /// <summary>
        /// Vanilla runs full AI only for the 20 entities nearest each player and the rest at a
        /// tenth, so with the garrison and the horde about, raiders out at the walls barely move.
        /// On the cure's night its raiders always run full AI, so the attack comes.
        /// </summary>
        [HarmonyPatch(typeof(World), nameof(World.EntityActivityUpdate))]
        private static class CureRaidersAwake
        {
            private static void Postfix(World __instance)
            {
                if (phase != Phase.Night)
                {
                    return;
                }

                foreach (int id in NpcSpawner.CureRaiderIds())
                {
                    if (__instance.GetEntity(id) is EntityAlive raider)
                    {
                        raider.aiActiveScale = 1f;
                    }
                }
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

                float scale = BloodMoonScale.Horde();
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
                    float scale = BloodMoonScale.Horde();
                    __result = Mathf.Max(scale > 0f ? 1 : 0, Mathf.RoundToInt(__result * scale));
                }
            }
        }

        [HarmonyPatch(typeof(AIDirectorBloodMoonParty), nameof(AIDirectorBloodMoonParty.InitParty))]
        private static class ScalePartyAlive
        {
            private static void Postfix(AIDirectorBloodMoonParty __instance)
            {
                float scale = BloodMoonScale.Horde();
                if (!Mathf.Approximately(scale, 1f))
                {
                    __instance.enemyActiveMax = Mathf.Max(scale > 0f ? 1 : 0, Mathf.RoundToInt(__instance.enemyActiveMax * scale));
                }
            }
        }
    }

    /// <summary>
    /// How big tonight's blood moon is, as multiples of vanilla's: the cure's night (Cure.cs), or
    /// the cloud thinning or thickening after the race (Ending.cs).
    /// </summary>
    internal static class BloodMoonScale
    {
        internal static float Horde() => Cure.Faction != null ? Cure.HordeScale() : Ending.HordeScale();

        /// <summary>Specials drawn by a base tonight, as a multiple.</summary>
        internal static float Specials(FactionBase b) => Cure.Faction != null ? Cure.SpecialScale(b) : Ending.SpecialScale();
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
