#!/usr/bin/env bash
# Runs the Unity tests headless and prints a summary.
# Usage: tools/run-tests.sh editmode|playmode [testFilter] [runName]
#   testFilter: a class, Class.Method, or regex (omit or "ALL" for everything)
#   runName:    names the result files in test-output/ (default: the mode)
#   PROJECT=dir runs another Unity project's tests (a proof lane's copy, Mod Studio's host copy)
set -u
MODE=${1:?usage: run-tests.sh editmode|playmode [testFilter] [runName]}
FILTER=${2:-ALL}
NAME=${3:-$MODE}
ROOT=$(cd "$(dirname "$0")/.." && pwd)
PROJECT="${PROJECT:-$ROOT/ExportedProject}"
OUT="$ROOT/test-output"
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/2020.3.18f1/Editor/Unity}"
case "$MODE" in
  editmode) PLATFORM=EditMode ;;
  playmode) PLATFORM=PlayMode ;;
  *) echo "mode must be editmode or playmode" >&2; exit 64 ;;
esac
mkdir -p "$OUT"
XML="$OUT/$NAME.xml"
LOG="$OUT/$NAME.log"
rm -f "$XML"
ARGS=(-batchmode -projectPath "$PROJECT" -runTests -testPlatform "$PLATFORM" -testResults "$XML" -logFile "$LOG")
[ "$FILTER" != ALL ] && ARGS+=(-testFilter "$FILTER")
DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 "$UNITY" "${ARGS[@]}" >/dev/null 2>&1
CODE=$?
echo "exit=$CODE  results=$XML  log=$LOG"
if [ "$CODE" = 139 ] && [ -f "$XML" ] && grep -q "Caught fatal signal" "$LOG" 2>/dev/null && grep -q "Saving results to" "$LOG" 2>/dev/null; then
  echo "Note: Unity crashed during editor shutdown after saving results (intermittent Unity 2020.3 crash, see docs/testing.md); the results below are complete."
fi
if grep -q "error CS" "$LOG" 2>/dev/null; then
  echo "Compile errors:"
  grep "error CS" "$LOG" | sed 's/^.*Assets\//Assets\//' | sort -u | head -20
fi
[ -f "$XML" ] || { echo "No results written (compile error, project open in the Editor, or Unity failed to start)."; exit "$CODE"; }
python3 - "$XML" <<'PY'
import re, sys
from collections import defaultdict
s = open(sys.argv[1]).read()
run = re.search(r'<test-run [^>]*', s).group(0)
print(' '.join(f'{k}={v}' for k, v in re.findall(r'\b(total|passed|failed|inconclusive|skipped|duration)="([^"]*)"', run)))
groups = defaultdict(list)
for m in re.finditer(r'<test-case [^>]*fullname="([^"]+)"[^>]*result="(Failed|Inconclusive)".*?</test-case>', s, re.S):
    name = m.group(1).replace('&quot;', '')
    msg = re.search(r'<message><!\[CDATA\[(.*?)\]\]>', m.group(0), re.S)
    lines = [l.strip() for l in (msg.group(1) if msg else '').split('\n') if l.strip()]
    key = lines[1] if len(lines) > 1 and lines[0].endswith('logged errors:') else (lines[0] if lines else '')
    key = re.sub(r'\d+', 'N', key)[:200]
    groups[(m.group(2), key)].append(name)
for (result, key), names in sorted(groups.items(), key=lambda kv: (kv[0][0], -len(kv[1]))):
    print(f'{result} x{len(names)}: {key}')
    for n in names[:5]:
        print(f'    {n}')
    if len(names) > 5:
        print(f'    ... and {len(names) - 5} more')
PY
exit "$CODE"
