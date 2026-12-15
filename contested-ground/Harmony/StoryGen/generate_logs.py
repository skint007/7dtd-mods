#!/usr/bin/env python3
"""Records the story POIs' audio logs (lore.LOGS) with ElevenLabs into the mod's AudioLogs/ folder.

A dev tool, like Harmony/VoiceGen/generate_voices.py: 16-bit PCM mono WAVs at 22050 Hz, silence trimmed, a pocket
recorder's narrow band (high- and low-pass), levelled to -16 LUFS. Harmony/AudioLogs.cs loads them; the items
(cgStoryLog*) name their clip as log_<id in lower case>. Clips that exist are skipped, so a stopped run resumes.

    generate_logs.py --dry-run     list the missing clips and the characters they cost
    generate_logs.py               record them (spends ElevenLabs credits)

The key is read from ~/.config/elevenlabs/7dtd-mods.env (ELEVENLABS_API_KEY) and never printed.
"""
import argparse
import json
import struct
import subprocess
import sys
import time
import urllib.error
import urllib.request
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import lore  # noqa: E402

OUT = HERE.parents[1] / "AudioLogs"
KEY_FILE = Path.home() / ".config" / "elevenlabs" / "7dtd-mods.env"
RATE = 22050
MODEL = "eleven_v4"
SETTINGS = {"stability": 0.45, "similarity_boost": 0.75}
# ElevenLabs premade voices, none of them used by the NPC voices (VoiceGen) or Common Sense. Premade voices retire on
# 2026-12-31: recorded clips keep working, re-recording after that needs new ones here.
VOICES = {
    "okafor": ("Xb7hH8MSUJpSbSDYk0k2", "Alice"),
    "technician": ("iP95p4xoKVk53GoZ742B", "Chris"),
    "brandt": ("cjVigY5qzO86Huf0OWal", "Eric"),
    "quill": ("hpp4J3VqNfWAUOO0d1Us", "Bella"),
}
# Eleven v4 audio tags: how each log is spoken.
TAGS = {"Clinic": "[tired] ", "Air": "[uneasy] ", "Evac": "[quietly] ", "Lab01": "[whispering] ", "Lab02": "[exhausted] "}


def api_key():
    for line in KEY_FILE.read_text().splitlines():
        line = line.strip().removeprefix("export ").strip()
        if line.startswith("ELEVENLABS_API_KEY="):
            return line.split("=", 1)[1].strip().strip("'\"")
    sys.exit(f"ELEVENLABS_API_KEY not found in {KEY_FILE}")


def speak(key, voice_id, text):
    url = f"https://api.elevenlabs.io/v1/text-to-speech/{voice_id}?output_format=pcm_{RATE}"
    body = json.dumps({"text": text, "model_id": MODEL, "voice_settings": SETTINGS}).encode()
    for attempt in range(5):
        req = urllib.request.Request(url, data=body, headers={"xi-api-key": key, "Content-Type": "application/json"})
        try:
            with urllib.request.urlopen(req, timeout=180) as response:
                return response.read()
        except urllib.error.HTTPError as e:
            if e.code in (429, 500, 502, 503) and attempt < 4:
                time.sleep(5 * (attempt + 1))
                continue
            sys.exit(f"ElevenLabs returned {e.code}: {e.read()[:300].decode(errors='replace')}")
    raise AssertionError("unreachable")


def master(pcm):
    trim = "silenceremove=start_periods=1:start_threshold=-50dB"
    chain = f"{trim},areverse,{trim},areverse,highpass=f=220,lowpass=f=4200,loudnorm=I=-16:TP=-1:LRA=11"
    result = subprocess.run(["ffmpeg", "-loglevel", "error", "-f", "s16le", "-ar", str(RATE), "-ac", "1", "-i", "-",
                             "-af", chain, "-ar", str(RATE), "-ac", "1", "-f", "s16le", "-"],
                            input=pcm, capture_output=True, check=True)
    if len(result.stdout) < RATE:
        sys.exit("ElevenLabs returned a near-empty take; run again to retry it")
    return result.stdout


def wav(samples):
    fmt = struct.pack("<HHIIHH", 1, 1, RATE, RATE * 2, 2, 16)
    body = b"WAVE" + b"fmt " + struct.pack("<I", len(fmt)) + fmt + b"data" + struct.pack("<I", len(samples)) + samples
    return b"RIFF" + struct.pack("<I", len(body)) + body


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--dry-run", action="store_true")
    args = parser.parse_args()
    todo = []
    for log_id, (_, voice, text) in lore.LOGS.items():
        path = OUT / f"log_{log_id.lower()}.wav"
        if not path.exists():
            todo.append((path, VOICES[voice][0], TAGS.get(log_id, "") + text))
    print(f"{len(lore.LOGS)} logs: {len(todo)} to record, {sum(len(t) for _, _, t in todo)} characters")
    if args.dry_run or not todo:
        for path, _, text in todo:
            print(f"  {path.name}: {text[:70]}...")
        return
    key = api_key()
    OUT.mkdir(exist_ok=True)
    for path, voice_id, text in todo:
        path.write_bytes(wav(master(speak(key, voice_id, text))))
        print(f"  wrote {path.name} ({path.stat().st_size // 1024} KB)")


if __name__ == "__main__":
    main()
