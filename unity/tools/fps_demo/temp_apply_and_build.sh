#!/usr/bin/env bash
# Native work must be separately licensed and admitted. Never publish results
# back into the original saved project; that is a distinct reviewed operation.
set -euo pipefail
script_dir=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
if [[ "$#" != 1 || "$1" != --run-native ]]; then
  echo "Create and verify an independent project with sync_temp_project.sh first. Native invocation requires explicit --run-native and an authorized licensed editor job." >&2
  exit 2
fi
: "${TEMP_PROJECT:?Provide the exact newly created independent TEMP_PROJECT}"
[[ "$TEMP_PROJECT" = /* ]] || { echo "TEMP_PROJECT must be absolute" >&2; exit 2; }
UNITY_BIN="${UNITY_BIN:-/data/apps/Unity/Hub/Editor/6000.4.0f1/Editor/Unity}"
[[ -x "$UNITY_BIN" ]] || { echo "Editor executable unavailable" >&2; exit 2; }
# This proves exact pre-editor receipt equality only; it is not license or
# broker approval. The caller must hold those separately before invocation.
python3 -B "$script_dir/prepare_isolated_project.py" verify --destination "$TEMP_PROJECT"
# Never clear lockfiles or automatically copy assets/builds over the original.
# Run under the current admitted owner identity, not an implicit sudo hop.
"$UNITY_BIN" -batchmode -nographics -projectPath "$TEMP_PROJECT" -executeMethod HPR.ThirdPartyAssetIntegrator.ApplySelectedLocalPacksFromBatch -quit -logFile -
if [[ -e "$TEMP_PROJECT/Temp/UnityLockfile" || -L "$TEMP_PROJECT/Temp/UnityLockfile" ]]; then
  echo "UnityLockfile remains; do not clear it or start another editor." >&2
  exit 2
fi
"$UNITY_BIN" -batchmode -nographics -projectPath "$TEMP_PROJECT" -executeMethod HPR.SceneBootstrap.BuildLinux -quit -logFile -
test -f "$TEMP_PROJECT/Assets/Scenes/Gameplay.unity"
test -x "$TEMP_PROJECT/Build/Linux/FPSDemo.x86_64"
echo "Private candidate only: $TEMP_PROJECT"
echo "No source promotion performed. Review exact changed source and build separately."
