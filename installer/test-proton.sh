#!/bin/bash
# Tests the Windows installer (installer/out/lokr-moddable-installer.exe) through Proton, in a throwaway prefix, where
# Wine's Mono stands for the .NET Framework: what runs without downloading anything real.
#   status:  the game found through a made-up Steam folder on Windows paths (Z:), its library holding a reflink copy of
#            the real game;
#   install: a downloads list pinned to files served from 127.0.0.1: a made-up Python (a little Windows program printing
#            builder-like lines) and a made-up .NET runtime, both fetched, checked and unpacked by the Windows code; the
#            payload unpacked; that "Python" run with the builder's arguments, its steps read and its stop reported;
#   window:  the installer without a command on a private display: its first page captured, Install clicked,
#            the same work run from the window to its end page, captured (window-setup.png, window-end.png in the cache).
# Usage: installer/test-proton.sh   (after build.sh; LOKR_DISPLAY of a private Xvfb, e.g. :233). Exits 1 on a failure.
set -u
HERE="$(cd "$(dirname "$0")" && pwd)"
EXE="$HERE/out/lokr-moddable-installer.exe"
STEAM_REAL="${LOKR_STEAM:-$HOME/.local/share/Steam}"
PROTON="${LOKR_PROTON:-$STEAM_REAL/steamapps/common/Proton - Experimental}"
CACHE="${LOKR_TEST_CACHE:-$HOME/.cache/lokr-c3-test}"
DISPLAY_TO_USE="${LOKR_DISPLAY:?set LOKR_DISPLAY to a private Xvfb display}"
[ -f "$EXE" ] || { echo "no $EXE: run build.sh first"; exit 1; }
[ -f "$CACHE/game-master/legends.exe" ] || { echo "no game copy in $CACHE/game-master: run test-steam.sh first"; exit 1; }
WORK="$(mktemp -d "$CACHE/proton.XXXXXX")"
failed=0
server=
check() {
	if eval "$2"; then echo "ok   $1"; else echo "FAIL $1"; failed=1; fi
}
winpath() {
	echo "Z:$1" | tr / '\\'
}
cleanup() {
	[ -n "$server" ] && kill "$server" 2>/dev/null
	WINEPREFIX="$WORK/prefix/pfx" "$PROTON/files/bin/wineserver" -k 2>/dev/null
	sleep 1
	if [ $failed = 0 ]; then rm -rf "$WORK"; else echo "logs kept in $WORK"; fi
}
trap cleanup EXIT
mkdir -p "$WORK/fake" "$WORK/serve" "$WORK/prefix"
cat > "$WORK/fake/fake.csproj" <<'XML'
<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net472</TargetFramework><AssemblyName>python</AssemblyName></PropertyGroup></Project>
XML
cat > "$WORK/fake/Program.cs" <<'CS'
static class Program
{
	static int Main(string[] args)
	{
		System.Console.WriteLine("fake python: " + string.Join(" | ", args));
		System.Console.WriteLine("STEPS check place compile");
		System.Console.WriteLine("== check");
		System.Console.WriteLine("== place");
		System.Console.WriteLine("BUILD STOPPED at place: a made-up Python");
		return 1;
	}
}
CS
dotnet build "$WORK/fake/fake.csproj" -c Release --nologo -v q -o "$WORK/fake/out" > "$WORK/fake.log" 2>&1 || { cat "$WORK/fake.log"; exit 1; }
(cd "$WORK/fake/out" && zip -q "$WORK/serve/python-embed.zip" python.exe && cp python.exe dotnet.exe && zip -q "$WORK/serve/dotnet-runtime.zip" dotnet.exe)
PORT="$(python3 -c 'import socket; s=socket.socket(); s.bind(("127.0.0.1", 0)); print(s.getsockname()[1])')"
python3 -m http.server --bind 127.0.0.1 --directory "$WORK/serve" "$PORT" > "$WORK/server.log" 2>&1 &
server=$!
python3 - "$WORK/serve" "http://127.0.0.1:$PORT" "$WORK/fetch.json" <<'PY'
import hashlib, json, os, sys
serve, base, out = sys.argv[1:]
def pin(name, folder, check):
    path = os.path.join(serve, name)
    return {"about": "a made-up " + folder, "system": "windows", "url": base + "/" + name, "size": os.path.getsize(path),
            "sha256": hashlib.sha256(open(path, "rb").read()).hexdigest(), "folder": folder, "check": check}
json.dump({"files": [pin("python-embed.zip", "python", "python.exe"), pin("dotnet-runtime.zip", "dotnet", "dotnet.exe")]}, open(out, "w"))
PY
STEAM="$WORK/steam"
LIB="$WORK/lib"
GAME="$LIB/steamapps/common/Legends of Kingdom Rush"
mkdir -p "$STEAM/steamapps" "$LIB/steamapps/common"
printf '"libraryfolders"\n{\n\t"1"\n\t{\n\t\t"path"\t\t"%s"\n\t}\n}\n' "$(winpath "$LIB" | sed 's/\\/\\\\/g')" > "$STEAM/steamapps/libraryfolders.vdf"
printf '"AppState"\n{\n\t"appid"\t\t"1904860"\n\t"installdir"\t\t"Legends of Kingdom Rush"\n}\n' > "$LIB/steamapps/appmanifest_1904860.acf"
cp -a --reflink=auto "$CACHE/game-master" "$GAME"
OUT="$WORK/LoKR Moddable"
proton() {
	(
		unset SteamAppId SteamGameId SteamOverlayGameId WAYLAND_DISPLAY
		export STEAM_COMPAT_CLIENT_INSTALL_PATH="$STEAM_REAL" STEAM_COMPAT_DATA_PATH="$WORK/prefix" DISPLAY="$DISPLAY_TO_USE" PULSE_SERVER=unix:/nonexistent
		export WINEDLLOVERRIDES="winealsa.drv=d;wineoss.drv=d;winepulse.drv=d" WINEDEBUG=-all
		cd "$WORK" && "$PROTON/proton" run "$@"
	)
}
in_cmd() {
	local log="$1"; shift
	local line="\"$(winpath "$EXE")\""
	for argument in "$@"; do line="$line \"$argument\""; done
	printf '@echo off\r\n%s > "%s" 2>&1\r\necho EXIT %%errorlevel%% >> "%s"\r\n' "$line" "$(winpath "$WORK/$log")" "$(winpath "$WORK/$log")" > "$WORK/$log.cmd"
	proton cmd.exe /c "$(winpath "$WORK/$log.cmd")" > "$WORK/$log.proton" 2>&1
	sed -n 's/^EXIT \([0-9]*\).*/\1/p' "$WORK/$log" | tail -1
}
in_cmd status.log status --steam "$(winpath "$STEAM")" --out "$(winpath "$OUT")" > /dev/null
check "status: the game found through the Steam folder given" "grep -qi 'Your game: Z:.*Legends of Kingdom Rush' '$WORK/status.log'"
code="$(in_cmd install.log install --yes --steam "$(winpath "$STEAM")" --out "$(winpath "$OUT")" --fetches "$(winpath "$WORK/fetch.json")")"
check "install: stops (the made-up Python), exit 1" "[ '$code' = 1 ]"
check "install: Python and the runtime fetched, checked and unpacked" "[ \$(grep -c 'fetched and checked' '$WORK/install.log') = 2 ] && [ -f '$OUT/installer/tools/python/python.exe' ] && [ -f '$OUT/installer/tools/dotnet/dotnet.exe' ]"
check "install: the payload unpacked" "[ -f '$OUT/installer/payload/builder/lokr-game.py' ] && [ -f '$OUT/installer/payload/tools/patcher/unityless-patcher.dll' ] && [ -f '$OUT/installer/payload/tools/csc/lokr-csc.dll' ]"
check "install: the builder's arguments (tools, Roslyn, the game, developer mode)" "grep -q 'fake python: .*lokr-game.py | --out | Z:.*LoKR Moddable | --game | Z:.*Legends of Kingdom Rush | --tools | .*tools | --roslyn-from | .*csc' '$OUT/installer/install.log' && grep -q ' --dev' <(grep 'fake python' '$OUT/installer/install.log' | tr '|' ' ')"
check "install: its steps read and its stop reported" "grep -q 'Placing the builder' '$WORK/install.log' && grep -q 'The build stopped at \"place\"' '$WORK/install.log'"
shoot() {
	local id geometry
	id="$(DISPLAY="$DISPLAY_TO_USE" xdotool search --name 'LoKR Moddable installer' 2>/dev/null | head -1)"
	[ -n "$id" ] || return 1
	geometry="$(DISPLAY="$DISPLAY_TO_USE" xdotool getwindowgeometry --shell "$id" | awk -F= '/^X=/{x=$2} /^Y=/{y=$2} /^WIDTH=/{w=$2} /^HEIGHT=/{h=$2} END{print w"x"h"+"x"+"y}')"
	DISPLAY="$DISPLAY_TO_USE" import -window root "$WORK/screen.png" 2>/dev/null && magick "$WORK/screen.png" -crop "$geometry" +repage "$1"
}
rm -rf "$OUT"
proton "$EXE" --steam "$(winpath "$STEAM")" --out "$(winpath "$OUT")" --fetches "$(winpath "$WORK/fetch.json")" > "$WORK/window.log" 2>&1 &
window=$!
for _ in $(seq 1 60); do
	sleep 1
	DISPLAY="$DISPLAY_TO_USE" xdotool search --name 'LoKR Moddable installer' > /dev/null 2>&1 && break
done
sleep 3
shoot "$WORK/window-setup.png"
check "window: its first page (the game, the folder, Play) shown" "[ -f '$WORK/window-setup.png' ]"
id="$(DISPLAY="$DISPLAY_TO_USE" xdotool search --name 'LoKR Moddable installer' 2>/dev/null | head -1)"
[ -n "$id" ] && DISPLAY="$DISPLAY_TO_USE" xdotool mousemove --window "$id" ${LOKR_INSTALL_BUTTON:-68 367} click 1
for _ in $(seq 1 60); do
	sleep 1
	grep -q 'BUILD STOPPED' "$OUT/installer/install.log" 2>/dev/null && break
done
sleep 3
shoot "$WORK/window-end.png"
check "window: Install (clicked) ran the work and its end page shows" "grep -q 'The build stopped at \"place\"' '$OUT/installer/install.log' && [ -f '$WORK/window-end.png' ]"
mkdir -p "${LOKR_WINDOW_SHOTS:-$CACHE}"
for shot in window-setup window-end; do [ -f "$WORK/$shot.png" ] && cp "$WORK/$shot.png" "${LOKR_WINDOW_SHOTS:-$CACHE}/$shot.png"; done
WINEPREFIX="$WORK/prefix/pfx" "$PROTON/files/bin/wineserver" -k 2>/dev/null
wait "$window" 2>/dev/null
[ $failed = 0 ] && echo "INSTALLER PROTON TEST: all passed (the window's pages: ${LOKR_WINDOW_SHOTS:-$CACHE}/window-setup.png, window-end.png)" || echo "INSTALLER PROTON TEST: failed"
exit $failed
