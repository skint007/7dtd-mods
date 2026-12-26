#!/usr/bin/env bash
# Pack baked cars into the mod's car bundle (Resources/CgCars.unity3d).
#   bundle.sh <work_dir> [out_file]
# Packs every car Config/blocks.xml names in CgCars.unity3d (block models end in "Block"; the
# driven car is the same name without it), plus the wheels each car can wear, the steering wheel
# and the livery atlas (art/liveries.png, laid out by art/liveries.txt; see artgen/liveries.py). <work_dir> is
# the folder build_all.sh baked into (not under /tmp when Unity runs in the Flatpak). The Unity
# project in unity/ is copied to <work_dir>/unity so its Library cache stays out of the mod folder.
#
# Needs Unity 2022.3.62f2 (the game's version) with Windows Build Support. UNITY=<command> sets how
# the editor is started; by default it is ~/Unity/Hub/Editor/2022.3.62f2/Editor/Unity, run inside
# the Unity Hub Flatpak when that is installed (the editor then uses the Hub's sign-in and licence).
set -euo pipefail
here="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
work="$(realpath "$1")"
out="$(realpath -m "${2:-$here/../../Resources/CgCars.unity3d}")"
project="$work/unity"

editor="$HOME/Unity/Hub/Editor/2022.3.62f2/Editor/Unity"
if [[ -n "${UNITY:-}" && -x "$UNITY" ]]; then
  unity=("$UNITY")
elif [[ -n "${UNITY:-}" ]]; then
  read -r -a unity <<<"$UNITY"
elif flatpak info com.unity.UnityHub >/dev/null 2>&1; then
  unity=(flatpak run "--command=$editor" com.unity.UnityHub)
  if [[ "$work/" == /tmp/* || "$work/" == /var/tmp/* ]]; then
    echo "FAILED: $work is under /tmp, which the Unity Hub Flatpak cannot see; use a folder elsewhere"
    exit 1
  fi
else
  unity=("$editor")
fi

if [[ -n "${CARS:-}" ]]; then
  cars="$(echo "$CARS" | tr ', ' '\n\n' | sed '/^$/d' | sort -u)"
else
  cars="$(grep -o 'CgCars\.unity3d?[A-Za-z0-9]*' "$here/../../Config/blocks.xml" | cut -d'?' -f2 | sed 's/Block$//' | sort -u || true)"
fi
if [[ -z "$cars" ]]; then
  echo "FAILED: found no CgCars models in Config/blocks.xml"
  exit 1
fi
missing=()
for model in $cars cgCarSteer; do
  [[ -f "$work/$model/$model.cgm" ]] || missing+=("$model")
done
if (( ${#missing[@]} )); then
  echo "FAILED: no bake in $work for: ${missing[*]}"
  exit 1
fi

if [[ -e "$project" && ! -f "$project/Assets/Editor/CarBundle.cs" ]]; then
  echo "FAILED: $project exists and is not this script's Unity project"
  exit 1
fi
mkdir -p "$project"
for part in Assets/Editor Assets/Game Assets/Shaders ProjectSettings/ProjectVersion.txt ProjectSettings/TagManager.asset Packages/manifest.json; do
  mkdir -p "$(dirname "$project/$part")"
  rsync -a --delete --exclude '*.meta' "$here/unity/$part" "$(dirname "$project/$part")/"
done

livery=()
if [[ -f "$here/art/liveries.png" && -f "$here/art/liveries.txt" ]]; then
  # liveries.txt: the grid and each cell's clear margin ("4x4 0.03125") on the first line, then one
  # "kind=chance|cell:paint,..." a line
  livery=(-cgLivery "$here/art/liveries.png" -cgLiveryGrid "$(head -1 "$here/art/liveries.txt")"
          -cgLiveries "$(tail -n +2 "$here/art/liveries.txt" | sed '/^$/d' | paste -sd';')")
fi

log="$work/unity-build-cars.log"
rm -f "$log"
"${unity[@]}" -batchmode -nographics -quit -projectPath "$project" -buildTarget Win64 \
  -executeMethod CarBundle.Build -cgSource "$work" -cgOut "$out" -cgBundle cgcars.unity3d \
  -cgCars "$(echo "$cars" | paste -sd,)" "${livery[@]}" -logFile "$log" &
pid=$!
trap 'kill "$pid" 2>/dev/null || true' INT TERM EXIT
while kill -0 "$pid" 2>/dev/null; do
  if grep -q -E 'Exiting batchmode|Aborting batchmode|^CAR_BUILD_FAILED' "$log" 2>/dev/null; then
    sleep 3
    kill "$pid" 2>/dev/null || true
    break
  fi
  sleep 2
done
wait "$pid" 2>/dev/null || true

if ! grep -q '^CAR_BUILD_OK' "$log"; then
  echo "FAILED (see $log)"
  grep -E 'CAR_BUILD_FAILED|error CS|Shader error|No valid Unity Editor license' "$log" | head -20
  exit 1
fi
grep '^CAR_BUILD_OK' "$log"
