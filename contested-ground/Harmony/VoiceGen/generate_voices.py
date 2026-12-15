#!/usr/bin/env python3
"""Records Contested Ground's NPC voice lines with ElevenLabs and writes Config/sounds.xml.

A dev tool: it lives under Harmony/, which doesn't ship. It reads lines.md next to it and,
for every line and each voice that records it (all six, unless a `Voices:` line under the
line's heading names fewer), writes Voices/<line id>_<voice>.wav in the mod folder: 16-bit PCM,
mono, 22050 Hz, silence trimmed and levelled to -15 LUFS with peaks at -1 dBFS (ffmpeg), like
the Common Sense lines. Clips that already exist are skipped, so a stopped run can resume.

    generate_voices.py --dry-run       list the missing clips and the characters they cost
    generate_voices.py                 record the missing clips (spends ElevenLabs credits)
    generate_voices.py --placeholder   write short tones instead, with no API calls (testing)
    generate_voices.py --xml-only      only rewrite Config/sounds.xml

--out DIR writes the clips somewhere else, such as a test server's copy of the mod. A real
run replaces placeholder clips. The API key is read from ~/.config/elevenlabs/7dtd-mods.env
(ELEVENLABS_API_KEY) and never printed.
"""

import argparse
import json
import math
import re
import struct
import subprocess
import sys
import time
import urllib.error
import urllib.request
from pathlib import Path

HERE = Path(__file__).resolve().parent
MOD = HERE.parent.parent
LINES = HERE / "lines.md"
SOUNDS_XML = MOD / "Config" / "sounds.xml"
KEY_FILE = Path.home() / ".config" / "elevenlabs" / "7dtd-mods.env"

# ElevenLabs premade voices: gritty, adult, and distinct from each other and from the
# Common Sense player voices (Harry, Jessica). Names are credited in the README.
# ElevenLabs retires its default (premade) voices on December 31, 2026. Recorded clips keep
# working; recording or resuming after that needs new voices here (and in the README).
VOICES = {
    "m1": ("N2lVS1w4EtoT3dr4eOWO", "Callum"),   # husky, gravelly
    "m2": ("pNInz6obpgDQGcFmaJgB", "Adam"),     # brash, firm
    "m3": ("pqHfZKP75CvOlQylNhV4", "Bill"),     # older, weathered
    "f1": ("EXAVITQu4vr4xnSDxMaL", "Sarah"),    # mature, confident
    "f2": ("XrExE9yKIg1WjnnlVkGX", "Matilda"),  # low alto
    "f3": ("pFZP5JQG7iQjIQuC4Bku", "Lily"),     # British, steady
}

MODEL = "eleven_v4"
SETTINGS = {"stability": 0.4, "similarity_boost": 0.75}
RATE = 22050

# Eleven v4 audio tags put in front of a category's lines. Combat lines are yelled.
TAGS = {"search": "[shouting] ", "found": "[shouting] ", "fight": "[shouting] ", "special": "[shouting] "}

# Placeholder clips carry this chunk so a real run knows to replace them.
PLACEHOLDER_CHUNK = b"cgph"

CLIP_PREFIX = "ContestedGround/Voices/"
NODE_PREFIX = "cgvoice_"


def read_lines():
    """(id, text, voices) for every `- id: "text"` line in lines.md. A `Voices: m1 f2` line limits
    the lines after it to those voices, up to the next heading."""
    found = []
    voices = list(VOICES)
    for row in LINES.read_text(encoding="utf-8").splitlines():
        if row.startswith("#"):
            voices = list(VOICES)
        elif row.startswith("Voices:"):
            voices = row.split(":", 1)[1].split()
            unknown = [v for v in voices if v not in VOICES]
            if unknown or not voices:
                sys.exit(f"Unknown voices {unknown} in {LINES}: {row}")
        elif m := re.match(r'^- (\w+): "(.+)"\s*$', row):
            found.append((m.group(1), m.group(2), voices))
    if not found:
        sys.exit(f"No lines found in {LINES}")
    ids = [line_id for line_id, _, _ in found]
    if len(ids) != len(set(ids)):
        sys.exit(f"Duplicate line ids in {LINES}")
    return found


def wav_bytes(samples, extra_chunk=b""):
    """A mono 16-bit PCM WAV at RATE from raw little-endian samples."""
    fmt = struct.pack("<HHIIHH", 1, 1, RATE, RATE * 2, 2, 16)
    body = b"WAVE" + b"fmt " + struct.pack("<I", len(fmt)) + fmt + extra_chunk
    body += b"data" + struct.pack("<I", len(samples)) + samples + (b"\0" if len(samples) & 1 else b"")
    return b"RIFF" + struct.pack("<I", len(body)) + body


def is_placeholder(path):
    return PLACEHOLDER_CHUNK in path.read_bytes()[:64]


def placeholder(index):
    """A quiet half-second tone whose pitch differs per line, so lines can be told apart."""
    freq = 300 + 40 * (index % 12)
    n = RATE // 2
    samples = b"".join(struct.pack("<h", int(6000 * math.sin(2 * math.pi * freq * i / RATE) * min(1, (n - i) / 800))) for i in range(n))
    return wav_bytes(samples, PLACEHOLDER_CHUNK + struct.pack("<I", 0))


def api_key():
    for line in KEY_FILE.read_text().splitlines():
        line = line.strip().removeprefix("export ").strip()
        if line.startswith("ELEVENLABS_API_KEY="):
            return line.split("=", 1)[1].strip().strip("'\"")
    sys.exit(f"ELEVENLABS_API_KEY not found in {KEY_FILE}")


def speak(key, voice_id, text):
    """Raw 16-bit mono PCM at RATE from ElevenLabs, retrying on rate limits and server errors."""
    url = f"https://api.elevenlabs.io/v1/text-to-speech/{voice_id}?output_format=pcm_{RATE}"
    body = json.dumps({"text": text, "model_id": MODEL, "voice_settings": SETTINGS}).encode()
    for attempt in range(5):
        req = urllib.request.Request(url, data=body, headers={"xi-api-key": key, "Content-Type": "application/json"})
        try:
            with urllib.request.urlopen(req, timeout=120) as response:
                return response.read()
        except urllib.error.HTTPError as e:
            if e.code in (429, 500, 502, 503) and attempt < 4:
                time.sleep(5 * (attempt + 1))
                continue
            sys.exit(f"ElevenLabs returned {e.code}: {e.read()[:300].decode(errors='replace')}")
    raise AssertionError("unreachable")


def master(pcm):
    """Trims leading and trailing silence and levels the clip, back to 16-bit mono PCM at RATE."""
    trim = "silenceremove=start_periods=1:start_threshold=-50dB"
    chain = f"{trim},areverse,{trim},areverse,loudnorm=I=-15:TP=-1:LRA=11"
    result = subprocess.run(
        ["ffmpeg", "-loglevel", "error", "-f", "s16le", "-ar", str(RATE), "-ac", "1", "-i", "-",
         "-af", chain, "-ar", str(RATE), "-ac", "1", "-f", "s16le", "-"],
        input=pcm, capture_output=True, check=True)
    # Nothing left after trimming (a silent take) would be saved, rejected by the game, and then
    # skipped on every later run.
    if len(result.stdout) < RATE // 5 * 2:
        sys.exit("ElevenLabs returned a silent or near-empty take; run again to retry it")
    return result.stdout


def write_xml(lines):
    nodes = []
    for line_id, _, voices in lines:
        for voice in voices:
            clip = f"{line_id}_{voice}"
            nodes.append(
                f'    <SoundDataNode name="{NODE_PREFIX}{clip}"> <AudioSource name="@:Sounds/Prefabs/AudioSource_PlayerCombat.prefab"/>\n'
                f'      <AudioClip ClipName="{CLIP_PREFIX}{clip}"/>\n'
                f'      <maxVoicesPerEntity value="1"/> <LocalCrouchVolumeScale value="1.0"/> <CrouchNoiseScale value="1"/> <NoiseScale value="1"/> <MaxVoices value="10"/> <MaxRepeatRate value="0"/>\n'
                f'    </SoundDataNode>')
    SOUNDS_XML.write_text(
        "<configs>\n"
        "  <!-- NPC voice lines: one node per line and voice, \"cgvoice_<line id>_<voice>\". Written by\n"
        "       Harmony/VoiceGen/generate_voices.py from lines.md; edit those, not this file.\n"
        "       The clips are WAV files in Voices/, loaded by Harmony/NpcVoices.cs. No Noise entry:\n"
        "       talking doesn't draw zombies. MaxRepeatRate 0: vanilla's default limit is per node\n"
        "       across all NPCs, and NpcVoices.cs already spaces the lines. -->\n"
        "  <append xpath=\"/Sounds\">\n" + "\n".join(nodes) + "\n  </append>\n</configs>\n",
        encoding="utf-8")
    print(f"Wrote {len(nodes)} sound nodes to {SOUNDS_XML}")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--dry-run", action="store_true")
    mode.add_argument("--placeholder", action="store_true")
    mode.add_argument("--xml-only", action="store_true")
    parser.add_argument("--out", type=Path, default=MOD / "Voices")
    args = parser.parse_args()

    lines = read_lines()
    if not args.dry_run:
        write_xml(lines)
    if args.xml_only:
        return

    todo = []
    for index, (line_id, text, voices) in enumerate(lines):
        tag = TAGS.get(line_id.split("_")[0], "")
        for voice in voices:
            voice_id = VOICES[voice][0]
            path = args.out / f"{line_id}_{voice}.wav"
            if not path.exists() or (not args.placeholder and is_placeholder(path)):
                todo.append((index, path, voice_id, tag + text))

    characters = sum(len(text) for _, _, _, text in todo)
    clips = sum(len(voices) for _, _, voices in lines)
    print(f"{len(lines)} lines, {clips} clips: {len(todo)} to write, {characters} characters")
    if args.dry_run:
        for _, path, _, text in todo:
            print(f"  {path.name}: {text}")
    if args.dry_run or not todo:
        return

    args.out.mkdir(parents=True, exist_ok=True)
    key = None if args.placeholder else api_key()
    for done, (index, path, voice_id, text) in enumerate(todo, 1):
        data = placeholder(index) if args.placeholder else wav_bytes(master(speak(key, voice_id, text)))
        # Write then rename, so a stopped run never leaves half a clip behind.
        part = path.with_suffix(".part")
        part.write_bytes(data)
        part.replace(path)
        print(f"[{done}/{len(todo)}] {path.name}")


if __name__ == "__main__":
    main()
