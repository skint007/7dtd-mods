#!/usr/bin/env bash
# look.sh <car> [out_dir]: quick renders of a car's geometry, tiled into <out_dir>/<car>_sheet.png
set -euo pipefail
here="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"
car="$1"; out="${2:-${OUT:-/tmp/cg-cars-look}}"
mkdir -p "$out"
blender -b --factory-startup --python-exit-code 1 -P "$here/make.py" -- "$car" --look "$out/$car.png" 2>&1 | grep -E "LOOK|Error|error|Traceback|line |File" | grep -v "^LOOK" || true
magick montage "$out/${car}"_[0-5].png -tile 3x2 -geometry 800x560+2+2 "$out/${car}_sheet.png"
echo "$out/${car}_sheet.png"
