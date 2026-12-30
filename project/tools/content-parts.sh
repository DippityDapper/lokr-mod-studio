#!/usr/bin/env bash
# What makes up a piece of content (workstream V1): its data file, its own abilities,
# the content it uses, its text keys, the assets it names, and what uses it; or the sharing report for the package decision.
# Usage: tools/content-parts.sh <kind>:<id>[,<kind>:<id>...] [--mods DIR|default]
#        tools/content-parts.sh --sharing [--mods DIR|default]
#   kind: unit, ability, encounter, quest, item, loottable, mapmodifier, template (e.g. unit:OrcShaman)
# The report is printed and kept in test-output/content-parts.txt (or content-sharing.txt).
set -u
MODS=""
ITEM=""
SHARING=0
while [ $# -gt 0 ]; do
  case "$1" in
    --mods) MODS=$2; shift 2 ;;
    --sharing) SHARING=1; shift ;;
    *:*) ITEM=$1; shift ;;
    *) echo "usage: content-parts.sh <kind>:<id>[,...] | --sharing [--mods DIR|default]" >&2; exit 64 ;;
  esac
done
[ -z "$ITEM" ] && [ "$SHARING" = 0 ] && { echo "usage: content-parts.sh <kind>:<id>[,...] | --sharing [--mods DIR|default]" >&2; exit 64; }
ROOT=$(cd "$(dirname "$0")/.." && pwd)
OUT="$ROOT/test-output"
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/2020.3.18f1/Editor/Unity}"
mkdir -p "$OUT"
[ "$SHARING" = 1 ] && REPORT="$OUT/content-sharing.txt" || REPORT="$OUT/content-parts.txt"
LOG="$OUT/content-parts.log"
rm -f "$REPORT"
ARGS=(-batchmode -projectPath "$ROOT/ExportedProject" -executeMethod ContentPartsCli.Run -report "$REPORT" -logFile "$LOG")
[ -n "$ITEM" ] && ARGS+=(-item "$ITEM")
if [ -n "$MODS" ]; then
  [ "$MODS" = default ] && ARGS+=(-mods default) || ARGS+=(-mods "$(cd "$MODS" && pwd)")
fi
DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 "$UNITY" "${ARGS[@]}" >/dev/null 2>&1
CODE=$?
if [ -f "$REPORT" ]; then
  cat "$REPORT"
else
  echo "No report written; see $LOG"
  grep -e "error CS" -e CONTENT_PARTS_FAILED "$LOG" 2>/dev/null | sed 's/^.*Assets\//Assets\//' | sort -u | head -20
fi
exit "$CODE"
