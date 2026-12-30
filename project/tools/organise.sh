#!/usr/bin/env bash
# Organises the project's exported assets into Assets/Game.
# Usage: tools/organise.sh plan [root|types|units]   writes test-output/organise/moves.tsv and folders.txt; moves nothing
#        tools/organise.sh snapshot <label>     writes every bundle's plan as address and GUID (test-output/organise/<label>.tsv)
#        tools/organise.sh apply                moves the files in moves.tsv (GUIDs kept); back up first
# The Editor must not have the project open.
set -u
ROOT=$(cd "$(dirname "$0")/.." && pwd)
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/2020.3.18f1/Editor/Unity}"
mkdir -p "$ROOT/test-output/organise"
LOG="$ROOT/test-output/organise/$1.log"
case "$1" in
  plan) ARGS=(-executeMethod ProjectOrganiser.Plan -phase "${2:-root}") ;;
  snapshot) ARGS=(-executeMethod ProjectOrganiser.Snapshot -label "${2:?label}") ;;
  apply) ARGS=(-executeMethod ProjectOrganiser.Apply) ;;
  *) echo "usage: organise.sh plan [root|types|units] | snapshot <label> | apply" >&2; exit 64 ;;
esac
DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 "$UNITY" -batchmode -projectPath "$ROOT/ExportedProject" "${ARGS[@]}" -logFile "$LOG" >/dev/null 2>&1
CODE=$?
grep -h -e "ORGANISE_" -e "error CS" "$LOG" | grep -v "^UnityEngine\|Debug:Log\|ORGANISE_SKIP" | sed 's/^.*Assets\//Assets\//' | sort -u | head -20
grep -c "ORGANISE_SKIP" "$LOG" | sed 's/^/skipped (target taken): /'
exit "$CODE"
