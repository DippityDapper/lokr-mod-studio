#!/usr/bin/env bash
# Writes a shipped adventure map as map.json (nodes, roads, curve settings): the starting point for a mod map.
# Usage: tools/map-export.sh <MapName> <out.json>   (maps: MapContentZogMapWIP forest, MapContentMountains mountain, MapContentWasteland, MapSilveroak, MapTutorial)
# Put the result in Mods/<mod>/assets/scenario/<NewMapName>/map.json (docs/modding/map-json.md).
set -u
[ $# -eq 2 ] || { echo "usage: map-export.sh <MapName> <out.json>" >&2; exit 64; }
ROOT=$(cd "$(dirname "$0")/.." && pwd)
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/2020.3.18f1/Editor/Unity}"
mkdir -p "$ROOT/test-output"
LOG="$ROOT/test-output/map-export.log"
mkdir -p "$(dirname "$2")"
OUT="$(cd "$(dirname "$2")" && pwd)/$(basename "$2")"
DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 "$UNITY" -batchmode -projectPath "$ROOT/ExportedProject" -executeMethod MapExportCli.Run -map "$1" -out "$OUT" -logFile "$LOG" >/dev/null 2>&1
CODE=$?
grep -h -e MAP_EXPORT -e "error CS" "$LOG" | grep -v "^UnityEngine\|Debug:Log" | sed 's/^.*Assets\//Assets\//' | sort -u | head -10
exit "$CODE"
