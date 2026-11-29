#!/usr/bin/env bash
# Copy the built plugin and music into the game's BepInEx/plugins folder.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
GAME_DIR="${GAME_DIR:-$HOME/.local/share/Steam/steamapps/common/CRACK}"
DLL="$ROOT/src/CrackRave/bin/Release/CrackRave.dll"

if [[ ! -f "$DLL" ]]; then
  echo "Plugin DLL not found at $DLL. Run ./build.sh first." >&2
  exit 1
fi

DEST="$GAME_DIR/BepInEx/plugins/CrackRave"
mkdir -p "$DEST/audio"
cp -f "$DLL" "$DEST/"
cp -f "$ROOT/audio/"*.ogg "$DEST/audio/"
cp -f "$ROOT/audio/tracks.json" "$DEST/audio/"
echo "Installed: $DEST/CrackRave.dll"
echo "Audio:     $DEST/audio/"
