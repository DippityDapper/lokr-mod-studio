#!/bin/bash
# Tests the built Linux installer (installer/out/lokr-moddable-installer) on the real Steam game without touching it or
# Steam's settings: the game copied once into a cache, then reflink copies of it in a made-up Steam library beside a
# made-up Steam folder holding a copy of this machine's Steam users' localconfig.vdf (and links to the Steam runtime
# pieces Proton reads), the .NET runtime served from 127.0.0.1 (made from this machine's own, so nothing is downloaded)
# with a list of downloads pinned to it. A process named lokr-test-steam stands for Steam (LOKR_STEAM_PROCESS_NAMES), so
# the installer must wait for it to close before setting Play.
#   install: the copy built by the real builder from the payload (the smoke test and Mod Studio's check passing), Play
#            set in developer mode once "Steam" closed, Mod Studio's shortcut with its own icon, the game's, the record;
#   again:   the build goes on from what changed (nothing), a mod in game/Mods kept;
#   uninstall: Steam's settings, the applications folder, the installer's note and the game copy as they were, only the
#            player's mod left.
# Usage: installer/test-steam.sh   (after build.sh; DISPLAY of a private Xvfb, e.g. LOKR_DISPLAY=:233; the cache is
# ~/.cache/lokr-c3-test, LOKR_TEST_CACHE). Exits 1 on a failure, its logs kept.
set -u
HERE="$(cd "$(dirname "$0")" && pwd)"
TOOLS="$HERE/../tools"
[ -d "$TOOLS" ] || TOOLS="$HERE/../builder"
INSTALLER="$HERE/out/lokr-moddable-installer"
STEAM_REAL="${LOKR_STEAM:-$HOME/.local/share/Steam}"
GAME_REAL="${LOKR_GAME:-$(python3 -c "import importlib.util,sys; s=importlib.util.spec_from_file_location('g', '$TOOLS/lokr-game.py'); m=importlib.util.module_from_spec(s); s.loader.exec_module(m); g=m.SteamGame.find(); print(g.folder if g else '')")}"
CACHE="${LOKR_TEST_CACHE:-$HOME/.cache/lokr-c3-test}"
[ -x "$INSTALLER" ] || { echo "no $INSTALLER: run build.sh first"; exit 1; }
[ -f "$GAME_REAL/legends.exe" ] || { echo "the Steam game wasn't found (LOKR_GAME)"; exit 1; }
mkdir -p "$CACHE"
WORK="$(mktemp -d "$CACHE/steam.XXXXXX")"
failed=0
check() {
	if eval "$2"; then echo "ok   $1"; else echo "FAIL $1"; failed=1; fi
}
server=
fake=
cleanup() {
	[ -n "$server" ] && kill "$server" 2>/dev/null
	[ -n "$fake" ] && kill "$fake" 2>/dev/null
	if [ $failed = 0 ]; then rm -rf "$WORK"; else echo "logs and folders kept in $WORK"; fi
}
trap cleanup EXIT
MASTER="$CACHE/game-master"
if [ ! -f "$MASTER/legends.exe" ] || ! cmp -s "$MASTER/legends_Data/Managed/Ironhide.Legends.dll" "$GAME_REAL/legends_Data/Managed/Ironhide.Legends.dll"; then
	rm -rf "$MASTER" && cp -a "$GAME_REAL" "$MASTER" || { echo "the game couldn't be copied"; exit 1; }
	rm -rf "$MASTER/BepInEx" "$MASTER/winhttp.dll" "$MASTER/doorstop_config.ini" "$MASTER/.doorstop_version" "$MASTER/changelog.txt" "$MASTER/Mods"
fi
SERVE="$CACHE/serve"
RUNTIME="$SERVE/dotnet-runtime-local-linux-x64.tar.gz"
if [ ! -f "$RUNTIME" ]; then
	mkdir -p "$SERVE"
	root="$(dirname "$(readlink -f "$(command -v dotnet)")")"
	version="$(ls "$root/shared/Microsoft.NETCore.App" | sort -V | tail -1)"
	(cd "$root" && tar -czf "$RUNTIME" dotnet host/fxr "shared/Microsoft.NETCore.App/$version") || { echo "no .NET runtime here to serve"; exit 1; }
fi
PORT="$(python3 -c 'import socket; s=socket.socket(); s.bind(("127.0.0.1", 0)); print(s.getsockname()[1])')"
python3 -m http.server --bind 127.0.0.1 --directory "$SERVE" "$PORT" > "$WORK/server.log" 2>&1 &
server=$!
FETCHES="$WORK/fetch.json"
python3 - "$RUNTIME" "http://127.0.0.1:$PORT/$(basename "$RUNTIME")" "$FETCHES" <<'PY'
import hashlib, json, os, sys
path, url, out = sys.argv[1:]
json.dump({"files": [{"about": "the .NET runtime (this machine's, served locally)", "system": "linux", "url": url, "size": os.path.getsize(path),
                      "sha256": hashlib.sha256(open(path, "rb").read()).hexdigest(), "folder": "dotnet", "check": "dotnet"}]}, open(out, "w"))
PY
STEAM="$WORK/steam"
LIB="$WORK/lib"
GAME="$LIB/steamapps/common/Legends of Kingdom Rush"
mkdir -p "$STEAM/steamapps" "$LIB/steamapps/common" "$LIB/steamapps/compatdata/1904860/pfx"
printf '"libraryfolders"\n{\n\t"0"\n\t{\n\t\t"path"\t\t"%s"\n\t}\n\t"1"\n\t{\n\t\t"path"\t\t"%s"\n\t}\n}\n' "$STEAM" "$LIB" > "$STEAM/steamapps/libraryfolders.vdf"
for part in legacycompat ubuntu12_32 ubuntu12_64 linux32 linux64 steamrt32 steamrt64 steamclient.dll steamclient64.dll; do
	[ -e "$STEAM_REAL/$part" ] && ln -s "$STEAM_REAL/$part" "$STEAM/$part"
done
for config in "$STEAM_REAL"/userdata/*/config/localconfig.vdf; do
	user="$(basename "$(dirname "$(dirname "$config")")")"
	[ "$user" = 0 ] && continue
	mkdir -p "$STEAM/userdata/$user/config" && cp "$config" "$STEAM/userdata/$user/config/localconfig.vdf"
done
ls "$STEAM"/userdata/*/config/localconfig.vdf > /dev/null 2>&1 || { echo "no Steam user's localconfig.vdf to copy"; exit 1; }
REAL_LIB="$(dirname "$(dirname "$(dirname "$GAME_REAL")")")"
cp "$REAL_LIB/steamapps/appmanifest_1904860.acf" "$LIB/steamapps/"
cp "$REAL_LIB/steamapps/compatdata/1904860/config_info" "$LIB/steamapps/compatdata/1904860/"
cp "$REAL_LIB/steamapps/compatdata/1904860/pfx/user.reg" "$LIB/steamapps/compatdata/1904860/pfx/"
cp -a --reflink=auto "$MASTER" "$GAME"
export XDG_DATA_HOME="$WORK/share" LOKR_STEAM_PROCESS_NAMES=lokr-test-steam DISPLAY="${LOKR_DISPLAY:-${DISPLAY:-}}"
unset WAYLAND_DISPLAY
mkdir -p "$XDG_DATA_HOME/applications" "$WORK/fake"
cp /bin/sleep "$WORK/fake/lokr-test-steam"
OUT="$WORK/LoKR Moddable"
game_snapshot() {
	(cd "$GAME" && find . -type f -exec sha1sum {} \; | sort; find . -type d | sort)
}
snapshot() {
	game_snapshot
	(cd "$STEAM" && find userdata -type f -exec sha1sum {} \; | sort)
	(cd "$XDG_DATA_HOME" && find . | sort)
	sha1sum "$LIB/steamapps/compatdata/1904860/pfx/user.reg"
}
game_snapshot > "$WORK/game-before.txt"
snapshot > "$WORK/before.txt"
start_steam() {
	"$WORK/fake/lokr-test-steam" 3600 &
	fake=$!
}
close_steam_when_asked() {
	for _ in $(seq 1 1800); do
		grep -q "Steam is running" "$1" 2>/dev/null && break
		kill -0 "$2" 2>/dev/null || break
		sleep 1
	done
	sleep 3
	kill "$fake" 2>/dev/null
	fake=
}
started=$(date +%s)
start_steam
"$INSTALLER" install --yes --steam "$STEAM" --out "$OUT" --fetches "$FETCHES" --steam-wait 1800 > "$WORK/install.log" 2>&1 &
installer=$!
close_steam_when_asked "$WORK/install.log" $installer
wait $installer
code=$?
echo "install: exit $code in $(( $(date +%s) - started )) s"
check "install: exit 0" "[ $code = 0 ]"
check "install: the runtime fetched from the local server and checked" "grep -q 'fetched and checked' '$WORK/install.log' && [ -x '$OUT/installer/tools/dotnet/dotnet' ]"
check "install: the build done, the smoke test and Mod Studio's check passed" "grep -q 'BUILD DONE' '$OUT/installer/install.log' && grep -q 'smoke test: PASS' '$OUT/installer/install.log' && grep -q 'STUDIO_CHECK PASS' '$OUT/installer/install.log'"
check "install: the prebuilt tools on the fetched runtime alone (no SDK)" "grep -q 'the prebuilt tools in' '$OUT/installer/install.log' && grep -q 'prebuilt: ' '$OUT/installer/install.log' && [ ! -e '$OUT/installer/tools/dotnet/sdk' ]"
check "install: it waited for Steam to close" "grep -q 'Steam is running' '$WORK/install.log'"
check "install: Play starts the copy in developer mode" "grep -q \"LaunchOptions.*$OUT/steam-launch.sh.*%command% -dev\" \$(ls '$STEAM'/userdata/*/config/localconfig.vdf | head -1)"
if grep -q "another launch option" "$OUT/installer/install.log"; then
	check "install: the game's own launch option replaced and kept to be put back" "grep -q 'kept to be put back' '$OUT/installer/install.log' && grep -q launchOptionsBefore '$OUT/game-build-state.json'"
fi
check "install: Mod Studio has its own icon" "python3 '$TOOLS/unityless/icons.py' png '$OUT/game/lokr-mod-studio.exe' 256 '$WORK/studio.png' && cmp -s '$WORK/studio.png' '$TOOLS/unityless/studio/lokr-mod-studio.png'"
check "install: Mod Studio's menu entry with its icon" "grep -q 'Icon=$OUT/lokr-mod-studio.png' '$XDG_DATA_HOME/applications/lokr-moddable-studio.desktop'"
check "install: the game's menu entry" "grep -q 'Exec=\"$OUT/play-moddable.sh\"' '$XDG_DATA_HOME/applications/lokr-moddable-game.desktop'"
check "install: the record and the note" "grep -q '^play on dev' '$OUT/lokr-install.txt' && grep -qx '$OUT' '$XDG_DATA_HOME/lokr-modding/installer/workspace.txt'"
check "install: the installer's copy in the workspace" "cmp -s '$INSTALLER' '$OUT/installer/lokr-moddable-installer'"
check "install: the Steam game unchanged" "game_snapshot | diff -q - '$WORK/game-before.txt' > /dev/null"
mkdir -p "$OUT/game/Mods/test-mod" && echo '{"id": "test-mod"}' > "$OUT/game/Mods/test-mod/mod.json"
started=$(date +%s)
"$INSTALLER" install --yes --steam "$STEAM" --out "$OUT" --fetches "$FETCHES" > "$WORK/again.log" 2>&1
code=$?
echo "again: exit $code in $(( $(date +%s) - started )) s"
check "again: exit 0" "[ $code = 0 ]"
check "again: nothing fetched or rebuilt" "grep -q 'already fetched' '$WORK/again.log' && grep -q 'unpacked already' '$WORK/again.log' && tail -60 '$OUT/installer/install.log' | grep -q ' STEPS $'"
check "again: the mod kept" "[ -f '$OUT/game/Mods/test-mod/mod.json' ]"
check "again: Steam not waited for (Play already set)" "! grep -q 'Steam is running' '$WORK/again.log'"
start_steam
"$INSTALLER" uninstall --yes --steam "$STEAM" --out "$OUT" --fetches "$FETCHES" --steam-wait 600 > "$WORK/uninstall.log" 2>&1 &
installer=$!
close_steam_when_asked "$WORK/uninstall.log" $installer
wait $installer
code=$?
check "uninstall: exit 0" "[ $code = 0 ]"
check "uninstall: it waited for Steam to close" "grep -q 'Steam is running' '$WORK/uninstall.log'"
check "uninstall: only the player's mod left" "[ \"\$(cd '$OUT' && find . | sort | tr '\n' ' ')\" = '. ./game ./game/Mods ./game/Mods/test-mod ./game/Mods/test-mod/mod.json ' ]"
rm -rf "$OUT"
snapshot > "$WORK/after.txt"
check "uninstall: the game, Steam's settings, the applications folder and the note as they were" "diff '$WORK/before.txt' '$WORK/after.txt' > '$WORK/diff.txt'"
[ -s "$WORK/diff.txt" ] && head -20 "$WORK/diff.txt"
[ $failed = 0 ] && echo "INSTALLER STEAM TEST: all passed" || echo "INSTALLER STEAM TEST: failed"
exit $failed
