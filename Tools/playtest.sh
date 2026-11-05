#!/usr/bin/env bash
# Plays every mode with bots and saves stills of each round (Assets/_Game/Tests/PlayMode/PlaytestShots.cs) into
# Recordings/Playtest, with the log's errors in errors.txt.
# Usage: Tools/playtest.sh [ModeClass,ModeClass,...]   (default: every mode)
set -u
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
UNITY="${UNITY:-/d/UnityEditors/6000.6.7f1/Editor/Unity.exe}"
export PLAYTEST_MODES="${1:-}"
OUT="${PLAYTEST_OUT:-$ROOT/Recordings/Playtest}"
mkdir -p "$OUT"
"$UNITY" -batchmode -projectPath "$ROOT" -runTests -testPlatform PlayMode \
  -testFilter CarParty.Tests.PlaytestShots \
  -testResults "$OUT/playtest.xml" -logFile "$OUT/playtest.log"
echo "exit $?"
grep -a "^\[Playtest\]" "$OUT/playtest.log"
