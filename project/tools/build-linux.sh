#!/usr/bin/env bash
# Builds the native Linux version: the asset bundles (StreamingAssets/AssetBundles/Linux), then the player.
# Usage: tools/build-linux.sh [bundles|player|smoke|smoke-mods|mod-bundles|all] [--out DIR]
#   bundles: builds every bundle for StandaloneLinux64 and compares it with the shipped Windows bundles
#            (report: test-output/bundles/parity.txt; plan and match notes: test-output/bundles/plan/).
#   player:  builds the player into DIR (default: builds/linux), without the Windows bundles.
#   smoke:   runs the built player windowless (-batchmode -nographics -smoketest) with its config folder
#            (saves, prefs) in a throwaway XDG_CONFIG_HOME: it reaches the main menu, loads the seeded
#            roguelike map, the tutorial map, the quick test fight and the atlas (opening on an unlock), and exits 0 only if every step got there without
#            exceptions and all 8 Linux bundles loaded. Rendering is not checked.
#   smoke-mods: the smoke test with the fixture mods in a throwaway folder the player is started with (-smoketest-mods -mods DIR): C#, images, sounds, text, rigs (one baked by the kit), the kit's minimal character with its rig (and drawn with a flipbook), its minimal abilities, sprite effect, projectile and particle effect (built into its bundle by the kit), its minimal battlefield and encounter, its minimal quest, particle effects from files and variants of game assets cast by a mod ability, its example atlas (a polaroid on the game's atlas and an atlas of its own), the hooks fixture (every extension hook: buttons, settings, HUD widgets, tooltips, hero panels, credits), a flipbook unit, a unit made with the kit's unit editor, a character as one package folder, a mod downloaded from a local mod server through the Mods screen,
#            effects, a map, a battlefield and asset bundles (built first by mod-bundles when missing) must work in the player.
#   mod-bundles: builds the fixture mods' asset bundles (TestFixtures/ModsBundles/*/bundles/Linux).
#   all:     bundles, player, smoke (the default).
# SMOKE_LOG=name logs a smoke run to test-output/name.log (default linux-smoke), so two can run at once (tools/proof.sh).
# Exit code 0 on success, 1 otherwise. The Editor must not have the project open.
set -u
STEP=${1:-all}
OUT_ARGS=()
[ "${2:-}" = "--out" ] && OUT_ARGS=(-out "$(mkdir -p "$3" && cd "$3" && pwd)")
ROOT=$(cd "$(dirname "$0")/.." && pwd)
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/2020.3.18f1/Editor/Unity}"
mkdir -p "$ROOT/test-output"
run() {
  local method=$1 log="$ROOT/test-output/$2.log"
  echo "Running $method (log: $log)"
  DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 "$UNITY" -batchmode -projectPath "$ROOT/ExportedProject" -executeMethod "$method" "${OUT_ARGS[@]}" -logFile "$log" >/dev/null 2>&1
  local code=$?
  grep -E "BUNDLE_PLAN|BUNDLE_PARITY|PLAYER_BUILD|_FAILED|error CS" "$log" | sed 's/^.*Assets\//Assets\//' | head -20
  [ -f "$ROOT/test-output/bundles/parity.txt" ] && [ "$method" = LinuxBundleBuild.Build ] && grep -v "^  " "$ROOT/test-output/bundles/parity.txt"
  return $code
}
smoke() {
  local dir=${OUT_ARGS[1]:-$ROOT/builds/linux} home log code
  home=$(mktemp -d)
  log="$ROOT/test-output/${SMOKE_LOG:-linux-smoke}.log"
  echo "Smoke test: $dir/legends.x86_64 -smoketest (config: $home, log: $log)"
  XDG_CONFIG_HOME="$home" timeout 600 "$dir/legends.x86_64" -batchmode -nographics -smoketest "$@" -logFile "$log" >/dev/null 2>&1
  code=$?
  local bundles
  bundles=$(grep -c "^Loading AssetBundle: .* from: $dir/legends_Data/StreamingAssets/AssetBundles/Linux/" "$log")
  rm -rf "$home"
  echo "SMOKE bundles loaded=$bundles/8 player exit=$code"
  grep "^SMOKETEST" "$log" | grep -v "^SMOKETEST started"
  [ "$code" -eq 0 ] && [ "$bundles" -eq 8 ] && grep -q "^SMOKETEST PASS" "$log"
}
smoke_mods() {
  local mods code
  [ -f "$ROOT/ExportedProject/TestFixtures/ModsBundles/bundled/bundles/Linux/units.fixture-bundled" ] || run ModBundleFixtureBuild.Run mod-bundle-fixtures || return 1
  mods=$(mktemp -d)
  cp -r "$ROOT/ExportedProject/TestFixtures/ModsCSharp/good" "$ROOT/ExportedProject/TestFixtures/ModsCSharp/uses-good" "$mods/"
  cp -r "$ROOT/ExportedProject/TestFixtures/ModsAssets/portraits" "$mods/"
  cp -r "$ROOT/ExportedProject/TestFixtures/ModsExtend/extend" "$mods/"
  cp -r "$ROOT/ExportedProject/TestFixtures/ModsMap/new-map" "$mods/"
  cp -r "$ROOT/ExportedProject/TestFixtures/ModsBoard/new-board" "$mods/"
  cp -r "$ROOT/ExportedProject/TestFixtures/ModsBundles/bundled" "$mods/"
  cp -r "$ROOT/ExportedProject/TestFixtures/ModsEditors/editor-units" "$mods/"
  cp -r "$ROOT/ExportedProject/TestFixtures/ModsEditors/editor-abilities" "$mods/"
  cp -r "$ROOT/ExportedProject/TestFixtures/ModsEditors/editor-encounters" "$mods/"
  cp -r "$ROOT/ExportedProject/TestFixtures/ModsEditors/editor-text" "$mods/"
  cp -r "$ROOT/ExportedProject/TestFixtures/ModsPackages/package-knight" "$mods/"
  cp -r "$ROOT/ExportedProject/TestFixtures/ModsHooks/hooks" "$mods/"
  cp -r "$ROOT/ExportedProject/TestFixtures/ModsRigs/baked-rig" "$ROOT/ExportedProject/TestFixtures/ModsRigs/minimal-character" "$ROOT/ExportedProject/TestFixtures/ModsRigs/minimal-flipbook-character" "$ROOT/ExportedProject/TestFixtures/ModsFlipbooks/blob" "$ROOT/ExportedProject/TestFixtures/ModsAbilities/minimal-abilities" "$ROOT/ExportedProject/TestFixtures/ModsEffects/minimal-effects" "$ROOT/ExportedProject/TestFixtures/ModsParticles/minimal-particles" "$ROOT/ExportedProject/TestFixtures/ModsBattlefields/minimal-battlefield" "$ROOT/ExportedProject/TestFixtures/ModsQuests/minimal-quest" "$ROOT/ExportedProject/TestFixtures/ModsAdventures/minimal-adventure" "$ROOT/ExportedProject/TestFixtures/ModsAdventures/example-atlas" "$ROOT/ExportedProject/TestFixtures/ModsParticleFiles/particle-files" "$mods/"
  smoke -smoketest-mods -mods "$mods"
  code=$?
  rm -rf "$mods"
  grep "^Mod scripts:" "$ROOT/test-output/${SMOKE_LOG:-linux-smoke}.log"
  return $code
}
case "$STEP" in
  bundles) run LinuxBundleBuild.Build linux-bundles ;;
  player) run LinuxPlayerBuild.Build linux-player ;;
  smoke) smoke ;;
  smoke-mods) smoke_mods ;;
  mod-bundles) run ModBundleFixtureBuild.Run mod-bundle-fixtures ;;
  all) run LinuxBundleBuild.Build linux-bundles && run LinuxPlayerBuild.Build linux-player && smoke ;;
  *) echo "usage: build-linux.sh [bundles|player|smoke|smoke-mods|mod-bundles|all] [--out DIR]" >&2; exit 64 ;;
esac
