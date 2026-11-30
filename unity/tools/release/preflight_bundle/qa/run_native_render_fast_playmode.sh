#!/usr/bin/env bash
# Private only; prove real Edit->Play->Edit with Domain Reload disabled.
set -euo pipefail
out=${1:?Already accepted independent native Unity6 buyer project required}
[[ "$out" = /data/var/marketplace-account-setup/unity-producer-current/* &&
   -f "$out/combined-project-preflight-qa/receipt.txt" ||
   "$out" = /data/var/marketplace-account-setup/unity-producer-current/* &&
   -f "$out/combined-project-preflight-qa-with-runtime-fixture/receipt.txt" ]]
project="${2:-$out/buyer}"
if [[ "$project" != "$out/buyer" ]]; then
  [[ "$project" = /data/tmp/hpr-preflight-one-root-native-*/buyer && -f "$out/exact-native-buyer-identity-after.json" ]]
fi
source=$(cd -- "$(dirname "$0")" && pwd)/HprProjectPreflightRenderingFastPlaymode.cs
unity=/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity
receipt="$out/native-render-domain-reload-disabled-receipt.txt"
log="$out/native-render-domain-reload-disabled.unity.log"
[[ -f "$project/Assets/HPRProjectPreflight/Editor/HprProjectPreflightWindow.cs" ||
   -f "$project/Assets/HPRProjectPreflightSuite/HPRProjectPreflight/Editor/HprProjectPreflightWindow.cs" ]]
test -f "$project/Assets/HPRPrivateRenderQA/TemporaryShader.mat"
test -f "$project/Assets/HprAnimatorQaImpossible.controller"
test -s "$project/Assets/HprPrivateRuntimeInputProbe.cs"
test -x "$unity"
test ! -e "$receipt" && test ! -e "$log"
if ps -eo comm | grep -qx Unity;then echo 'Other Unity Editor running, not launching';exit 4;fi
if [[ ! -e "$project/Assets/Editor/HprProjectPreflightRenderingFastPlaymode.cs" ]];then
  cp "$source" "$project/Assets/Editor/HprProjectPreflightRenderingFastPlaymode.cs"
else
  cmp "$source" "$project/Assets/Editor/HprProjectPreflightRenderingFastPlaymode.cs"
fi
export HOME=/home/hans USER=hans LOGNAME=hans DISPLAY=:1 XAUTHORITY=/home/hans/.Xauthority XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
export HPR_PROJECT_PREFLIGHT_RENDER_FAST_PLAY_RECEIPT="$receipt"
# Deliberately no -quit: test exits only after observing true Unity state
# changes and restoring Editor settings, or returns a failure.
timeout 300 "$unity" -batchmode -nographics -projectPath "$project" -executeMethod HprProjectPreflightRenderingFastPlaymode.Run -logFile "$log" >"$out/native-render-domain-reload-disabled.stdout" 2>&1 || {
 grep -n -A5 -B2 -E 'HPR_PROJECT_PREFLIGHT_RENDER_FAST_PLAY_QA_FAIL|error CS[0-9]|InvalidOperationException' "$log" | tail -24 >&2 || true
 exit 5
}
test -s "$receipt"
grep -q '^HPR_PROJECT_PREFLIGHT_RENDER_DOMAIN_RELOAD_DISABLED_PASS' "$receipt"
grep -q '^entered_play=1' "$receipt"
grep -q '^returned_edit=1' "$receipt"
grep -q '^actual_three_module_rendering_input_animator_scan_in_both_states=PASS' "$receipt"
grep -q '^original_7_saved_rendering_animator_assets_and_manifest_unchanged=PASS' "$receipt"
cat "$receipt"
echo HPR_PROJECT_PREFLIGHT_REAL_UNITY6_DOMAIN_RELOAD_DISABLED_ACCEPTANCE_PASS
