#!/usr/bin/env bash
# Private first-party real Unity author/export -> new buyer/import -> saved
# Animator Controller QA. Never overwrite or upload a provider listing.
set -euo pipefail
out=${1:?Fresh controlled private output directory needed}
[[ "$out" = /data/var/marketplace-account-setup/unity-producer-current/* && ! -e "$out" ]] || {
 echo 'Refusing non-project or existing test path';exit 3;
}
qa=$(cd -- "$(dirname "$0")" && pwd)
source=$(cd -- "$qa/../Assets" && pwd)
unity=${UNITY_BIN:-/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity}
[[ -x "$unity" && -s "$source/HPRAnimatorContract/Editor/HprAnimatorContractAudit.cs" ]]
mkdir -m 0700 "$out"
export HOME=/home/hans USER=hans LOGNAME=hans DISPLAY=${DISPLAY:-:1} XAUTHORITY=${XAUTHORITY:-/home/hans/.Xauthority}
export XDG_RUNTIME_DIR=${XDG_RUNTIME_DIR:-/run/user/1000} DBUS_SESSION_BUS_ADDRESS=${DBUS_SESSION_BUS_ADDRESS:-unix:path=/run/user/1000/bus} LP_NUM_THREADS=2
export HPR_ANIM_PACKAGE_OUT="$out/HPR_Animator_Contract_Enhanced_PRIVATE.unitypackage"
export HPR_ANIM_QA_OUT="$out/real-native-qa"
run(){
 step=$1;shift;echo "HPR_ANIMATOR_NATIVE_STAGE $step";
 timeout 480 "$unity" -batchmode -nographics -quit "$@" -logFile "$out/$step.unity.log" > "$out/$step.stdout" 2>&1 || {
    grep -E 'error CS[0-9]|InvalidOperationException|HPR_ANIMATOR|QA: ' "$out/$step.unity.log" | tail -24 >&2 || true
    exit 5
 }
}
run author-create -createProject "$out/author"
cp -a "$source/HPRAnimatorContract" "$source/HPRAnimatorContract.meta" "$out/author/Assets/"
mkdir -p "$out/author/Assets/Editor"
cp "$qa/HprAnimatorContractExport.cs" "$out/author/Assets/Editor/"
run author-export -projectPath "$out/author" -executeMethod HprAnimatorContractExport.Run
grep -q 'HPR_ANIMATOR_CONTRACT_EXPORTED' "$out/author-export.unity.log"
test -s "$HPR_ANIM_PACKAGE_OUT"
run buyer-create -createProject "$out/buyer"
run buyer-import -projectPath "$out/buyer" -importPackage "$HPR_ANIM_PACKAGE_OUT"
python3 "$qa/check_animator_archive.py" --archive "$HPR_ANIM_PACKAGE_OUT" --project "$out/buyer" --receipt "$out/strict-buyer-source-identity.json" > "$out/strict-buyer-source-identity.stdout"
mkdir -p "$out/buyer/Assets/Editor"
cp "$qa/HprAnimatorContractNativeQa.cs" "$out/buyer/Assets/Editor/"
run buyer-native -projectPath "$out/buyer" -executeMethod HprAnimatorContractNativeQa.Run
grep -q '^native_qa=PASS' "$out/real-native-qa/receipt.txt"
grep -q '^six_native_bool_float_int_contradictions=PASS' "$out/real-native-qa/receipt.txt"
grep -q '^four_native_feasible_bool_float_int_trigger_controls=PASS' "$out/real-native-qa/receipt.txt"
grep -q '^all_four_controller_bytes_unchanged=PASS' "$out/real-native-qa/receipt.txt"
printf 'HPR_ANIMATOR_ENHANCED_GENUINE_NATIVE_BUYER_PASS\n'
cat "$out/real-native-qa/receipt.txt"
