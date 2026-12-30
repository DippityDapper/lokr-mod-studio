#!/usr/bin/env bash
# The game's content packages (workstream V).
# Usage: tools/content-packages.sh index        writes Resources/packages/index.json from the package folders (after adding, moving or removing one)
#        tools/content-packages.sh strings [--dry]  moves each package's own text out of the shared tables into packages/<package>/strings/ (V6)
# The Editor must not have the project open.
set -u
ROOT=$(cd "$(dirname "$0")/.." && pwd)
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/2020.3.18f1/Editor/Unity}"
mkdir -p "$ROOT/test-output"
LOG="$ROOT/test-output/content-packages.log"
case "${1:-}" in
  index) METHOD=ContentPackagesCli.WriteIndex ;;
  strings) METHOD=PackageStringsCli.Move ;;
  *) echo "usage: content-packages.sh index | strings [--dry]" >&2; exit 64 ;;
esac
EXTRA=()
[ "${2:-}" = "--dry" ] && EXTRA=(-dry)
DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 "$UNITY" -batchmode -projectPath "$ROOT/ExportedProject" -executeMethod "$METHOD" "${EXTRA[@]}" -logFile "$LOG" >/dev/null 2>&1
CODE=$?
grep -h -e "CONTENT_PACKAGES" -e "PACKAGE_STRINGS" -e "error CS" "$LOG" | grep -v "^UnityEngine\|Debug:Log" | sed 's/^.*Assets\//Assets\//' | sort -u | head -20
exit "$CODE"
