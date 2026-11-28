#!/usr/bin/env bash
# PRIVATE author/export -> fresh buyer/import -> genuine saved render/Animator/
# Input integrated Project Preflight QA. No external upload/terms/account effects.
set -euo pipefail
out=${1:?Fresh protected Unity buyer QA output required}
[[ "$out" = /data/var/marketplace-account-setup/unity-producer-current/* && ! -e "$out" ]] || {
 echo 'Refusing existing or external source destination';exit 3;
}
qa=$(cd -- "$(dirname "$0")" && pwd)
source=$(cd -- "$qa/../.." && pwd)
unity=${UNITY_BIN:-/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity}
[[ -x "$unity" ]]
mkdir -m 0700 "$out"
export HOME=/home/hans USER=hans LOGNAME=hans DISPLAY=${DISPLAY:-:1} XAUTHORITY=${XAUTHORITY:-/home/hans/.Xauthority}
export XDG_RUNTIME_DIR=${XDG_RUNTIME_DIR:-/run/user/1000} DBUS_SESSION_BUS_ADDRESS=${DBUS_SESSION_BUS_ADDRESS:-unix:path=/run/user/1000/bus} LP_NUM_THREADS=2
export HPR_PREFLIGHT_BUNDLE_OUT="$out/HPR_Project_Preflight_Four_Module_PRIVATE.unitypackage"
export HPR_RENDER_PREPARE_RECEIPT="$out/render-prepare-receipt.txt"
export HPR_RENDER_VERIFY_RECEIPT="$out/render-verify-receipt.txt"
export HPR_ANIM_QA_OUT="$out/animator-native-qa"
export HPR_PREFLIGHT_QA_OUT="$out/combined-project-preflight-qa"
run(){
 step=$1;shift;echo "HPR_FOUR_MODULE_PREFLIGHT_STAGE $step"
 timeout 480 "$unity" -batchmode -nographics -quit "$@" -logFile "$out/$step.unity.log" > "$out/$step.stdout" 2>&1 || {
  grep -n -A6 -B2 -E 'error CS[0-9]|HPR_(PREFLIGHT|RENDER|ANIM)|Exception|QA:' "$out/$step.unity.log" | tail -35 >&2 || true
  exit 5
 }
}
run author-create -createProject "$out/author"
for module in input_readiness_audit/HPRInputReadiness animator_contract_audit/HPRAnimatorContract render_readiness_audit/HPRRenderReadiness preflight_bundle/HPRProjectPreflight;do
 product=${module%%/*}
 name=${module##*/}
 root="$source/$product/Assets/$name"
 [[ -d "$root" && -f "$root.meta" ]]
 cp -a "$root" "$root.meta" "$out/author/Assets/"
done
mkdir -p "$out/author/Assets/Editor"
cp "$qa/HprProjectPreflightExporter.cs" "$out/author/Assets/Editor/"
run author-export -projectPath "$out/author" -executeMethod HprProjectPreflightExporter.Run
grep -q 'HPR_PROJECT_PREFLIGHT_BUNDLE_EXPORTED' "$out/author-export.unity.log"
run buyer-create -createProject "$out/buyer"
run buyer-import -projectPath "$out/buyer" -importPackage "$HPR_PREFLIGHT_BUNDLE_OUT"
python3 "$qa/check_bundle_identity.py" --archive "$HPR_PREFLIGHT_BUNDLE_OUT" --project "$out/buyer" --receipt "$out/exact-four-module-buyer-archive-identity.json" > "$out/exact-four-module-buyer-archive-identity.stdout"
mkdir -p "$out/buyer/Assets/Editor" "$out/buyer/Assets/HPRPrivateShaderQA"
cp "$source/render_readiness_audit/qa/HprRenderPrivateNativeQa.cs" "$out/buyer/Assets/Editor/"
cp "$source/animator_contract_audit/qa/HprAnimatorContractNativeQa.cs" "$out/buyer/Assets/Editor/"
cp "$qa/HprProjectPreflightNativeQa.cs" "$out/buyer/Assets/Editor/"
# Input Readiness scans ordinary runtime C# files, not only Editor-only QA.
# This harmless synthetic source exists only under the disposable buyer's
# Assets/ folder, outside the exact four shipped vendor module roots.
cp "$qa/HprPrivateRuntimeInputProbe.cs" "$out/buyer/Assets/HprPrivateRuntimeInputProbe.cs"
cp "$source/render_readiness_audit/qa/HprPrivateDisposable.shader" "$out/buyer/Assets/HPRPrivateShaderQA/HprPrivateDisposable.shader"
run buyer-render-prepare -projectPath "$out/buyer" -executeMethod HprRenderPrivateNativeQa.Prepare
grep -q '^HPR_RENDER_PREPARE_NATIVE_PASS' "$HPR_RENDER_PREPARE_RECEIPT"
shader="$out/buyer/Assets/HPRPrivateShaderQA/HprPrivateDisposable.shader"
[[ -f "$shader" && ! -L "$shader" ]]
cmp "$shader" "$source/render_readiness_audit/qa/HprPrivateDisposable.shader"
rm -- "$shader"
if [[ -f "$shader.meta" && ! -L "$shader.meta" ]];then rm -- "$shader.meta";fi
run buyer-render-verify -projectPath "$out/buyer" -executeMethod HprRenderPrivateNativeQa.Verify
grep -q '^HPR_RENDER_READINESS_REAL_NATIVE_PASS' "$HPR_RENDER_VERIFY_RECEIPT"
run buyer-animator-native -projectPath "$out/buyer" -executeMethod HprAnimatorContractNativeQa.Run
grep -q '^native_qa=PASS' "$HPR_ANIM_QA_OUT/receipt.txt"
grep -q '^six_native_bool_float_int_contradictions=PASS' "$HPR_ANIM_QA_OUT/receipt.txt"
run buyer-combined-native -projectPath "$out/buyer" -executeMethod HprProjectPreflightNativeQa.Run
grep -q '^real_saved_shader_and_empty_material_slot_in_combined_bundle=PASS' "$HPR_PREFLIGHT_QA_OUT/receipt.txt"
grep -q '^material_scope_does_not_narrow_input_animator=PASS' "$HPR_PREFLIGHT_QA_OUT/receipt.txt"
grep -q '^invalid_material_scope_fails_closed=PASS' "$HPR_PREFLIGHT_QA_OUT/receipt.txt"
grep -q '^combined_json_create_only_outside_project=PASS' "$HPR_PREFLIGHT_QA_OUT/receipt.txt"
# The final scan must not mutate any previously generated original buyer data.
grep -q '^original_material_prefab_and_manifest_sha_unchanged=PASS' "$HPR_RENDER_VERIFY_RECEIPT"
cat "$HPR_PREFLIGHT_QA_OUT/receipt.txt"
echo HPR_PROJECT_PREFLIGHT_FOUR_MODULE_REAL_NATIVE_BUYER_ACCEPTANCE_PASS
