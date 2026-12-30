#!/usr/bin/env bash
# Builds the moddable game when its committed code changed since the last build (bundles, then the player, into
# builds/linux), then plays it in developer mode, so Mod Studio's link can connect. Made for a desktop shortcut.
# With uncommitted changes in ExportedProject (another session at work) or a failed build, the last build is played.
# LAUNCH_DRY=1 only says what it would do.
set -u
ROOT=$(cd "$(dirname "$0")/.." && pwd)
PLAYER="$ROOT/builds/linux/legends.x86_64"
STAMP="$ROOT/builds/linux/.built-from"
head=$(git -C "$ROOT" rev-parse HEAD)
built=$(cat "$STAMP" 2>/dev/null)
wait_key() { echo; read -r -p "Press Enter to close. " _; }
if pgrep -f "$PLAYER" >/dev/null; then
  echo "The moddable game is already running."
  wait_key
  exit 0
fi
build=no
if [ "$built" != "$head" ]; then
  if [ -n "$(git -C "$ROOT" status --porcelain -- ExportedProject)" ]; then
    echo "The project has uncommitted changes (another session may be working on it), so the last build is played."
  else
    build=yes
  fi
fi
if [ -n "${LAUNCH_DRY:-}" ]; then
  echo "dry run: head=$head built=${built:-none} build=$build player=$([ -x "$PLAYER" ] && echo present || echo missing)"
  exit 0
fi
if [ "$build" = yes ]; then
  echo "Building the moddable game from ${head:0:9} (bundles, then the player; this takes a few minutes)..."
  if (cd "$ROOT" && nice -n 10 tools/build-linux.sh bundles && nice -n 10 tools/build-linux.sh player); then
    echo "$head" > "$STAMP"
  else
    echo "The build failed (logs: test-output/linux-bundles.log, test-output/linux-player.log), so the last build is played."
  fi
fi
if [ ! -x "$PLAYER" ]; then
  echo "There is no build of the game in builds/linux yet."
  wait_key
  exit 1
fi
echo "Starting the moddable game in developer mode (log: test-output/linux-play.log)."
"$ROOT/tools/play-linux.sh" -dev
code=$?
[ $code -ne 0 ] && { echo "The game stopped with code $code."; wait_key; }
exit $code
