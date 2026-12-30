#!/usr/bin/env bash
# Proves a change with its stages side by side: each Unity run plays in its own copy-on-write copy of the
# project (Unity opens a project in one Editor at a time), laid out as the workspace is and writing into this test-output,
# so a proof takes as long as its longest lane and the project itself is only read (but for new files, below). Each lane's copy holds only the tests it
# runs, and every run is unfiltered, so [Explicit] tests stay out as in a whole run (Unity runs them when a filter names
# their class or assembly). Each test lane's copy has a product name of its own (Legends-<lane>), so Unity gives it its own
# save, temporary cache and prefs folders (two lanes on one throwaway save slot overwrote each other's save, w47); the
# player's copy keeps the game's. Lanes: the game's EditMode tests in two halves (game, game2: tools/split-tests.py, balanced by
# the times in tools/test-times.txt); Play mode without the encounter scene twins (EncounterEquivalenceTests left out of the
# copy); the player built in a copy, then both smoke runs at once on two copies of it (the build copied back to builds/linux),
# then, for fast and full, the Windows player built there and smoke-tested through Proton; and for full,
# EncounterEquivalenceTests in a lane of its own. New files without a .meta (in the project's Assets) are first imported in
# the project itself, so the lanes share one .meta each instead of making their own. Every Unity run takes a slot shared with
# the build lanes, at low priority (tools/unity-slot.sh; UNITY=the Editor itself runs it directly).
# Usage: tools/proof.sh game|fast|full NAME   (game: an everyday game change, the game's lanes; fast: those and the Windows
# player, for a release; full: fast and the scene twins; LANES=dir puts the copies elsewhere; SEQUENTIAL=1 runs the lanes one
# after another; KEEP_LANES=1 keeps the copies afterwards)
# Prints one line per stage (TOOLS-PY: the Python tools' tests, unittest's count and verdict only, not what the tested tools
# print, META when new files were imported, EDIT, PLAY, PLAYER, SMOKE, SMOKE-MODS, WINDOWS, WINDOWS SMOKE, WINDOWS
# SMOKE-MODS), each lane's time and DONE; results in test-output/NAME-*.
set -u
cd "$(dirname "$0")/.."
ROOT=$PWD
WORKSPACE=$(dirname "$ROOT")
OUT="$ROOT/test-output"
LANES="${LANES:-$HOME/.cache/lokr-proof-lanes}"
export UNITY="${UNITY:-$ROOT/tools/unity-slot.sh}"
mode="${1:?game, fast or full}"
case "$mode" in game|fast|full) ;; *) echo "game, fast or full, not $mode"; exit 64 ;; esac; name="${2:?a name for the results}"
mkdir -p "$OUT" "$LANES"
started=$(date +%s)

open_in_unity() {
  pgrep -af "Unity" | grep -v -- "-batchmode" | grep -qi -- "-projectpath $1"
}

copy() {
  local lane="$LANES/$1"
  rm -rf "$lane"
  mkdir -p "$lane/reconstructed-project"
  local parts=() part
  for part in ExportedProject tools docs scripts-baseline AuxiliaryFiles own-bundle; do
    [ -e "$part" ] && parts+=("$part")
  done
  cp -a --reflink=auto "${parts[@]}" "$lane/reconstructed-project/"
  rm -rf "$lane/reconstructed-project/ExportedProject/Temp" "$lane/reconstructed-project/ExportedProject/Library/ScriptAssemblies"
  ln -s "$OUT" "$lane/reconstructed-project/test-output"
}

project() {
  echo "$LANES/$1/reconstructed-project/ExportedProject"
}

shape() {
  local tests; tests="$(project "$1")/Assets/Tests"
  [ "$1" = player ] || sed -i "s/^  productName: .*/  productName: Legends-$1/" "$(project "$1")/ProjectSettings/ProjectSettings.asset"
  case "$1" in
    game|game2)
      local out; out=$(tools/split-tests.py "$([ "$1" = game ] && echo 1 || echo 2)") || { echo "SPLIT failed: $out"; exit 1; }
      for f in $out; do rm -f "$tests/EditMode/$f" "$tests/EditMode/$f.meta"; done ;;
    play) rm -f "$tests/PlayMode/EncounterEquivalenceTests.cs" "$tests/PlayMode/EncounterEquivalenceTests.cs.meta" ;;
  esac
}

lane() {
  local lane=$1; shift
  if [ "${SEQUENTIAL:-}" = 1 ]; then
    run_lane "$lane" "$@"
  else
    run_lane "$lane" "$@" &
  fi
}

run_lane() {
  local lane=$1; shift
  local s; s=$(date +%s)
  "$@"
  echo "$lane $(( $(date +%s) - s ))s" > "$OUT/$name-$lane.time"
}

edit_lane() {
  PROJECT="$(project "$1")" tools/run-tests.sh editmode ALL "$name-edit-$1" > "$OUT/$name-edit-$1.out" 2>&1
}

play_lane() {
  PROJECT="$(project "$1")" tools/run-tests.sh playmode "$2" "$name-$1" > "$OUT/$name-$1.out" 2>&1
}

player_lane() {
  local copy="$LANES/player/reconstructed-project"
  if [ -d builds/linux ]; then
    mkdir -p "$copy/builds" && cp -a --reflink=auto builds/linux "$copy/builds/"
  fi
  echo "PLAYER $("$copy/tools/build-linux.sh" player 2>&1 | grep 'PLAYER_BUILD\|rror' | head -1)" > "$OUT/$name-player.out"
  rm -rf "$copy/builds/linux-mods" && cp -a --reflink=auto "$copy/builds/linux" "$copy/builds/linux-mods"
  SMOKE_LOG=linux-smoke "$copy/tools/build-linux.sh" smoke > "$OUT/$name-smoke.out" 2>&1 &
  SMOKE_LOG=linux-smoke-mods "$copy/tools/build-linux.sh" smoke-mods --out "$copy/builds/linux-mods" > "$OUT/$name-smoke-mods.out" 2>&1 &
  wait
  { echo "SMOKE $(grep 'SMOKETEST PASS\|SMOKETEST FAIL' "$OUT/$name-smoke.out" | cut -c1-150)"
    echo "SMOKE-MODS $(grep -h 'SMOKETEST PASS\|SMOKETEST FAIL' "$OUT/linux-smoke-mods.log" | cut -c1-150)"; } >> "$OUT/$name-player.out"
  if [ -x "$copy/builds/linux/legends.x86_64" ]; then
    rm -rf builds/linux && mkdir -p builds && cp -a --reflink=auto "$copy/builds/linux" builds/
  fi
  [ "$mode" = game ] || windows_player "$copy" >> "$OUT/$name-player.out"
}

# The Windows player built in the player's copy (its bundles, the player) and smoke-tested through Proton, plain and
# with the fixture mods, on a display of its own (Xvfb :98) unless LOKR_DISPLAY names one; left out without Proton or Xvfb.
windows_player() {
  local copy=$1 display=${LOKR_DISPLAY:-} xvfb=""
  [ -x "${LOKR_PROTON:-$HOME/.local/share/Steam/steamapps/common/Proton - Experimental}/proton" ] || { echo "WINDOWS left out: no Proton"; return; }
  if [ -z "$display" ]; then
    command -v Xvfb > /dev/null || { echo "WINDOWS left out: no Xvfb"; return; }
    display=:98
    Xvfb "$display" -screen 0 1280x720x24 -nolisten tcp > /dev/null 2>&1 &
    xvfb=$!
  fi
  LOKR_DISPLAY=$display "$copy/tools/build-windows.sh" all > "$OUT/$name-windows.out" 2>&1
  LOKR_DISPLAY=$display "$copy/tools/build-windows.sh" smoke-mods > "$OUT/$name-windows-mods.out" 2>&1
  [ -n "$xvfb" ] && kill "$xvfb"
  echo "WINDOWS $(grep 'PLAYER_BUILD\|PLAYER_BUILD_FAILED' "$OUT/$name-windows.out" | head -1 | sed 's/^ *//' | cut -c1-120)"
  echo "WINDOWS SMOKE $(grep 'SMOKETEST PASS\|SMOKETEST FAIL' "$OUT/$name-windows.out" | cut -c1-150)"
  echo "WINDOWS SMOKE-MODS $(grep 'SMOKETEST PASS\|SMOKETEST FAIL' "$OUT/$name-windows-mods.out" | cut -c1-150)"
}

unmetered() {
  python3 - "$ROOT/ExportedProject/Assets" <<'PY'
import os, sys
for top in sys.argv[1:]:
    for where, folders, files in os.walk(top):
        folders[:] = [f for f in folders if not f.startswith(".") and not f.endswith("~")]
        for name in folders + [f for f in files if not f.endswith(".meta")]:
            if not name.startswith(".") and not name.endswith("~") and not os.path.exists(os.path.join(where, name + ".meta")):
                print(os.path.join(where, name))
PY
}

if open_in_unity "$ROOT/ExportedProject"; then
  echo "The reconstruction is open in Unity: close it first (the proof copies its Library, which an open Editor changes)."; exit 1
fi
echo "TOOLS-PY $(python3 -m unittest discover -s tools/tests 2>&1 > /dev/null | grep -E '^(Ran |OK|FAILED)' | paste -sd' ')"
new=$(unmetered | wc -l)
if [ "$new" -gt 0 ]; then
  echo "META $new new file(s) without a .meta: importing them in the project first, so every lane has the same ones"
  DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 "${UNITY:-$HOME/Unity/Hub/Editor/2020.3.18f1/Editor/Unity}" -batchmode -quit -projectPath "$ROOT/ExportedProject" -logFile "$OUT/$name-import.log" > /dev/null 2>&1
  left=$(unmetered)
  [ -z "$left" ] || { echo "META still without a .meta (see test-output/$name-import.log):"; echo "$left" | head -5; exit 1; }
fi
rm -f "$OUT/$name"-*.time
lanes="game game2 play player"
[ "$mode" = full ] && lanes="$lanes scenes"
for l in $lanes; do copy "$l"; shape "$l"; done
lane game edit_lane game
lane game2 edit_lane game2
lane play play_lane play ALL
[ "$mode" = full ] && lane scenes play_lane scenes "^EncounterEquivalenceTests\\."
lane player player_lane
wait

python3 - "$OUT" "$name" "$mode" <<'PY'
import os, re, sys
out, name, mode = sys.argv[1:]
def results(*runs):
    totals, failed, missing = {}, [], []
    for run in runs:
        path = os.path.join(out, name + "-" + run + ".xml")
        if not os.path.exists(path):
            missing.append(run)
            continue
        s = open(path).read()
        head = re.search(r'<test-run [^>]*', s).group(0)
        for key in ("total", "passed", "failed", "inconclusive", "skipped"):
            totals[key] = totals.get(key, 0) + int(re.search(key + r'="(\d+)"', head).group(1))
        failed += re.findall(r'<test-case [^>]*fullname="([^"]+)"[^>]*result="Failed"', s)
    line = " ".join('%s="%d"' % kv for kv in totals.items())
    if missing:
        line += "  NO RESULTS from " + ", ".join(missing) + " (see test-output/%s-<lane>.out)" % name
    return line, failed
edit, edit_failed = results("edit-game", "edit-game2")
print("EDIT " + edit)
for f in edit_failed[:10]:
    print("  failed: " + f.replace("&quot;", ""))
play, play_failed = results(*(["play", "scenes"] if mode == "full" else ["play"]))
print("PLAY (%s) %s" % (mode, play))
for f in play_failed[:10]:
    print("  failed: " + f.replace("&quot;", "")[:120])
PY
cat "$OUT/$name-player.out"
echo "TIME $(cat "$OUT/$name"-*.time | paste -sd' '), wall $(( $(date +%s) - started ))s"
[ "${KEEP_LANES:-}" = 1 ] || for l in $lanes; do rm -rf "${LANES:?}/$l"; done
echo DONE
