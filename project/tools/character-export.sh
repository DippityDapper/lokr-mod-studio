#!/usr/bin/env bash
# Writes a level chain of unit definitions (…Lvl1 → …Lvl2 → …) as one character file: the starting point for a mod character.
# Usage: tools/character-export.sh <first level unit id> <out.json>   (for example RLHumanGeraldLightSeekerLvl1)
# Put the result in Mods/<mod>/balance/unitdefinitions/ and rename the character and its levels (docs/modding/ability-unit-json.md, "Characters").
set -u
[ $# -eq 2 ] || { echo "usage: character-export.sh <first level unit id> <out.json>" >&2; exit 64; }
ROOT=$(cd "$(dirname "$0")/.." && pwd)
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/2020.3.18f1/Editor/Unity}"
mkdir -p "$ROOT/test-output"
LOG="$ROOT/test-output/character-export.log"
mkdir -p "$(dirname "$2")"
OUT="$(cd "$(dirname "$2")" && pwd)/$(basename "$2")"
DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 "$UNITY" -batchmode -projectPath "$ROOT/ExportedProject" -executeMethod MapExportCli.Run -character "$1" -out "$OUT" -logFile "$LOG" >/dev/null 2>&1
CODE=$?
grep -h -e MAP_EXPORT -e "error CS" "$LOG" | grep -v "^UnityEngine\|Debug:Log" | sed 's/^.*Assets\//Assets\//' | sort -u | head -10
exit "$CODE"
