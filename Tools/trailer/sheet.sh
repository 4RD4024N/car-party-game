#!/usr/bin/env bash
# Contact sheet of clips: sheet.sh out.jpg clip1.mp4 clip2.mp4 ...  (4 frames a clip, one row each)
out="$1"; shift
dir="$(mktemp -d)"; i=0; inputs=()
for f in "$@"; do
  frames=$(ffprobe -v error -count_packets -select_streams v:0 -show_entries stream=nb_read_packets -of csv=p=0 "$f")
  step=$(( (frames + 3) / 4 )); [ $step -lt 1 ] && step=1
  ffmpeg -loglevel error -y -i "$f" -vf "select='not(mod(n\,$step))',scale=400:-1,drawtext=text='$(basename "$f" .mp4)':x=6:y=6:fontsize=16:fontcolor=white:box=1:boxcolor=black@0.6,tile=4x1" -frames:v 1 "$dir/$i.png"
  inputs+=(-i "$dir/$i.png"); i=$((i+1))
done
if [ $i -eq 1 ]; then cp "$dir/0.png" "$out"; else ffmpeg -loglevel error -y "${inputs[@]}" -filter_complex "vstack=$i" -q:v 3 "$out"; fi
