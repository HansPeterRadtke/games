#!/usr/bin/env bash
set -euo pipefail
# Native isolated author then fresh buyer. Requires separate broker admission.
test "$#" -eq 3
out=$1; work=$2;version=$3
qa=$(cd "$(dirname "$0")" && pwd)
product=$(cd "$qa/.." && pwd)
case "$version" in
  6000.6.8f1) input=1.20.1;;
  2022.3.22f1) input=1.7.0;;
  *) exit 2;;
esac
editor="/data/apps/Unity/Hub/Editor/$version/Editor/Unity"
tar="/data/apps/Unity/Hub/Editor/$version/Editor/Data/Resources/PackageManager/Editor/com.unity.inputsystem-$input.tgz"
[[ "$work" = /data/tmp/hpr-input-contract-native-* && "$out" = /data/var/marketplace-account-setup/unity-producer-current/* && ! -e "$work" && ! -e "$out" && -f "$tar" ]]
umask 077
mkdir "$out" "$work"
export HPR_INPUT_ACTION_NATIVE_OUT="$out"
export HPR_INPUT_ACTION_NATIVE_ARCHIVE="$out/HPR_Input_Action_Contracts_PRIVATE.unitypackage"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
make_project(){
 mkdir -p "$1/Assets" "$1/Packages" "$1/ProjectSettings"
 printf 'm_EditorVersion: %s\n' "$version" > "$1/ProjectSettings/ProjectVersion.txt"
 printf '{"dependencies":{}}\n' >"$1/Packages/manifest.json"
}
run(){
 name=$1;shift
 test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt $((50*1024*1024*1024))
 timeout 360 "$editor" -batchmode -nographics -quit "$@" -logFile "$out/$name.unity.log" >"$out/$name.stdout" 2>&1 || {
 grep -n -A4 -B3 -E 'error CS|Exception|HPR_INPUT_ACTION_QA|Package Manager' "$out/$name.unity.log" | tail -60 >&2 || true;exit 5; }
}
make_project "$work/author"
cp -a "$product/Assets/." "$work/author/Assets/"
mkdir "$work/author/Assets/Editor"
cp "$qa/HprInputActionAuthorQa.cs" "$work/author/Assets/Editor/"
run author-export -projectPath "$work/author" -executeMethod HprInputActionAuthorQa.Export
grep -q HPR_INPUT_ACTION_NO_PACKAGE_AND_NATIVE_EXPORT_PASS "$out/author-export.unity.log"
make_project "$work/buyer"
python3 - "$work/buyer" "$tar" <<'PY'
from pathlib import Path
import json,sys
p=Path(sys.argv[1]);t=sys.argv[2]
(p/'Packages/manifest.json').write_text(json.dumps({'dependencies':{'com.unity.inputsystem':'file:'+t,'com.unity.modules.uielements':'1.0.0'}},indent=2))
PY
run buyer-import -projectPath "$work/buyer" -importPackage "$HPR_INPUT_ACTION_NATIVE_ARCHIVE"
python3 - "$work/buyer" "$out" <<'PY'
from pathlib import Path
import json,sys
p,o=map(Path,sys.argv[1:]);d=json.loads((p/'Packages/packages-lock.json').read_text())['dependencies']
assert d['com.unity.inputsystem']['source']=='local-tarball',d
assert all(v['source'] in ('builtin','local-tarball','local') for v in d.values()),d
(o/'local-package-lock.json').write_text(json.dumps(d,indent=2))
PY
python3 -B "$qa/verify_native_archive.py" --archive "$HPR_INPUT_ACTION_NATIVE_ARCHIVE" --original "$product/Assets/HPRInputActionContracts" --buyer "$work/buyer" --receipt "$out/native-identity.json"
mkdir "$work/buyer/Assets/Editor"
cp "$qa/HprInputActionNativeQa.cs" "$work/buyer/Assets/Editor/"
run buyer-prepare -projectPath "$work/buyer" -executeMethod HprInputActionNativeQa.Prepare
grep -q HPR_INPUT_ACTION_NATIVE_PREPARE_PASS "$out/buyer-prepare.unity.log"
run buyer-verify -projectPath "$work/buyer" -executeMethod HprInputActionNativeQa.Verify
grep -q '^HPR_INPUT_ACTION_NATIVE_BUYER_PASS' "$out/native-receipt.txt"
python3 -B "$qa/verify_native_archive.py" --archive "$HPR_INPUT_ACTION_NATIVE_ARCHIVE" --original "$product/Assets/HPRInputActionContracts" --buyer "$work/buyer" --receipt "$out/native-identity-after.json"
echo HPR_INPUT_ACTION_NATIVE_AUTHOR_BUYER_PASS
