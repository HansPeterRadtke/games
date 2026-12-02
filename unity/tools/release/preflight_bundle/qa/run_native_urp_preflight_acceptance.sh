#!/usr/bin/env bash
# Private actual active-URP host test; separate fresh broker admission required.
# Only installed Editor packages and its shipped registry tarballs are used.
set -euo pipefail
test "$#" -eq 4
stage=$1
archive=$2
out=$3
work=$4
qa=$(cd "$(dirname "$0")" && pwd)
release=$(cd "$qa/../.." && pwd)
unity=/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity
pm=/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Data/Resources/PackageManager
[[ "$out" = /data/var/marketplace-account-setup/unity-producer-current/* &&
 "$work" = /data/tmp/hpr-preflight-one-root-native-*/urp-buyer &&
 ! -e "$out" && ! -e "$work" && -f "$archive" && -x "$unity" ]]
test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt $((50*1024*1024*1024))
umask 077
mkdir "$out"
mkdir -p "$work/Assets" "$work/Packages" "$work/ProjectSettings"
printf 'm_EditorVersion: 6000.6.8f1\n' > "$work/ProjectSettings/ProjectVersion.txt"
# Explicit installed closure. The official bundled tar files are referenced,
# not copied into the distributed package. No new remote versions are requested.
python3 - "$pm" "$work" "$out" <<'PY'
import json,sys
from pathlib import Path
pm,work,out=map(Path,sys.argv[1:])
builtins={json.loads(f.read_text())["name"]:json.loads(f.read_text())
          for f in (pm/"BuiltInPackages").glob("*/package.json")}
needed={"com.unity.render-pipelines.universal":"17.6.0",
        "com.unity.render-pipelines.core":"17.6.0",
        "com.unity.render-pipelines.universal-config":"17.6.0",
        "com.unity.shadergraph":"17.6.0",
        "com.unity.burst":"2.0.0",
        "com.unity.collections":"6.6.0",
        "com.unity.graph-authoring":"1.0.0",
        "com.unity.ext.nunit":"2.1.0",
        "com.unity.test-framework":"1.8.0",
        "com.unity.test-framework.performance":"6.6.0",
        "com.unity.modules.imgui":"1.0.0",
        "com.unity.modules.jsonserialize":"1.0.0"}
assert all(builtins[k]["version"]==v for k,v in needed.items())
for name,version in (("com.unity.nuget.mono-cecil","1.11.6"),("com.unity.profiling.core","1.0.3"),("com.unity.searcher","4.9.5")):
 tar=pm/"Editor"/(name+"-"+version+".tgz")
 assert tar.is_file() and tar.stat().st_size>0
 needed[name]="file:"+str(tar)
for k in list(needed):
 if k in builtins:
  assert set(builtins[k].get("dependencies",{}))<=set(needed),(k,builtins[k].get("dependencies"))
manifest={"dependencies":needed}
(work/"Packages/manifest.json").write_text(json.dumps(manifest,indent=2)+"\n")
(out/"host-local-package-manifest.json").write_text(json.dumps(manifest,indent=2)+"\n")
PY
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
export HPR_PREFLIGHT_URP_OUT="$out"
run(){
 local name=$1;shift
 test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt $((50*1024*1024*1024))
 timeout 450 "$unity" -batchmode -nographics -quit -projectPath "$work" "$@" -logFile "$out/$name.unity.log" >"$out/$name.stdout" 2>&1 || {
  grep -n -A4 -B3 -E 'error CS|Exception|HPR_PREFLIGHT_URP_QA|Package Manager' "$out/$name.unity.log" | tail -60 >&2 || true
  exit 5
 }
}
run buyer-import -importPackage "$archive"
python3 -B "$qa/prepare_single_root_native_stage.py" verify --stage "$stage" --archive "$archive" --buyer "$work" --receipt "$out/native-urp-buyer-identity.json"
# Verify the actual package resolver did not introduce any unpinned registry download.
python3 - "$work" "$out" <<'PY'
from pathlib import Path
import json,sys
w,o=map(Path,sys.argv[1:])
d=json.loads((w/"Packages/packages-lock.json").read_text())["dependencies"]
assert d["com.unity.render-pipelines.universal"]["version"]=="17.6.0"
assert all(v.get("source") in ("builtin","local-tarball","local") for v in d.values()),[(k,v.get("source")) for k,v in d.items()]
(o/"actual-local-package-lock.json").write_text(json.dumps(d,indent=2)+"\n")
PY
mkdir "$work/Assets/Editor" "$work/Assets/HPRPrivateShaderQA"
cp "$qa/HprProjectPreflightUrpNativeQa.cs" "$work/Assets/Editor/"
cp "$qa/HprPrivateRuntimeInputProbe.cs" "$work/Assets/"
cp "$release/render_readiness_audit/qa/HprPrivateDisposable.shader" "$work/Assets/HPRPrivateShaderQA/"
run urp-prepare -executeMethod HprProjectPreflightUrpNativeQa.Prepare
grep -q '^HPR_PREFLIGHT_URP_PREPARE_PASS' "$out/urp-prepare-receipt.txt"
shader="$work/Assets/HPRPrivateShaderQA/HprPrivateDisposable.shader"
test -f "$shader" && test ! -L "$shader"
cmp "$shader" "$release/render_readiness_audit/qa/HprPrivateDisposable.shader"
rm -- "$shader"
if test -f "$shader.meta" && test ! -L "$shader.meta";then rm -- "$shader.meta";fi
run urp-verify -executeMethod HprProjectPreflightUrpNativeQa.Verify
grep -q '^HPR_PREFLIGHT_NATIVE_ACTIVE_URP_PASS' "$out/urp-verify-receipt.txt"
python3 -B "$qa/prepare_single_root_native_stage.py" verify --stage "$stage" --archive "$archive" --buyer "$work" --receipt "$out/native-urp-buyer-identity-after.json"
echo HPR_PREFLIGHT_NATIVE_ACTIVE_URP_BUYER_ACCEPTANCE_PASS
