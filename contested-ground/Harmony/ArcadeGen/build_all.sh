#!/usr/bin/env bash
# Bake the arcade machines, casino games, lab, rail, seat and air station props, then pack them into the mod's asset bundles.
#   build_all.sh <work_dir> [machine ...]
# <work_dir> gets the bakes and previews. The panel artwork comes from art/ (ART=<dir> for
# another folder). Needs Blender 4.2+ (Cycles, CPU). With machines named, only those are baked
# and the bundle is left alone: run bundle.sh when they look right.
set -euo pipefail
here="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
mkdir -p "$1"
work="$(realpath "$1")"; shift
art="$(realpath "${ART:-$here/art}")"
# machine[:variant] and the size of its colour map
all=(upright:space=2048 upright:gator=2048 upright:lunar=2048 upright:knuckle=2048 upright:graveyard=2048
     cocktail=1024 pinball:motherlode=2048 pinball:nighthowler=2048 alley=2048 airhockey=2048 claw=2048
     racer=2048 hoops=2048 whack=2048 tokens=1024
     slots:tumbleweed=2048 slots:atomic=2048 slots:paydirt=2048 slots:doubloons=2048 slots:cosmic=2048 slots:poker=2048
     tables:roulette=2048 tables:poker=2048 tables:blackjack=2048 tables:craps=2048 props:wheel=2048 props:stool=1024
     props:jackpot=1024
     lab:freezer=2048 lab:freezer_ajar=2048 lab:freezer_running=2048 lab:autoclave=2048 lab:bio_cabinet=2048
     lab:filter_bank=2048 lab:filter_bank_open=2048 lab:decon_shower=2048 lab:chamber_port=1024 lab:chamber_hatch=2048
     rail:semaphore=2048 rail:water_column=1024 rail:signal_head=1024 rail:lever_frame=2048 rail:wheelset=1024
     seat:waterwheel=2048 seat:millstones=2048 seat:crusher=2048 seat:crane=2048
     air:met_head=1024 air:inlet=1024 air:hi_vol=1024)
want=("$@")
for w in "${want[@]}"; do
  if [[ ! " ${all[*]%=*} " == *" $w "* ]]; then
    echo "unknown machine: $w (known: ${all[*]%=*})"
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
  if [[ -z "$name" ]]; then echo "FAILED $m (see $log)"; failed=1; else echo "baked $name"; fi
done
if (( failed )); then exit 1; fi
if (( ${#want[@]} == 0 )); then
  "$here/bundle.sh" "$work" CgArcade
  "$here/bundle.sh" "$work" CgCasino
  "$here/bundle.sh" "$work" CgLab
  "$here/bundle.sh" "$work" CgRail
  "$here/bundle.sh" "$work" CgSeat
  "$here/bundle.sh" "$work" CgAir
fi
echo ALLDONE
