#!/usr/bin/env bash
# PRIVATE first-party three-module fixed-scope Unity release candidate QA.
# Never send a provider action or ship test helper classes.
set -euo pipefail
out=${1:?Fresh private evidence root required}
[[ "$out" = /data/var/marketplace-account-setup/unity-producer-current/* && ! -e "$out" ]] || {
 echo 'Refusing existing or out-of-project QA path'; exit 3;
}
qa=$(cd -- "$(dirname "$0")" && pwd)
release=$(cd "$qa/../.." && pwd)
unity=${UNITY_BIN:-/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity}
[[ -x "$unity" ]]
mkdir -m 0700 "$out"
export HOME=/home/hans USER=hans LOGNAME=hans DISPLAY=${DISPLAY:-:1} XAUTHORITY=${XAUTHORITY:-/home/hans/.Xauthority} XDG_RUNTIME_DIR=${XDG_RUNTIME_DIR:-/run/user/1000} DBUS_SESSION_BUS_ADDRESS=${DBUS_SESSION_BUS_ADDRESS:-unix:path=/run/user/1000/bus} LP_NUM_THREADS=2
export HPR_ANIMATION_GATE_ARCHIVE="$out/HPR_Animation_Release_Gate_PRIVATE.unitypackage"
export HPR_ANIM_QA_OUT="$out/animator-native-qa"
export HPR_EVENT_AUDIT_RECEIPT="$out/event-native-receipt.txt"
export HPR_ANIMATION_GATE_INTEGRATION_RECEIPT="$out/integration-native-receipt.txt"
run(){
 step=$1;shift
 echo "HPR_ANIMATION_RELEASE_NATIVE_STAGE $step"
 timeout 480 "$unity" -batchmode -nographics -quit "$@" -logFile "$out/$step.unity.log" > "$out/$step.stdout" 2>&1 || {
   grep -n -A5 -B2 -E 'error CS[0-9]|Exception|HPR_ANIM|QA:' "$out/$step.unity.log" | tail -34 >&2 || true
   exit 5
 }
}
run author-create -createProject "$out/author"
for vendor in animator_contract_audit/HPRAnimatorContract animation_event_receiver_audit/HPRAnimationEventAudit animation_release_gate/HPRAnimationReleaseGate;do
 dir=${vendor%%/*}
 name=${vendor##*/}
 source="$release/$dir/Assets/$name"
 [[ -d "$source" && -f "$source.meta" ]]
 cp -a "$source" "$source.meta" "$out/author/Assets/"
done
mkdir -p "$out/author/Assets/Editor"
cp "$qa/HprAnimationReleaseGateExport.cs" "$out/author/Assets/Editor/"
run author-export -projectPath "$out/author" -executeMethod HprAnimationReleaseGateExport.Run
grep -q 'HPR_ANIMATION_RELEASE_GATE_NATIVE_EXPORT_PASS' "$out/author-export.unity.log"
python3 "$qa/verify_archive.py" "$HPR_ANIMATION_GATE_ARCHIVE" \
 "$release/animator_contract_audit/Assets/HPRAnimatorContract" \
 "$release/animation_event_receiver_audit/Assets/HPRAnimationEventAudit" \
 "$release/animation_release_gate/Assets/HPRAnimationReleaseGate" > "$out/source-and-archive-identity.json"
run buyer-create -createProject "$out/buyer"
run buyer-import -projectPath "$out/buyer" -importPackage "$HPR_ANIMATION_GATE_ARCHIVE"
# Preserve the buyer's exact installed vendor asset and GUID state before
# allowing any synthetic QA files. QA scripts are outside all three roots.
mkdir -p "$out/buyer/Assets/Editor" "$out/buyer/Assets/PrivateAnimationGateQA"
cp "$release/animation_event_receiver_audit/qa/HprEventAuditFixtureReceiver.cs" "$out/buyer/Assets/PrivateAnimationGateQA/"
cp "$release/animation_event_receiver_audit/qa/HprEventAuditNativeQa.cs" "$out/buyer/Assets/Editor/"
cp "$release/animator_contract_audit/qa/HprAnimatorContractNativeQa.cs" "$out/buyer/Assets/Editor/"
cp "$qa/HprAnimationReleaseGateNativeQa.cs" "$out/buyer/Assets/Editor/"
run buyer-event-qa -projectPath "$out/buyer" -executeMethod HprEventAuditNativeQa.Run
grep -q '^HPR_ANIMATION_EVENT_REAL_NATIVE_PASS' "$HPR_EVENT_AUDIT_RECEIPT"
run buyer-animator-qa -projectPath "$out/buyer" -executeMethod HprAnimatorContractNativeQa.Run
grep -q '^native_qa=PASS' "$HPR_ANIM_QA_OUT/receipt.txt"
grep -q '^six_native_bool_float_int_contradictions=PASS' "$HPR_ANIM_QA_OUT/receipt.txt"
run buyer-combined-qa -projectPath "$out/buyer" -executeMethod HprAnimationReleaseGateNativeQa.Run
grep -q '^HPR_ANIMATION_RELEASE_GATE_REAL_NATIVE_PASS' "$HPR_ANIMATION_GATE_INTEGRATION_RECEIPT"
grep -q '^six_real_impossible_transition_condition_findings=PASS' "$HPR_ANIMATION_GATE_INTEGRATION_RECEIPT"
grep -q '^all_original_source_assets_and_manifest_sha_unchanged=PASS' "$HPR_ANIMATION_GATE_INTEGRATION_RECEIPT"
echo HPR_ANIMATION_RELEASE_GATE_NATIVE_BUYER_ACCEPTANCE_PASS
cat "$HPR_ANIMATION_GATE_INTEGRATION_RECEIPT"
