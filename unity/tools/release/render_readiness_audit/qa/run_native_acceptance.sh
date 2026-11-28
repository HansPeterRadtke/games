#!/usr/bin/env bash
# Private fixed-scope author/export => clean buyer/import => genuine lost-shader test.
# No customer project, provider action or other worker resource is touched.
set -euo pipefail
out=${1:?Fresh protected private QA output directory required}
[[ "$out" = /data/var/marketplace-account-setup/unity-producer-current/* && ! -e "$out" ]] || {
 echo 'Existing or outside-project test path refused'; exit 3;
}
qa=$(cd -- "$(dirname "$0")" && pwd)
source=$(cd -- "$qa/../Assets" && pwd)
unity=${UNITY_BIN:-/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity}
[[ -x "$unity" && -f "$source/HPRRenderReadiness/Editor/HprRenderReadinessAudit.cs" ]]
mkdir -m 0700 "$out"
export HOME=/home/hans USER=hans LOGNAME=hans DISPLAY=${DISPLAY:-:1} XAUTHORITY=${XAUTHORITY:-/home/hans/.Xauthority}
export XDG_RUNTIME_DIR=${XDG_RUNTIME_DIR:-/run/user/1000} DBUS_SESSION_BUS_ADDRESS=${DBUS_SESSION_BUS_ADDRESS:-unix:path=/run/user/1000/bus} LP_NUM_THREADS=2
export HPR_RENDER_ARCHIVE="$out/HPR_Rendering_Readiness_PRIVATE.unitypackage"
export HPR_RENDER_PREPARE_RECEIPT="$out/native-prepare-receipt.txt"
export HPR_RENDER_VERIFY_RECEIPT="$out/native-verify-receipt.txt"
run(){
 stage=$1;shift;echo "HPR_RENDER_NATIVE_STAGE $stage"
 timeout 480 "$unity" -batchmode -nographics -quit "$@" -logFile "$out/$stage.unity.log" > "$out/$stage.stdout" 2>&1 || {
    grep -n -A6 -B2 -E 'error CS[0-9]|HPR_RENDER|Exception|QA:' "$out/$stage.unity.log" | tail -32 >&2 || true
    exit 5
 }
}
run author-create -createProject "$out/author"
cp -a "$source/HPRRenderReadiness" "$source/HPRRenderReadiness.meta" "$out/author/Assets/"
mkdir -p "$out/author/Assets/Editor"
cp "$qa/HprRenderPrivateNativeQa.cs" "$out/author/Assets/Editor/"
run author-export -projectPath "$out/author" -executeMethod HprRenderPrivateNativeQa.Export
grep -q HPR_RENDER_READINESS_NATIVE_EXPORT_PASS "$out/author-export.unity.log"
python3 "$qa/verify_archive.py" "$HPR_RENDER_ARCHIVE" "$source/HPRRenderReadiness" > "$out/source-and-archive-identity.json"
run buyer-create -createProject "$out/buyer"
run buyer-import -projectPath "$out/buyer" -importPackage "$HPR_RENDER_ARCHIVE"
mkdir -p "$out/buyer/Assets/Editor" "$out/buyer/Assets/HPRPrivateShaderQA"
cp "$qa/HprRenderPrivateNativeQa.cs" "$out/buyer/Assets/Editor/"
cp "$qa/HprPrivateDisposable.shader" "$out/buyer/Assets/HPRPrivateShaderQA/HprPrivateDisposable.shader"
run buyer-prepare -projectPath "$out/buyer" -executeMethod HprRenderPrivateNativeQa.Prepare
grep -q '^HPR_RENDER_PREPARE_NATIVE_PASS' "$HPR_RENDER_PREPARE_RECEIPT"
shader="$out/buyer/Assets/HPRPrivateShaderQA/HprPrivateDisposable.shader"
[[ -f "$shader" && ! -L "$shader" ]]
cmp "$shader" "$qa/HprPrivateDisposable.shader"
# Remove ONLY the copy of our original disposable QA Shader source from
# this exact synthetic buyer project, never originals or buyer assets.
rm -- "$shader"
if [[ -f "$shader.meta" && ! -L "$shader.meta" ]];then rm -- "$shader.meta";fi
run buyer-verify -projectPath "$out/buyer" -executeMethod HprRenderPrivateNativeQa.Verify
grep -q '^HPR_RENDER_READINESS_REAL_NATIVE_PASS' "$HPR_RENDER_VERIFY_RECEIPT"
grep -q '^original_material_prefab_and_manifest_sha_unchanged=PASS' "$HPR_RENDER_VERIFY_RECEIPT"
echo HPR_RENDER_READINESS_FRESH_NATIVE_BUYER_ACCEPTANCE_PASS
cat "$HPR_RENDER_VERIFY_RECEIPT"
