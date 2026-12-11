#!/usr/bin/env bash
# Generate flat panel artwork with Codex's image tool, one image per job line.
# usage: gen.sh jobs.tsv out_dir [parallel]
set -uo pipefail
mkdir -p "$2/logs" || exit 1
jobs="$(realpath "$1")" && out="$(realpath "$2")" || exit 1
par="${3:-4}"
one() {
  local name="$1" aspect="$2" desc="$3" out="$4"
  [[ -s "$out/$name.png" ]] && { echo "skip $name"; return 0; }
  local prompt="\$imagegen Create one image and save it as ./$name.png in the current directory (copy it there from wherever the tool writes it). Aspect ratio: $aspect. $desc Flat, front-on, print-ready 2D artwork only: no cabinet, no machine, no frame, no border, no perspective, no mockup, no drop shadow around the art; the artwork fills the entire image edge to edge. Clean freshly printed look, not weathered. Original fictional design: no real brands, logos or characters from existing games. Reply only with the saved path and pixel size."
  for try in 1 2; do
    (cd "$out" && timeout 600 codex exec --skip-git-repo-check -s workspace-write -c model_reasoning_effort=low "$prompt" >"$out/logs/$name.$try.log" 2>&1)
    [[ -s "$out/$name.png" ]] && { echo "ok $name"; return 0; }
  done
  echo "FAILED $name"
  return 1
}
export -f one
while IFS=$'\t' read -r name aspect desc || [[ -n "$name" ]]; do
  [[ -z "$name" ]] && continue
  printf '%s\0%s\0%s\0%s\0' "$name" "$aspect" "$desc" "$out"
done <"$jobs" | xargs -0 -n4 -P"$par" bash -c 'one "$@"' _ || { echo "some images failed (see $out/logs)"; exit 1; }
echo ALLDONE
