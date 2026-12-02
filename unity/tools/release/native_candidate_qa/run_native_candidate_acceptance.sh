#!/usr/bin/env bash
# Requires separate native resource admission. No legal consent or publisher actions.
set -euo pipefail
test "$#" -eq 6
kind=$1; manifest=$2; pin=$3; out=$4; work=$5; version=$6
qa="$(cd "$(dirname "$0")" && pwd)"
release="$(cd "$qa/.." && pwd)"
case "$kind" in optional-preflight|optional-preflight-v6|production-flow|production-flow-v011|production-flow-v012|input-contracts-v5|input-contracts-v6) ;; *) exit 2;; esac
case "$version" in
  2022.3.22f1) input=1.7.0;;
  6000.6.8f1) input=1.20.1;;
  *) exit 2;;
esac
unity="/data/apps/Unity/Hub/Editor/$version/Editor/Unity"
localtar="/data/apps/Unity/Hub/Editor/$version/Editor/Data/Resources/PackageManager/Editor/com.unity.inputsystem-$input.tgz"
[[ "$manifest" = /data/var/marketplace-account-setup/unity-producer-current/* &&
   "$out" = /data/var/marketplace-account-setup/unity-producer-current/* &&
   "$work" = /data/tmp/hpr-private-native-candidate-* && -x "$unity" &&
   ! -e "$out" && ! -L "$out" && ! -e "$work" && ! -L "$work" ]]
# The established optional input native floor is 50 GiB. Keep a further
# 2 GiB launch margin for the three tiny author/buyer trees; earlier five
# native fixture trees used about 1 GiB allocated combined. This is not a
# substitute for the system's independent storage and workload admission.
space(){
 local floor=$1
 test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt "$((floor*1024*1024*1024))" ||
 { echo "Insufficient safe /data headroom (required > ${floor} GiB)" >&2; return 6; }
}
space 52
# Require canonical ordinary parents before creating any files.
python3 -B - "$out" "$work" "$qa" <<'PY'
from pathlib import Path
import sys
sys.path.insert(0,sys.argv[3])
from verify_candidate import ordinary, PRIVATE, WORK
out,work=map(Path,sys.argv[1:3])
ordinary(out.parent,PRIVATE,directory=True)
ordinary(work.parent,WORK,directory=True)
PY
umask 077
mkdir "$out" "$work"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
export HPR_NATIVE_CANDIDATE_KIND="$kind"
export HPR_NATIVE_CANDIDATE_ARCHIVE="$out/HPR_Private_Native_Candidate.unitypackage"
export HPR_OPTIONAL_PREFLIGHT_QA_OUT="$out"
export HPR_INPUT_ACTION_NATIVE_OUT="$out"
export HPR_INPUT_CONSUMER_NATIVE_OUT="$out"
make_project(){
 mkdir -p "$1/Assets" "$1/Packages" "$1/ProjectSettings"
 printf 'm_EditorVersion: %s\n' "$version" >"$1/ProjectSettings/ProjectVersion.txt"
 printf '{"dependencies":{}}\n' >"$1/Packages/manifest.json"
}
run(){
 local name=$1;shift
 space 50
 timeout 360 "$unity" -batchmode -nographics -quit "$@" -logFile "$out/$name.unity.log" >"$out/$name.stdout" 2>&1 || {
   grep -n -A4 -B3 -E 'error CS|Exception|HPR_.*FAIL|Package Manager' "$out/$name.unity.log" | tail -60 >&2 || true
   return 5
 }
}
identity(){
 python3 -B "$qa/verify_candidate.py" verify --kind "$kind" --manifest "$manifest" --manifest-sha256 "$pin"   --archive "$HPR_NATIVE_CANDIDATE_ARCHIVE" --project "$1" --receipt "$out/$2.json"
}
local_lock(){
 python3 -B - "$1" "$out/$2.json" "$3" "$localtar" "$qa" <<'PY'
import json,sys
from pathlib import Path
sys.path.insert(0,sys.argv[5])
from verify_candidate import package_evidence
project,receipt=map(Path,sys.argv[1:3])
expected=sys.argv[3]
r=package_evidence(project,expected,Path(sys.argv[4]) if expected=="present" else None)
with receipt.open('x') as f:json.dump(r,f,indent=2)
PY
}
make_project "$work/author"
python3 -B "$qa/verify_candidate.py" materialize --kind "$kind" --manifest "$manifest" --manifest-sha256 "$pin"  --project "$work/author" --receipt "$out/author-source.json"
mkdir "$work/author/Assets/Editor"
cp "$qa/HprNativeCandidateAuthorQa.cs" "$work/author/Assets/Editor/"
run author-export -projectPath "$work/author" -executeMethod HprNativeCandidateAuthorQa.Export
grep -q HPR_NATIVE_CANDIDATE_AUTHOR_EXPORT_PASS "$out/author-export.unity.log"
make_project "$work/buyer"
run buyer-import -projectPath "$work/buyer" -importPackage "$HPR_NATIVE_CANDIDATE_ARCHIVE"
identity "$work/buyer" buyer-identity-before
if [[ "$kind" == production-flow || "$kind" == production-flow-v011 || "$kind" == production-flow-v012 ]];then
 mkdir "$work/buyer/Assets/Editor"
 cp "$release/production_flow_lab/qa/HprProductionFlowNativeQa.cs" "$work/buyer/Assets/Editor/"
 if [[ "$kind" == production-flow-v011 || "$kind" == production-flow-v012 ]];then
  local_lock "$work/buyer" flow-package-lock-before absent
  cp "$release/production_flow_lab/qa/HprProductionFlowScenarioNativeQa.cs" "$work/buyer/Assets/Editor/"
  run buyer-verify -projectPath "$work/buyer" -executeMethod HprProductionFlowScenarioNativeQa.Verify
  grep -q HPR_PRODUCTION_FLOW_SCENARIO_NATIVE_BUYER_PASS "$out/buyer-verify.unity.log"
  local_lock "$work/buyer" flow-package-lock-after absent
  cmp "$out/flow-package-lock-before.json" "$out/flow-package-lock-after.json"
 else
  run buyer-verify -projectPath "$work/buyer" -executeMethod HprProductionFlowNativeQa.Verify
 fi
 grep -q HPR_PRODUCTION_FLOW_NATIVE_BUYER_PASS "$out/buyer-verify.unity.log"
 identity "$work/buyer" buyer-identity-after
 printf '%s\n' 'HPR_PRODUCTION_FLOW_NATIVE_BATCH_ACCEPTANCE_PASS_NOT_GUI' >"$out/native-batch-result.txt"
else
 local_lock "$work/buyer" absent-package-lock absent
 mkdir "$work/buyer/Assets/Editor"
 if [[ "$kind" == input-contracts-v5 || "$kind" == input-contracts-v6 ]];then
  cp "$release/input_action_contract_audit/qa/HprInputActionV5AbsentQa.cs" "$work/buyer/Assets/Editor/"
  run absent-verify -projectPath "$work/buyer" -executeMethod HprInputActionV5AbsentQa.Verify
  grep -q HPR_INPUT_V5_ABSENT_PASS "$out/absent-verify.unity.log"
 else
  cp "$qa/HprOptionalPreflightNativeQa.cs" "$work/buyer/Assets/Editor/"
  run absent-verify -projectPath "$work/buyer" -executeMethod HprOptionalPreflightNativeQa.VerifyAbsent
  grep -q HPR_OPTIONAL_PREFLIGHT_ABSENT_PASS "$out/absent-verify.unity.log"
  if [[ "$kind" == optional-preflight-v6 ]];then
   cp "$release/input_action_contract_audit/qa/HprInputActionV5AbsentQa.cs" "$work/buyer/Assets/Editor/"
   run absent-consumer-verify -projectPath "$work/buyer" -executeMethod HprInputActionV5AbsentQa.Verify
   grep -q HPR_INPUT_V5_ABSENT_PASS "$out/absent-consumer-verify.unity.log"
  fi
 fi
 identity "$work/buyer" absent-buyer-identity-after
 local_lock "$work/buyer" absent-package-lock-after absent
 cmp "$out/absent-package-lock.json" "$out/absent-package-lock-after.json"
 # Preserve the absent buyer; a genuinely independent second buyer has
 # only the known local official Input System tarball, no network download.
 test -f "$localtar"
 make_project "$work/present-buyer"
 python3 -B - "$work/present-buyer" "$localtar" <<'PY'
from pathlib import Path
import json,sys
p=Path(sys.argv[1])
(p/'Packages/manifest.json').write_text(json.dumps({'dependencies':{
 'com.unity.inputsystem':'file:'+sys.argv[2],
 'com.unity.modules.uielements':'1.0.0'}},indent=2))
PY
 run present-import -projectPath "$work/present-buyer" -importPackage "$HPR_NATIVE_CANDIDATE_ARCHIVE"
 local_lock "$work/present-buyer" present-package-lock present
 identity "$work/present-buyer" present-buyer-identity-before
 mkdir "$work/present-buyer/Assets/Editor"
 cp "$release/input_action_contract_audit/qa/HprInputActionNativeQa.cs" "$work/present-buyer/Assets/Editor/"
 if [[ "$kind" == input-contracts-v5 || "$kind" == input-contracts-v6 || "$kind" == optional-preflight-v6 ]];then
  # The attachable MonoBehaviour must live outside an Editor folder.
  # Only the private test buyer receives it, never the author or archive.
  mkdir "$work/present-buyer/Assets/HprPrivateInputConsumerScripts"
  cp "$release/input_action_contract_audit/qa/HprInputConsumerNativeProbe.cs" "$work/present-buyer/Assets/HprPrivateInputConsumerScripts/"
  cp "$release/input_action_contract_audit/qa/HprInputConsumerNativeQa.cs" "$work/present-buyer/Assets/Editor/"
 fi
 if [[ "$kind" == optional-preflight || "$kind" == optional-preflight-v6 ]];then
  cp "$qa/HprOptionalPreflightNativeQa.cs" "$work/present-buyer/Assets/Editor/"
 fi
 run input-prepare -projectPath "$work/present-buyer" -executeMethod HprInputActionNativeQa.Prepare
 grep -q HPR_INPUT_ACTION_NATIVE_PREPARE_PASS "$out/input-prepare.unity.log"
 run input-verify -projectPath "$work/present-buyer" -executeMethod HprInputActionNativeQa.Verify
 grep -q '^HPR_INPUT_ACTION_NATIVE_BUYER_PASS' "$out/native-receipt.txt"
 if [[ "$kind" == input-contracts-v5 || "$kind" == input-contracts-v6 || "$kind" == optional-preflight-v6 ]];then
  run consumer-prepare -projectPath "$work/present-buyer" -executeMethod HprInputConsumerNativeQa.Prepare
  grep -q HPR_INPUT_CONSUMER_NATIVE_PREPARE_PASS "$out/consumer-prepare.unity.log"
  run consumer-verify -projectPath "$work/present-buyer" -executeMethod HprInputConsumerNativeQa.Verify
  grep -q HPR_INPUT_CONSUMER_NATIVE_BUYER_PASS "$out/consumer-verify.unity.log"
 fi
 if [[ "$kind" == optional-preflight || "$kind" == optional-preflight-v6 ]];then
  run present-verify -projectPath "$work/present-buyer" -executeMethod HprOptionalPreflightNativeQa.VerifyPresent
  grep -q HPR_OPTIONAL_PREFLIGHT_PRESENT_PASS "$out/present-verify.unity.log"
 fi
 identity "$work/present-buyer" present-buyer-identity-after
 local_lock "$work/present-buyer" present-package-lock-after present
 cmp "$out/present-package-lock.json" "$out/present-package-lock-after.json"
 if [[ "$kind" == input-contracts-v5 || "$kind" == input-contracts-v6 ]];then
  if [[ "$kind" == input-contracts-v6 ]];then
   printf '%s\n' 'HPR_INPUT_V6_NATIVE_DEPENDENCY_AND_CONSUMER_MATRIX_PASS_NOT_GUI' >"$out/native-batch-result.txt"
  else
   printf '%s\n' 'HPR_INPUT_V5_NATIVE_DEPENDENCY_AND_CONSUMER_MATRIX_PASS_NOT_GUI' >"$out/native-batch-result.txt"
  fi
 elif [[ "$kind" == optional-preflight-v6 ]];then
  printf '%s\n' 'HPR_OPTIONAL_PREFLIGHT_V6_NATIVE_DEPENDENCY_AND_CONSUMER_MATRIX_PASS_NOT_GUI_OR_FULL_BASE_QA' >"$out/native-batch-result.txt"
 else
  printf '%s\n' 'HPR_OPTIONAL_PREFLIGHT_NATIVE_DEPENDENCY_MATRIX_PASS_NOT_GUI_OR_FULL_BASE_QA' >"$out/native-batch-result.txt"
 fi
fi
# Do not auto-delete the worktrees. Retain independent acceptance evidence;
# the owning agent verifies exit/handles and archives unique fixtures before cleanup.
