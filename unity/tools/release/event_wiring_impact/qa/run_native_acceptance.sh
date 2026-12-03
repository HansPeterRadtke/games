#!/usr/bin/env bash
# Requires separately admitted managed job and fresh output.
set -euo pipefail
test "$#" -eq 5
manifest=$1;pin=$2;out=$3;work=$4;version=$5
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
mkdir "$out" "$work"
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
identity(){
 python3 -B "$q/verify_archive.py" verify --manifest "$manifest" --pin "$pin" --project "$1" --archive "$a" --receipt "$out/$2.json"
}
make_project "$work/author"
python3 -B "$q/verify_archive.py" materialize --manifest "$manifest" --pin "$pin" --project "$work/author" --receipt "$out/author-source.json"
mkdir "$work/author/Assets/Editor"
cp "$q/HprEventWiringNativeQa.cs" "$work/author/Assets/Editor/"
cp "$q/HprEventWireFixture.cs" "$work/author/Assets/"
run author-export -projectPath "$work/author" -executeMethod HprEventWiringNativeQa.Export
grep -q HPR_EVENT_WIRING_AUTHOR_PASS "$out/author-export.unity.log"
make_project "$work/buyer"
run buyer-import -projectPath "$work/buyer" -importPackage "$a"
identity "$work/buyer" buyer-identity-before
mkdir "$work/buyer/Assets/Editor"
cp "$q/HprEventWiringNativeQa.cs" "$work/buyer/Assets/Editor/"
cp "$q/HprEventWireFixture.cs" "$work/buyer/Assets/"
# Native fixture intentionally changes only the fresh isolated QA scene
# and restores the global layer matrix before exit.
sha256sum "$work/buyer/Packages/manifest.json" >"$out/manifest-before.txt"
run buyer-verify -projectPath "$work/buyer" -executeMethod HprEventWiringNativeQa.Verify
grep -q HPR_EVENT_WIRING_NATIVE_PASS "$out/buyer-verify.unity.log"
identity "$work/buyer" buyer-identity-after
cmp "$out/buyer-identity-before.json" "$out/buyer-identity-after.json"
sha256sum -c "$out/manifest-before.txt"
sha256sum "$work/buyer/Assets/HprPrivateEventWireQa.unity" "$work/buyer/Assets/HprPrivateEventWireQa.unity.meta" "$work/buyer/Assets/HprPrivateEventWireQa.prefab" "$work/buyer/Assets/HprPrivateEventWireQa.prefab.meta" >"$out/gui-fixture-sha.txt"
printf '%s\n' 'HPR_EVENT_WIRING_NATIVE_ACCEPTANCE_PASS_NOT_GUI' >"$out/native-batch-result.txt"
