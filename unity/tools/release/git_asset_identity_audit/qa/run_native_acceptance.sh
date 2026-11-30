#!/usr/bin/env bash
# Only launch through an explicitly admitted, distinct native resource-broker job.
set -euo pipefail
test "$#" -eq 3
out=$1
work=$2
version=$3
qa=$(cd "$(dirname "$0")" && pwd)
source="$qa/../Assets/HPRGitAssetIdentity"
unity="/data/apps/Unity/Hub/Editor/$version/Editor/Unity"
[[ "$out" = /data/var/marketplace-account-setup/unity-producer-current/* &&
   "$work" = /data/tmp/hpr-git-identity-native-* &&
   ! -e "$out" && ! -e "$work" && -x "$unity" ]]
test "$(df -PB1 /data | awk 'NR==2 {print $4}')" -ge $((45*1024*1024*1024))
umask 077
mkdir "$out" "$work"
export HPR_GIT_NATIVE_OUT="$out" HPR_GIT_NATIVE_FIXTURE="$work/fixture"
mkdir "$HPR_GIT_NATIVE_FIXTURE"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
export GIT_CONFIG_NOSYSTEM=1 GIT_CONFIG_GLOBAL=/dev/null
export GIT_TERMINAL_PROMPT=0 GIT_ALLOW_PROTOCOL=''
make_project(){
  mkdir -p "$1/Assets" "$1/Packages" "$1/ProjectSettings"
  printf '{"dependencies":{}}\n' >"$1/Packages/manifest.json"
  printf 'm_EditorVersion: %s\n' "$version" >"$1/ProjectSettings/ProjectVersion.txt"
}
run(){
  local stage=$1;shift
  echo "NATIVE_STAGE $stage"
  test "$(df -PB1 /data | awk 'NR==2 {print $4}')" -ge $((40*1024*1024*1024))
  timeout 300 "$unity" -batchmode -nographics -quit "$@" -logFile "$out/$stage.unity.log" >"$out/$stage.stdout" 2>&1 || {
    tail -35 "$out/$stage.unity.log" 2>/dev/null || true
    exit 5
  }
}
make_project "$work/author"
cp -a "$source" "$source.meta" "$work/author/Assets/"
mkdir "$work/author/Assets/Editor"
cp "$qa/HprGitIdentityNativeQa.cs" "$work/author/Assets/Editor/"
run author -projectPath "$work/author" -executeMethod HprGitIdentityNativeQa.Author
grep -q '^HPR_NATIVE_GIT_IDENTITY_AUTHOR_PASS' "$out/native-author-receipt.txt"
git -C "$HPR_GIT_NATIVE_FIXTURE" init -q
git -C "$HPR_GIT_NATIVE_FIXTURE" config user.name PrivateQA
git -C "$HPR_GIT_NATIVE_FIXTURE" config user.email qa@localhost
git -C "$HPR_GIT_NATIVE_FIXTURE" config commit.gpgsign false
git -C "$HPR_GIT_NATIVE_FIXTURE" add -- Assets
git -C "$HPR_GIT_NATIVE_FIXTURE" commit -q -m native-original
python3 - "$HPR_GIT_NATIVE_FIXTURE" "$out" <<'PY'
from pathlib import Path
import hashlib,re,sys,shutil
root,out=map(Path,sys.argv[1:])
m=root/"Assets/HprPrivateNativeIdentity.prefab.meta"
old=m.read_bytes()
match=re.search(rb"(?m)^guid: ([a-f0-9]{32})$",old)
assert match
new=hashlib.sha256(b"private-native-Git-drift-test").hexdigest()[:32].encode()
assert match[1]!=new
(out/"original-native-prefab.meta").write_bytes(old)
shutil.copy2(root/"Assets/HprPrivateNativeIdentity.prefab",out/"original-native-prefab.prefab")
shutil.copy2(root/"Assets/HprPrivateNativeConsumer.unity",out/"original-native-consumer.unity")
shutil.copy2(root/"Assets/HprPrivateNativeConsumer.unity.meta",out/"original-native-consumer.unity.meta")
m.write_bytes(old[:match.start(1)]+new+old[match.end(1):])
(out/"changed-native-prefab.meta").write_bytes(m.read_bytes())
PY
make_project "$work/buyer"
run buyer-import -projectPath "$work/buyer" -importPackage "$out/HPR_Git_Asset_Identity_PRIVATE.unitypackage"
python3 -B "$qa/verify_native_archive.py" --archive "$out/HPR_Git_Asset_Identity_PRIVATE.unitypackage" --original "$source" --buyer "$work/buyer" --receipt "$out/native-archive-identity.json"
mkdir "$work/buyer/Assets/Editor"
cp "$qa/HprGitIdentityNativeQa.cs" "$work/buyer/Assets/Editor/"
run buyer-native -projectPath "$work/buyer" -executeMethod HprGitIdentityNativeQa.Buyer
grep -q '^HPR_NATIVE_GIT_IDENTITY_BUYER_PASS' "$out/native-buyer-receipt.txt"
echo HPR_GIT_ASSET_IDENTITY_REAL_NATIVE_AUTHOR_AND_BUYER_PASS
