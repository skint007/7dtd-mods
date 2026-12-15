using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ContestedGround
{
    /// <summary>
    /// NPCs talk. The clips are 16-bit PCM WAVs in the mod's Voices/ folder named
    /// <c>&lt;line id&gt;_&lt;voice&gt;</c>, six voices (m1-m3, f1-f3) each saying every line. Mod XML can
    /// only point at audio in a Unity asset bundle, so, as in Common Sense, each WAV is read into an
    /// AudioClip and put in the game's clip cache, where Config/sounds.xml's node
    /// <c>cgvoice_&lt;clip&gt;</c> finds it. Harmony/VoiceGen/generate_voices.py writes both from lines.md.
    ///
    /// The server decides who says what (<see cref="Update"/>) and plays it on the NPC; vanilla
    /// relays it to the players nearby. A line's id starts with its pool: idle, war_&lt;faction id&gt;,
    /// friend, search, found, fight. special_&lt;kind&gt;, fight_reload, and fight_got are pools of one.
    /// </summary>
    internal static class NpcVoices
    {
        internal const string NodePrefix = "cgvoice_";
        internal const string ClipPrefix = "ContestedGround/Voices/";
        private static readonly string[] MaleVoices = { "m1", "m2", "m3" };
        private static readonly string[] FemaleVoices = { "f1", "f2", "f3" };

        private const float CheckSeconds = 0.5f;
        // About as far as a line carries (the sound's audio source). Nobody starts a line while an
        // NPC within this is talking, or one a player within this of both could hear.
        private const float HearRange = 50f;
        // How long an opening callout, a special warning, or a found-you line waits for a turn.
        private const float RetrySeconds = 4f;
        private const float LineMargin = 0.5f;
        private const float IdleMin = 45f, IdleMax = 120f, IdleRange = 25f;
        private const float FriendRange = 4f, FriendChance = 0.3f, FriendCooldown = 120f;
        private const float SearchMin = 15f, SearchMax = 30f;
        private const float FightMin = 10f, FightMax = 20f;
        private const float ReloadChance = 0.4f, GotChance = 0.5f;

        /// <summary>Clip name (line id and voice) -> length in seconds. Filled on every machine.</summary>
        internal static readonly Dictionary<string, float> Clips = new Dictionary<string, float>();

        // "<voice>:<pool>" -> clip names.
        private static readonly Dictionary<string, List<string>> pools = new Dictionary<string, List<string>>();

        private sealed class State
        {
            internal float NextCheck, BusyUntil, NextIdle, NextFight, NextFriend, RetryUntil, SeenAt;
            internal EntityAlive Target, Pending;
            internal bool Reloading, Found;
            internal string Last;
            // Friendly players within greeting range at the last check.
            internal readonly HashSet<int> Near = new HashSet<int>();
        }

        private static readonly ConditionalWeakTable<EntityCgNpc, State> states = new ConditionalWeakTable<EntityCgNpc, State>();
        // NPCs talking and when they finish. Their lines follow them, so overlap uses where they are now.
        private static readonly List<(Entity who, float until)> talking = new List<(Entity, float)>();
        // (faction index, hunted player id) -> when that hunt squad may call out again.
        private static readonly Dictionary<(int, int), float> squadNext = new Dictionary<(int, int), float>();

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
        }

        private static string PoolOf(string line)
        {
            string[] words = line.Split('_');
            return words[0] == "war" && words.Length > 1 ? "war_" + words[1]
                : words[0] == "special" || line == "fight_reload" || line == "fight_got" ? line
                : words[0];
        }

        /// <summary>The NPC's voice: male or female to match its body, then one of three by entity id.</summary>
        internal static string VoiceOf(EntityCgNpc npc)
        {
            string[] voices = npc.IsMale ? MaleVoices : FemaleVoices;
            return voices[new System.Random(npc.entityId ^ 0x5f3759d).Next(voices.Length)];
        }

        /// <summary>
        /// Server, every update of a live NPC: says a line when something happens (a new target,
        /// a reload, a kill, finding its hunted player, a special), now and then in a fight or
        /// while searching, idle chatter near players, and a greeting for friendly players walking by.
        /// </summary>
        internal static void Update(EntityCgNpc npc)
        {
            if (Clips.Count == 0)
            {
                return;
            }

            float now = Time.time;
            State s = states.GetOrCreateValue(npc);
            if (now < s.NextCheck || !npc.IsAlive() || npc.Role == NpcRole.Captive)
            {
                return;
            }

            s.NextCheck = now + CheckSeconds;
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

            EntityAlive last = s.Target;
            bool reloadStarted = npc.Reloading && !s.Reloading;
            s.Reloading = npc.Reloading;
            int hunted = NpcSpawner.HuntOf(npc.entityId);
            // Kept up to date in fights too, so a player who walked up mid-fight isn't greeted after it.
            bool friendArrived = FriendArrived(npc, s);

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

            if (friendArrived && now >= s.NextFriend && Random.value < FriendChance && Say(npc, s, "friend"))
            {
                s.NextFriend = now + FriendCooldown;
                return;
            }

            // Quartermasters and scientists greet people but don't chat; they have their dialog.
            if (npc.Role == NpcRole.Quartermaster || npc.Role == NpcRole.Scientist)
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
                    Say(npc, s, "idle", npc.Faction != null ? "war_" + npc.Faction.Id : null);
                }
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
        private static bool Overlaps(EntityCgNpc npc, Vector3 other)
        {
            if ((other - npc.position).sqrMagnitude < HearRange * HearRange)
            {
                return true;
            }

            foreach (EntityPlayer player in npc.world.Players.list)
            {
                if (npc.GetDistanceSq(player) < HearRange * HearRange && (other - player.position).sqrMagnitude < HearRange * HearRange)
                {
                    return true;
                }
            }

            return false;
        }

        // Whether a player the NPC doesn't treat as an enemy came within greeting range since the
        // last check. Each player who walks up counts, even with another one already standing there.
        private static bool FriendArrived(EntityCgNpc npc, State s)
        {
            bool arrived = false;
            foreach (EntityPlayer player in npc.world.Players.list)
            {
                if (player.IsAlive() && !player.IsSpectator && npc.GetDistanceSq(player) <= FriendRange * FriendRange && !Npcs.IsEnemy(npc.Faction, player))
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
        /// Plays a random line from the pools on the NPC, not the one it said last, unless it's
        /// still talking or another NPC nearby is. Returns whether it spoke.
        /// </summary>
        internal static bool Say(EntityCgNpc npc, string pool) => Say(npc, states.GetOrCreateValue(npc), pool);

        private static bool Say(EntityCgNpc npc, State s, string pool, string pool2 = null)
        {
            float now = Time.time;
            talking.RemoveAll(t => t.until <= now || t.who == null);
            if (now < s.BusyUntil || talking.Exists(t => t.who != npc && Overlaps(npc, t.who.position)))
            {
                return false;
            }

            string voice = VoiceOf(npc);
            List<string> options = new List<string>();
            foreach (string name in new[] { pool, pool2 })
            {
                if (name != null && pools.TryGetValue(voice + ":" + name, out List<string> clips))
                {
                    options.AddRange(clips);
                }
            }

            // "Need anything, see the quartermaster." isn't for the quartermaster to say.
            if (npc.Role == NpcRole.Quartermaster)
            {
                options.RemoveAll(c => c.StartsWith("friend_qm_"));
            }

            if (options.Count > 1)
            {
                options.Remove(s.Last);
            }

            if (options.Count == 0)
            {
                return false;
            }

            string clip = options[Random.Range(0, options.Count)];
            s.Last = clip;
            s.BusyUntil = now + Clips[clip] + LineMargin;
            talking.Add((npc, s.BusyUntil));
            npc.PlayOneShot(NodePrefix + clip);
            NpcDebug.Log(npc, $"says {clip}");
            return true;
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
