#!/usr/bin/env bash
# Builds the Windows version: the asset bundles for StandaloneWindows64 (builds/bundles-windows),
# then the player (builds/windows, with those bundles in place of the shipped ones), and smoke-tests it through Proton.
# Usage: tools/build-windows.sh [bundles|player|smoke|smoke-mods|mod-bundles|all] [--out DIR]
#   bundles: every bundle for StandaloneWindows64 (LinuxBundleBuild.BuildWindows), into builds/bundles-windows.
#   player:  the player into DIR (default: builds/windows), its StreamingAssets holding only the built Windows bundles.
#   smoke:   the built player run windowless through Proton (-batchmode -nographics -smoketest), in a throwaway Wine
#            prefix and silent: the steps of build-linux.sh's smoke, and all 8 Windows bundles loaded. Needs Proton
#            (LOKR_PROTON, default Steam's Proton - Experimental) and an X display (LOKR_DISPLAY, default :99, e.g.
#            Xvfb :99). Rendering is not checked.
#   smoke-mods: the smoke test with the fixture mods (build-linux.sh's list) in a throwaway folder (-smoketest-mods
#            -mods DIR), their asset bundles for Windows built first (mod-bundles) when missing.
#   mod-bundles: builds the fixture mods' asset bundles for Windows (TestFixtures/ModsBundles/*/bundles/Windows).
#   all:     bundles, player, smoke (the default).
# SMOKE_LOG=name logs a smoke run to test-output/name.log (default windows-smoke).
# Exit code 0 on success, 1 otherwise. The Editor must not have the project open.
set -u
STEP=${1:-all}
OUT_ARGS=()
[ "${2:-}" = "--out" ] && OUT_ARGS=(-out "$(mkdir -p "$3" && cd "$3" && pwd)")
ROOT=$(cd "$(dirname "$0")/.." && pwd)
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/2020.3.18f1/Editor/Unity}"
STEAM="$HOME/.local/share/Steam"
PROTON="${LOKR_PROTON:-$STEAM/steamapps/common/Proton - Experimental}"
mkdir -p "$ROOT/test-output"
run() {
  local method=$1 log="$ROOT/test-output/$2.log"
  echo "Running $method (log: $log)"
  DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 "$UNITY" -batchmode -projectPath "$ROOT/ExportedProject" -executeMethod "$method" "${OUT_ARGS[@]}" -logFile "$log" >/dev/null 2>&1
  local code=$?
  grep -E "BUNDLE_PLAN|PLAYER_BUILD|_FAILED|error CS" "$log" | sed 's/^.*Assets\//Assets\//' | head -20
  return $code
}
smoke() {
  local dir=${OUT_ARGS[1]:-$ROOT/builds/windows} prefix log code bundles
  prefix=$(mktemp -d)
  log="$ROOT/test-output/${SMOKE_LOG:-windows-smoke}.log"
  rm -f "$log"
  echo "Smoke test: $dir/legends.exe -smoketest through Proton (prefix: $prefix, log: $log)"
  STEAM_COMPAT_CLIENT_INSTALL_PATH="$STEAM" STEAM_COMPAT_DATA_PATH="$prefix" DISPLAY="${LOKR_DISPLAY:-:99}" \
    PROTON_USE_WINED3D=1 PULSE_SERVER=unix:/nonexistent WINEDLLOVERRIDES="winealsa.drv=d;wineoss.drv=d" \
    timeout 900 "$PROTON/proton" run "$dir/legends.exe" -batchmode -nographics -smoketest "$@" -logFile "Z:$log" >/dev/null 2>&1
  code=$?
  WINEPREFIX="$prefix/pfx" "$PROTON/files/bin/wineserver" -k 2>/dev/null
  bundles=$(grep -c "^Loading AssetBundle: .* from: .*StreamingAssets/AssetBundles/Windows/" "$log" 2>/dev/null)
  rm -rf "$prefix"
  echo "SMOKE bundles loaded=$bundles/8 player exit=$code"
  grep "^SMOKETEST" "$log" 2>/dev/null | grep -v "^SMOKETEST started"
  [ "$code" -eq 0 ] && [ "$bundles" -eq 8 ] && grep -q "^SMOKETEST PASS" "$log"
}
smoke_mods() {
  local mods code fixtures="$ROOT/ExportedProject/TestFixtures"
  [ -f "$fixtures/ModsBundles/bundled/bundles/Windows/units.fixture-bundled" ] || run ModBundleFixtureBuild.RunWindows windows-mod-bundle-fixtures || return 1
  mods=$(mktemp -d)
  for fixture in ModsCSharp/good ModsCSharp/uses-good ModsAssets/portraits ModsExtend/extend ModsMap/new-map ModsBoard/new-board ModsBundles/bundled ModsEditors/editor-units ModsEditors/editor-abilities ModsEditors/editor-encounters ModsEditors/editor-text ModsPackages/package-knight ModsHooks/hooks ModsRigs/baked-rig ModsRigs/minimal-character ModsRigs/minimal-flipbook-character ModsFlipbooks/blob ModsAbilities/minimal-abilities ModsEffects/minimal-effects ModsParticles/minimal-particles ModsBattlefields/minimal-battlefield ModsQuests/minimal-quest ModsAdventures/minimal-adventure ModsAdventures/example-atlas ModsParticleFiles/particle-files; do
    cp -r "$fixtures/$fixture" "$mods/"
  done
  SMOKE_LOG=${SMOKE_LOG:-windows-smoke-mods} smoke -smoketest-mods -mods "Z:$mods"
  code=$?
  rm -rf "$mods"
  grep "^Mod scripts:" "$ROOT/test-output/${SMOKE_LOG:-windows-smoke-mods}.log"
  return $code
}
case "$STEP" in
  bundles) run LinuxBundleBuild.BuildWindows windows-bundles ;;
  player) run WindowsPlayerBuild.Build windows-player ;;
  smoke) smoke ;;
  smoke-mods) smoke_mods ;;
  mod-bundles) run ModBundleFixtureBuild.RunWindows windows-mod-bundle-fixtures ;;
  all) run LinuxBundleBuild.BuildWindows windows-bundles && run WindowsPlayerBuild.Build windows-player && smoke ;;
  *) echo "unknown step $STEP"; exit 1 ;;
esac
