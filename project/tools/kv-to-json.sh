#!/usr/bin/env bash
# Converts KeyValues content (abilities, unit definitions, unit stats) to JSON (workstream O), proving each file reads back as the same tree.
# Usage: tools/kv-to-json.sh [--mod DIR] [--localization] [--write]
#   --mod: convert one mod's files instead of the base game's.
#   --localization: convert the "KEY" = "text" tables under localization/ instead (G4).
#   --write: replace each .txt with its .json (only when every file converts); without it the JSON goes to test-output/kv-json for a look.
# Exit code 0 when every file converted. The report is printed and kept in test-output/kv-to-json.txt.
set -u
MOD=""
WRITE=""
LOCALIZATION=""
while [ $# -gt 0 ]; do
  case "$1" in
    --mod) MOD=$2; shift 2 ;;
    --write) WRITE=1; shift ;;
    --localization) LOCALIZATION=1; shift ;;
    *) echo "usage: kv-to-json.sh [--mod DIR] [--localization] [--write]" >&2; exit 64 ;;
  esac
done
ROOT=$(cd "$(dirname "$0")/.." && pwd)
OUT="$ROOT/test-output"
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/2020.3.18f1/Editor/Unity}"
mkdir -p "$OUT"
REPORT="$OUT/kv-to-json.txt"
LOG="$OUT/kv-to-json.log"
rm -f "$REPORT"
rm -rf "$OUT/kv-json"
ARGS=(-batchmode -projectPath "$ROOT/ExportedProject" -executeMethod KeyValuesJsonCli.Run -report "$REPORT" -logFile "$LOG" -out "$OUT/kv-json")
[ -n "$MOD" ] && ARGS+=(-mod "$(cd "$MOD" && pwd)")
[ -n "$WRITE" ] && ARGS+=(-write)
[ -n "$LOCALIZATION" ] && ARGS+=(-localization)
DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 "$UNITY" "${ARGS[@]}" >/dev/null 2>&1
CODE=$?
if [ -f "$REPORT" ]; then
  cat "$REPORT"
else
  echo "No report written; see $LOG"
  grep -e "error CS" -e KV_TO_JSON_FAILED "$LOG" 2>/dev/null | sed 's/^.*Assets\//Assets\//' | sort -u | head -20
fi
exit "$CODE"
