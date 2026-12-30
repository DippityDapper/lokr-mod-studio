#!/usr/bin/env bash
# Our own bundle, lokr-modding (docs/modding/shader-presets.md): only our work (the shader presets, particle materials,
# effect prefabs, interface pieces), built for the native Linux build and the no-Unity Windows copy, and checked to hold
# nothing of the game's before it ships with the builder.
# Usage: tools/own-bundle.sh build|check|all [GAME_DATA]
#   build: Unity (batch) runs OwnBundleBuild.Build: makes the sources in ExportedProject/Assets/OwnBundle, refuses any
#          that are or use the game's, builds own-bundle/Linux/lokr-modding and own-bundle/Windows/lokr-modding.
#   check: the unityless patcher's own-bundle-check on both: every object listed into own-bundle/<platform>/contents.txt,
#          refused when any is the game's (a reference outside Unity's built-ins, a script, a game name or a game
#          object's data). GAME_DATA is the Steam game's legends_Data (read only; found through Steam's library
#          folders when not given).
#   all:   build, then check (the default).
# Exit code 0 on success, 1 otherwise. The Editor must not have the project open for build.
set -u
STEP=${1:-all}
ROOT=$(cd "$(dirname "$0")/.." && pwd)
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/2020.3.18f1/Editor/Unity}"
mkdir -p "$ROOT/test-output"
build() {
  local log="$ROOT/test-output/own-bundle-build.log"
  echo "Building our bundle (log: $log)"
  DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 "$UNITY" -batchmode -projectPath "$ROOT/ExportedProject" -executeMethod OwnBundleBuild.Build -logFile "$log" >/dev/null 2>&1
  local code=$?
  grep -E "OWN_BUNDLE|error CS|Shader error" "$log" | sed 's/^.*Assets\//Assets\//' | head -30
  return $code
}
game_data() {
  [ -n "${1:-}" ] && { echo "$1"; return; }
  local steam="$HOME/.local/share/Steam" library
  for library in "$steam/steamapps" $(grep -o '"path"[[:space:]]*"[^"]*"' "$steam/steamapps/libraryfolders.vdf" 2>/dev/null | sed 's/.*"\([^"]*\)"$/\1\/steamapps/'); do
    [ -f "$library/common/Legends of Kingdom Rush/legends_Data/globalgamemanagers" ] && { echo "$library/common/Legends of Kingdom Rush/legends_Data"; return; }
  done
}
check() {
  local data patcher="$ROOT/test-output/own-bundle-patcher" code=0 platform
  data=$(game_data "${1:-}")
  [ -d "$data" ] || { echo "the game's legends_Data wasn't found; give it as GAME_DATA"; return 1; }
  (cd "$ROOT/tools/unityless/patcher" && dotnet build -o "$patcher" -p:BaseIntermediateOutputPath="$patcher/obj/" >/dev/null 2>&1) || { echo "the patcher didn't build"; return 1; }
  for platform in Linux Windows; do
    echo "Checking own-bundle/$platform/lokr-modding against $data"
    DOTNET_ROLL_FORWARD=LatestMajor "$patcher/unityless-patcher" own-bundle-check "$ROOT/own-bundle/$platform/lokr-modding" "$data" "$ROOT/own-bundle/$platform/contents.txt" || code=1
  done
  return $code
}
case "$STEP" in
  build) build ;;
  check) check "${2:-}" ;;
  all) build && check "${2:-}" ;;
  *) echo "unknown step $STEP (build, check or all)" >&2; exit 2 ;;
esac
