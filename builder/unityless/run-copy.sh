#!/bin/bash
# Runs a COPY of the Steam game headless and silent through Proton:
# a throwaway copy of the game's Proton prefix, its own Xvfb, no sound, Unity's log written to LOG.
# Stops the game after SECONDS (or when the log shows the main menu / an exception storm) and kills only its own processes.
# Usage: tools/unityless/run-copy.sh GAME_COPY LOG [SECONDS] [-- extra game args]   (default args: -batchmode -nographics)
# LOKR_RUN_PREFIX=DIR runs in that prefix as it is (not copied, not removed: save-check.sh's throwaway copy);
# LOKR_DISPLAY=:N uses that (virtual) display instead of starting an Xvfb; LOKR_EXE=NAME runs that program of the copy
# instead of legends.exe (lokr-mod-studio.exe: Mod Studio under its own name).
set -u
GAME="$(cd "$1" && pwd)"; LOG="$2"; SECONDS_MAX="${3:-120}"; shift 3 2>/dev/null || shift $#
[ "${1:-}" = "--" ] && shift
ARGS=("$@"); [ ${#ARGS[@]} -eq 0 ] && ARGS=(-batchmode -nographics)
case "$GAME" in */steamapps/common/*) echo "refusing to run a Steam library folder: use a copy"; exit 1;; esac
STEAM="$HOME/.local/share/Steam"
PROTON="${LOKR_PROTON:-$STEAM/steamapps/common/Proton - Experimental}"
GAME_PREFIX="${LOKR_PREFIX:-}"
if [ -z "$GAME_PREFIX" ]; then
	for library in "$STEAM/steamapps" $(grep -o '"path"[[:space:]]*"[^"]*"' "$STEAM/steamapps/libraryfolders.vdf" 2>/dev/null | sed 's/.*"\([^"]*\)"$/\1\/steamapps/'); do
		[ -d "$library/compatdata/1904860" ] && { GAME_PREFIX="$library/compatdata/1904860"; break; }
	done
fi
if [ -n "${LOKR_RUN_PREFIX:-}" ]; then
	PREFIX="$LOKR_RUN_PREFIX"
else
	[ -n "$GAME_PREFIX" ] || { echo "the game's Proton prefix (compatdata/1904860) wasn't found; set LOKR_PREFIX"; exit 1; }
	mkdir -p "${XDG_CACHE_HOME:-$HOME/.cache}/lokr-unityless"
	PREFIX="$(mktemp -d "${XDG_CACHE_HOME:-$HOME/.cache}/lokr-unityless/prefix.XXXXXX")" || { echo "no folder for the prefix copy"; exit 1; }
	[ -d "$PREFIX" ] || { echo "no throwaway prefix folder"; exit 1; }
	cp -a --reflink=auto "$GAME_PREFIX/." "$PREFIX/" || { echo "the prefix couldn't be copied"; exit 1; }
fi
xvfb=
if [ -n "${LOKR_DISPLAY:-}" ]; then
	RUN_DISPLAY="$LOKR_DISPLAY"
else
	DISPLAY_NUM="${LOKR_DISPLAY_NUM:-137}"
	[ -e "/tmp/.X11-unix/X$DISPLAY_NUM" ] && { echo "display :$DISPLAY_NUM is taken; set LOKR_DISPLAY_NUM"; exit 1; }
	Xvfb ":$DISPLAY_NUM" -screen 0 1600x900x24 -nolisten tcp >/dev/null 2>&1 &
	xvfb=$!
	RUN_DISPLAY=":$DISPLAY_NUM"
	sleep 1
fi
rm -f "$LOG"
WINLOG="Z:$(echo "$LOG" | tr / '\\')"
(
	unset SteamAppId SteamGameId SteamOverlayGameId
	export STEAM_COMPAT_CLIENT_INSTALL_PATH="$STEAM" STEAM_COMPAT_DATA_PATH="$PREFIX"
	export DISPLAY="$RUN_DISPLAY" PROTON_USE_WINED3D=1 PULSE_SERVER=unix:/nonexistent
	export WINEDLLOVERRIDES="winealsa.drv=d;wineoss.drv=d;winepulse.drv=d"
	unset WAYLAND_DISPLAY
	cd "$GAME" && exec setsid "$PROTON/proton" run "$GAME/${LOKR_EXE:-legends.exe}" -logFile "$WINLOG" "${ARGS[@]}"
) > "$LOG.proton" 2>&1 &
runner=$!
start=$(date +%s)
while [ $(( $(date +%s) - start )) -lt "$SECONDS_MAX" ]; do
	sleep 3
	kill -0 "$runner" 2>/dev/null || break
	[ -f "$LOG" ] && grep -q "UNITYLESS-STOP\|^SMOKETEST PASS\|^SMOKETEST FAIL\|^STUDIO_CHECK \|^STUDIO_CAPTURE_DONE" "$LOG" && { sleep 5; break; }
done
pgid="$(ps -o pgid= -p "$runner" 2>/dev/null | tr -d ' ')"
[ -n "$pgid" ] && kill -- -"$pgid" 2>/dev/null
WINEPREFIX="$PREFIX/pfx" "$PROTON/files/bin/wineserver" -k 2>/dev/null
sleep 2
[ -n "$xvfb" ] && { kill "$xvfb" 2>/dev/null; wait "$xvfb" 2>/dev/null; }
[ -z "${LOKR_RUN_PREFIX:-}" ] && rm -rf "$PREFIX"
echo "ran $(( $(date +%s) - start ))s; log: $LOG ($(wc -l < "$LOG" 2>/dev/null || echo 0) lines)"
