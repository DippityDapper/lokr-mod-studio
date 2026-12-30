#!/usr/bin/env bash
# Plays the native Linux build (builds/linux, from tools/build-linux.sh) in a 1600x900 window.
# Saves and settings: ~/.config/unity3d/IronhideGameStudio/Legends Linux (separate from the Editor's).
# Usage: tools/play-linux.sh [--log-buttons] [extra Unity player arguments]
#   --log-buttons: log each gamepad button press (LOKR_GAMEPAD_LOG=1).
# The log goes to test-output/linux-play.log.
set -u
ROOT=$(cd "$(dirname "$0")/.." && pwd)
if [ "${1:-}" = "--log-buttons" ]; then
  export LOKR_GAMEPAD_LOG=1
  shift
fi
mkdir -p "$ROOT/test-output"
exec "$ROOT/builds/linux/legends.x86_64" -screen-fullscreen 0 -screen-width 1600 -screen-height 900 -logFile "$ROOT/test-output/linux-play.log" "$@"
