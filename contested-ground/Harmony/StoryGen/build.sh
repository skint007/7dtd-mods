#!/bin/bash
# build.sh <script>...: build raw/<prefab>, raise its sleepers to vanilla's, weather it into final/, run `7dtd-kit poi design` and `poi lint`, print
# the errors and warnings, and copy the finished prefab into the mod's Prefabs/POIs.
#   ./build.sh clinic airstation evac groundzero
# Needs the 7dtd-agent-kit checkout (KIT) and the game (SEVEN_DAYS_TO_DIE).
set -eo pipefail
cd "$(dirname "$0")"
KIT=${KIT:-/home/skint007/projects/games/7dtd-agent-kit}
export SEVEN_DAYS_TO_DIE=${SEVEN_DAYS_TO_DIE:-"/spare/SteamLibrary/steamapps/common/7 Days To Die"}
export SDTDKIT_MODS="$(cd ../.. && pwd)"
POIS="$SDTDKIT_MODS/Prefabs/POIs"
mkdir -p raw final logs
for script in "$@"; do
  out=$(python3 -I "$script.py" | tee "logs/$script.build")
  base=$(echo "$out" | sed -n 's/^OK \([^ ]*\) .*/\1/p')
  [ -n "$base" ] || { echo "$script: build failed"; exit 1; }
  echo "$out" | tail -2
  tmp="final/.build_$base"
  rm -rf "$tmp" && mkdir -p "$tmp"
  mkdir "$tmp/sleepers"
  (cd "$KIT" && uv run 7dtd-kit poi edit rebalance-sleepers "$OLDPWD/raw/$base" "$OLDPWD/$tmp/sleepers/$base" > "$OLDPWD/logs/$script.sleepers" 2>&1)
  (cd "$KIT" && uv run 7dtd-kit poi edit weather "$OLDPWD/$tmp/sleepers/$base" "$OLDPWD/$tmp/$base" --amount 2.0 > "$OLDPWD/logs/$script.weather" 2>&1)
  for ext in tts xml blocks.nim ins; do mv -f "$tmp/$base.$ext" final/; done
  # Sign canvases stamped from vanilla parts need their sign library beside the prefab, or they show pink.
  rm -f "final/${base}_signs.xml"
  if [ -f "$tmp/${base}_signs.xml" ]; then mv -f "$tmp/${base}_signs.xml" final/; fi
  rm -rf "$tmp"
  (cd "$KIT" && uv run 7dtd-kit poi design "$OLDPWD/final/$base" > "$OLDPWD/logs/$script.design" 2>/dev/null) || true
  (cd "$KIT" && uv run 7dtd-kit poi lint "$OLDPWD/final/$base" > "$OLDPWD/logs/$script.lint" 2>/dev/null) || true
  python3 -I - "logs/$script.design" "logs/$script.lint" <<'PY'
import json, sys
d = json.load(open(sys.argv[1]))
for f in d["findings"]:
    if f["severity"] in ("error", "warn"):
        print(f"  {f['severity']:5} {f['check']:28} {f['message'][:150]}  {str(f.get('cells', ''))[:70]}")
s = d["stats"]
print("  ", {k: s[k] for k in ("room_sizes", "same_size_room_pct", "plain_cube_pct", "shapes", "wall_decor_per_100_floor",
                               "outside_bare_concrete_pct", "outside_finish") if k in s})
try:
    l = json.load(open(sys.argv[2]))
    for k in ("errors", "warnings"):
        for m in l.get(k, []):
            print(f"  lint {k[:-1]}: {m}")
except Exception as e:
    print("  lint unreadable:", e)
PY
  for ext in tts xml blocks.nim ins; do cp -f "final/$base.$ext" "$POIS/"; done
  if [ -f "final/${base}_signs.xml" ]; then cp -f "final/${base}_signs.xml" "$POIS/"; else rm -f "$POIS/${base}_signs.xml"; fi
done
