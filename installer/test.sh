#!/bin/bash
# Tests the built Linux installer (installer/out/lokr-moddable-installer) on made-up Steam libraries, quickly (no real
# build): the game not found, found without its Proton prefix, the downloads list unpinned or pinned to the wrong file
# (refused, nothing fetched or kept), then a made-up game with its prefix: the .NET runtime fetched from 127.0.0.1 and
# checked, the builder unpacked and run until it stops at the made-up game (said as such), a run again fetching and
# unpacking nothing, and uninstalling that started install leaving nothing; the applications folder and the made-up
# Steam's settings untouched throughout.
# Usage: installer/test.sh   (after build.sh). Exits 1 on a failure, its logs kept.
set -u
HERE="$(cd "$(dirname "$0")" && pwd)"
INSTALLER="$HERE/out/lokr-moddable-installer"
CACHE="${LOKR_TEST_CACHE:-$HOME/.cache/lokr-c3-test}"
[ -x "$INSTALLER" ] || { echo "no $INSTALLER: run build.sh first"; exit 1; }
mkdir -p "$CACHE"
WORK="$(mktemp -d "$CACHE/fake.XXXXXX")"
failed=0
server=
check() {
	if eval "$2"; then echo "ok   $1"; else echo "FAIL $1"; failed=1; fi
}
cleanup() {
	[ -n "$server" ] && kill "$server" 2>/dev/null
	if [ $failed = 0 ]; then rm -rf "$WORK"; else echo "logs kept in $WORK"; fi
}
trap cleanup EXIT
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
sleep 1
fetches() {
	python3 - "$RUNTIME" "http://127.0.0.1:$PORT/$(basename "$RUNTIME")" "$1" "$2" <<'PY'
import hashlib, json, os, sys
path, url, out, kind = sys.argv[1:]
size, digest = os.path.getsize(path), hashlib.sha256(open(path, "rb").read()).hexdigest()
if kind == "unpinned":
    size, digest = 0, ""
elif kind == "wrong":
    digest = "0" * 64
json.dump({"files": [{"about": "the .NET runtime (served locally)", "system": "linux", "url": url, "size": size, "sha256": digest, "folder": "dotnet", "check": "dotnet"}]}, open(out, "w"))
PY
}
fetches "$WORK/pinned.json" pinned
fetches "$WORK/unpinned.json" unpinned
fetches "$WORK/wrong.json" wrong
export XDG_DATA_HOME="$WORK/share" LOKR_STEAM_PROCESS_NAMES=lokr-test-steam
mkdir -p "$XDG_DATA_HOME/applications"
STEAM="$WORK/steam"
LIB="$WORK/lib"
GAME="$LIB/steamapps/common/Legends of Kingdom Rush"
OUT="$WORK/LoKR Moddable"
mkdir -p "$STEAM/steamapps" "$STEAM/userdata/111/config" "$LIB/steamapps/common"
printf '"libraryfolders"\n{\n\t"0"\n\t{\n\t\t"path"\t\t"%s"\n\t}\n\t"1"\n\t{\n\t\t"path"\t\t"%s"\n\t}\n}\n' "$STEAM" "$LIB" > "$STEAM/steamapps/libraryfolders.vdf"
printf '"UserLocalConfigStore"\n{\n\t"Software"\n\t{\n\t\t"Valve"\n\t\t{\n\t\t\t"Steam"\n\t\t\t{\n\t\t\t\t"apps"\n\t\t\t\t{\n\t\t\t\t}\n\t\t\t}\n\t\t}\n\t}\n}\n' > "$STEAM/userdata/111/config/localconfig.vdf"
run() {
	local log="$1"; shift
	"$INSTALLER" "$@" --yes --steam "$STEAM" --out "$OUT" > "$WORK/$log.log" 2>&1
}
untouched() {
	(cd "$STEAM" && find . -type f -exec sha1sum {} \; | sort; cd "$XDG_DATA_HOME" && find . | sort)
}
untouched > "$WORK/untouched.before"
run nogame install --fetches "$WORK/pinned.json"
check "no game: exit 1, said so" "[ $? = 1 ] && grep -q \"wasn't found in Steam's libraries\" '$WORK/nogame.log' && [ ! -e '$OUT' ]"
printf '"AppState"\n{\n\t"appid"\t\t"1904860"\n\t"installdir"\t\t"Legends of Kingdom Rush"\n}\n' > "$LIB/steamapps/appmanifest_1904860.acf"
mkdir -p "$GAME/legends_Data/Managed" && echo exe > "$GAME/legends.exe" && echo dll > "$GAME/legends_Data/Managed/Ironhide.Legends.dll"
run noprefix install --fetches "$WORK/pinned.json"
check "no prefix: exit 1, start the game once" "[ $? = 1 ] && grep -q 'start Legends of Kingdom Rush once' '$WORK/noprefix.log' && [ ! -e '$OUT' ]"
mkdir -p "$LIB/steamapps/compatdata/1904860/pfx" && printf 'WINE REGISTRY Version 2\n' > "$LIB/steamapps/compatdata/1904860/pfx/user.reg"
requests() {
	grep -c 'GET /' "$WORK/server.log"
}
run unpinned install --fetches "$WORK/unpinned.json"
check "unpinned download: refused, nothing requested" "[ $? = 1 ] && grep -q 'no pinned size and SHA-256' '$WORK/unpinned.log' && [ \"\$(requests)\" = 0 ]"
run wrong install --fetches "$WORK/wrong.json"
check "wrong download: refused and deleted" "[ $? = 1 ] && grep -q \"isn't the pinned file\" '$WORK/wrong.log' && [ -z \"\$(ls -A '$OUT/installer/tools' 2>/dev/null)\" ]"
run stops install --fetches "$WORK/pinned.json"
check "made-up game: the runtime fetched and checked" "grep -q 'fetched and checked' '$WORK/stops.log' && '$OUT/installer/tools/dotnet/dotnet' --list-runtimes | grep -q 'Microsoft.NETCore.App 10'"
check "made-up game: the builder unpacked and run with the prebuilt tools" "grep -q 'Unpacked the builder' '$WORK/stops.log' && grep -q 'the prebuilt tools in' '$OUT/installer/install.log'"
check "made-up game: the build stopped at compile, said so" "grep -q 'The build stopped at \"compile\"' '$WORK/stops.log' && grep -q 'BUILD STOPPED at compile' '$OUT/installer/install.log'"
check "made-up game: the builder's reason shown with it" "[ \"\$(grep -A1 'The build stopped at \"compile\":' '$WORK/stops.log' | sed -n 2p | grep -cv '^(its log')\" = 1 ]"
before=$(requests)
run again install --fetches "$WORK/pinned.json"
check "again: nothing fetched or unpacked again" "grep -q 'already fetched' '$WORK/again.log' && grep -q 'unpacked already' '$WORK/again.log' && [ \"\$(requests)\" = $before ]"
run status status
check "status: the workspace and the game" "grep -q 'Your game: $GAME' '$WORK/status.log' && grep -q '(installed)' '$WORK/status.log'"
run uninstall uninstall --fetches "$WORK/pinned.json"
check "uninstalling the started install: exit 0, nothing left" "[ $? = 0 ] && [ ! -e '$OUT' ]"
untouched > "$WORK/untouched.after"
check "Steam's settings and the applications folder untouched" "diff -q '$WORK/untouched.before' '$WORK/untouched.after' > /dev/null"
[ $failed = 0 ] && echo "INSTALLER TESTS: all passed" || echo "INSTALLER TESTS: failed"
exit $failed
