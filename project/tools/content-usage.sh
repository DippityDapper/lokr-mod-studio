#!/usr/bin/env bash
# Lists content a player can't reach (workstream N): quests, encounters, templates, units, abilities, items, loot tables and map modifiers.
# Usage: tools/content-usage.sh [--mods DIR|default]
#   --mods: include the mods under DIR (default: ExportedProject/Mods), so a mod can see its own dead content.
# The report is printed and kept in test-output/content-usage.txt. Candidates for review, not removals.
set -u
MODS=""
while [ $# -gt 0 ]; do
  case "$1" in
    --mods) MODS=$2; shift 2 ;;
    *) echo "usage: content-usage.sh [--mods DIR|default]" >&2; exit 64 ;;
  esac
done
ROOT=$(cd "$(dirname "$0")/.." && pwd)
OUT="$ROOT/test-output"
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/2020.3.18f1/Editor/Unity}"
mkdir -p "$OUT"
REPORT="$OUT/content-usage.txt"
LOG="$OUT/content-usage.log"
rm -f "$REPORT"
ARGS=(-batchmode -projectPath "$ROOT/ExportedProject" -executeMethod ContentUsageCli.Run -report "$REPORT" -logFile "$LOG")
if [ -n "$MODS" ]; then
  [ "$MODS" = default ] && ARGS+=(-mods default) || ARGS+=(-mods "$(cd "$MODS" && pwd)")
fi
DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 "$UNITY" "${ARGS[@]}" >/dev/null 2>&1
CODE=$?
if [ -f "$REPORT" ]; then
  cat "$REPORT"
else
  echo "No report written; see $LOG"
  grep -e "error CS" -e CONTENT_USAGE_FAILED "$LOG" 2>/dev/null | sed 's/^.*Assets\//Assets\//' | sort -u | head -20
fi
exit "$CODE"
