using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ContestedGround
{
    /// <summary>
    /// The world after the cure (#109). Server (or host) only, apart from <see cref="EndingView"/>.
    ///
    /// When the race is won, whoever won (the rules are in <see cref="CureRace"/>):
    /// - Unless the Bandits won, the cure is in the air: Turning switches off (nobody goes down
    ///   or rises any more, players included; the turned already up stay), ground zero stops
    ///   breeding specials, no special joins a horde outside blood moons, and each blood moon
    ///   after the cure is smaller, with fewer specials, down to a floor
    ///   (<see cref="Settings.CloudThinning"/>, <see cref="Settings.ThinnedHordeFloor"/>,
    ///   <see cref="Settings.ThinnedSpecialsFloor"/>).
    /// - The winner's ending changes the world (<see cref="EndingKind"/>): Whiteriver's has
    ///   fewer wandering hordes and its patrols on roads near its bases; the Duke's has
    ///   checkpoints on roads near its bases that ask other players for a toll in dukes and open
    ///   fire on those who don't pay; the Free Traders' has every trader stock more and sell
    ///   doses of the cure, which heal; the Bandits' loses the cure, so turning stays on,
    ///   specials keep coming and each blood moon is harder (<see cref="Settings.BanditHardening"/>).
    /// - A player faction's members pick Whiteriver's, the Duke's or the Free Traders' ending by
    ///   vote at its scientist within a game day; with no votes, Whiteriver's applies. Its own
    ///   NPCs run the patrols or checkpoints.
    /// The ending is saved in ContestedGround.xml, and every player is told what changed (once,
    /// on their next spawn if they were away).
    /// </summary>
    internal static class Ending
    {
        private const float UpdateSeconds = 3f;
        // Road patrols: how often a player on a road may draw one, how far from the ruler's
        // bases, how many NPCs at most (times Settings.RoadPatrols).
        private const float RoadPatrolCheckSeconds = 90f;
        private const float RoadRange = 600f;
        private const int MaxRoadPatrolNpcs = 9;
        // Checkpoints: put up on a road a player is on within this of a ruler's base, at most
        // this many per base, none within CheckpointSpacing of another.
        private const float CheckpointRange = 500f;
        private const float CheckpointSpacing = 250f;
        private const int MaxCheckpointsPerBase = 3;
        // The guards stand while a player is this close, warn at WarnRange, and open fire on a
        // player who comes within PassRange without paying after TollGraceSeconds.
        private const float GuardRange = 180f;
        private const float WarnRange = 30f;
        private const float ClearRange = 45f;
        private const float PassRange = 12f;
        private const float TollGraceSeconds = 20f;
        private const float DodgeSeconds = 300f;
        private const float DodgeReach = 150f;
        private const ulong PaidTicks = 24000;
        internal const string TollDueCVar = "cgTollDue";
        // Where the checkpoint that asked is, so the toll's dialog options show on its guards only.
        internal const string TollXCVar = "cgTollX";
        internal const string TollZCVar = "cgTollZ";
        internal const string CureItem = "cgCureDose";
        private const string CureMarketGroup = "cgCureMarket";

        private sealed class Checkpoint
        {
            internal FactionBase Base;
            internal Vector3 Spot;
            internal readonly List<int> Guards = new List<int>();
            // Its guards were all killed: it stays down until nobody is near, then is manned again.
            internal bool Cleared;
        }

        private static CureRace Race => Research.Race;

        internal static EndingKind Kind => Race.Kind;

        private static readonly List<Checkpoint> checkpoints = new List<Checkpoint>();
        // Player entity id -> world time their toll runs out; when they were warned; until when
        // the guards shoot them.
        private static readonly Dictionary<int, ulong> paidUntil = new Dictionary<int, ulong>();
        private static readonly Dictionary<int, float> warned = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> dodging = new Dictionary<int, float>();
        // Players waiting for their game to say how many dukes it took for a toll. Kept until the
        // answer comes or the player leaves the game.
        private static readonly Dictionary<int, float> paying = new Dictionary<int, float>();
        // A payment still unanswered after this long no longer holds off the lingering penalty.
        private const float PayingGraceSeconds = 30f;
        // The checkpoint each warned player was warned at, and which side of it they came from:
        // leaving on the far side is going through, leaving the way they came is turning back.
        private static readonly Dictionary<int, (Checkpoint at, Vector2 from)> approach = new Dictionary<int, (Checkpoint, Vector2)>();
        // How close to a checkpoint guard a player must be to pay or refuse.
        private const float GuardTalkRange = 6f;
        // How far above or below a checkpoint a player can be and still be at it.
        private const float VerticalReach = 8f;
        // When each warned player first came within PassRange of the guards.
        private static readonly Dictionary<int, float> atGuards = new Dictionary<int, float>();
        // Each warned player's last position and how close they've come to the post since the
        // warning, along the path between checks (a car covers tens of metres between them).
        private static readonly Dictionary<int, (Vector2 last, float closest)> track = new Dictionary<int, (Vector2, float)>();
        // Players told about the cure while a player faction votes, this session.
        private static readonly HashSet<int> toldVote = new HashSet<int>();
        private static readonly Dictionary<int, float> nextRoadPatrol = new Dictionary<int, float>();
        private static readonly HashSet<int> toldRoads = new HashSet<int>();
        private static float nextUpdate;

        /// <summary>The faction whose ending it is: the winner, while it's still around.</summary>
        internal static Faction Ruler => Kind == EndingKind.None ? null : Research.Winner;

        /// <summary>A short name for an ending, for messages and the faction screen.</summary>
        internal static string Title(EndingKind kind) => kind switch
        {
            EndingKind.Vote => "the vote is on",
            EndingKind.Free => "the cure given free",
            EndingKind.Rule => "the Duke's roads",
            EndingKind.Markets => "markets are back",
            EndingKind.Lost => "the cure is lost",
            _ => "",
        };

        /// <summary>What each ending does, in a sentence, for whoever runs it.</summary>
        internal static string Changes(EndingKind kind, Faction ruler)
        {
            string who = ruler?.Name ?? "Its makers";
            switch (kind)
            {
                case EndingKind.Free:
                    return $"The cure is given out free. Settlements are coming back: fewer hordes wander, and {who} patrols the roads near its bases.";
                case EndingKind.Rule:
                    return $"The cure goes to the loyal. {who} holds checkpoints on the roads near its bases: pay the toll of {Settings.Toll} dukes or be shot.";
                case EndingKind.Markets:
                    return "The cure is for sale. Markets are back: every trader stocks more, and sells doses of the cure.";
                case EndingKind.Lost:
                    return "The Bandits burned the cure. The air will never clear: the dead keep rising, specials keep coming, and every blood moon is worse than the last.";
                default:
                    return "";
            }
        }

        // ---- The race won ----

        /// <summary>Each player hears what changed once, now or when they're next in the world.</summary>
        internal static void Tell(EntityPlayer player)
        {
            // Not while they're still loading in: messages are lost then, and Spawned tells them.
            if (Kind == EndingKind.None || Kind == EndingKind.Vote || !player.IsAlive() || !Story.InWorld(player))
            {
                return;
            }

            string id = PlayerStore.Active ? PlayerStore.IdOf(PlayerStore.Of(player)) : null;
            if (id != null && !Race.FirstHeard(id))
            {
                return;
            }

            string cure = Kind == EndingKind.Lost ? "The cure is lost." : "The cure is in the air: nobody goes down or turns any more, and blood moons thin out, with fewer specials, as the cloud clears.";
            // On screen too, for players with chat hidden: what changed, in a few words.
            Standing.Notify(player, Kind == EndingKind.Lost ? "The cure is lost: the air will never clear." : $"The cure is in the air: {Title(Kind)}.");
            Standing.Tell(player, $"{cure} {Changes(Kind, Ruler)}");
            PlayerStore.Dirty = true;
        }

        /// <summary>A player spawned: tells them the ending if they haven't heard it. Server only.</summary>
        internal static void Spawned(EntityPlayer player)
        {
            // A reconnect keeps the entity id: the toll starts over with a fresh warning.
            if (player.Buffs.GetCustomVar(TollDueCVar) > 0f)
            {
                player.Buffs.SetCustomVar(TollDueCVar, 0f);
            }

            warned.Remove(player.entityId);
            approach.Remove(player.entityId);
            atGuards.Remove(player.entityId);
            track.Remove(player.entityId);
            Tell(player);

            // Back during a player faction's vote: the cure is out already, whatever it's for.
            if (Kind == EndingKind.Vote && Research.Winner != null && Standing.MemberOf(player) != Research.Winner && toldVote.Add(player.entityId))
            {
                Standing.Tell(player, $"{Research.Winner.Name} made the cure and it's in the air: nobody goes down or turns any more. They're deciding what the world does with it.");
            }

            // A member of the winning player faction back during its vote.
            if (Kind == EndingKind.Vote && Research.Winner != null && Standing.MemberOf(player) == Research.Winner)
            {
                Standing.Tell(player, $"{Research.Winner.Name} made the cure, and its members are voting on what it's for. Talk to {Story.ScientistName(Research.Winner)} to vote: give it out free, hand it out for loyalty, or sell it.");
            }
        }

        // ---- The vote ----

        /// <summary>A member of the winning player faction voted at its scientist. Returns the answer. Server only.</summary>
        internal static string Vote(EntityPlayer player, int choice)
        {
            Faction ruler = Research.Winner;
            EndingKind kind = (EndingKind)choice;
            string why = Race.VoteRefused(Standing.MemberOf(player), player.IsAlive(), kind);
            if (why != null)
            {
                return why;
            }

            EntityCgNpc scientist = GameManager.Instance.World.Entities.list.OfType<EntityCgNpc>()
                .FirstOrDefault(n => n.Role == NpcRole.Scientist && n.Faction == ruler && n.IsAlive() && !NpcSpawner.IsLeaving(n.entityId) && (n.position - player.position).magnitude <= Story.TalkRange);
            if (scientist == null)
            {
                return $"Vote at {Story.ScientistName(ruler)}.";
            }

            string id = PlayerStore.Active ? PlayerStore.IdOf(PlayerStore.Of(player)) : null;
            Debug.Log($"[ContestedGround] {player.EntityName} votes for {kind}");
            return Race.Vote(id ?? GameRaceWorld.EntityVoter + player.entityId, kind)
                ? "Your vote is in. Everyone has voted."
                : $"Your vote is in: {Title(kind)}. {Tally()}";
        }

        private static string Tally() => "Votes so far: " + string.Join(", ", CureRace.Choices.Select(k => $"{Title(k)} {Race.VotesFor(k)}")) + ".";

        /// <summary>Specials outside blood moons (ground zero's, a wandering horde's): none once the cure is out.</summary>
        internal static float OffNightSpecials() => Race.CureOut ? 0f : 1f;

        // ---- Each turn ----

        internal static void Update()
        {
            float now = Time.time;
            if (now < nextUpdate)
            {
                return;
            }

            nextUpdate = now + UpdateSeconds;
            World world = GameManager.Instance.World;
            Race.CheckEnding();
            Faction ruler = Ruler;
            bool usable = ruler != null && ruler.Active && !FactionServer.IsBroken(ruler);
            if (Kind == EndingKind.Free && usable && Settings.RoadPatrols > 0f)
            {
                RoadPatrols(world, ruler, now);
            }

            if (Kind == EndingKind.Rule && usable)
            {
                Checkpoints(world, ruler, now);
            }
            else if (checkpoints.Count > 0)
            {
                checkpoints.ForEach(Dismiss);
                checkpoints.Clear();
            }

            foreach (int id in dodging.Where(d => d.Value < now).Select(d => d.Key).ToList())
            {
                dodging.Remove(id);
            }
        }

        // ---- Roads ----

        private static bool IsRoad(BlockValue bv)
        {
            string name = bv.Block?.GetBlockName();
            return name == "terrAsphalt" || name == "terrGravel" || (name != null && name.StartsWith("concreteShapes:roadPaint"));
        }

        /// <summary>Whether a position is on a road: asphalt or gravel (or road paint) under the feet.</summary>
        internal static bool OnRoad(World world, Vector3 pos)
        {
            Vector3i feet = World.worldToBlockPos(pos);
            for (int dy = 0; dy <= 2; dy++)
            {
                if (IsRoad(world.GetBlock(feet - new Vector3i(0, dy, 0))))
                {
                    return true;
                }
            }

            return false;
        }

        // A road cell in a ring around a point, loaded, preferring the given direction.
        private static bool FindRoad(World world, Vector3 center, float min, float max, Vector3 toward, out Vector3 spot)
        {
            toward.y = 0f;
            for (int tries = 0; tries < 60; tries++)
            {
                Vector2 dir = Random.insideUnitCircle.normalized;
                if (toward.sqrMagnitude > 0.01f && tries < 40)
                {
                    Vector3 t = toward.normalized;
                    dir = (new Vector2(t.x, t.z) * 1.5f + dir).normalized;
                }

                float dist = Random.Range(min, max);
                int x = Mathf.FloorToInt(center.x + dir.x * dist);
                int z = Mathf.FloorToInt(center.z + dir.y * dist);
                if (!world.IsChunkAreaLoaded(x, 0, z))
                {
                    continue;
                }

                // The surface: the top block that isn't air, at or just above the height map (which can
                // sit a block below a road).
                int y = world.GetHeight(x, z) + 2;
                while (y > 1 && world.GetBlock(new Vector3i(x, y, z)).isair)
                {
                    y--;
                }

                if (IsRoad(world.GetBlock(new Vector3i(x, y, z))) && !world.GetBlock(new Vector3i(x, y + 1, z)).Block.IsCollideMovement)
                {
                    spot = new Vector3(x + 0.5f, y + 1, z + 0.5f);
                    return true;
                }
            }

            spot = default;
            return false;
        }

        private static FactionBase NearestBaseOf(Faction f, Vector3 pos) =>
            FactionServer.Territory?.Bases.Where(b => b.Owner == f).OrderBy(b => b.DistanceTo(pos)).FirstOrDefault();

        // Whiteriver's ending: its patrols walk the roads near its bases.
        private static void RoadPatrols(World world, Faction ruler, float now)
        {
            int out_ = NpcSpawner.PatrolNpcsOf(ruler);
            foreach (EntityPlayer player in world.Players.list)
            {
                if (!player.IsAlive() || out_ >= MaxRoadPatrolNpcs * Settings.RoadPatrols || !OnRoad(world, player.position))
                {
                    continue;
                }

                FactionBase home = NearestBaseOf(ruler, player.position);
                if (home == null || home.DistanceTo(player.position) > RoadRange)
                {
                    continue;
                }

                if (nextRoadPatrol.TryGetValue(player.entityId, out float due) && now < due)
                {
                    continue;
                }

                nextRoadPatrol[player.entityId] = now + RoadPatrolCheckSeconds / Mathf.Max(0.25f, Settings.RoadPatrols);
                if (!FindRoad(world, player.position, 50f, 80f, player.GetVelocityPerSecond(), out Vector3 spot))
                {
                    continue;
                }

                int made = NpcSpawner.SpawnPatrol(ruler, spot, player.position, 3);
                out_ += made;
                if (made > 0)
                {
                    Debug.Log($"[ContestedGround] {ruler.Name} road patrol of {made} at {spot} near {player.EntityName}");
                    if (toldRoads.Add(player.entityId))
                    {
                        Standing.Notify(player, $"{ruler.Name} patrols the roads near its bases now.");
                    }
                }
            }
        }

        // ---- The Duke's checkpoints ----

        private static void Checkpoints(World world, Faction ruler, float now)
        {
            ulong time = world.worldTime;
            foreach (Checkpoint c in checkpoints.ToList())
            {
                // Its base went to someone else.
                if (c.Base.Owner != ruler)
                {
                    Dismiss(c);
                    checkpoints.Remove(c);
                }
            }

            // Put one up on the road ahead of a player coming through, near a base.
            foreach (EntityPlayer player in world.Players.list)
            {
                if (!player.IsAlive() || Standing.MemberOf(player) == ruler || !OnRoad(world, player.position)
                    || checkpoints.Any(c => Flat(c.Spot, player.position) < CheckpointSpacing))
                {
                    continue;
                }

                FactionBase home = NearestBaseOf(ruler, player.position);
                if (home == null || home.DistanceTo(player.position) > CheckpointRange || checkpoints.Count(c => c.Base == home) >= MaxCheckpointsPerBase)
                {
                    continue;
                }

                if (FindRoad(world, player.position, 40f, 70f, player.GetVelocityPerSecond(), out Vector3 spot)
                    && !checkpoints.Any(c => Flat(c.Spot, spot) < CheckpointSpacing))
                {
                    checkpoints.Add(new Checkpoint { Base = home, Spot = spot });
                    Debug.Log($"[ContestedGround] {ruler.Name} checkpoint for base #{home.Id} at {spot}");
                }
            }

            foreach (Checkpoint c in checkpoints)
            {
                // Killed counts; unloaded with its chunk (gone, not dead) doesn't.
                bool killed = c.Guards.Any(id => world.GetEntity(id) is EntityAlive g && g.IsDead());
                c.Guards.RemoveAll(id => !(world.GetEntity(id) is EntityAlive g) || g.IsDead() || Npcs.Gone(g));
                if (killed && c.Guards.Count == 0)
                {
                    c.Cleared = true;
                }

                bool someone = world.Players.list.Any(p => Flat(p.position, c.Spot) < GuardRange);
                if (!someone)
                {
                    Dismiss(c);
                    c.Cleared = false;
                    continue;
                }

                // Manned whenever someone's about. A squad killed to the last man isn't replaced
                // while anyone is still near: the way is open until they've gone.
                if (c.Guards.Count == 0 && !c.Cleared)
                {
                    for (int i = 0; i < Mathf.Max(1, Settings.CheckpointGuards); i++)
                    {
                        EntityCgNpc guard = Npcs.Spawn(ruler, i == 0 ? NpcRole.Ranged : (i == 1 ? NpcRole.Ranged : NpcRole.Melee), c.Spot + new Vector3(i - 1, 0f, (i % 2) * 1.5f));
                        if (guard != null)
                        {
                            guard.SetPost(c.Spot, 3f, false);
                            c.Guards.Add(guard.entityId);
                        }
                    }
                }
            }

            // The toll.
            foreach (EntityPlayer player in world.Players.list)
            {
                int id = player.entityId;
                Checkpoint near = checkpoints.Where(c => c.Guards.Count > 0).OrderBy(c => Flat(c.Spot, player.position)).FirstOrDefault();
                // Not someone well above or below the road (mining under it, on a bridge).
                float distance = near != null && Mathf.Abs(player.position.y - near.Spot.y) <= VerticalReach ? Flat(near.Spot, player.position) : float.MaxValue;
                bool owes = Owes(player, ruler, time);
                bool away = !approach.TryGetValue(id, out (Checkpoint at, Vector2 from) came) || Flat(came.at.Spot, player.position) > ClearRange;
                float closest = float.MaxValue;
                if (came.at != null && track.TryGetValue(id, out (Vector2 last, float closest) path))
                {
                    Vector2 here = new Vector2(player.position.x, player.position.z);
                    closest = Mathf.Min(path.closest, ToSegment(new Vector2(came.at.Spot.x, came.at.Spot.z), path.last, here));
                    track[id] = (here, closest);
                }

                if (!owes || (distance > ClearRange && away))
                {
                    // Warned, unpaid, and now clear on the far side of the checkpoint from where
                    // they came: they went through (on foot or in a car between checks). Leaving
                    // the way they came is turning back.
                    // A post whose guards are gone has nobody to open fire.
                    // ...having come up to the guards: someone on a road alongside never did.
                    if (owes && came.at != null && came.at.Guards.Count > 0 && closest <= PassRange && !dodging.ContainsKey(id) && Vector2.Dot(came.from, Side(came.at, player.position)) < 0f)
                    {
                        Dodge(player, came.at, "You went through without paying the toll.");
                    }

                    if (player.Buffs.GetCustomVar(TollDueCVar) > 0f)
                    {
                        player.Buffs.SetCustomVar(TollDueCVar, 0f);
                    }

                    warned.Remove(id);
                    approach.Remove(id);
                    atGuards.Remove(id);
                    track.Remove(id);
                    continue;
                }

                // Only someone on the road: walking past in the fields isn't using it.
                if (distance <= WarnRange && !warned.ContainsKey(id) && OnRoad(world, player.position))
                {
                    warned[id] = now;
                    // Where they came from. Driving (a car can be past the guards by the first
                    // check), behind them. On foot, behind them if they're heading for it, else
                    // where they stand (someone already turning away).
                    Vector3 v = player.GetVelocityPerSecond();
                    Vector2 back = new Vector2(-v.x, -v.z);
                    bool driving = back.sqrMagnitude > 36f;
                    bool toward = Vector2.Dot(-back, -Side(near, player.position)) > 0f;
                    approach[id] = (near, driving || (back.sqrMagnitude > 4f && toward) ? back : Side(near, player.position));
                    track[id] = (new Vector2(player.position.x, player.position.z), distance);
                    player.Buffs.SetCustomVar(TollDueCVar, 1f);
                    player.Buffs.SetCustomVar(TollXCVar, near.Spot.x);
                    player.Buffs.SetCustomVar(TollZCVar, near.Spot.z);
                    Standing.Notify(player, $"{ruler.Name} checkpoint: the toll is {Settings.Toll} dukes.");
                    Standing.Tell(player, $"{ruler.Name} checkpoint. The toll is {Settings.Toll} dukes: talk to a guard to pay, or turn back. Go through without paying and they open fire.");
                }
                else if (distance > PassRange)
                {
                    // Backed away from the guards: the grace starts again when they come back.
                    atGuards.Remove(id);
                }
                else if (warned.ContainsKey(id))
                {
                    // The grace runs from reaching the guards, not from the warning.
                    if (!atGuards.TryGetValue(id, out float at))
                    {
                        atGuards[id] = at = now;
                    }

                    bool waiting = paying.TryGetValue(id, out float since) && now - since <= PayingGraceSeconds;
                    if (now - at > TollGraceSeconds && !dodging.ContainsKey(id) && !waiting)
                    {
                        Dodge(player, near, "You didn't pay the toll.");
                    }
                }
            }

            // A payment whose player left the game is never answered.
            foreach (int id in paying.Keys.Where(id => !world.Players.list.Any(p => p.entityId == id)).ToList())
            {
                paying.Remove(id);
            }
        }

        // How close a point comes to the line from a to b, flat.
        private static float ToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return (a + ab * t - p).magnitude;
        }

        // Which way from a checkpoint a position lies, flat.
        private static Vector2 Side(Checkpoint c, Vector3 pos) => new Vector2(pos.x - c.Spot.x, pos.z - c.Spot.z);

        // Whether a player owes the ruler's toll: not one of its own, not paid up, and not someone
        // its NPCs shoot on sight anyway (Hostile, or a rival faction's member below Friendly, by
        // the standing rules everywhere).
        private static bool Owes(EntityPlayer player, Faction ruler, ulong time) =>
            ruler != null && Settings.Toll > 0 && player.IsAlive() && !SpawnGrace.Has(player) && Standing.MemberOf(player) != ruler && !(paidUntil.TryGetValue(player.entityId, out ulong until) && until > time)
            && !Standing.ShotOnSight(player, ruler);

        // The checkpoint whose living guard this is, if the player stands at it.
        private static Checkpoint GuardAt(EntityPlayer player, int npcId)
        {
            Checkpoint c = CheckpointOf(npcId);
            return c != null && GameManager.Instance.World.GetEntity(npcId) is EntityCgNpc guard && guard.IsAlive()
                && (guard.position - player.position).magnitude <= GuardTalkRange ? c : null;
        }

        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        private static void Dismiss(Checkpoint c)
        {
            World world = GameManager.Instance.World;
            foreach (int id in c.Guards)
            {
                (world.GetEntity(id) as EntityAlive)?.ForceDespawn();
            }

            c.Guards.Clear();
        }

        // The guards open fire on a player who went through without paying or refused.
        private static void Dodge(EntityPlayer player, Checkpoint c, string why)
        {
            Faction ruler = Ruler;
            dodging[player.entityId] = Time.time + DodgeSeconds;
            World world = GameManager.Instance.World;
            foreach (int id in c?.Guards ?? new List<int>())
            {
                if (world.GetEntity(id) is EntityCgNpc guard)
                {
                    guard.HuntTarget = player;
                }
            }

            Debug.Log($"[ContestedGround] {player.EntityName} is dodging {Story.Possessive(ruler?.Name)} toll: {why}");
            Standing.Notify(player, $"{why} {(ruler != null ? Story.Possessive(ruler.Name) : "The")} guards open fire.");
        }

        /// <summary>
        /// Whether the ruler's NPCs shoot this player for dodging a toll: for a while after, near
        /// a checkpoint. From Npcs.IsEnemy.
        /// </summary>
        internal static bool Dodging(EntityPlayer player, Faction own)
        {
            if (own == null || own != Ruler || !dodging.TryGetValue(player.entityId, out float until) || until < Time.time)
            {
                return false;
            }

            return checkpoints.Any(c => Flat(c.Spot, player.position) < DodgeReach);
        }

        private static Checkpoint CheckpointOf(int npcId) => checkpoints.FirstOrDefault(c => c.Guards.Contains(npcId));

        /// <summary>A player asked a checkpoint guard to take the toll. Returns the answer, or null while their game takes it. Server only.</summary>
        internal static string PayToll(EntityPlayer player, int npcId)
        {
            // Only at the checkpoint that warned them, from a guard they can talk to.
            Checkpoint c = GuardAt(player, npcId);
            if (Kind != EndingKind.Rule || Ruler == null || c == null || !approach.TryGetValue(player.entityId, out (Checkpoint at, Vector2 from) offer) || offer.at != c)
            {
                return "There's no toll to pay here.";
            }

            if (paidUntil.TryGetValue(player.entityId, out ulong until) && until > GameManager.Instance.World.worldTime)
            {
                return "You've paid already. Go on through.";
            }

            if (!Owes(player, Ruler, GameManager.Instance.World.worldTime))
            {
                return "There's no toll for you here.";
            }

            if (paying.ContainsKey(player.entityId))
            {
                return null;
            }

            // Their game takes the toll whole or not at all, and says which.
            paying[player.entityId] = Time.time;

            int taken = Story.Take(player, PlayerFactions.DukesItem, Settings.Toll, StoryOp.TakeToll);
            return taken < 0 ? null : TollTaken(player, taken);
        }

        /// <summary>The player's game took dukes for the toll (or the host's own did). Server only.</summary>
        internal static string TollTaken(EntityPlayer player, int count)
        {
            // Only an answer to a toll the server asked for.
            if (!paying.Remove(player.entityId))
            {
                return null;
            }

            // Their game takes it whole or not at all: short of it, nothing was taken.
            if (count < Settings.Toll)
            {
                return $"You need {Settings.Toll} dukes for the toll. Turn back, or pay another way: they'll shoot.";
            }

            paidUntil[player.entityId] = GameManager.Instance.World.worldTime + PaidTicks;
            dodging.Remove(player.entityId);
            warned.Remove(player.entityId);
            approach.Remove(player.entityId);
            atGuards.Remove(player.entityId);
            track.Remove(player.entityId);
            player.Buffs.SetCustomVar(TollDueCVar, 0f);
            foreach (Checkpoint c in checkpoints)
            {
                foreach (int id in c.Guards)
                {
                    if (GameManager.Instance.World.GetEntity(id) is EntityCgNpc guard && guard.HuntTarget == player)
                    {
                        guard.HuntTarget = null;
                    }
                }
            }

            Debug.Log($"[ContestedGround] {player.EntityName} paid {Story.Possessive(Ruler?.Name)} toll");
            return $"Toll paid. Safe passage through {(Ruler != null ? Story.Possessive(Ruler.Name) : "the")} checkpoints for a day.";
        }

        /// <summary>A player told a checkpoint guard they won't pay. Server only.</summary>
        internal static string RefuseToll(EntityPlayer player, int npcId)
        {
            Checkpoint c = GuardAt(player, npcId);
            if (Kind != EndingKind.Rule || c == null || !Owes(player, Ruler, GameManager.Instance.World.worldTime)
                || !approach.TryGetValue(player.entityId, out (Checkpoint at, Vector2 from) offer) || offer.at != c)
            {
                return "There's no toll here.";
            }

            Dodge(player, c, "You refused the toll.");
            return null;
        }

        // ---- The Free Traders' markets ----

        /// <summary>Every trader stocks more and sells doses of the cure, once markets are back.</summary>
        [HarmonyPatch(typeof(TraderInfo), nameof(TraderInfo.Spawn))]
        private static class MarketStock
        {
            private static void Postfix(TraderInfo __instance, GameRandom random, List<ItemStack> __result)
            {
                // A client restocks a trader whose window it has open through a reset, and sends the
                // stock to the server: it goes by the ending the server sent it.
                EndingKind kind = SingletonMonoBehaviour<ConnectionManager>.Instance?.IsServer == true ? Kind : ClientResearch.Ending.Kind;
                if (kind != EndingKind.Markets || __instance.IsVendingMachine || __instance.PlayerOwned || __result == null)
                {
                    return;
                }

                // A second pass over the trader's list: more of everything.
                __instance.SpawnLootItemsFromList(random, __instance.traderItems, -1, __result, null);
                if (TraderInfo.traderItemGroups != null && TraderInfo.traderItemGroups.TryGetValue(CureMarketGroup, out TraderInfo.TraderItemGroup group))
                {
                    // One draw: the group's own count (3 to 6 picks) is how many it adds.
                    __instance.SpawnItemsFromGroup(random, group, 1, __result, false);
                }
            }
        }

        /// <summary>A trader last stocked before markets came back restocks the next time it's opened.</summary>
        [HarmonyPatch(typeof(TraderManager), nameof(TraderManager.TraderInventoryRequested))]
        private static class RestockForMarkets
        {
            private static void Prefix(TraderData trader, out bool __state)
            {
                // Traders only: vending machines and player-owned stock aren't part of the market.
                TraderInfo info = trader != null && trader.TraderID >= 0 && TraderInfo.traderInfoList != null && trader.TraderID < TraderInfo.traderInfoList.Length ? TraderInfo.traderInfoList[trader.TraderID] : null;
                // A trader first opened since the ending (no stock date yet) is stamped too.
                __state = Kind == EndingKind.Markets && info != null && !info.IsVendingMachine && !info.PlayerOwned && trader.lastInventoryUpdate < Race.EndingSince;
                if (__state)
                {
                    trader.lastInventoryUpdate = 0;
                }
            }

            // Vanilla dates a restock to the start of its interval, which can be before the
            // ending: mark it as stocked since the ending, so it isn't forced again.
            private static void Postfix(TraderData trader, bool __state)
            {
                if (__state && trader.lastInventoryUpdate < Race.EndingSince)
                {
                    trader.lastInventoryUpdate = Race.EndingSince;
                }
            }
        }

        // ---- Whiteriver's quieter roads ----

        /// <summary>Fewer wandering hordes once settlements come back (Settings.FewerHordes of them don't come).</summary>
        [HarmonyPatch(typeof(AIDirectorWanderingHordeComponent), nameof(AIDirectorWanderingHordeComponent.StartSpawning))]
        private static class FewerHordes
        {
            private static bool Prefix(AIDirectorWanderingHordeComponent __instance, AIWanderingHordeSpawner.SpawnType _spawnType)
            {
                if (Kind != EndingKind.Free || _spawnType != AIWanderingHordeSpawner.SpawnType.Horde || Random.value >= Settings.FewerHordes)
                {
                    return true;
                }

                Debug.Log("[ContestedGround] A wandering horde didn't come: the roads are safer now");
                __instance.ChooseNextTime(_spawnType);
                return false;
            }
        }

        // ---- No new specials ----

        private static bool picking;

        /// <summary>
        /// Specials that join vanilla's hordes (Config/entitygroups.xml) thin out with the cloud:
        /// a pick that lands on one is picked again, unless the night's special roll says keep it.
        /// </summary>
        [HarmonyPatch(typeof(EntityGroups), nameof(EntityGroups.GetRandomEntityFromGroupMaxTier))]
        private static class ThinHordeSpecials
        {
            private static void Postfix(string _sEntityGroupName, EntityClass.EntityTierTypes maxTier, ref int lastClassId, bool isEnemy, bool isAnimal, GameRandom random, ref int __result)
            {
                if (picking || Kind == EndingKind.None || __result < 0 || !IsSpecialClass(__result))
                {
                    return;
                }

                // Vanilla's sky, not BloodMoon.Active: the horde's first pick comes in the frame the
                // sky turns, before this mod's update sees it.
                float keep = GameManager.Instance.World?.aiDirector?.BloodMoonComponent?.BloodMoonActive == true ? Race.SpecialScale(null) : OffNightSpecials();
                if (Random.value < keep)
                {
                    return;
                }

                picking = true;
                try
                {
                    for (int i = 0; i < 6; i++)
                    {
                        int again = EntityGroups.GetRandomEntityFromGroupMaxTier(_sEntityGroupName, maxTier, ref lastClassId, isEnemy, isAnimal, random);
                        if (again >= 0 && !IsSpecialClass(again))
                        {
                            __result = again;
                            return;
                        }
                    }

                    // Nothing but specials came up: no spawn this time (vanilla's callers skip a -1).
                    __result = -1;
                }
                finally
                {
                    picking = false;
                }
            }

            private static bool IsSpecialClass(int classId) =>
                EntityClass.list.TryGetValue(classId, out EntityClass ec) && ec.entityClassName.StartsWith("cgZombie");
        }

        // ---- Clients and testing ----

        /// <summary>What clients are told about the ending.</summary>
        internal static EndingView View() => new EndingView { Kind = Kind, Moons = (byte)Mathf.Min(Race.Moons, 255) };

        internal static void Clear()
        {
            checkpoints.Clear();
            paidUntil.Clear();
            warned.Clear();
            dodging.Clear();
            paying.Clear();
            approach.Clear();
            atGuards.Clear();
            track.Clear();
            toldVote.Clear();
            nextRoadPatrol.Clear();
            toldRoads.Clear();
        }

        internal static string Report()
        {
            if (Kind == EndingKind.None)
            {
                return "The race is on: no ending yet.";
            }

            string vote = Kind == EndingKind.Vote ? $" Vote ends at {Race.VoteUntil}. {Tally()}" : "";
            return $"Ending: {Kind} ({Title(Kind)}), run by {Ruler?.Name ?? "nobody"}, since day {Race.EndingDay}. Turning {(Turning.Enabled ? "on" : "off")}. "
                + $"{Race.Moons} blood moons since: horde x{Race.HordeScale():0.##}, specials x{Race.SpecialScale(null):0.##}, off-night specials x{OffNightSpecials():0.##}.{vote} "
                + $"Checkpoints: {string.Join("; ", checkpoints.Select(c => $"base #{c.Base.Id} at {c.Spot} ({c.Guards.Count} guards)"))}. "
                + $"Players: {string.Join("; ", GameManager.Instance.World.Players.list.Select(p => $"{p.EntityName} {(OnRoad(GameManager.Instance.World, p.position) ? "on a road" : "off road")}, {NearestBaseOf(Ruler, p.position)?.DistanceTo(p.position) ?? -1:0} m from {Ruler?.Name}'s nearest base{(p.Buffs.GetCustomVar(TollDueCVar) > 0f ? ", owes the toll" : "")}"))}.";
        }

        /// <summary>For testing: sets the ending outright, or ends the vote now.</summary>
        internal static string Command(EntityPlayer caller, string sub, string arg)
        {
            switch (sub)
            {
                case "set":
                    if (!Research.Over)
                    {
                        return "The race isn't won yet: cgstory set <faction> 100 first.";
                    }

                    if (!System.Enum.TryParse(arg, true, out EndingKind kind) || kind == EndingKind.None)
                    {
                        return "Usage: cgending set <free|rule|markets|lost|vote>";
                    }

                    if (kind != EndingKind.Vote)
                    {
                        Turning.SetEnabled(kind == EndingKind.Lost);
                    }

                    Race.SetEnding(kind);
                    return Report();
                case "resolve":
                    if (Kind != EndingKind.Vote)
                    {
                        return "There's no vote on.";
                    }

                    Race.CloseVote();
                    return Report();
                case "vote":
                    if (caller == null || !int.TryParse(arg, out int choice))
                    {
                        return "Usage: cgending vote <2 free|3 rule|4 markets> (as the calling player)";
                    }

                    return Vote(caller, choice);
                case "moons":
                    if (!int.TryParse(arg, out int n))
                    {
                        return "Usage: cgending moons <n>";
                    }

                    Race.SetMoons(n);
                    return Report();
                case "trader":
                {
                    EntityTrader trader = caller == null ? null : GameManager.Instance.World.Entities.list.OfType<EntityTrader>()
                        .OrderBy(t => (t.position - caller.position).sqrMagnitude).FirstOrDefault();
                    if (trader?.TraderData == null)
                    {
                        return "No trader loaded.";
                    }

                    trader.TraderData.lastInventoryUpdate = 0;
                    GameManager.Instance.traderManager.TraderInventoryRequested(trader.TraderData, -1);
                    int doses = trader.TraderData.PrimaryInventory.Where(x => x.Item.itemValue.ItemClass?.Name == CureItem).Sum(x => x.Item.count);
                    return $"{trader.EntityName} restocked: {trader.TraderData.PrimaryInventory.Count} stacks, {doses} doses of the cure.";
                }

                default:
                    return Report();
            }
        }
    }

    /// <summary>What a client knows about the ending.</summary>
    internal struct EndingView
    {
        internal EndingKind Kind;
        internal byte Moons;
    }

    /// <summary>Admin and testing command for the world after the cure.</summary>
    [UnityEngine.Scripting.Preserve]
    public class ConsoleCmdCgEnding : ConsoleCmdAbstract
    {
        public override string[] getCommands() => new[] { "cgending" };

        public override string getDescription() => "Contested Ground: the world after the cure (admin and testing).";

        public override string getHelp() =>
            "cgending                          - the ending, blood moon scaling, checkpoints\n" +
            "cgending set <free|rule|markets|lost|vote> - set the ending (the race must be won)\n" +
            "cgending resolve                  - end a player faction's vote now\n" +
            "cgending vote <2|3|4>             - vote as yourself: 2 free, 3 the Duke's way, 4 markets\n" +
            "cgending moons <n>                - set how many blood moons have come since the cure\n" +
            "cgending trader                   - restock the trader nearest you now and count its doses of the cure";

        public override void Execute(List<string> args, CommandSenderInfo sender)
        {
            if (!FactionServer.Running)
            {
                CommandUtil.Out("The faction server isn't running.");
                return;
            }

            string sub = args.Count > 0 ? args[0].ToLowerInvariant() : "";
            string arg = args.Count > 1 ? args[1] : null;
            // The player to act as: the last argument for vote, the first for trader; you by default.
            EntityPlayer player = CommandUtil.Player(sub == "trader" ? arg : args.Count > 2 ? args[2] : null, sender);
            CommandUtil.Out(Ending.Command(player, sub, arg));
        }
    }
}
