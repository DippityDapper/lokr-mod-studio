#!/bin/bash
# Proves a moddable copy keeps its own saves: makes a throwaway copy of the game's real Proton prefix (holding the real
# saves), hashes the real game's save folder (AppData/LocalLow/IronhideGameStudio/Legends), its registry settings
# (Software\IronhideGameStudio\Legends in user.reg) and Steam's cloud folders for the game (userdata/*/1904860, only
# read), runs the copy in that prefix (run-copy.sh), and hashes them again: PASS when nothing of the real game's
# changed and the copy's own folder (Legends Moddable) was written. The real prefix and Steam's folders are only read;
# the copy's Mods folder is set aside meanwhile (the smoke test plays the base game).
# Usage: tools/unityless/save-check.sh GAME_COPY LOG [SECONDS] [-- game args]   (default args: -batchmode -nographics -smoketest)
set -u
HERE="$(cd "$(dirname "$0")" && pwd)"
COPY="$1"; LOG="$2"; SECONDS_MAX="${3:-600}"; shift 3 2>/dev/null || shift $#
[ "${1:-}" = "--" ] && shift
ARGS=("$@"); [ ${#ARGS[@]} -eq 0 ] && ARGS=(-batchmode -nographics -smoketest)
STEAM="$HOME/.local/share/Steam"
GAME_PREFIX="${LOKR_PREFIX:-}"
if [ -z "$GAME_PREFIX" ]; then
	for library in "$STEAM/steamapps" $(grep -o '"path"[[:space:]]*"[^"]*"' "$STEAM/steamapps/libraryfolders.vdf" 2>/dev/null | sed 's/.*"\([^"]*\)"$/\1\/steamapps/'); do
		[ -d "$library/compatdata/1904860" ] && { GAME_PREFIX="$library/compatdata/1904860"; break; }
	done
fi
[ -d "$GAME_PREFIX/pfx" ] || { echo "the game's Proton prefix wasn't found; set LOKR_PREFIX"; exit 1; }
PRODUCT="$(sed -n 2p "$COPY/legends_Data/app.info")"
[ "$PRODUCT" != "Legends" ] || { echo "the copy is still named Legends: run the builder's identity step first"; exit 1; }
WORK="$(mktemp -d "${XDG_CACHE_HOME:-$HOME/.cache}/lokr-unityless/save-check.XXXXXX")"
echo "copying the game's prefix into $WORK (throwaway)"
cp -a --reflink=auto "$GAME_PREFIX/." "$WORK/" || { echo "the prefix couldn't be copied"; rm -rf "$WORK"; exit 1; }
USERS="$WORK/pfx/drive_c/users/steamuser"
LOCALLOW="$USERS/AppData/LocalLow/IronhideGameStudio"
state() {
	(cd "$LOCALLOW/Legends" 2>/dev/null && find . -type f -print0 | sort -z | xargs -0 -r sha256sum)
	awk 'BEGIN{p=0} /^\[Software\\\\IronhideGameStudio\\\\Legends\]/{p=1; print; next} /^\[/{p=0} p' "$WORK/pfx/user.reg"
	for d in "$STEAM"/userdata/*/1904860; do [ -d "$d" ] && (cd "$d" && find . -type f -print0 | sort -z | xargs -0 -r sha256sum | sed "s|^|$(basename "$(dirname "$d")") |"); done
}
state > "$WORK/before.txt"
echo "real game's state: $(grep -c . "$WORK/before.txt") lines ($(ls "$LOCALLOW/Legends" 2>/dev/null | wc -l) files in LocalLow/IronhideGameStudio/Legends)"
[ -d "$COPY/Mods" ] && mv "$COPY/Mods" "$WORK/Mods.aside"
LOKR_RUN_PREFIX="$WORK" "$HERE/run-copy.sh" "$COPY" "$LOG" "$SECONDS_MAX" -- "${ARGS[@]}"
[ -d "$WORK/Mods.aside" ] && mv "$WORK/Mods.aside" "$COPY/Mods"
state > "$WORK/after.txt"
own="$LOCALLOW/$PRODUCT"
echo "the copy's own folder ($PRODUCT): $(ls "$own" 2>/dev/null | tr '\n' ' ')"
echo "the copy's registry key: $(grep -c "^\[Software\\\\\\\\IronhideGameStudio\\\\\\\\$PRODUCT\]" "$WORK/pfx/user.reg") section(s)"
grep "^SMOKETEST PASS\|^SMOKETEST FAIL" "$LOG" | cut -c1-200
if cmp -s "$WORK/before.txt" "$WORK/after.txt" && [ -d "$own" ]; then
	echo "SAVE-CHECK PASS: the real game's saves, settings and Steam cloud files are unchanged; the copy wrote its own ($PRODUCT)"
	code=0
else
	echo "SAVE-CHECK FAIL:"; diff "$WORK/before.txt" "$WORK/after.txt" | head -20; [ -d "$own" ] || echo "  the copy's own folder wasn't written"
	code=1
fi
rm -rf "$WORK"
exit $code
