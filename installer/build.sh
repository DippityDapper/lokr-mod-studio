#!/bin/bash
# Builds the LoKR Moddable installer into installer/out/: the payload (pack-payload.py: the builder as the release has
# it, its two .NET tools prebuilt here so players need only the .NET runtime, the Roslyn DLLs), then
# lokr-moddable-installer.exe for Windows (.NET Framework 4.7.2, part of Windows 10 and 11; a window) and
# lokr-moddable-installer for Linux (self-contained, one file; questions in a terminal).
# Usage: installer/build.sh [RELEASE_DIR]   (in the release: its own folder by default; in the reconstruction, without
# it, a LOCAL TEST build holding the reconstruction's sources, which never leaves this machine). The Roslyn DLLs come
# from $LOKR_ROSLYN, else the reconstruction's Assets/Plugins/Roslyn, else (a release) NuGet, checked by roslyn.json.
set -eu
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(dirname "$HERE")"
RELEASE="${1:-}"
if [ -z "$RELEASE" ] && [ -f "$ROOT/recipe/reconstruction.recipe.gz" ]; then RELEASE="$ROOT"; fi
STAGE="$(mktemp -d)"
trap 'rm -rf "$STAGE"' EXIT
ROSLYN="${LOKR_ROSLYN:-}"
if [ -z "$ROSLYN" ] && [ -f "$ROOT/ExportedProject/Assets/Plugins/Roslyn/Microsoft.CodeAnalysis.dll" ]; then ROSLYN="$ROOT/ExportedProject/Assets/Plugins/Roslyn"; fi
if [ -z "$ROSLYN" ]; then
	ROSLYN="$STAGE/roslyn"
	python3 - "$RELEASE/builder/roslyn.json" "$ROSLYN" <<'PY'
import hashlib, io, json, os, sys, urllib.request, zipfile
pins, target = json.load(open(sys.argv[1]))["files"], sys.argv[2]
os.makedirs(target, exist_ok=True)
for pin in pins:
    data = zipfile.ZipFile(io.BytesIO(urllib.request.urlopen("https://www.nuget.org/api/v2/package/%s/%s" % (pin["package"], pin["version"])).read())).read(pin["path"])
    if hashlib.sha256(data).hexdigest() != pin["sha256"]:
        sys.exit("%s from NuGet isn't the pinned one" % pin["file"])
    open(os.path.join(target, pin["file"]), "wb").write(data)
PY
fi
if [ -n "$RELEASE" ]; then
	python3 "$HERE/pack-payload.py" --out "$STAGE/payload" --release "$RELEASE" --roslyn "$ROSLYN"
else
	python3 "$HERE/pack-payload.py" --out "$STAGE/payload" --roslyn "$ROSLYN" ${LOKR_STUDIO:+--studio "$LOKR_STUDIO"}
fi
BUILDER="$STAGE/payload/builder"
dotnet build "$BUILDER/unityless/patcher/patcher.csproj" -c Release --nologo -v q -p:RestoreLockedMode=true \
	--artifacts-path "$STAGE/patcher-build" -o "$STAGE/payload/tools/patcher" > "$STAGE/patcher.log" || { cat "$STAGE/patcher.log"; exit 1; }
dotnet build "$BUILDER/unityless/csc/lokr-csc.csproj" -c Release --nologo -v q -p:RoslynDir="$ROSLYN" \
	--artifacts-path "$STAGE/csc-build" -o "$STAGE/csc" > "$STAGE/csc.log" || { cat "$STAGE/csc.log"; exit 1; }
cp "$STAGE/csc/lokr-csc.dll" "$STAGE/csc/lokr-csc.deps.json" "$STAGE/csc/lokr-csc.runtimeconfig.json" "$STAGE/payload/tools/csc/"
rm -f "$STAGE/payload/tools/patcher/"*.pdb
python3 "$HERE/pack-payload.py" --zip "$STAGE/payload" "$STAGE/payload.zip"
OUT="$HERE/out"
rm -rf "$OUT" && mkdir -p "$OUT"
cd "$HERE"
dotnet build LokrInstaller.csproj -c Release -f net472 --nologo -v q -p:Payload="$STAGE/payload.zip" \
	--artifacts-path "$STAGE/win-build" -o "$STAGE/win" > "$STAGE/win.log" || { cat "$STAGE/win.log"; exit 1; }
cp "$STAGE/win/lokr-moddable-installer.exe" "$OUT/"
dotnet publish LokrInstaller.csproj -c Release -f net8.0 -r linux-x64 --self-contained --nologo -v q -p:PublishSingleFile=true \
	-p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:Payload="$STAGE/payload.zip" \
	--artifacts-path "$STAGE/linux-build" -o "$STAGE/linux" > "$STAGE/linux.log" || { cat "$STAGE/linux.log"; exit 1; }
cp "$STAGE/linux/lokr-moddable-installer" "$OUT/"
cp "$STAGE/payload/version.txt" "$OUT/version.txt"
ls -la "$OUT"
if [ -f "$STAGE/payload/LOCAL-ONLY" ]; then
	echo "INSTALLER BUILT (LOCAL TEST BUILD: it holds the reconstruction's sources, the game's code among them; never share it): $(cat "$OUT/version.txt")"
else
	echo "INSTALLER BUILT: $(cat "$OUT/version.txt")"
fi
