#!/usr/bin/env bash
# beauty.sh <car> [views] [extra args]: sky-lit renders with stand-in materials, tiled into one sheet
set -euo pipefail
here="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"
car="$1"; views="${2-f,s,r}"; shift; shift || true
out="${OUT:-/tmp/cg-cars-look}"
mkdir -p "$out"
blender -b --factory-startup --python-exit-code 1 -P "$here/dev/beauty.py" -- "$car" "$out/${car}_b.png" --views "$views" "$@" 2>&1 | grep -E "^GPU|Error|error|Traceback|line [0-9]|File \"" || true
files=(); for v in ${views//,/ }; do files+=("$out/${car}_b_$v.png"); done
prev=""; for a in "$@"; do if [[ "$prev" == "--cam" ]]; then files+=("$out/${car}_b_${a%%:*}.png"); fi; prev="$a"; done
n=${#files[@]}; cols=$(( n > 3 ? 3 : n ))
magick montage "${files[@]}" -tile "${cols}x" -geometry +2+2 "$out/${car}_beauty.jpg"
echo "$out/${car}_beauty.jpg"
