"""Cuts the studio's films (Videos/CarParty, Cameras.Studio.StudioRecorder) into clips: one around each moment the game
noticed (crash, big air, duel, round and match wins, moments marked by hand) and a few at random, for reels and the trailer.

Usage: python Tools/trailer/cut_highlights.py [folder or film.mp4 ...] [--random N] [--min-weight W] [--out DIR]
Default folder: Videos/CarParty. Clips go to <folder>/clips. Needs ffmpeg (FFMPEG env or PATH).
"""
import argparse
import json
import os
import random
import shutil
import subprocess
import sys
from pathlib import Path

BEFORE, AFTER = 4.0, 3.0      # seconds kept before and after a moment
RANDOM_LENGTH = 6.0


def ffmpeg():
    exe = os.environ.get("FFMPEG") or os.environ.get("TRAILER_FFMPEG") or shutil.which("ffmpeg")
    if not exe:
        sys.exit("ffmpeg not found (set FFMPEG or put it on PATH)")
    return exe


def duration(film):
    probe = shutil.which("ffprobe") or str(Path(ffmpeg()).with_name("ffprobe" + Path(ffmpeg()).suffix))
    try:
        out = subprocess.run([probe, "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", str(film)],
                             capture_output=True, text=True, check=True).stdout.strip()
        return float(out)
    except (OSError, subprocess.CalledProcessError, ValueError):
        return None


def spans(moments, length, min_weight):
    """Windows around the moments, overlapping ones joined; each keeps the kinds in it."""
    out = []
    for m in sorted(moments, key=lambda m: m["t"]):
        if m.get("weight", 0) < min_weight:
            continue
        start, end = max(0.0, m["t"] - BEFORE), m["t"] + AFTER
        if length:
            end = min(end, length)
        if out and start <= out[-1][1]:
            out[-1][1] = max(out[-1][1], end)
            out[-1][2].add(m["kind"])
        else:
            out.append([start, end, {m["kind"]}])
    return out


def random_spans(length, taken, count, rng):
    out = []
    if not length or length < RANDOM_LENGTH * 2:
        return out
    for _ in range(count * 20):
        if len(out) >= count:
            break
        start = rng.uniform(0, length - RANDOM_LENGTH)
        end = start + RANDOM_LENGTH
        if any(start < b and end > a for a, b, *_ in taken + out):
            continue
        out.append([start, end, {"random"}])
    return out


def cut(film, start, end, target):
    subprocess.run([ffmpeg(), "-y", "-loglevel", "error", "-ss", f"{start:.2f}", "-i", str(film), "-t", f"{end - start:.2f}",
                    "-c:v", "libx264", "-preset", "fast", "-crf", "18", "-pix_fmt", "yuv420p", "-an", str(target)], check=True)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("paths", nargs="*")
    parser.add_argument("--random", type=int, default=3, help="random clips per film")
    parser.add_argument("--min-weight", type=float, default=1.5)
    parser.add_argument("--out")
    parser.add_argument("--seed", type=int)
    args = parser.parse_args()
    rng = random.Random(args.seed)

    paths = [Path(p) for p in args.paths] or [Path.home() / "Videos" / "CarParty"]
    films = []
    for p in paths:
        films += sorted(p.glob("*.mp4")) if p.is_dir() else [p]
    if not films:
        sys.exit("no films found")

    made = 0
    for film in films:
        notes = film.with_suffix(".json")
        moments = json.loads(notes.read_text(encoding="utf-8")).get("moments", []) if notes.exists() else []
        length = duration(film)
        out = Path(args.out) if args.out else film.parent / "clips"
        out.mkdir(parents=True, exist_ok=True)
        windows = spans(moments, length, args.min_weight)
        windows += random_spans(length, windows, args.random, rng)
        for i, (start, end, kinds) in enumerate(sorted(windows, key=lambda w: w[0])):
            name = f"{film.stem}_{i:02}_{'-'.join(sorted(kinds))}.mp4"
            cut(film, start, end, out / name)
            print(f"{name}: {start:.1f}-{end:.1f}s")
            made += 1
    print(f"{made} clips")


if __name__ == "__main__":
    main()
