#!/usr/bin/env bash
# builds the realistic cars (and the night hunt's creature) and exports them to Assets/_Game/Art/RealCars/<name>/<name>.fbx
# usage: ArtSource/RealCars/build_all.sh [name ...]  (no names: every car)
# BLENDER=<path> overrides blender; each car logs to reports/<name>.log, a failed car is not exported
set -u
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
BLENDER="${BLENDER:-/d/Steam/steamapps/common/Blender/blender.exe}"
declare -A GEN=(
  [dodge-charger-1969]=gen_dodge_charger_1969.py
  [mercedes-w124]=gen_mercedes_w124.py
  [lada-niva]=gen_lada_niva.py
  [lamborghini-countach]=gen_lamborghini_countach.py
  [lancia-delta-integrale]=gen_lancia_delta_integrale.py
  [mitsubishi-l300]=gen_mitsubishi_l300.py
  [fiat-126p-mavi]=gen_fiat_126p.py
  [sedan-sports]=gen_sedan_sports.py
  [hatchback-sports]=gen_hatchback_sports.py
  [sedan]=gen_sedan.py
  [suv]=gen_suv.py
  [truck]=gen_truck.py
  [van]=gen_van.py
  [race-future]=gen_race_future.py
  [race]=gen_race.py
  [creature]=gen_creature.py
  [porsche-911]=gen_porsche_911.py
  [s13-coupe]=gen_s13_coupe.py
  [porsche-992]=gen_porsche_992.py
  [golf-mk5]=gen_golf_mk5.py
  [rally-sedan]=gen_rally_sedan.py
  [saloon-80s]=gen_saloon_80s.py
  [s1-quattro]=gen_s1_quattro.py
  [yaris]=gen_yaris.py
  [coupe-g22]=gen_coupe_g22.py
  [muscle-s197]=gen_muscle_s197.py
  [rally-hatch]=gen_rally_hatch.py
  [rally-wedge]=gen_rally_wedge.py
  [roadster-90s]=gen_roadster_90s.py
  [patrol-sedan]=gen_patrol_sedan.py
  [interceptor]=gen_interceptor.py
  [pony-60s]=gen_pony_60s.py
  [muscle-70]=gen_muscle_70.py
  [muscle-66]=gen_muscle_66.py
  [hatch-80s]=gen_hatch_80s.py
  [coupe-fd]=gen_coupe_fd.py
  [coupe-r34]=gen_coupe_r34.py
  [coupe-a80]=gen_coupe_a80.py
  [pickup-p703]=gen_pickup_p703.py
  [pickup-an120]=gen_pickup_an120.py
  [pickup-w470]=gen_pickup_w470.py
  [pickup-c10]=gen_pickup_c10.py
  [coupe-v10]=gen_coupe_v10.py
  [hyper-v12]=gen_hyper_v12.py
  [gt-v8]=gen_gt_v8.py
)
NAMES=("$@")
[ ${#NAMES[@]} -eq 0 ] && NAMES=(dodge-charger-1969 mercedes-w124 lada-niva lamborghini-countach lancia-delta-integrale mitsubishi-l300 fiat-126p-mavi sedan-sports hatchback-sports sedan suv truck van race-future race creature porsche-911 s13-coupe porsche-992 golf-mk5 rally-sedan saloon-80s s1-quattro yaris coupe-g22 muscle-s197 rally-hatch rally-wedge roadster-90s patrol-sedan interceptor pony-60s coupe-fd coupe-r34 coupe-a80 pickup-p703 pickup-an120 pickup-w470 pickup-c10 coupe-v10 hyper-v12 gt-v8 muscle-70 muscle-66 hatch-80s)
status=0
cd "$HERE"
for name in "${NAMES[@]}"; do
  gen="${GEN[$name]:-}"
  if [ -z "$gen" ]; then echo "$name: no generator"; status=1; continue; fi
  mkdir -p "$HERE/reports"; log="$HERE/reports/$name.log"
  "$BLENDER" -b --python "$gen" -- "$HERE/$name.blend" > "$log" 2>&1
  if ! grep -q "^CHECK OK" "$log" || grep -q "Traceback" "$log"; then
    echo "$name: BUILD FAILED (see $log)"; grep -E "CHECK ERROR|Error" "$log" | head -5; status=1; continue
  fi
  mkdir -p "$ROOT/Assets/_Game/Art/RealCars/$name"
  "$BLENDER" -b "$HERE/$name.blend" --python export_realcar.py -- "$name" "$ROOT/Assets/_Game/Art/RealCars/$name/$name.fbx" >> "$log" 2>&1
  [ -f "$HERE/$name.png" ] && mv "$HERE/$name.png" "$ROOT/Assets/_Game/Art/RealCars/$name/$name.png"   # a car with an atlas
  if ! grep -q "^EXPORTED" "$log"; then echo "$name: EXPORT FAILED (see $log)"; status=1; continue; fi
  echo "$name: $(grep -E '^BODY BBOX' "$log" | sed 's/BODY BBOX //')"
done
exit $status
