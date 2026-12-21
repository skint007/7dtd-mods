#!/usr/bin/env bash
# Pack baked train cars into the mod's train bundle (Resources/CgTrains.unity3d).
#   bundle.sh <work_dir> [out_file]
# Packs every car baked in <work_dir> (a folder with <name>.train.json that lists trucks), the
# trucks they ride on, and the livery atlas (art/liveries.png, laid out by art/liveries.txt; see
# artgen/liveries.py). Writes <work_dir>/train_bounds.json (each block prefab's bounds), which
# blocks.py reads. The shaders and the game's stand-in classes come from ../CarGen/unity: the
# trains wear the car shader. The Unity project is put together in <work_dir>/unity so its cache
# stays out of the mod folder.
#
# Needs Unity 2022.3.62f2 (the game's version) with Windows Build Support. UNITY=<command> sets how
# the editor is started; by default it is ~/Unity/Hub/Editor/2022.3.62f2/Editor/Unity, run inside
# the Unity Hub Flatpak when that is installed (the editor then uses the Hub's sign-in and licence).
set -euo pipefail
here="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
work="$(realpath "$1")"
out="$(realpath -m "${2:-$here/../../Resources/CgTrains.unity3d}")"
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

trains=()
for j in "$work"/*/*.train.json; do
  if grep -q '"trucks"' "$j"; then
    trains+=("$(basename "$(dirname "$j")")")
  fi
done
if (( ${#trains[@]} == 0 )); then
  echo "FAILED: no baked train cars in $work"
  exit 1
fi

if [[ -e "$project" && ! -f "$project/Assets/Editor/TrainBundle.cs" ]]; then
  echo "FAILED: $project exists and is not this script's Unity project"
  exit 1
fi
mkdir -p "$project/Assets" "$project/ProjectSettings" "$project/Packages"
rsync -a --delete --exclude '*.meta' "$here/unity/Assets/Editor" "$project/Assets/"
rsync -a --delete --exclude '*.meta' "$here/../CarGen/unity/Assets/Shaders" "$here/../CarGen/unity/Assets/Game" "$project/Assets/"
cp "$here/unity/ProjectSettings/ProjectVersion.txt" "$here/unity/ProjectSettings/TagManager.asset" "$project/ProjectSettings/"
cp "$here/unity/Packages/manifest.json" "$project/Packages/"

livery=()
if [[ -f "$here/art/liveries.png" && -f "$here/art/liveries.txt" ]]; then
  livery=(-cgLivery "$here/art/liveries.png" -cgLiveryGrid "$(head -1 "$here/art/liveries.txt")"
          -cgLiveries "$(tail -n +2 "$here/art/liveries.txt" | sed '/^$/d' | paste -sd';')")
fi

log="$work/unity-build-trains.log"
rm -f "$log"
"${unity[@]}" -batchmode -nographics -quit -projectPath "$project" -buildTarget Win64 \
  -executeMethod TrainBundle.Build -cgSource "$work" -cgOut "$out" -cgBundle cgtrains.unity3d \
  -cgTrains "$(IFS=,; echo "${trains[*]}")" "${livery[@]}" -logFile "$log" &
pid=$!
trap 'kill "$pid" 2>/dev/null || true' INT TERM EXIT
while kill -0 "$pid" 2>/dev/null; do
  if grep -q -E 'Exiting batchmode|Aborting batchmode|^TRAIN_BUILD_FAILED' "$log" 2>/dev/null; then
    sleep 3
    kill "$pid" 2>/dev/null || true
    break
  fi
  sleep 2
done
wait "$pid" 2>/dev/null || true

if ! grep -q '^TRAIN_BUILD_OK' "$log"; then
  echo "FAILED (see $log)"
  grep -E 'TRAIN_BUILD_FAILED|error CS|Shader error|No valid Unity Editor license' "$log" | head -20
  exit 1
fi
cp "$work/train_bounds.json" "$here/train_bounds.json"
grep '^TRAIN_BUILD_OK' "$log"
