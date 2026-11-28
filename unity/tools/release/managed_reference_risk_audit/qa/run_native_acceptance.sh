#!/usr/bin/env bash
set -euo pipefail
out=${1:?New protected private evidence root required}
[[ "$out" = /data/var/marketplace-account-setup/* && ! -e "$out" ]] || { echo 'Refuse existing or non-protected output'; exit 3; }
qa=$(cd -- "$(dirname "$0")" && pwd)
assets=$(cd "$qa/../Assets" && pwd)
unity=${UNITY_BIN:-/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity}
[[ -x "$unity" && -f "$assets/HPRManagedReferenceRisk/Editor/HprManagedReferenceRiskAudit.cs" ]]
mkdir -m 0700 "$out"
export HOME=/home/hans USER=hans LOGNAME=hans DISPLAY=${DISPLAY:-:1} XAUTHORITY=${XAUTHORITY:-/home/hans/.Xauthority}
export XDG_RUNTIME_DIR=${XDG_RUNTIME_DIR:-/run/user/1000} DBUS_SESSION_BUS_ADDRESS=${DBUS_SESSION_BUS_ADDRESS:-unix:path=/run/user/1000/bus} LP_NUM_THREADS=2
export HPR_MANAGED_RISK_ARCHIVE="$out/HPR_Managed_Reference_Recovery_Risk_PRIVATE.unitypackage"
export HPR_MANAGED_RISK_PREPARE_RECEIPT="$out/native-prepare-receipt.txt"
export HPR_MANAGED_RISK_VERIFY_RECEIPT="$out/native-verify-receipt.txt"
run(){
 stage=$1;shift;echo "HPR_MANAGED_RISK_STAGE $stage"
 timeout 480 "$unity" -batchmode -nographics -quit "$@" -logFile "$out/$stage.unity.log" > "$out/$stage.stdout" 2>&1 || {
   grep -E 'error CS[0-9]|Exception|HPR_MANAGED_RISK' "$out/$stage.unity.log" | tail -25 >&2 || true
   exit 4
 }
}
run author-create -createProject "$out/author"
cp -a "$assets/HPRManagedReferenceRisk" "$assets/HPRManagedReferenceRisk.meta" "$out/author/Assets/"
mkdir -p "$out/author/Assets/Editor"
cp "$qa/HprPrivateRiskNativeQa.cs" "$out/author/Assets/Editor/"
# The author-side private QA class also declares the later buyer verification
# method and therefore must compile against these fixture host types.
# Their copied location is OUTSIDE the narrowly exported buyer root.
for host in HprPrivateRiskAssetHost.cs HprPrivateRiskBehaviourHost.cs HprPrivateRiskStableData.cs; do
    cp "$qa/$host" "$out/author/Assets/"
done
run author-export -projectPath "$out/author" -executeMethod HprPrivateRiskNativeQa.Export
grep -q HPR_MANAGED_RISK_NATIVE_EXPORT_PASS "$out/author-export.unity.log"
python3 "$qa/verify_archive.py" "$HPR_MANAGED_RISK_ARCHIVE" "$assets" > "$out/archive-identity.json"
run buyer-create -createProject "$out/buyer"
run buyer-import -projectPath "$out/buyer" -importPackage "$HPR_MANAGED_RISK_ARCHIVE"
mkdir -p "$out/buyer/Assets/Editor" "$out/buyer/Assets/PrivateRiskQA"
cp "$qa/HprPrivateRiskNativeQa.cs" "$out/buyer/Assets/Editor/"
cp "$qa/HprPrivateRiskSetup.cs" "$out/buyer/Assets/Editor/"
for host in HprPrivateRiskAssetHost.cs HprPrivateRiskBehaviourHost.cs HprPrivateRiskStableData.cs; do
    cp "$qa/$host" "$out/buyer/Assets/PrivateRiskQA/"
done
cp "$qa/HprPrivateRiskVanishingType.cs" "$out/buyer/Assets/PrivateRiskQA/"
run buyer-prepare -projectPath "$out/buyer" -executeMethod HprPrivateRiskSetup.Prepare
grep -q HPR_MANAGED_RISK_NATIVE_PREPARE_PASS "$HPR_MANAGED_RISK_PREPARE_RECEIPT"
# Deliberately erase ONLY the two disposable fixture sources from this exact
# own private buyer after verified serialized state and prep receipt. Retained
# canonical repo qa copies are never deleted and the buyer package is intact.
for file in "$out/buyer/Assets/Editor/HprPrivateRiskSetup.cs" "$out/buyer/Assets/PrivateRiskQA/HprPrivateRiskVanishingType.cs"; do
    [[ -f "$file" && ! -L "$file" ]]
    cmp "$file" "$qa/$(basename "$file")"
    rm -- "$file"
    if [[ -f "$file.meta" && ! -L "$file.meta" ]]; then rm -- "$file.meta"; fi
done
run buyer-verify -projectPath "$out/buyer" -executeMethod HprPrivateRiskNativeQa.Verify
grep -q HPR_MANAGED_RISK_REAL_NATIVE_PASS "$HPR_MANAGED_RISK_VERIFY_RECEIPT"
cat "$HPR_MANAGED_RISK_VERIFY_RECEIPT"
echo HPR_MANAGED_RISK_NATIVE_BUYER_ACCEPTANCE_PASS
