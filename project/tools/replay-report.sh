#!/usr/bin/env bash
# Replays a bug report's run headless (step d3b): the run in the report's save, or
# its game log's last run, restarted on an isolated profile made from the save and played from its seed with its choice log
# (the base game's content; no save written). Prints how much of the log it followed, the first drift and where it stopped;
# exits 0 when it followed every entry. Unity must be closed.
# Usage: tools/replay-report.sh REPORT.zip
[ $# -eq 1 ] && [ -f "$1" ] || { echo "usage: replay-report.sh REPORT.zip" >&2; exit 64; }
ROOT=$(cd "$(dirname "$0")/.." && pwd)
OUT="$ROOT/test-output"
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/2020.3.18f1/Editor/Unity}"
mkdir -p "$OUT"
REPORT="$OUT/report-replay.txt"
LOG="$OUT/report-replay.log"
rm -f "$REPORT"
ZIP="$(cd "$(dirname "$1")" && pwd)/$(basename "$1")"
DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 "$UNITY" -batchmode -projectPath "$ROOT/ExportedProject" -executeMethod ReportReplayCli.Run -report "$ZIP" -out "$REPORT" -logFile "$LOG" >/dev/null 2>&1
CODE=$?
if [ -f "$REPORT" ]; then
  cat "$REPORT"
else
  echo "No replay written; see $LOG"
  grep "error CS" "$LOG" 2>/dev/null | sed 's/^.*Assets\//Assets\//' | sort -u | head -20
fi
exit "$CODE"
