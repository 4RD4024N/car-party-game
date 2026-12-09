#!/usr/bin/env bash
# Builds the startup plugin that brings Steam's overlay into games not launched by Steam (see the .c file).
set -e
cd "$(dirname "$0")/../.."
gcc -O2 -shared -s -static-libgcc -o Assets/_Game/Plugins/Windows/x86_64/SteamEarlyOverlay.dll \
    Tools/SteamEarlyOverlay/steam_early_overlay.c -ladvapi32
echo built
