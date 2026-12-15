using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Scripting;

namespace ContestedGround
{
    /// <summary>
    /// The lab team's audio logs (Config/items.xml cgStoryLog*): pocket recorders found in the story POIs. Playing
    /// one plays its clip to the player holding it, and only to them; playing it again, or another log, stops it.
    /// The clips are 16-bit PCM WAVs in the mod's AudioLogs/ folder (Harmony/StoryGen/generate_logs.py records them),
    /// read into AudioClips at startup the way NPC voices are (<see cref="NpcVoices"/>). Client side.
    /// </summary>
    internal static class AudioLogs
    {
        internal const string ClipPrefix = "ContestedGround/AudioLogs/";
        private const string AudioSource = "@:Sounds/Prefabs/AudioSource_VO.prefab";

        private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private static AudioSource playing;
        private static string playingClip;

        /// <summary>Call once at startup. Dedicated servers play no audio and skip it.</summary>
        internal static void Load(string modPath)
        {
            string folder = Path.Combine(modPath, "AudioLogs");
            if (GameManager.IsDedicatedServer || !Directory.Exists(folder))
            {
                return;
            }

            foreach (string path in Directory.GetFiles(folder, "*.wav"))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                try
                {
                    float[] samples = ReadWav(path, out int channels, out int rate);
                    AudioClip clip = AudioClip.Create(ClipPrefix + name, samples.Length / channels, channels, rate, false);
                    clip.SetData(samples, 0);
                    clips[name] = clip;
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[ContestedGround] Could not load {path}: {e.Message}");
                }
            }

            Debug.Log($"[ContestedGround] Loaded {clips.Count} audio logs");
        }

        /// <summary>Plays a log to the local player, or stops it if it's the one playing. Returns whether it's now playing.</summary>
        internal static bool Toggle(EntityPlayerLocal player, string clip)
        {
            bool same = playingClip == clip && playing != null && playing.isPlaying;
            Stop();
            if (same)
            {
                return false;
            }

            if (player == null || clip == null || !clips.TryGetValue(clip, out AudioClip audio))
            {
                Debug.LogWarning($"[ContestedGround] No audio log clip {clip}");
                return false;
            }

            // The game's voice-over source, so the log plays at the voice volume setting.
            Audio.Manager.audioClipAssetCache[ClipPrefix + clip] = audio;
            AudioSource source = Audio.Manager.LoadAudio(false, 0f, ClipPrefix + clip, AudioSource);
            if (source == null)
            {
                return false;
            }

            source.spatialBlend = 0f;
            source.loop = false;
            Transform t = source.transform;
            t.SetParent(player.transform, false);
            t.localPosition = Vector3.zero;
            source.Play();
            UnityEngine.Object.Destroy(source.gameObject, audio.length + 0.5f);
            playing = source;
            playingClip = clip;
            return true;
        }

        internal static void Stop()
        {
            if (playing != null)
            {
                playing.Stop();
                UnityEngine.Object.Destroy(playing.gameObject);
            }

            playing = null;
            playingClip = null;
        }

        // A 16-bit PCM WAV's samples as floats.
        private static float[] ReadWav(string path, out int channels, out int rate)
        {
            byte[] data = File.ReadAllBytes(path);
            if (data.Length < 12 || data[0] != 'R' || data[1] != 'I' || data[2] != 'F' || data[3] != 'F')
            {
                throw new InvalidDataException("not a RIFF file");
            }

            channels = 1;
            rate = 22050;
            int pos = 12;
            while (pos + 8 <= data.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(data, pos, 4);
                int size = BitConverter.ToInt32(data, pos + 4);
                int body = pos + 8;
                if (size < 0 || size > data.Length - body)
                {
                    throw new InvalidDataException($"bad {id} chunk size {size}");
                }
                if (id == "fmt ")
                {
                    if (BitConverter.ToInt16(data, body) != 1 || BitConverter.ToInt16(data, body + 14) != 16)
                    {
                        throw new InvalidDataException("only 16-bit PCM");
                    }

                    channels = BitConverter.ToInt16(data, body + 2);
                    rate = BitConverter.ToInt32(data, body + 4);
                }
                else if (id == "data")
                {
                    int count = Math.Min(size, data.Length - body) / 2;
                    float[] samples = new float[count];
                    for (int i = 0; i < count; i++)
                    {
                        samples[i] = BitConverter.ToInt16(data, body + i * 2) / 32768f;
                    }

                    return samples;
                }

                pos = body + size + (size & 1);
            }

            throw new InvalidDataException("no data chunk");
        }
    }

    /// <summary>An audio log in hand: using it plays or stops its clip (the Clip property). Client side.</summary>
    [Preserve]
    public class ItemActionCgAudioLog : ItemAction
    {
        internal string Clip;

        public override void ReadFrom(DynamicProperties _props)
        {
            base.ReadFrom(_props);
            _props.ParseString("Clip", ref Clip);
        }

        public override void ExecuteAction(ItemActionData _actionData, bool _bReleased)
        {
            if (!_bReleased || Time.time - _actionData.lastUseTime < Delay)
            {
                return;
            }

            _actionData.lastUseTime = Time.time;
            if (_actionData.invData.holdingEntity is EntityPlayerLocal player)
            {
                AudioLogs.Toggle(player, Clip);
            }
        }
    }

    /// <summary>The Play option an audio log gets in the backpack and toolbelt.</summary>
    [Preserve]
    public class ItemActionEntryCgPlayLog : BaseItemActionEntry
    {
        public ItemActionEntryCgPlayLog(XUiController _controller)
            : base(_controller, "cgStoryContextPlay", "ui_game_symbol_twitch_sound_effects", GamepadShortCut.DPadUp)
        {
        }

        public override void OnActivated()
        {
            if (ItemController is XUiC_ItemStack stack && !stack.ItemStack.IsEmpty()
                && stack.ItemStack.itemValue.ItemClass?.Actions?.FirstOrDefault(a => a is ItemActionCgAudioLog) is ItemActionCgAudioLog log
                && ItemController.xui.playerUI.entityPlayer is EntityPlayerLocal player)
            {
                AudioLogs.Toggle(player, log.Clip);
            }
        }

        [HarmonyLib.HarmonyPatch(typeof(XUiC_ItemActionList), nameof(XUiC_ItemActionList.AddActionActions))]
        private static class AddToLogs
        {
            private static void Postfix(XUiC_ItemActionList __instance, ItemClass itemClass, IItemStackController stackController)
            {
                if (itemClass?.Actions != null && itemClass.Actions.Any(a => a is ItemActionCgAudioLog) && stackController?.Controller != null
                    && (stackController.StackLocation == XUiC_ItemStack.StackLocationTypes.Backpack || stackController.StackLocation == XUiC_ItemStack.StackLocationTypes.ToolBelt))
                {
                    __instance.AddActionListEntry(new ItemActionEntryCgPlayLog(stackController.Controller));
                }
            }
        }
    }
}
