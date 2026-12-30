#!/usr/bin/env bash
# Starts new mod content from a working example: a unit, an ability, a quest (offered in forest) or an adventure (on the forest map), with its English text.
# Usage: tools/new-content.sh unit|ability|quest|adventure <Id> --mod path/to/Mods/my-mod
#   The mod folder is made (with a mod.json) when missing. Then check it: tools/check-content.sh --mods path/to/Mods --added
# Exit code 0 when the content was written. The result is printed and kept in test-output/new-content.txt.
set -u
[ $# -ge 4 ] && [ "$3" = "--mod" ] || { echo "usage: new-content.sh unit|ability|quest|adventure <Id> --mod path/to/Mods/my-mod" >&2; exit 64; }
KIND=$1
ID=$2
mkdir -p "$4"
MOD=$(cd "$4" && pwd)
ROOT=$(cd "$(dirname "$0")/.." && pwd)
OUT="$ROOT/test-output"
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/2020.3.18f1/Editor/Unity}"
mkdir -p "$OUT"
REPORT="$OUT/new-content.txt"
LOG="$OUT/new-content.log"
rm -f "$REPORT"
DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 "$UNITY" -batchmode -projectPath "$ROOT/ExportedProject" -executeMethod ContentScaffoldCli.Run -kind "$KIND" -id "$ID" -mod "$MOD" -report "$REPORT" -logFile "$LOG" >/dev/null 2>&1
CODE=$?
if [ -f "$REPORT" ]; then
  cat "$REPORT"
  [ "$CODE" = 0 ] && echo "Check it: tools/check-content.sh --mods $(dirname "$MOD") --added"
else
  echo "No result written; see $LOG"
  grep "error CS" "$LOG" 2>/dev/null | sed 's/^.*Assets\//Assets\//' | sort -u | head -20
fi
exit "$CODE"
