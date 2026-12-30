#!/usr/bin/env bash
# Checks new or changed content headless in seconds: units, encounters, quests, adventures, items and loot tables, the game's text and names, optionally with mods.
# Usage: tools/check-content.sh [--mods DIR|default] [--units Id1,Id2] [--abilities a,b] [--encounters combat_a,combat_b] [--strings]
#   --abilities: each ability's parents (InheritsFrom), modifiers, unknown modifiers it applies, AbilitySpecial values it never uses, and the units that have it.
#   --quests: each quest's encounters, which adventures offer it, and headless plays from a fresh run under three seeds.
#   --adventures: each adventure's config, quest assigner, map and achievements, and a short headless run.
#   --items: every item's icon and every loot table's entries.
#   --package: every unit, ability, encounter and quest in the game's content packages named (mountain/trolls, forest).
#   --added: with --mods, checks every unit, encounter, quest, adventure and item the mods add or replace, plus --strings and --names.
#   --names: words in content names that are neither in the English text nor in tools/name-allowlist.txt (likely typos; warnings only).
#   --strings: every name and description content shows has English text, mod translations cover their English, and fit the language's font.
#   --mods: check with the mods under DIR (default: ExportedProject/Mods); the report lists what they loaded, replaced and added.
# Exit code 0 when nothing has errors (and no mod was skipped), 1 otherwise. The report is printed and kept in test-output/content-check.txt.
set -u
UNITS=""
ABILITIES=""
ENCOUNTERS=""
STRINGS=""
NAMES=""
QUESTS=""
ADVENTURES=""
ITEMS=""
ADDED=""
PACKAGE=""
MODS=""
while [ $# -gt 0 ]; do
  case "$1" in
    --units) UNITS=$2; shift 2 ;;
    --abilities) ABILITIES=$2; shift 2 ;;
    --encounters) ENCOUNTERS=$2; shift 2 ;;
    --strings) STRINGS=1; shift ;;
    --names) NAMES=1; shift ;;
    --quests) QUESTS=$2; shift 2 ;;
    --adventures) ADVENTURES=$2; shift 2 ;;
    --items) ITEMS=1; shift ;;
    --added) ADDED=1; shift ;;
    --package) PACKAGE=$2; shift 2 ;;
    --mods) MODS=$2; shift 2 ;;
    *) echo "usage: check-content.sh [--mods DIR|default] [--units Id1,Id2] [--abilities a,b] [--encounters combat_a,combat_b] [--quests Q,R] [--adventures A,B] [--package P,Q] [--items] [--added] [--strings] [--names]" >&2; exit 64 ;;
  esac
done
[ -n "$UNITS$ABILITIES$ENCOUNTERS$QUESTS$ADVENTURES$PACKAGE$ITEMS$ADDED$STRINGS$NAMES$MODS" ] || { echo "usage: check-content.sh [--mods DIR|default] [--units Id1,Id2] [--abilities a,b] [--encounters combat_a,combat_b] [--quests Q,R] [--adventures A,B] [--package P,Q] [--items] [--added] [--strings] [--names]" >&2; exit 64; }
ROOT=$(cd "$(dirname "$0")/.." && pwd)
OUT="$ROOT/test-output"
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/2020.3.18f1/Editor/Unity}"
mkdir -p "$OUT"
REPORT="$OUT/content-check.txt"
LOG="$OUT/content-check.log"
rm -f "$REPORT"
ARGS=(-batchmode -projectPath "$ROOT/ExportedProject" -executeMethod ContentCheckCli.Run -report "$REPORT" -logFile "$LOG")
[ -n "$UNITS" ] && ARGS+=(-units "$UNITS")
[ -n "$ABILITIES" ] && ARGS+=(-abilities "$ABILITIES")
[ -n "$ENCOUNTERS" ] && ARGS+=(-encounters "$ENCOUNTERS")
[ -n "$STRINGS" ] && ARGS+=(-strings)
[ -n "$NAMES" ] && ARGS+=(-names)
[ -n "$QUESTS" ] && ARGS+=(-quests "$QUESTS")
[ -n "$ADVENTURES" ] && ARGS+=(-adventures "$ADVENTURES")
[ -n "$ITEMS" ] && ARGS+=(-items)
[ -n "$ADDED" ] && ARGS+=(-added)
[ -n "$PACKAGE" ] && ARGS+=(-package "$PACKAGE")
if [ -n "$MODS" ]; then
  [ "$MODS" = default ] && ARGS+=(-mods default) || ARGS+=(-mods "$(cd "$MODS" && pwd)")
fi
DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 "$UNITY" "${ARGS[@]}" >/dev/null 2>&1
CODE=$?
if [ -f "$REPORT" ]; then
  cat "$REPORT"
else
  echo "No report written; see $LOG"
  grep "error CS" "$LOG" 2>/dev/null | sed 's/^.*Assets\//Assets\//' | sort -u | head -20
fi
exit "$CODE"
