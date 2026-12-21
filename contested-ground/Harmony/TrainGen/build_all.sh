#!/usr/bin/env bash
# Bake the train cars and their trucks, render the cars' icons, then pack the bundle and write
# the blocks. Draw the liveries first if they changed: python3 artgen/liveries.py
#   build_all.sh <work_dir> [model ...]
# <work_dir> gets the bakes and previews (not under /tmp when Unity runs in the Flatpak). With
# models named, only those are baked and the bundle is left alone: run bundle.sh, then
# python3 blocks.py, when they look right. Needs Blender 4.2+ (Cycles, CPU) and, for the bundle,
# Unity (see bundle.sh).
set -euo pipefail
here="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
mkdir -p "$1"
work="$(realpath "$1")"; shift
art="$(realpath "${ART:-$here/art}")"
# model and the size of its colour map
all=(truck:freight=1024 truck:switcher=1024 boxcar=2048 hopper=2048 tank=2048 flatcar=2048 gondola=2048 caboose=2048 switcher=2048)
want=("$@")
for w in "${want[@]}"; do
  if [[ ! " ${all[*]%=*} " == *" $w "* ]]; then
    echo "unknown model: $w (known: ${all[*]%=*})"
    exit 2
  fi
done
failed=0
cd "$here"
for entry in "${all[@]}"; do
  m="${entry%=*}"; size="${entry#*=}"
  if (( ${#want[@]} )) && [[ ! " ${want[*]} " == *" $m "* ]]; then continue; fi
  log="$work/$(echo "$m" | tr ':' '_').log"
  blender -b --factory-startup --python-exit-code 1 -P make.py -- "$m" --art "$art" --out "$work" --size "$size" --samples 16 >"$log" 2>&1 || true
  name="$(grep -o '^DONE [A-Za-z]*' "$log" | cut -d' ' -f2 || true)"
  if [[ -z "$name" ]]; then echo "FAILED $m (see $log)"; failed=1; continue; fi
  echo "baked $name"
  if grep -q '"trucks"' "$work/$name/$name.train.json"; then
    icons="$here/../../UIAtlases/ItemIconAtlas"
    blender -b --factory-startup --python-exit-code 1 -P icon.py -- "$work" "$name" "$work/$name/$name.icon.png" >"$work/$name/icon.log" 2>&1 \
      && uv run --quiet --with pillow python -I -c "
import sys; from PIL import Image
Image.open(sys.argv[1]).resize((160, 160), Image.LANCZOS).save(sys.argv[2])" "$work/$name/$name.icon.png" "$icons/$name.png" \
      && echo "icon $name" || { echo "FAILED icon $name (see $work/$name/icon.log)"; failed=1; }
  fi
done
if (( failed )); then exit 1; fi
if (( ${#want[@]} == 0 )); then
  "$here/bundle.sh" "$work"
  python3 "$here/blocks.py"
fi
echo ALLDONE
