using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace CommonSense
{
    /// <summary>
    /// Loads the shout and quip voice lines from the mod's Voices folder. Mod XML can only point at audio
    /// inside a Unity asset bundle, which needs the Unity editor to build. Instead, this reads each
    /// 16-bit PCM WAV, builds an <see cref="AudioClip"/>, and puts it in the game's clip cache under
    /// <c>CommonSense/Voices/&lt;file name&gt;</c>. Config/sounds.xml uses those names as ClipName,
    /// and the game finds them in the cache before it looks anywhere else.
    /// </summary>
    internal static class Voices
    {
        private const string ClipPrefix = "CommonSense/Voices/";

        /// <summary>
        /// The shout lines. Each has a sound node per voice in Config/sounds.xml named
        /// <c>commonsense_shout_&lt;line&gt;1</c> (male) and <c>...2</c> (female), and WAV files
        /// <c>&lt;line&gt;_m.wav</c> and <c>&lt;line&gt;_f.wav</c>.
        /// </summary>
        internal static readonly string[] Lines =
        {
            "hey", "overhere", "dickhead", "ugly", "dinner", "comeget",
            "zombiezombie", "freshmeat", "piece", "meatsacks", "sob", "brains",
        };

        // Played in place of the swear lines for players with the profanity filter on.
        internal const string CleanLine = "hey";

        // The local player's voice is busy until this time, so a shout and a quip never overlap.
        internal static float BusyUntil;

        /// <summary>
        /// Picks a random index below <paramref name="count"/>, never <paramref name="last"/>
        /// twice in a row, and stores the pick in <paramref name="last"/>. Start it at -1.
        /// </summary>
        internal static int Pick(int count, ref int last)
        {
            int pick;
            if (last < 0 || count < 2)
            {
                pick = UnityEngine.Random.Range(0, count);
            }
            else
            {
                pick = UnityEngine.Random.Range(0, count - 1);
                if (pick >= last)
                {
                    pick++;
                }
            }

            last = pick;
            return pick;
        }

        /// <summary>Length of a line's clip for the given voice, in seconds, or 0 if it didn't load.</summary>
        internal static float Seconds(string line, bool male)
        {
            string name = ClipPrefix + line + (male ? "_m" : "_f");
            return Audio.Manager.audioClipAssetCache.TryGetValue(name, out AudioClip clip) && clip != null ? clip.length : 0f;
        }

        /// <summary>
        /// Call once at startup. Loads Voices/ and Sounds/, which holds the car alarm, under
        /// <c>CommonSense/Voices/</c> and <c>CommonSense/Sounds/</c>. Dedicated servers play no
        /// audio, so they skip this.
        /// </summary>
        internal static void Load(string modPath)
        {
            if (GameManager.IsDedicatedServer)
            {
                return;
            }

            LoadFolder(modPath, "Voices");
            LoadFolder(modPath, "Sounds");
        }

        private static void LoadFolder(string modPath, string folderName)
        {
            string folder = Path.Combine(modPath, folderName);
            if (!Directory.Exists(folder))
            {
                return;
            }

            int loaded = 0;
            foreach (string path in Directory.GetFiles(folder, "*.wav"))
            {
                string name = "CommonSense/" + folderName + "/" + Path.GetFileNameWithoutExtension(path);
                try
                {
                    Audio.Manager.audioClipAssetCache[name] = ReadWav(path, name);
                    loaded++;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Common Sense] Could not load {path}: {e.Message}");
                }
            }

            Debug.Log($"[Common Sense] Loaded {loaded} clips from {folderName}");
        }

        // Reads a 16-bit PCM WAV of any rate and channel count.
        private static AudioClip ReadWav(string path, string clipName)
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

            int channels = 0, rate = 0;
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

                    AudioClip clip = AudioClip.Create(clipName, samples.Length / channels, channels, rate, false);
                    clip.SetData(samples, 0);
                    return clip;
                }

                reader.BaseStream.Position = next;
            }

            throw new InvalidDataException("no data chunk");
        }

        private static string ReadTag(BinaryReader reader)
        {
            return Encoding.ASCII.GetString(reader.ReadBytes(4));
        }
    }

    /// <summary>
    /// The shouter picks the line, so listeners can't each skip a swear line the way vanilla's
    /// random clip choice does. Vanilla plays a node's non-profane clips for players with the
    /// profanity filter on, and the swear lines' nodes have none, so give them the clean line's
    /// clip as it loads. Config/sounds.xml lists the clean line first.
    /// </summary>
    [HarmonyPatch(typeof(Audio.Manager), nameof(Audio.Manager.AddAudioData))]
    internal static class CleanShoutPatch
    {
        private const string NodePrefix = Shout.SoundPrefix + "_";

        [HarmonyPostfix]
        private static void UseCleanLine(Audio.XmlData _data)
        {
            string name = _data.soundGroupName;
            if (!_data.hasProfanity || name == null || !name.StartsWith(NodePrefix, StringComparison.OrdinalIgnoreCase) ||
                _data.cleanClipMap == null || _data.cleanClipMap.Count > 0)
            {
                return;
            }

            // The node name ends in the voice digit, 1 or 2.
            string cleanName = NodePrefix + Voices.CleanLine + name.Substring(name.Length - 1);
            if (Audio.Manager.audioData.TryGetValue(cleanName, out Audio.XmlData clean) && clean.audioClipMap.Count > 0)
            {
                _data.cleanClipMap = new List<Audio.ClipSourceMap>(clean.audioClipMap);
            }
        }
    }
}
