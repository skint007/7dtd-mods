using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace CommonSense
{
    /// <summary>
    /// Loads the shout voice lines from the mod's Voices folder. Mod XML can only point at audio
    /// inside a Unity asset bundle, which needs the Unity editor to build. Instead, this reads each
    /// 16-bit PCM WAV, builds an <see cref="AudioClip"/>, and puts it in the game's clip cache under
    /// <c>CommonSense/Voices/&lt;file name&gt;</c>. Config/sounds.xml uses those names as ClipName,
    /// and the game finds them in the cache before it looks anywhere else.
    /// </summary>
    internal static class Voices
    {
        private const string ClipPrefix = "CommonSense/Voices/";

        /// <summary>Length of the longest voice line loaded, in seconds, or 0 if none loaded.</summary>
        internal static float LongestSeconds { get; private set; }

        /// <summary>Call once at startup. Dedicated servers play no audio, so they skip this.</summary>
        internal static void Load(string modPath)
        {
            string folder = Path.Combine(modPath, "Voices");
            if (GameManager.IsDedicatedServer || !Directory.Exists(folder))
            {
                return;
            }

            int loaded = 0;
            foreach (string path in Directory.GetFiles(folder, "*.wav"))
            {
                string name = ClipPrefix + Path.GetFileNameWithoutExtension(path);
                try
                {
                    AudioClip clip = ReadWav(path, name);
                    Audio.Manager.audioClipAssetCache[name] = clip;
                    LongestSeconds = Mathf.Max(LongestSeconds, clip.length);
                    loaded++;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Common Sense] Could not load {path}: {e.Message}");
                }
            }

            Debug.Log($"[Common Sense] Loaded {loaded} voice lines, longest {LongestSeconds:0.0}s");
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
}
