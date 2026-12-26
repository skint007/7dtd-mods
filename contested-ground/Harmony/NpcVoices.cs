using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ContestedGround
{
    /// <summary>Who an NPC is, beyond its role: it picks which lines the NPC says and how it talks.</summary>
    internal enum Personality
    {
        Veteran,
        Tired,
        Bitter,
        Joker,
        Jumpy,
        Cheerful,
    }

    /// <summary>
    /// NPCs talk. The clips are 16-bit PCM WAVs in the mod's Voices/ folder named
    /// <c>&lt;line id&gt;_&lt;voice&gt;</c>, six voices (m1-m3, f1-f3). Mod XML can only point at audio
    /// in a Unity asset bundle, so, as in Common Sense, each WAV is read into an AudioClip and put
    /// in the game's clip cache, where Config/sounds.xml's node <c>cgvoice_&lt;clip&gt;</c> finds it.
    /// Harmony/VoiceGen/generate_voices.py writes both from lines.md.
    ///
    /// The server decides who says what (<see cref="Update"/>) and plays it on the NPC; vanilla
    /// relays it to the players nearby. A line's pool is its id without the last word (idle,
    /// war_&lt;faction id&gt;, friend, &lt;personality&gt;_idle, role_guard, ask_home, news_lost...);
    /// special_&lt;kind&gt;, fight_reload, and fight_got are pools of one. Each NPC has a
    /// <see cref="Personality"/> tied to its voice, and personality lines are only recorded in
    /// the two voices that carry it.
    /// </summary>
    internal static class NpcVoices
    {
        internal const string NodePrefix = "cgvoice_";
        internal const string ClipPrefix = "ContestedGround/Voices/";
        private static readonly string[] MaleVoices = { "m1", "m2", "m3" };
        private static readonly string[] FemaleVoices = { "f1", "f2", "f3" };

        // The two personalities each voice carries. lines.md records each personality's lines in
        // exactly these voices (its "Voices:" lines), one male and one female each.
        private static readonly Dictionary<string, Personality[]> VoicePersonalities = new Dictionary<string, Personality[]>
        {
            ["m1"] = new[] { Personality.Bitter, Personality.Joker },
            ["m2"] = new[] { Personality.Jumpy, Personality.Cheerful },
            ["m3"] = new[] { Personality.Veteran, Personality.Tired },
            ["f1"] = new[] { Personality.Veteran, Personality.Joker },
            ["f2"] = new[] { Personality.Tired, Personality.Bitter },
            ["f3"] = new[] { Personality.Jumpy, Personality.Cheerful },
        };

        private const float CheckSeconds = 0.5f;
        // About as far as a line carries (the sound's audio source). Nobody starts a line while an
        // NPC within this is talking, or one a player within this of both could hear.
        private const float HearRange = 50f;
        // How long an opening callout, a special warning, a found-you line or an answer waits for a turn.
        private const float RetrySeconds = 4f;
        private const float LineMargin = 0.5f;
        private const float IdleMin = 45f, IdleMax = 120f, IdleRange = 25f;
        private const float FriendRange = 4f, FriendChance = 0.3f, FriendCooldown = 120f;
        private const float PleaChance = 0.6f, PleaCooldown = 60f;
        // How long a freed prisoner's thanks may wait for others to finish: longer than any line,
        // since it's their only one.
        private const float FreedWait = 15f;
        private const float SearchMin = 15f, SearchMax = 30f;
        private const float FightMin = 10f, FightMax = 20f;
        private const float ReloadChance = 0.4f, GotChance = 0.5f;
        // Two idle NPCs this close talk to each other, at this chance per idle line.
        private const float ChatRange = 8f, ChatChance = 0.35f;
        // How often fresh news wins over other idle chatter, and how often a nearby friend answers it.
        private const float NewsChance = 0.6f, AnswerNewsChance = 0.5f;
        // Of talks between two NPCs, how many start with a story line instead of a question.
        private const float StoryChatShare = 0.25f;
        // News counts as fresh for this long. Once an NPC tells a piece of news, nobody within
        // earshot of them repeats it for NewsQuiet seconds; each NPC tells it once.
        private const float NewsSeconds = 900f, NewsQuiet = 600f;
        // Friends of an NPC who died this close by mention it once their fight is over, if it was
        // this recent. At most MateLines of them do.
        private const float MateRange = 25f, MateSeconds = 120f;
        private const int MateLines = 2;
        // An NPC doesn't say any of its last few lines again while it has others to say.
        private const int RecentLines = 6;

        private static readonly string[] ChatTopics = { "home", "war", "cure" };

        /// <summary>Clip name (line id and voice) -> length in seconds. Filled on every machine.</summary>
        internal static readonly Dictionary<string, float> Clips = new Dictionary<string, float>();

        // "<voice>:<pool>" -> clip names.
        private static readonly Dictionary<string, List<string>> pools = new Dictionary<string, List<string>>();

        private sealed class State
        {
            internal float NextCheck, BusyUntil, NextIdle, NextFight, NextFriend, NextPlea, RetryUntil, SeenAt;
            internal EntityAlive Target, Pending;
            internal bool Reloading, Found;
            // Its last few lines, newest last.
            internal readonly List<string> Recent = new List<string>();
            // Friendly players within greeting range at the last check.
            internal readonly HashSet<int> Near = new HashSet<int>();
            // An answer it owes another NPC: the pool, and from when until when it may say it.
            internal string Reply;
            internal float ReplyAt, ReplyUntil;
            // A friend who died nearby, and when.
            internal int MateId = -1;
            internal float MateAt;
            // News it has told (keys from NewsFor).
            internal readonly HashSet<string> Told = new HashSet<string>();
        }

        private static readonly ConditionalWeakTable<EntityCgNpc, State> states = new ConditionalWeakTable<EntityCgNpc, State>();
        // Lines playing and when they finish. Lines on an NPC follow it, so overlap uses where it is
        // now; a line played at a spot (a freed prisoner's, who) is null and uses where.
        private static readonly List<(Entity who, Vector3 where, float until)> talking = new List<(Entity, Vector3, float)>();
        // A freed prisoner's thanks waiting for a turn: the clip, where, and from when until when.
        private static readonly List<(string clip, Vector3 where, float from, float until)> freedLines = new List<(string, Vector3, float, float)>();
        // (faction index, hunted player id) -> when that hunt squad may call out again.
        private static readonly Dictionary<(int, int), float> squadNext = new Dictionary<(int, int), float>();
        // News key -> where and when NPCs told it lately.
        private static readonly Dictionary<string, List<(Vector3 where, float at)>> told = new Dictionary<string, List<(Vector3, float)>>();

        /// <summary>
        /// Call once at startup. Reads every clip in Voices/. Dedicated servers play no audio, so
        /// they only keep the lengths, which decide when an NPC may talk again.
        /// </summary>
        internal static void Load(string modPath)
        {
            string folder = Path.Combine(modPath, "Voices");
            if (!Directory.Exists(folder))
            {
                return;
            }

            foreach (string path in Directory.GetFiles(folder, "*.wav"))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                int split = name.LastIndexOf('_');
                if (split <= 0)
                {
                    continue;
                }

                try
                {
                    float[] samples = ReadWav(path, out int channels, out int rate);
                    if (!GameManager.IsDedicatedServer)
                    {
                        AudioClip clip = AudioClip.Create(ClipPrefix + name, samples.Length / channels, channels, rate, false);
                        clip.SetData(samples, 0);
                        Audio.Manager.audioClipAssetCache[ClipPrefix + name] = clip;
                    }

                    Clips[name] = (float)samples.Length / channels / rate;
                    string key = name.Substring(split + 1) + ":" + PoolOf(name.Substring(0, split));
                    if (!pools.TryGetValue(key, out List<string> pool))
                    {
                        pools[key] = pool = new List<string>();
                    }

                    pool.Add(name);
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[ContestedGround] Could not load {path}: {e.Message}");
                }
            }

            Debug.Log($"[ContestedGround] Loaded {Clips.Count} NPC voice clips");
            foreach (KeyValuePair<string, Personality[]> voice in VoicePersonalities)
            {
                foreach (Personality personality in voice.Value)
                {
                    if (Clips.Count > 0 && !pools.ContainsKey(voice.Key + ":" + PersonalityPool(personality, "idle")))
                    {
                        Debug.LogWarning($"[ContestedGround] Voice {voice.Key} has no {personality} lines; lines.md and NpcVoices disagree on which voices carry it.");
                    }
                }
            }
        }

        /// <summary>A line's pool: its id without the last word, except the pools of one.</summary>
        internal static string PoolOf(string line)
        {
            if (line.StartsWith("special_") || line == "fight_reload" || line == "fight_got")
            {
                return line;
            }

            int split = line.LastIndexOf('_');
            return split > 0 ? line.Substring(0, split) : line;
        }

        /// <summary>The NPC's voice: male or female to match its body, then one of three by entity id.</summary>
        internal static string VoiceOf(EntityCgNpc npc)
        {
            string[] voices = npc.IsMale ? MaleVoices : FemaleVoices;
            return voices[new System.Random(npc.entityId ^ 0x5f3759d).Next(voices.Length)];
        }

        /// <summary>The NPC's personality: one of the two its voice carries, by entity id.</summary>
        internal static Personality PersonalityOf(EntityCgNpc npc)
        {
            Personality[] two = VoicePersonalities[VoiceOf(npc)];
            return two[new System.Random(Seed(npc.entityId, 0x2c1b3c6d)).Next(two.Length)];
        }

        /// <summary>
        /// A seed for picking something about an NPC from its entity id. System.Random's first
        /// numbers follow its seed closely, so NPCs with ids next to each other picked alike;
        /// mixing the bits first spreads them.
        /// </summary>
        internal static int Seed(int entityId, int salt)
        {
            uint h = (uint)(entityId ^ salt);
            h ^= h >> 16;
            h *= 0x85ebca6b;
            h ^= h >> 13;
            h *= 0xc2b2ae35;
            h ^= h >> 16;
            return (int)(h & 0x7fffffff);
        }

        private static string PersonalityPool(Personality personality, string kind) => personality.ToString().ToLowerInvariant() + "_" + kind;

        /// <summary>The NPC's role pool (role_guard...), or null for quartermasters, scientists and cooks.</summary>
        internal static string RolePool(EntityCgNpc npc)
        {
            switch (npc.Role)
            {
                case NpcRole.Sentry:
                    return "role_sentry";
                case NpcRole.Officer:
                    return "role_officer";
                case NpcRole.Captive:
                    return "role_prisoner";
                case NpcRole.Quartermaster:
                case NpcRole.Scientist:
                case NpcRole.Cook:
                    return null;
                default:
                    // Inside a base counts as guarding it (a contract's jailers aren't in the garrison).
                    return npc.Faction == null ? "role_wanderer"
                        : NpcSpawner.GuardedBy(npc.entityId) != null || FactionServer.Territory?.At(npc.position) != null ? "role_guard"
                        : "role_patrol";
            }
        }

        // Its faction's war talk and greetings. Player-founded factions share one pool of each.
        private static string WarPool(EntityCgNpc npc) => FactionPool(npc, "war_");

        private static string GreetPool(EntityCgNpc npc) => FactionPool(npc, "greet_");

        private static string FactionPool(EntityCgNpc npc, string prefix) => npc.Faction == null ? null : prefix + (npc.Faction.PlayerMade ? "player" : npc.Faction.Id);

        /// <summary>
        /// Server, every update of a live NPC: says a line when something happens (a new target,
        /// a reload, a kill, finding its hunted player, a special, a friend dying), now and then in
        /// a fight or while searching, idle chatter near players (news, its personality, its role,
        /// its faction, talking with a friend nearby), and a greeting for friendly players walking
        /// by. Prisoners call out to players who come close.
        /// </summary>
        internal static void Update(EntityCgNpc npc)
        {
            if (Clips.Count == 0)
            {
                return;
            }

            float now = Time.time;
            State s = states.GetOrCreateValue(npc);
            if (now < s.NextCheck || !npc.IsAlive())
            {
                return;
            }

            s.NextCheck = now + CheckSeconds;
            if (npc.Role == NpcRole.Captive)
            {
                // Not once they're out (Escorts.cs): their thanks went with the rescue.
                if (!Escorts.IsFree(npc.entityId))
                {
                    Plead(npc, s, now);
                }

                return;
            }

            if (s.NextIdle == 0f)
            {
                s.NextIdle = now + Random.Range(IdleMin, IdleMax);
            }

            // A target that just died counts as gone, though the AI may not have dropped it yet.
            EntityAlive target = npc.GetAttackTarget();
            if (target != null && !target.IsAlive())
            {
                target = null;
            }

            // A fight drops any answer it owed.
            if (target != null)
            {
                s.Reply = null;
            }

            EntityAlive last = s.Target;
            bool reloadStarted = npc.Reloading && !s.Reloading;
            s.Reloading = npc.Reloading;
            int hunted = NpcSpawner.HuntOf(npc.entityId);
            // Kept up to date in fights too, so a player who walked up mid-fight isn't greeted after it.
            bool friendArrived = Arrived(npc, s, true);

            // A target change in the same check is handled at the next one.
            if (reloadStarted)
            {
                if (Random.value < ReloadChance)
                {
                    Say(npc, s, "fight_reload");
                }

                return;
            }

            // A hunter closing in on its player (within 50 m it goes for them, seen or not) keeps
            // searching until it sees them close enough to hear it, then calls out that it found
            // them. Lines carry about that far, so this is when the player hears the search.
            if (target != null && target.entityId == hunted && !s.Found)
            {
                s.Target = target;
                s.Pending = null;
                if (!npc.CanSee(target) || npc.GetDistanceSq(target) > HearRange * HearRange)
                {
                    s.SeenAt = 0f;
                    Search(npc, s, hunted, now);
                }
                else
                {
                    if (s.SeenAt == 0f)
                    {
                        s.SeenAt = now;
                    }

                    if (Say(npc, s, "found") || now >= s.SeenAt + RetrySeconds)
                    {
                        s.Found = true;
                        s.NextFight = now + Random.Range(FightMin, FightMax);
                    }
                }

                return;
            }

            // Back on the target it had: any callout still waiting is dropped, so the next new
            // target gets a full wait of its own.
            if (target == last)
            {
                s.Pending = null;
            }
            else
            {
                // A special warning or opening a fight waits a few seconds for a turn to talk; a kill
                // callout is skipped when someone is talking.
                bool special = target != null && SpecialZombies.IsSpecial(target);
                bool opening = target != null && last == null;
                bool said = special ? Say(npc, s, "special_" + SpecialZombies.NameOf(target).ToLowerInvariant())
                    : last != null && !last.IsAlive() && Random.value < GotChance ? Say(npc, s, "fight_got")
                    : opening && Say(npc, s, "fight");
                if (!said && (special || opening))
                {
                    if (s.Pending != target)
                    {
                        s.Pending = target;
                        s.RetryUntil = now + RetrySeconds;
                    }

                    if (now < s.RetryUntil)
                    {
                        return;
                    }
                }

                s.Pending = null;
                s.Target = target;
                // A fight starting, or a line just said, restarts the chatter timer; switching
                // targets mid-fight doesn't.
                if (said || last == null)
                {
                    s.NextFight = now + Random.Range(FightMin, FightMax);
                }

                if (said || target == null)
                {
                    return;
                }
            }

            if (target != null)
            {
                if (now >= s.NextFight)
                {
                    s.NextFight = now + Random.Range(FightMin, FightMax);
                    Say(npc, s, "fight");
                }

                return;
            }

            // An answer to a friend who just spoke to it, once they've finished.
            if (s.Reply != null)
            {
                if (now >= s.ReplyAt && (Say(npc, s, s.Reply) || now >= s.ReplyUntil))
                {
                    s.Reply = null;
                }

                return;
            }

            // A friend died near it: once the fight's over, a word for them (two friends at most).
            if (s.MateId >= 0)
            {
                string key = "mate:" + s.MateId;
                if (now - s.MateAt > MateSeconds || !MayTell(npc, key, MateLines, anywhere: true))
                {
                    s.MateId = -1;
                }
                else if (PlayerWithin(npc, HearRange) && Say(npc, s, "news_mate"))
                {
                    Told(npc, key);
                    s.MateId = -1;
                    return;
                }
            }

            Personality personality = PersonalityOf(npc);
            if (friendArrived && now >= s.NextFriend && Random.value < FriendChance && Say(npc, s, ("friend", 1f), (PersonalityPool(personality, "friend"), 0.6f), (GreetPool(npc), 0.4f)))
            {
                s.NextFriend = now + FriendCooldown;
                return;
            }

            // Quartermasters, scientists and cooks greet people but don't chat; they have their dialog or kitchen.
            if (npc.Role == NpcRole.Quartermaster || npc.Role == NpcRole.Scientist || npc.Role == NpcRole.Cook)
            {
                return;
            }

            // Hunters still walking toward their player.
            if (npc.Search && hunted >= 0)
            {
                Search(npc, s, hunted, now);
                return;
            }

            // Raiders still on their raid don't chat.
            if (NpcSpawner.IsRaiding(npc.entityId))
            {
                return;
            }

            if (now >= s.NextIdle)
            {
                s.NextIdle = now + Random.Range(IdleMin, IdleMax);
                if (PlayerWithin(npc, IdleRange))
                {
                    Idle(npc, s, personality, now);
                }
            }
        }

        // An idle line: fresh news, a question for a friend standing close, or chatter.
        private static void Idle(EntityCgNpc npc, State s, Personality personality, float now)
        {
            EntityCgNpc partner = Random.value < ChatChance ? Partner(npc, now) : null;
            (string pool, string key)? news = NewsFor(npc, s, now);
            if (news.HasValue && Random.value < NewsChance && Say(npc, s, news.Value.pool))
            {
                s.Told.Add(news.Value.key);
                Told(npc, news.Value.key);
                if (partner != null && Random.value < AnswerNewsChance)
                {
                    Ask(partner, s, "answer_any", now);
                }

                return;
            }

            if (partner != null)
            {
                // A question for them, or now and then something people say about the leak, which
                // they answer as they would news.
                string topic = Topic(npc, s);
                bool story = Random.value < StoryChatShare;
                if (story ? Say(npc, s, "story") : Say(npc, s, "ask_" + topic))
                {
                    Ask(partner, s, story ? "answer_any" : "answer_" + topic, now);
                }

                return;
            }

            // Its own personality's lines most, then its role's and its faction's, then the
            // lines everyone has and the story.
            Say(npc, s, (PersonalityPool(personality, "idle"), 4f), (RolePool(npc), 2f), (WarPool(npc), 2f), ("idle", 2f), ("story", 1f));
        }

        // A topic with a question it hasn't asked in its last few lines, if there is one.
        private static string Topic(EntityCgNpc npc, State s)
        {
            string voice = VoiceOf(npc);
            List<string> fresh = ChatTopics.Where(topic => pools.TryGetValue(voice + ":ask_" + topic, out List<string> clips) && clips.Any(c => !s.Recent.Contains(c))).ToList();
            List<string> from = fresh.Count > 0 ? fresh : ChatTopics.ToList();
            return from[Random.Range(0, from.Count)];
        }

        // Has the partner answer from a pool once the speaker (whose state is given) has finished.
        private static void Ask(EntityCgNpc partner, State speaker, string pool, float now)
        {
            State p = states.GetOrCreateValue(partner);
            p.Reply = pool;
            p.ReplyAt = speaker.BusyUntil;
            p.ReplyUntil = p.ReplyAt + RetrySeconds;
            p.NextIdle = Mathf.Max(p.NextIdle, now + IdleMin);
        }

        // Another idle NPC on the same side close enough to talk to, or null.
        private static EntityCgNpc Partner(EntityCgNpc npc, float now)
        {
            foreach (Entity entity in npc.world.Entities.list)
            {
                if (entity is EntityCgNpc other && other != npc && other.IsAlive() && !Downed.IsDowned(other) && !Npcs.Gone(other) && npc.IsFriend(other)
                    && other.Role != NpcRole.Captive && other.Role != NpcRole.Quartermaster && other.Role != NpcRole.Scientist && other.Role != NpcRole.Cook
                    && npc.GetDistanceSq(other) <= ChatRange * ChatRange && other.GetAttackTarget() == null
                    && !NpcSpawner.IsRaiding(other.entityId) && NpcSpawner.HuntOf(other.entityId) < 0)
                {
                    State p = states.GetOrCreateValue(other);
                    if (p.Reply == null && now >= p.BusyUntil)
                    {
                        return other;
                    }
                }
            }

            return null;
        }

        // The freshest news this NPC hasn't told yet, and nobody near has just told: a blood moon
        // tonight, or one of its faction's bases attacked, lost or taken.
        private static (string pool, string key)? NewsFor(EntityCgNpc npc, State s, float now)
        {
            if (NpcNews.BloodMoonTonight())
            {
                string key = "bloodmoon:" + GameStats.GetInt(EnumGameStats.BloodMoonDay);
                if (!s.Told.Contains(key) && MayTell(npc, key, 1))
                {
                    return ("news_bloodmoon", key);
                }
            }

            Faction own = npc.Faction;
            if (own == null)
            {
                return null;
            }

            for (int i = NpcNews.Events.Count - 1; i >= 0; i--)
            {
                // Not break: a renewed attack keeps its place in the list with a new time.
                NewsEvent e = NpcNews.Events[i];
                if (now - e.At > NewsSeconds)
                {
                    continue;
                }

                // By name too: a player faction slot founded again is someone else.
                bool by = e.By == own && e.ByName == own.Name, from = e.From == own && e.FromName == own.Name;
                string pool = e.Kind == NewsKind.Taken && by ? "news_took"
                    : (e.Kind == NewsKind.Taken || e.Kind == NewsKind.Fell) && from ? "news_lost"
                    : e.Kind == NewsKind.Attacked && from ? "news_attacked"
                    : null;
                string key = "event:" + e.Id;
                if (pool != null && !s.Told.Contains(key) && MayTell(npc, key, 1))
                {
                    return (pool, key);
                }
            }

            return null;
        }

        // Whether fewer than max NPCs within earshot of this one (or anywhere) have told this lately.
        private static bool MayTell(EntityCgNpc npc, string key, int max, bool anywhere = false)
        {
            float now = Time.time;
            return !told.TryGetValue(key, out var list) || list.Count(t => now - t.at <= NewsQuiet && (anywhere || (t.where - npc.position).sqrMagnitude <= HearRange * HearRange)) < max;
        }

        private static void Told(EntityCgNpc npc, string key)
        {
            float now = Time.time;
            if (!told.TryGetValue(key, out var list))
            {
                told[key] = list = new List<(Vector3, float)>();
            }

            list.RemoveAll(t => now - t.at > NewsQuiet);
            list.Add((npc.position, now));
            if (told.Count > 200)
            {
                foreach (string old in told.Where(kv => kv.Value.All(t => now - t.at > NewsQuiet)).Select(kv => kv.Key).ToList())
                {
                    told.Remove(old);
                }
            }
        }

        /// <summary>Server: an NPC died. Others of its side nearby will say something once their fight is over.</summary>
        internal static void MateDied(EntityCgNpc dead)
        {
            float now = Time.time;
            foreach (Entity entity in dead.world.Entities.list)
            {
                if (entity is EntityCgNpc other && other != dead && other.IsAlive() && other.Role != NpcRole.Captive && other.Faction == dead.Faction
                    && other.GetDistanceSq(dead) <= MateRange * MateRange)
                {
                    State s = states.GetOrCreateValue(other);
                    s.MateId = dead.entityId;
                    s.MateAt = now;
                }
            }
        }

        /// <summary>
        /// Server: a player just freed this prisoner. A word of thanks where they stood, as they
        /// walk off (Escorts.cs). It waits for the prisoner's own line, or anyone's nearby, to finish.
        /// </summary>
        internal static void Freed(EntityCgNpc npc)
        {
            if (Clips.Count == 0 || !pools.TryGetValue(VoiceOf(npc) + ":role_freed", out List<string> clips))
            {
                return;
            }

            float from = Mathf.Max(Time.time, states.GetOrCreateValue(npc).BusyUntil);
            freedLines.Add((clips[Random.Range(0, clips.Count)], npc.position, from, from + FreedWait));
            NpcDebug.Log(npc, "is freed");
        }

        /// <summary>Drops lines waiting for a turn, for a new world.</summary>
        internal static void ClearQueue()
        {
            freedLines.Clear();
            talking.Clear();
        }

        /// <summary>Server, every update: plays freed prisoners' thanks once nobody near is talking.</summary>
        internal static void Tick()
        {
            float now = Time.time;
            for (int i = freedLines.Count - 1; i >= 0; i--)
            {
                (string clip, Vector3 where, float from, float until) = freedLines[i];
                if (now > until)
                {
                    freedLines.RemoveAt(i);
                    continue;
                }

                if (now < from)
                {
                    continue;
                }

                if (!Talking(where, null))
                {
                    // Here (a host) and once to every client. GameManager.PlaySoundAtPositionServer
                    // would reach a host's guests twice (a broadcast and a sound package).
                    if (!GameManager.IsDedicatedServer)
                    {
                        Audio.Manager.Play(where, NodePrefix + clip, -1, false, 1f);
                    }

                    SingletonMonoBehaviour<ConnectionManager>.Instance.SendPackage(NetPackageManager.GetPackage<NetPackageSoundAtPosition>().Setup(where, NodePrefix + clip, AudioRolloffMode.Logarithmic, (int)HearRange, -1, 1f));
                    talking.Add((null, where, now + Clips[clip] + LineMargin));
                    NpcDebug.Log(null, $"freed prisoner says {clip}");
                    freedLines.RemoveAt(i);
                }
            }
        }

        // A prisoner calls out to a player who comes close, now and then.
        private static void Plead(EntityCgNpc npc, State s, float now)
        {
            if (Arrived(npc, s, false) && now >= s.NextPlea && Random.value < PleaChance && Say(npc, s, "role_prisoner"))
            {
                s.NextPlea = now + PleaCooldown;
            }
        }

        // A search line, from one hunter of the squad at a time, when someone can hear it.
        private static void Search(EntityCgNpc npc, State s, int hunted, float now)
        {
            (int, int) squad = (npc.Faction?.Index ?? 0, hunted);
            if ((!squadNext.TryGetValue(squad, out float next) || now >= next) && PlayerWithin(npc, HearRange) && Say(npc, s, "search"))
            {
                squadNext[squad] = now + Random.Range(SearchMin, SearchMax);
            }
        }

        private static bool PlayerWithin(EntityCgNpc npc, float range)
        {
            foreach (EntityPlayer player in npc.world.Players.list)
            {
                if (player.IsAlive() && !player.IsSpectator && npc.GetDistanceSq(player) <= range * range)
                {
                    return true;
                }
            }

            return false;
        }

        // Whether a line from the NPC would overlap one playing at the given spot for someone.
        private static bool Overlaps(Vector3 at, Vector3 other)
        {
            if ((other - at).sqrMagnitude < HearRange * HearRange)
            {
                return true;
            }

            foreach (EntityPlayer player in GameManager.Instance.World.Players.list)
            {
                if ((player.position - at).sqrMagnitude < HearRange * HearRange && (other - player.position).sqrMagnitude < HearRange * HearRange)
                {
                    return true;
                }
            }

            return false;
        }

        // Whether a line someone else is saying would overlap one started at this spot.
        private static bool Talking(Vector3 at, Entity self)
        {
            float now = Time.time;
            talking.RemoveAll(t => t.until <= now || (t.who == null ? false : Npcs.Gone(t.who)));
            return talking.Exists(t => (t.who == null || t.who != self) && Overlaps(at, t.who != null ? t.who.position : t.where));
        }

        // Whether a player came within greeting range since the last check (only ones the NPC
        // doesn't treat as enemies, if friendsOnly). Each player who walks up counts, even with
        // another one already standing there.
        private static bool Arrived(EntityCgNpc npc, State s, bool friendsOnly)
        {
            bool arrived = false;
            foreach (EntityPlayer player in npc.world.Players.list)
            {
                if (player.IsAlive() && !player.IsSpectator && npc.GetDistanceSq(player) <= FriendRange * FriendRange && !(friendsOnly && Npcs.IsEnemy(npc.Faction, player)))
                {
                    arrived |= s.Near.Add(player.entityId);
                }
                else
                {
                    s.Near.Remove(player.entityId);
                }
            }

            return arrived;
        }

        /// <summary>
        /// Plays a random line from the pool on the NPC, not one it said lately, unless it's
        /// still talking or another NPC nearby is. Returns whether it spoke.
        /// </summary>
        // "chat" (for testing) asks a friend standing close a question instead, and they answer.
        internal static bool Say(EntityCgNpc npc, string pool)
        {
            State s = states.GetOrCreateValue(npc);
            if (pool != "chat")
            {
                return Say(npc, s, (pool, 1f));
            }

            EntityCgNpc partner = Partner(npc, Time.time);
            string topic = Topic(npc, s);
            if (partner == null || !Say(npc, s, "ask_" + topic))
            {
                return false;
            }

            Ask(partner, s, "answer_" + topic, Time.time);
            return true;
        }

        /// <summary>A greeting in the NPC's own words, if nobody near it is talking. For the talk dialog.</summary>
        internal static bool Greet(EntityCgNpc npc) => Clips.Count > 0 && Say(npc, states.GetOrCreateValue(npc), ("friend", 1f), (PersonalityPool(PersonalityOf(npc), "friend"), 1f), (GreetPool(npc), 0.5f));

        private static bool Say(EntityCgNpc npc, State s, string pool) => Say(npc, s, (pool, 1f));

        // Each pool gets its weight, shared among its lines, so a long pool doesn't drown out a
        // short one. Lines the NPC said lately are left out while it has others; failing that, it
        // says the one it said longest ago.
        private static bool Say(EntityCgNpc npc, State s, params (string pool, float weight)[] choices)
        {
            float now = Time.time;
            if (now < s.BusyUntil || Talking(npc.position, npc))
            {
                return false;
            }

            string voice = VoiceOf(npc);
            List<(string clip, float weight)> options = Options(npc, voice, choices, c => s.Recent.Contains(c));
            string clip;
            if (options.Count > 0)
            {
                float roll = Random.value * options.Sum(o => o.weight);
                clip = options[options.Count - 1].clip;
                foreach ((string name, float weight) in options)
                {
                    roll -= weight;
                    if (roll <= 0f)
                    {
                        clip = name;
                        break;
                    }
                }
            }
            else
            {
                // Every line it could say is one of its last few: the one it said longest ago.
                options = Options(npc, voice, choices, c => false);
                if (options.Count == 0)
                {
                    return false;
                }

                clip = options.OrderBy(o => s.Recent.IndexOf(o.clip)).First().clip;
            }

            s.Recent.Remove(clip);
            s.Recent.Add(clip);
            if (s.Recent.Count > RecentLines)
            {
                s.Recent.RemoveAt(0);
            }

            s.BusyUntil = now + Clips[clip] + LineMargin;
            talking.Add((npc, npc.position, s.BusyUntil));
            npc.PlayOneShot(NodePrefix + clip);
            NpcDebug.Log(npc, $"says {clip}");
            return true;
        }

        private static List<(string clip, float weight)> Options(EntityCgNpc npc, string voice, (string pool, float weight)[] choices, Func<string, bool> skip)
        {
            List<(string, float)> options = new List<(string, float)>();
            foreach ((string pool, float weight) in choices)
            {
                if (pool == null || !pools.TryGetValue(voice + ":" + pool, out List<string> clips))
                {
                    continue;
                }

                // "Need anything, see the quartermaster." isn't for the quartermaster to say.
                List<string> usable = clips.Where(c => !skip(c) && !(npc.Role == NpcRole.Quartermaster && c.StartsWith("friend_qm_"))).ToList();
                foreach (string clip in usable)
                {
                    options.Add((clip, weight / usable.Count));
                }
            }

            return options;
        }

        // Reads a 16-bit PCM WAV of any rate and channel count (Common Sense's reader).
        private static float[] ReadWav(string path, out int channels, out int rate)
        {
            using var reader = new BinaryReader(File.OpenRead(path));
            if (ReadTag(reader) != "RIFF")
            {
                throw new InvalidDataException("not a RIFF file");
            }

            reader.ReadInt32();
            if (ReadTag(reader) != "WAVE")
            {
                throw new InvalidDataException("not a WAVE file");
            }

            channels = 0;
            rate = 0;
            long length = reader.BaseStream.Length;
            while (reader.BaseStream.Position + 8 <= length)
            {
                string tag = ReadTag(reader);
                long size = reader.ReadUInt32();

                // A size past the end of the file means a truncated or corrupt file. Checking it
                // also keeps the loop moving forward and the sample buffer within the file.
                if (size > length - reader.BaseStream.Position)
                {
                    throw new InvalidDataException($"chunk '{tag}' runs past the end of the file");
                }

                long next = reader.BaseStream.Position + size + (size & 1);
                if (tag == "fmt ")
                {
                    short format = reader.ReadInt16();
                    channels = reader.ReadInt16();
                    rate = reader.ReadInt32();
                    reader.ReadInt32();
                    reader.ReadInt16();
                    short bits = reader.ReadInt16();
                    if (format != 1 || bits != 16)
                    {
                        throw new InvalidDataException($"needs 16-bit PCM, got format {format}, {bits}-bit");
                    }
                }
                else if (tag == "data")
                {
                    if (channels <= 0 || rate <= 0)
                    {
                        throw new InvalidDataException("missing or bad fmt chunk");
                    }

                    var samples = new float[size / 2 / channels * channels];
                    if (samples.Length == 0)
                    {
                        throw new InvalidDataException("no samples");
                    }

                    for (int i = 0; i < samples.Length; i++)
                    {
                        samples[i] = reader.ReadInt16() / 32768f;
                    }

                    return samples;
                }

                reader.BaseStream.Position = next;
            }

            throw new InvalidDataException("no data chunk");
        }

        private static string ReadTag(BinaryReader reader) => Encoding.ASCII.GetString(reader.ReadBytes(4));
    }
}
