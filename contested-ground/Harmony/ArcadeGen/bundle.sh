#!/usr/bin/env bash
# Pack baked machines into one of the mod's asset bundles (Resources/<bundle>.unity3d).
#   bundle.sh <work_dir> [bundle]
# bundle is CgArcade (the default), CgCasino, CgLab, CgRail, CgSeat or CgAir; it gets exactly the models Config/blocks.xml asks
# that bundle for. <work_dir> is the folder build_all.sh baked into (not under /tmp when Unity runs
# in the Flatpak).
# The Unity project in unity/ is copied to <work_dir>/unity so its Library cache stays out of the
# mod folder.
#
# Needs Unity 2022.3.62f2 (the game's version) with Windows Build Support. UNITY=<command> sets how
# the editor is started (the editor's path, or a command with arguments); by default it is ~/Unity/Hub/Editor/2022.3.62f2/Editor/Unity, run inside
# the Unity Hub Flatpak when that is installed (the editor then uses the Hub's sign-in and licence).
set -euo pipefail
here="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
work="$(realpath "$1")"
bundle="${2:-CgArcade}"
if [[ ! "$bundle" =~ ^[A-Za-z0-9]+$ ]]; then
  echo "FAILED: bad bundle name: $bundle"
  exit 1
fi
out="$(realpath "$here/../..")/Resources/$bundle.unity3d"
project="$work/unity"

editor="$HOME/Unity/Hub/Editor/2022.3.62f2/Editor/Unity"
if [[ -n "${UNITY:-}" && -x "$UNITY" ]]; then
  unity=("$UNITY")
elif [[ -n "${UNITY:-}" ]]; then
  read -r -a unity <<<"$UNITY"
elif flatpak info com.unity.UnityHub >/dev/null 2>&1; then
  unity=(flatpak run "--command=$editor" com.unity.UnityHub)
  # The sandbox has a /tmp of its own, so the editor would not see a work folder there.
  if [[ "$work/" == /tmp/* || "$work/" == /var/tmp/* ]]; then
    echo "FAILED: $work is under /tmp, which the Unity Hub Flatpak cannot see; use a folder elsewhere"
    exit 1
  fi
else
  unity=("$editor")
fi

# A bundle without one of the models blocks.xml asks for would ship blocks with no model.
models="$(grep -o "$bundle\\.unity3d?[^\"]*" "$here/../../Config/blocks.xml" | cut -d'?' -f2 | sort -u || true)"
if [[ -z "$models" ]]; then
  echo "FAILED: found no $bundle models in Config/blocks.xml"
  exit 1
fi
missing=()
while read -r model; do
  [[ -f "$work/$model/$model.cgm" ]] || missing+=("$model")
done <<<"$models"
if (( ${#missing[@]} )); then
  echo "FAILED: no bake in $work for: ${missing[*]}"
  exit 1
fi

# The sync below deletes what unity/ does not have, so only ever point it at a project it made.
if [[ -e "$project" && ! -f "$project/Assets/Editor/ArcadeBundle.cs" ]]; then
  echo "FAILED: $project exists and is not this script's Unity project"
  exit 1
fi
mkdir -p "$project"
for part in Assets/Editor Assets/Game Assets/Shaders ProjectSettings/ProjectVersion.txt ProjectSettings/TagManager.asset Packages/manifest.json; do
  mkdir -p "$(dirname "$project/$part")"
  rsync -a --delete --exclude '*.meta' "$here/unity/$part" "$(dirname "$project/$part")/"
done

log="$work/unity-build-$bundle.log"
rm -f "$log"
"${unity[@]}" -batchmode -nographics -quit -projectPath "$project" -buildTarget Win64 \
  -executeMethod ArcadeBundle.Build -cgSource "$work" -cgOut "$out" -cgBundle "$(echo "$bundle" | tr 'A-Z' 'a-z').unity3d" \
  -cgModels "$(echo "$models" | paste -sd,)" -logFile "$log" &
pid=$!
# Stopping this script stops the editor too, so it cannot finish later and replace the bundle.
trap 'kill "$pid" 2>/dev/null || true' INT TERM EXIT
# The editor leaves a compiler server behind that keeps the Flatpak sandbox open for ten minutes,
# so stop waiting once the log says the editor itself is done.
while kill -0 "$pid" 2>/dev/null; do
  if grep -q -E 'Exiting batchmode|Aborting batchmode|^ARCADE_BUILD_FAILED' "$log" 2>/dev/null; then
    sleep 3
    kill "$pid" 2>/dev/null || true
    break
  fi
  sleep 2
done
wait "$pid" 2>/dev/null || true

if ! grep -q '^ARCADE_BUILD_OK' "$log"; then
  echo "FAILED (see $log)"
  grep -E 'ARCADE_BUILD_FAILED|error CS|Shader error|No valid Unity Editor license' "$log" | head -20
  exit 1
fi
grep '^ARCADE_BUILD_OK' "$log"
