#!/usr/bin/env bash
# Regenerates docs/modding/content-api.md, the content API reference (every public member of the classes content and mod C# call),
# and docs/modding/ability-unit-reference.md (every ability, modifier and unit field, action and flag the parsers read).
# Usage: tools/content-api.sh [--mods DIR [--out DIR]]   (the Editor must not have the project open)
#   --mods DIR  both references with the mods under DIR instead, into --out (default test-output/):
#               the API reference with what the mods registered, the ability reference with their names
# ContentApiReferenceTests and AbilityFormatReferenceTests fail when the code changed and this wasn't run.
set -u
ROOT=$(cd "$(dirname "$0")/.." && pwd)
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/2020.3.18f1/Editor/Unity}"
mkdir -p "$ROOT/test-output"
LOG="$ROOT/test-output/content-api.log"
EXTRA=()
while [ $# -gt 0 ]; do
  case "$1" in
    --mods) EXTRA+=(-mods "$(cd "$2" && pwd)"); shift 2 ;;
    --out) mkdir -p "$2"; EXTRA+=(-out "$(cd "$2" && pwd)"); shift 2 ;;
    *) echo "unknown option $1" >&2; exit 2 ;;
  esac
done
DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 "$UNITY" -batchmode -projectPath "$ROOT/ExportedProject" -executeMethod ContentApiReferenceCli.Run "${EXTRA[@]}" -logFile "$LOG" >/dev/null 2>&1
CODE=$?
grep -h -e CONTENT_API -e "error CS" "$LOG" | sed 's/^.*Assets\//Assets\//' | sort -u | head -20
exit "$CODE"
