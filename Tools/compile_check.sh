#!/usr/bin/env bash
# Compile the game's C# without opening Unity (Unity can run only once per project at a time; this can run any number
# of times at once). Uses the compiler arguments Unity last wrote (Library/Bee/.../*.rsp) with today's source files:
# Runtime, then Editor and the PlayMode tests against the fresh Runtime. Prints the errors; exit 1 if there are any.
# Usage: Tools/compile_check.sh            (from the project root)
set -u
cd "$(dirname "$0")/.."
if [ "$(uname)" = "Darwin" ]; then
  SDK=/Applications/Unity/Hub/Editor/6000.6.7f1/Unity.app/Contents/Resources/Scripting/DotNetSdk
  CSC=$SDK/sdk/8.0.318/Roslyn/bincore/csc.dll
  DOTNET=$SDK/dotnet
  winpath() { echo "$1"; }
else
  CSC=/d/UnityEditors/6000.6.7f1/Editor/Data/DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll
  DOTNET=/d/UnityEditors/6000.6.7f1/Editor/Data/DotNetSdk/dotnet.exe
  winpath() { cygpath -m "$1"; }
fi
DAG=$(ls -d Library/Bee/artifacts/*.dag | head -1)
OUT=$(winpath "$(mktemp -d)")
mkdir -p "$OUT"
status=0

build() { # name, source folder(s)...
  local name=$1; shift
  local rsp="$OUT/$name.rsp"
  # The arguments without the old sources, outputs, analyzers and additional files; Runtime from this run.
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
