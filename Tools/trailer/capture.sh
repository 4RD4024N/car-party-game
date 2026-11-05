#!/usr/bin/env bash
# Films the trailers' footage (Assets/_Game/Tests/PlayMode/TrailerCapture.cs) into Recordings/Trailer/raw.
# Usage: Tools/trailer/capture.sh [segment,segment,...]   (default: every segment)
set -u
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
UNITY="${UNITY:-/d/UnityEditors/6000.6.7f1/Editor/Unity.exe}"
export TRAILER_FFMPEG="${TRAILER_FFMPEG:-$(command -v ffmpeg)}"
export TRAILER_SEGMENTS="${1:-}"
mkdir -p "$ROOT/Recordings/Trailer"
TAG="${TRAILER_SEGMENTS:-all}"; TAG="${TAG//,/-}"
"$UNITY" -batchmode -projectPath "$ROOT" -runTests -testPlatform PlayMode \
  -testFilter CarParty.Tests.TrailerCapture \
  -testResults "$ROOT/Recordings/Trailer/capture-$TAG.xml" -logFile "$ROOT/Recordings/Trailer/capture-$TAG.log"
echo "exit $?"
grep -a "^\[Trailer\]" "$ROOT/Recordings/Trailer/capture-$TAG.log"
