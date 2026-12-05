#!/bin/bash
set -euo pipefail
test "$#" = 1
version=$1
[[ "$version" = 2022.3.22f1 || "$version" = 6000.6.8f1 ]] || exit 2
root=$(cd "$(dirname "$0")/.." && pwd)
key=$(echo "$version" | tr . -)
base=/data/var/marketplace-account-setup/unity-producer-current/wave232-CALTASK_f9a7ac91392ef91a1707/shader-native-$key
u=/data/apps/Unity/Hub/Editor/$version/Editor/Unity
negative=/data/var/marketplace-account-setup/unity-player-reference-probe-20261123-wave63/unity2022actual65a/actual-Unity2022-Player.log
test -x "$u";test -s "$negative";test ! -e "$base"
umask 077;mkdir "$base"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus
export HPR_SHADER_LOG_QA_ROOT="$base" HPR_SHADER_LOG_ACTUAL_NEGATIVE="$negative"
sha256sum "$negative" > "$base/actual-negative-before.sha256"
run(){
 phase=$1;shift
 echo "SHADER_LOG_NATIVE $version $phase"
 timeout 450 "$u" -batchmode -nographics -quit "$@" -logFile "$base/$phase.unity.log" > "$base/$phase.stdout" 2>&1 || {
  grep -E 'error CS|Exception|HPR_SHADER_LOG_NATIVE_FAIL|executeMethod' "$base/$phase.unity.log" | tail -35 >&2 || :
  exit 6
 }
}
a="$base/author-project";b="$base/buyer-project"
archive="$base/hpr-missing-shader-variant-review-candidate.unitypackage"
run author-create -createProject "$a"
cp -a "$root/Assets/HPRShaderVariantLogReview" "$root/Assets/HPRShaderVariantLogReview.meta" "$a/Assets/"
mkdir -p "$a/Assets/Editor";cp "$root/qa/HprShaderLogNativeQa.cs" "$a/Assets/Editor/"
export HPR_SHADER_LOG_QA_SIDE=author
run author-qa -projectPath "$a" -executeMethod HprShaderLogNativeQa.Run
grep -q 'HPR_SHADER_LOG_NATIVE_PASS author' "$base/author-qa.unity.log"
run author-export -projectPath "$a" -executeMethod HprShaderLogNativeQa.Export
grep -q 'HPR_SHADER_LOG_REAL_EXPORT_PASS' "$base/author-export.unity.log"
python3 -B "$root/qa/verify_archive.py" "$archive" > "$base/verified-export.json"
run buyer-create -createProject "$b"
run buyer-import -projectPath "$b" -importPackage "$archive"
mkdir -p "$b/Assets/Editor";cp "$root/qa/HprShaderLogNativeQa.cs" "$b/Assets/Editor/"
export HPR_SHADER_LOG_QA_SIDE=buyer
run buyer-qa -projectPath "$b" -executeMethod HprShaderLogNativeQa.Run
grep -q 'HPR_SHADER_LOG_NATIVE_PASS buyer' "$base/buyer-qa.unity.log"
python3 -B "$root/qa/verify_archive.py" "$archive" --buyer "$b" > "$base/verified-buyer.json"
cmp "$base/author-comparison.json" "$base/buyer-comparison.json"
cmp "$base/author-actual-negative.json" "$base/buyer-actual-negative.json"
cmp "$base/author-receipt.txt" "$base/buyer-receipt.txt"
sha256sum "$negative" > "$base/actual-negative-after.sha256"
cmp "$base/actual-negative-before.sha256" "$base/actual-negative-after.sha256"
echo SHADER_LOG_NATIVE_AUTHOR_BUYER_PASS
