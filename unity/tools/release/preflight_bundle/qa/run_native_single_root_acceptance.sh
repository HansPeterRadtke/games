#!/usr/bin/env bash
# Private author export and independent fresh buyer; broker admission required.
set -euo pipefail
test "$#" -eq 4
stage=$1
out=$2
work=$3
version=$4
qa=$(cd "$(dirname "$0")" && pwd)
release=$(cd "$qa/../.." && pwd)
unity="/data/apps/Unity/Hub/Editor/$version/Editor/Unity"
[[ "$stage" = /data/var/marketplace-account-setup/unity-producer-current/* &&
   "$out" = /data/var/marketplace-account-setup/unity-producer-current/* &&
   "$work" = /data/tmp/hpr-preflight-one-root-native-* &&
   -f "$stage/NATIVE_AUTHOR_STAGE_MANIFEST.json" && -x "$unity" &&
   ! -e "$out" && ! -e "$work" ]]
umask 077
mkdir "$out" "$work"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
export HPR_PREFLIGHT_BUNDLE_OUT="$out/HPR_Project_Preflight_Suite_PRIVATE.unitypackage"
export HPR_RENDER_PREPARE_RECEIPT="$out/render-prepare-receipt.txt"
export HPR_RENDER_VERIFY_RECEIPT="$out/render-verify-receipt.txt"
export HPR_ANIM_QA_OUT="$out/animator-native-qa"
export HPR_PREFLIGHT_QA_OUT="$out/combined-project-preflight-qa"
make_project(){
  mkdir -p "$1/Assets" "$1/Packages" "$1/ProjectSettings"
  printf '{"dependencies":{}}\n' >"$1/Packages/manifest.json"
  printf 'm_EditorVersion: %s\n' "$version" >"$1/ProjectSettings/ProjectVersion.txt"
}
run(){
  local name=$1;shift
  echo "SINGLE_ROOT_NATIVE_STAGE $name"
  test "$(df -PB1 /data | awk 'NR==2 {print $4}')" -ge $((40*1024*1024*1024))
  timeout 300 "$unity" -batchmode -nographics -quit "$@" -logFile "$out/$name.unity.log" >"$out/$name.stdout" 2>&1 || {
    grep -n -A4 -B3 -E 'error CS|Exception|HPR_.*FAIL|HPR_.*QA:' "$out/$name.unity.log" | tail -60 >&2 || true
    exit 5
  }
}
make_project "$work/author"
cp -a "$stage/Assets/." "$work/author/Assets/"
mkdir "$work/author/Assets/Editor"
cp "$qa/HprProjectPreflightSingleRootQa.cs" "$qa/HprProjectPreflightNativeQa.cs" "$work/author/Assets/Editor/"
run author-export -projectPath "$work/author" -executeMethod HprProjectPreflightSingleRootQa.Export
grep -q 'HPR_SINGLE_ROOT_NATIVE_EXPORT_PASS' "$out/author-export.unity.log"
make_project "$work/buyer"
run buyer-import -projectPath "$work/buyer" -importPackage "$HPR_PREFLIGHT_BUNDLE_OUT"
python3 -B "$qa/prepare_single_root_native_stage.py" verify --stage "$stage" --archive "$HPR_PREFLIGHT_BUNDLE_OUT" --buyer "$work/buyer" --receipt "$out/exact-native-buyer-identity.json"
mkdir -p "$work/buyer/Assets/Editor" "$work/buyer/Assets/HPRPrivateShaderQA"
cp "$release/render_readiness_audit/qa/HprRenderPrivateNativeQa.cs" \
   "$release/animator_contract_audit/qa/HprAnimatorContractNativeQa.cs" \
   "$qa/HprProjectPreflightSingleRootQa.cs" "$qa/HprProjectPreflightNativeQa.cs" "$work/buyer/Assets/Editor/"
cp "$qa/HprPrivateRuntimeInputProbe.cs" "$work/buyer/Assets/"
cp "$release/render_readiness_audit/qa/HprPrivateDisposable.shader" "$work/buyer/Assets/HPRPrivateShaderQA/"
run buyer-render-prepare -projectPath "$work/buyer" -executeMethod HprRenderPrivateNativeQa.Prepare
grep -q '^HPR_RENDER_PREPARE_NATIVE_PASS' "$HPR_RENDER_PREPARE_RECEIPT"
shader="$work/buyer/Assets/HPRPrivateShaderQA/HprPrivateDisposable.shader"
test -f "$shader" && test ! -L "$shader"
cmp "$shader" "$release/render_readiness_audit/qa/HprPrivateDisposable.shader"
rm -- "$shader"
if test -f "$shader.meta" && test ! -L "$shader.meta";then rm -- "$shader.meta";fi
run buyer-render-verify -projectPath "$work/buyer" -executeMethod HprRenderPrivateNativeQa.Verify
grep -q '^HPR_RENDER_READINESS_REAL_NATIVE_PASS' "$HPR_RENDER_VERIFY_RECEIPT"
run buyer-animator -projectPath "$work/buyer" -executeMethod HprAnimatorContractNativeQa.Run
grep -q '^native_qa=PASS' "$HPR_ANIM_QA_OUT/receipt.txt"
run buyer-combined -projectPath "$work/buyer" -executeMethod HprProjectPreflightSingleRootQa.Buyer
grep -q 'HPR_SINGLE_ROOT_NATIVE_BUYER_PASS' "$out/buyer-combined.unity.log"
grep -q '^real_saved_shader_and_empty_material_slot_in_combined_bundle=PASS' "$HPR_PREFLIGHT_QA_OUT/receipt.txt"
python3 -B "$qa/prepare_single_root_native_stage.py" verify --stage "$stage" --archive "$HPR_PREFLIGHT_BUNDLE_OUT" --buyer "$work/buyer" --receipt "$out/exact-native-buyer-identity-after.json"
echo HPR_PREFLIGHT_ONE_ROOT_NATIVE_AUTHOR_BUYER_PASS
