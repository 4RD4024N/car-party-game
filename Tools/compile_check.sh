#!/usr/bin/env bash
# Compiles the game's C# without Unity, using the .rsp args Unity last wrote in Library/Bee. Exit 1 on errors.
# Usage: Tools/compile_check.sh            (from the project root)
set -u
cd "$(dirname "$0")/.."
CSC=/d/UnityEditors/6000.6.7f1/Editor/Data/DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll
DOTNET=/d/UnityEditors/6000.6.7f1/Editor/Data/DotNetSdk/dotnet.exe
DAG=$(ls -d Library/Bee/artifacts/*.dag | head -1)
OUT=$(cygpath -m "$(mktemp -d)")
mkdir -p "$OUT"
status=0

build() {
  local name=$1; shift
  local rsp="$OUT/$name.rsp"
  # drop old sources, outputs and analyzers; point Runtime at this run's dll
  grep -v '\.cs"$' "$DAG/$name.rsp" | grep -v '^-out:\|^-refout:\|^-analyzer:\|^/additionalfile:' \
    | sed "s#-r:\"$DAG/CarParty.Runtime.ref.dll\"#-r:\"$OUT/CarParty.Runtime.dll\"#" > "$rsp"
  echo "-out:\"$OUT/$name.dll\"" >> "$rsp"
  for dir in "$@"; do find "$dir" -name '*.cs' | sed 's#.*#"&"#' >> "$rsp"; done
  if ! "$DOTNET" "$CSC" "@$rsp" -nowarn:CS0618,CS0414,CS0162 2>&1 | grep -E 'error CS' ; then :; else status=1; fi
  [ -f "$OUT/$name.dll" ] || status=1
}

build CarParty.Runtime Assets/_Game/Scripts/Runtime
build CarParty.Editor Assets/_Game/Scripts/Editor
build CarParty.Tests.PlayMode Assets/_Game/Tests/PlayMode
rm -rf "$OUT"
if [ $status -eq 0 ]; then echo "COMPILE OK"; else echo "COMPILE FAILED"; fi
exit $status
