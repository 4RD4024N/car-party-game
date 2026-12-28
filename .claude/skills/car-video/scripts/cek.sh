#!/usr/bin/env bash
# cek.sh <step> <car> [paint] [pace]    step: dene | kayit | surus | kurgu | hepsi
#   car: its .blend's name in ArtSource/RealCars; paint: the number of NetworkPlayer.PaintColors (13: green)
#   dene: the recording at a third of its time, only to see that nothing breaks; hepsi: kayit, surus, kurgu
# From the environment: CAR_VIDEO_OUT (where it all goes), BLENDER, SECONDS_OF_IT (44), MUSIC, AT (kurgu.py)
# surus needs the filming code, which is not in the repository: FILM (a copy of the project to film in), UNITY
set -u
STEP=$1; CAR=$2; PAINT=${3:-13}; PACE=${4:-1}
K="$(cygpath -m "$(cd "$(dirname "$0")" && pwd)")"; P="$(cygpath -m "$(cd "$K/../../../.." && pwd)")"
first() { local f; for f in "$@"; do [ -n "$f" ] && [ -f "$f" ] && { echo "$f"; return; }; done; }
BL=$(first "${BLENDER:-}" "$(command -v blender)" /{c,d,e,f,g}/{Steam,SteamLibrary}/steamapps/common/Blender/blender.exe \
  "/c/Program Files (x86)/Steam/steamapps/common/Blender/blender.exe" "/c/Program Files/Blender Foundation"/*/blender.exe)
FILM=${FILM:-/d/cpg-film/c}; BLEND="$P/ArtSource/RealCars/$CAR.blend"
if [ -n "${CAR_VIDEO_OUT:-}" ]; then OUT=$CAR_VIDEO_OUT; elif [ -d /d/cpg-film/out ]; then OUT=/d/cpg-film/out/yapim; else OUT=$HOME/Videos/car-video; fi
OUT="$(cygpath -m "$OUT")/$CAR"
[ -n "$BL" ] || { echo "no Blender found: set BLENDER to its blender.exe"; exit 1; }
for x in ffmpeg ffprobe python; do command -v $x > /dev/null || { echo "$x is not installed"; exit 1; }; done
ffmpeg -hide_banner -filters 2>/dev/null | grep -q gfxcapture || { echo "this ffmpeg cannot record a window (no gfxcapture): a newer full build is needed"; exit 1; }
python -c "import numpy" 2>/dev/null || { echo "python has no numpy: pip install numpy"; exit 1; }
[ -f "$BLEND" ] || { echo "no $BLEND"; exit 1; }
mkdir -p "$OUT/cizim"

kayit() { # <folder> <pace>
  local O="$OUT/$1" B H W T RGB t0=$SECONDS
  [ -s "$OUT/cizim/ust.png" ] || "$BL" -b "$BLEND" --python "$K/referans.py" -- "$OUT/cizim" > "$OUT/cizim/log.txt" 2>&1
  RGB=$(python - "$P" "$PAINT" <<'PY'
import re, sys
s = open(sys.argv[1] + "/Assets/_Game/Scripts/Runtime/Players/NetworkPlayer.cs", encoding="utf-8").read()
def colours(name): return re.findall(r"new(?: Color)?\(([\d.]+)f?, ([\d.]+)f?, ([\d.]+)f?", s[s.index("Color[] " + name):].split("};")[0])
c = (colours("SlotColors") + colours("PaintColors"))[int(sys.argv[2])]
print(",".join("%.4f" % (x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4) for x in map(float, c)))
PY
  ) || return 1
  rm -rf "$O"; mkdir -p "$O"
  "$BL" --factory-startup --no-window-focus -p 1180 20 810 1400 --python "$K/modelle.py" -- "$BLEND" "$O" "$2" "$RGB" "$OUT/cizim" > "$O/blender.log" 2>&1 &
  B=$!
  for _ in $(seq 160); do [ -s "$O/hwnd.txt" ] && break; sleep 0.5; done
  [ -s "$O/hwnd.txt" ] || { echo "no window"; cat "$O/adimlar.txt" 2>/dev/null; tail -8 "$O/blender.log"; kill $B; return 1; }
  read -r H W T < "$O/hwnd.txt"; echo "window ${W}x$T"; touch "$O/go"
  { while [ ! -f "$O/done" ] && kill -0 $B 2>/dev/null && [ $((SECONDS - t0)) -lt 1500 ]; do sleep 0.5; done; echo q; } |
    ffmpeg -y -loglevel error -f lavfi -i "gfxcapture=hwnd=$H:max_framerate=60:capture_cursor=0,hwdownload,format=bgra" \
      -vf "crop=trunc(iw/2)*2:trunc(ih/2)*2,format=yuv420p" -r 60 -c:v libx264 -preset ultrafast -crf 14 "$O/ham.mp4"
  tail -4 "$O/adimlar.txt"; grep -E 'POPPED|Traceback' "$O/blender.log" | head
  echo "$1: $(ffprobe -v error -show_entries format=duration -of csv=p=0 "$O/ham.mp4") s of film, $((SECONDS - t0)) s"
  ffmpeg -v error -y -i "$O/ham.mp4" -vf "fps=44/$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$O/ham.mp4"),scale=250:-1,tile=11x4" -frames:v 1 "$O/tablo.png"
  grep -q "END ok" "$O/adimlar.txt"
}
surus() {
  ls "$P"/Assets/_Game/Tests/PlayMode/TrailerCapture*.cs > /dev/null 2>&1 || { echo "no filming code on this machine: the video is cut without the driving"; return 0; }
  local C=$FILM U; [ -d "$C/Assets" ] || { echo "no copy of the project at $C: set FILM"; return 1; }
  U=$(first "${UNITY:-}" /d/UnityEditors/*/Editor/Unity.exe "/c/Program Files/Unity/Hub/Editor/$(sed -n 's/^m_EditorVersion: //p' "$P/ProjectSettings/ProjectVersion.txt" | tr -d '\r')/Editor/Unity.exe")
  [ -e "$C/Temp/UnityLockfile" ] && { echo "$C is open in another Unity"; return 1; }
  cp -u "$P"/Assets/_Game/Tests/PlayMode/TrailerCapture*.cs "$C/Assets/_Game/Tests/PlayMode/"
  TRAILER_FFMPEG="$(cygpath -m "$(command -v ffmpeg)")" TRAILER_SEGMENTS=yapim_surus TRAILER_OUT="$OUT" TRAILER_VERTICAL=1 TRAILER_PLAIN=1 TRAILER_PORT=17799 TRAILER_CAR="$CAR" TRAILER_PAINT="$PAINT" \
    "$U" -batchmode -projectPath "$(cygpath -m "$C")" -runTests -testPlatform PlayMode -testFilter CarParty.Tests.TrailerCapture \
    -testResults "$OUT/surus.xml" -logFile "$OUT/surus.log"
  grep -aE "rolled|blank plates|error CS|Exception:" "$OUT/surus.log" | cut -c1-400 | uniq | head; ls "$OUT"/*surus*_quarter.mp4
}
kurgu() {
  local G; G=$(ls "$OUT"/*surus_quarter.mp4 2>/dev/null | head -1)
  python "$K/kurgu.py" "$OUT/kayit" "$OUT/reel.mp4" --seconds "${SECONDS_OF_IT:-44}" ${G:+--game "${G%_quarter.mp4}"} ${MUSIC:+--music "$MUSIC"} ${AT:+--at "$AT"} | grep -E "left out|total|no driving"
  ffmpeg -v error -y -i "$OUT/reel.mp4" -vf "fps=1,scale=220:-1,tile=11x6" -frames:v 1 "$OUT/reel_tablo.png"; ls -la "$OUT/reel.mp4"
}
case $STEP in
 dene) kayit dene 0.3;;
 kayit) kayit kayit "$PACE";;
 surus) surus;;
 kurgu) kurgu;;
 hepsi) kayit kayit "$PACE" && surus && kurgu;;
 *) sed -n 2,6p "$0"; exit 1;;
esac
