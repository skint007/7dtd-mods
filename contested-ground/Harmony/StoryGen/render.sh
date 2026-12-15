#!/bin/bash
# render.sh <prefab base> <out prefix>: the four corners outside, a cutaway at walking height, and one from above.
# Writes <out prefix>_{sw,ne,se,nw,cut,top}.png (kit renderer: the game's own models and textures, ~20 s each).
set -eo pipefail
KIT=${KIT:-/home/skint007/projects/games/7dtd-agent-kit}
base=$(realpath "$1"); out=$(realpath -m "$2"); ymax=${3:-6}
export SDTDKIT_MODS=${SDTDKIT_MODS:-"$(cd "$(dirname "$0")/../.." && pwd)"}
cd "$KIT"
r() { uv run 7dtd-kit poi render "$base" "${out}_$1.png" "${@:2}" --size 1400x900 > /dev/null 2>&1 & }
r sw --from 210 --pitch 30
r ne --from 30 --pitch 30
wait
r se --from 150 --pitch 30
r nw --from 330 --pitch 30
wait
r cut --from 200 --pitch 58 --ymax "$ymax"
r top --from 180 --pitch 85
wait
ls "$out"_*.png
