#!/usr/bin/env bash
# Private managed job only, no license or publishing effects.
set -euo pipefail
test "$#" -eq 7
manifest=$1;pin=$2;oldmanifest=$3;oldarchive=$4;out=$5;work=$6;version=$7
q="$(cd "$(dirname "$0")" && pwd)"
case "$version" in 2022.3.22f1|6000.6.8f1) ;;*) exit 2;;esac
unity="/data/apps/Unity/Hub/Editor/$version/Editor/Unity"
[[ "$manifest" = /data/var/marketplace-account-setup/unity-producer-current/* &&
 "$out" = /data/var/marketplace-account-setup/unity-producer-current/* &&
 "$work" = /data/tmp/hpr-private-native-candidate-event-wiring-* &&
 ! -e "$out" && ! -L "$out" && ! -e "$work" && ! -L "$work" ]]
space(){ test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt "$(($1*1024*1024*1024))"; }
space 58
umask 077
mkdir "$out" "$work" "$out/baseline"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
unset DISPLAY XAUTHORITY
export HPR_EVENT_WIRING_QA_OUT="$out"
a="$out/HPR_Event_Wiring_Impact_PRIVATE.unitypackage"
make_project(){
 mkdir -p "$1/Assets" "$1/Packages" "$1/ProjectSettings"
 printf 'm_EditorVersion: %s\n' "$version" >"$1/ProjectSettings/ProjectVersion.txt"
 printf '{"dependencies":{}}\n' >"$1/Packages/manifest.json"
}
run(){
 local name=$1;shift
 space 50
 timeout 360 "$unity" -batchmode -nographics -quit "$@" -logFile "$out/$name.unity.log" >"$out/$name.stdout" 2>&1 || {
 grep -n -A3 -B2 -E 'error CS|Exception|HPR_.*FAIL|Package Manager' "$out/$name.unity.log" | tail -70 >&2 || true
 return 5; }
}
install_qa(){
 mkdir "$1/Assets/Editor"
 cp "$q/HprEventWiringNativeQa.cs" "$q/HprEventAssetIdentityQa.cs" "$1/Assets/Editor/"
 cp "$q/HprEventWireFixture.cs" "$q/HprEventWireAsset.cs" "$1/Assets/"
}
verify(){
 python3 -B "$q/verify_archive.py" verify --manifest "$1" --pin "$2" --project "$3" --archive "$4" --receipt "$out/$5.json"
}
oldpin=abeda931c509298091f48c34b220c6e698e8dd46591f40dd5cc08916d4fa110d
make_project "$work/baseline"
run baseline-import -projectPath "$work/baseline" -importPackage "$oldarchive"
verify "$oldmanifest" "$oldpin" "$work/baseline" "$oldarchive" baseline-before
install_qa "$work/baseline"
HPR_EVENT_ASSET_QA_EXPECT=baseline HPR_EVENT_WIRING_QA_OUT="$out/baseline" run baseline-verify -projectPath "$work/baseline" -executeMethod HprEventAssetIdentityQa.Run
grep -q 'HPR_ASSET_IDENTITY_PASS baseline' "$out/baseline-verify.unity.log"
verify "$oldmanifest" "$oldpin" "$work/baseline" "$oldarchive" baseline-after
cmp "$out/baseline-before.json" "$out/baseline-after.json"
make_project "$work/author"
python3 -B "$q/verify_archive.py" materialize --manifest "$manifest" --pin "$pin" --project "$work/author" --receipt "$out/author-source.json"
install_qa "$work/author"
run author-export -projectPath "$work/author" -executeMethod HprEventWiringNativeQa.Export
grep -q HPR_EVENT_WIRING_AUTHOR_PASS "$out/author-export.unity.log"
make_project "$work/buyer"
run buyer-import -projectPath "$work/buyer" -importPackage "$a"
verify "$manifest" "$pin" "$work/buyer" "$a" buyer-before
install_qa "$work/buyer"
sha256sum "$work/buyer/Packages/manifest.json" >"$out/manifest-before.txt"
HPR_EVENT_ASSET_QA_EXPECT=corrected run buyer-verify -projectPath "$work/buyer" -executeMethod HprEventAssetIdentityQa.Run
grep -q HPR_EVENT_WIRING_NATIVE_PASS "$out/buyer-verify.unity.log"
grep -q 'HPR_ASSET_IDENTITY_PASS corrected' "$out/buyer-verify.unity.log"
verify "$manifest" "$pin" "$work/buyer" "$a" buyer-after
cmp "$out/buyer-before.json" "$out/buyer-after.json"
sha256sum -c "$out/manifest-before.txt"
printf '%s\n' HPR_EVENT_ASSET_IDENTITY_NATIVE_ACCEPTANCE_PASS_NOT_GUI >"$out/native-batch-result.txt"
