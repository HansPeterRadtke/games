#!/usr/bin/env bash
set -euo pipefail
umask 077
T="$(cd "$(dirname "$0")/.." && pwd)";E="$(dirname "$T")"
N="$E/wave217-CALTASK_6374633dd9f8f5cf9d55";H="$E/wave216-CALTASK_beee77b87c1da878ec75";Q="$N/skin_binding_delta_v011/qa"
W=/data/tmp/hpr-private-native-candidate-skin-6374633d-baseline;B="$W/buyer";O="$T/upgrade-urp"
U=/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity
A="$N/skin-v011-native-6000/HPR_Skin_Binding_Delta_PRIVATE.unitypackage"
M="$N/SKIN_BINDING_V011_MANIFEST.json";PIN=$(cat "$N/skin-manifest-pin.txt")
OLD="$H/skin-native-6000/HPR_Skin_Binding_Delta_PRIVATE.unitypackage"
OM="$H/SKIN_BINDING_V010_MANIFEST.json";OPIN=$(cat "$H/skin-manifest-pin.txt")
PM=/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Data/Resources/PackageManager
[[ "$T" = /data/var/marketplace-account-setup/unity-producer-current/wave218-CALTASK_b008b59b296d13e49213 && -d "$B" && ! -L "$W" && ! -e "$O" ]]
space(){ test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt "$((58*1024*1024*1024))"; }
space;mkdir "$O"
python3 -B "$N/qa/verify-v010.py" "$OM" "$OPIN" verify "$B" "$OLD" "$O/old-before.json"
cmp "$N/baseline/buyer-after.json" "$O/old-before.json"
python3 -B - "$N" "$W" <<'PY'
from pathlib import Path
import sys,hashlib,json,tarfile
n,w=map(Path,sys.argv[1:]);r=json.loads((n/(w.name+'-cleanup-precheck.json')).read_text());a=Path(r['snapshot'])
assert hashlib.sha256(a.read_bytes()).hexdigest()==r['snapshot_sha256']
with tarfile.open(a,'r:gz') as t:
 assert set(t.getnames())==set(r['source_files'])
 for m in t:
  size,digest=r['source_files'][m.name]
  assert m.size==size and hashlib.file_digest(t.extractfile(m),'sha256').hexdigest()==digest
  p=w/m.name;assert p.is_file() and (p.stat().st_size,hashlib.sha256(p.read_bytes()).hexdigest())==(size,digest)
PY
(cd "$B";sha256sum Assets/HprPrivateGarment{Custom,Standard}.fbx{,.meta} Assets/HprPrivateBaseline.unity{,.meta} >"$O/pre-upgrade-fixture.sha256")
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
unset DISPLAY XAUTHORITY
export HPR_SKIN_QA_OUT="$O"
run(){ local name=$1;shift;space;timeout 450 "$U" -batchmode -nographics -quit -projectPath "$B" "$@" -logFile "$O/$name.unity.log" >"$O/$name.stdout" 2>&1 || { grep -n -A3 -B2 -E 'error CS|Exception|HPR_.*FAIL' "$O/$name.unity.log" | tail -65 >&2 || true;return 5; }; }
run upgrade -importPackage "$A"
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$B" "$A" "$O/new-after-upgrade.json"
cmp "$N/skin-v011-native-6000/buyer-after.json" "$O/new-after-upgrade.json"
(cd "$B";sha256sum -c "$O/pre-upgrade-fixture.sha256")
echo HPR_SKIN_EXACT_UPGRADE_PASS >"$O/upgrade-result.txt"
# Preserve the old saved fixture, avoid reimporting its original files.
# Fresh imported acceptance uses copies at distinct paths in same isolated project.
python3 -B - "$PM" "$H/native-urp" "$B" "$O" <<'PY'
import json,sys,hashlib
from pathlib import Path
pm,p,b,o=map(Path,sys.argv[1:]);raw=(p/'host-local-package-manifest.json').read_bytes();d=json.loads(raw)['dependencies']
local={}
builtins={json.loads(f.read_text())['name']:json.loads(f.read_text()) for f in (pm/'BuiltInPackages').glob('*/package.json')}
for k,v in d.items():
 if v.startswith('file:'):
  f=Path(v[5:]);assert f.parent==pm/'Editor' and f.is_file() and f.stat().st_size>0
  with f.open('rb') as fp:local[k]={'path':str(f),'sha256':hashlib.file_digest(fp,'sha256').hexdigest()}
 else:assert builtins[k]['version']==v and set(builtins[k].get('dependencies',{}))<=set(d)
assert d['com.unity.render-pipelines.universal']=='17.6.0'
(b/'Packages/manifest.json').write_bytes(raw)
(o/'host-local-package-manifest.json').write_bytes(raw);(o/'local-dependencies.json').write_text(json.dumps(local,indent=2)+'\n')
PY
cp "$T/qa/HprSkinPipelinePrepare.cs" "$B/Assets/Editor/"
run prepare-pipeline -executeMethod HprSkinPipelinePrepare.Run
grep -Fx UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset "$O/PIPELINE_PREPARED.txt"
python3 -B - "$H/native-urp" "$B" "$O" <<'PY'
import json,sys
from pathlib import Path
p,b,o=map(Path,sys.argv[1:]);d=json.loads((b/'Packages/packages-lock.json').read_text())['dependencies']
assert d==json.loads((p/'actual-local-package-lock.json').read_text())
assert all(v.get('source') in ('builtin','local-tarball','local') for v in d.values())
(o/'actual-local-package-lock.json').write_text(json.dumps(d,indent=2)+'\n')
PY
# Original prior fixture paths remain untouched by the new test setup.
sed -e 's/HprPrivateGarmentCustom/HprPrivateUrpGarmentCustom/g' -e 's/HprPrivateGarmentStandard/HprPrivateUrpGarmentStandard/g' "$T/qa/HprImportedSkinNativeQa.cs" >"$B/Assets/Editor/HprImportedSkinNativeQa.cs"
cp "$N/fixture/OriginalGarment.fbx" "$B/Assets/HprPrivateUrpGarmentCustom.fbx"
cp "$N/fixture/OriginalGarment.fbx" "$B/Assets/HprPrivateUrpGarmentStandard.fbx"
export HPR_SKIN_EXPECT_URP=1
run prepare -executeMethod HprImportedSkinNativeQa.Prepare
grep -Fx HPR_IMPORTED_SKIN_PREPARE_PASS "$O/imported-cases.txt"
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$B" "$A" "$O/buyer-before.json"
cmp "$O/new-after-upgrade.json" "$O/buyer-before.json"
export LIBGL_ALWAYS_SOFTWARE=1 GALLIUM_DRIVER=llvmpipe B U Q
space
xvfb-run -a -n 191 -f "$O/Xauthority" -s '-screen 0 1600x1200x24 -nolisten tcp' /usr/bin/bash -c '
 set -e
 timeout --signal=TERM --kill-after=20 230 "$U" -force-glcore -projectPath "$B" -executeMethod HprImportedSkinNativeQa.Start -logFile "$HPR_SKIN_QA_OUT/buyer-play.unity.log" >"$HPR_SKIN_QA_OUT/buyer-play.stdout" 2>&1 &
 pid=$!
 trap '"'"'if kill -0 "$pid" 2>/dev/null;then kill -TERM "$pid";wait "$pid" || true;fi'"'"' EXIT
 python3 -B "$Q/drive_gui.py" >"$HPR_SKIN_QA_OUT/driver.log" 2>&1
 wait "$pid"
' >"$O/xvfb.stdout" 2>"$O/xvfb.stderr"
grep -Fx HPR_IMPORTED_SKIN_NATIVE_GUI_PASS "$O/imported-cases.txt"
grep -Fx 'actual pipeline URP' "$O/imported-cases.txt"
cmp "$O/click-before.sha256" "$O/click-after.sha256"
(cd "$B";sha256sum -c "$O/pre-upgrade-fixture.sha256";sha256sum -c "$O/click-after.sha256")
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$B" "$A" "$O/buyer-after.json"
cmp "$O/buyer-before.json" "$O/buyer-after.json"
echo HPR_SKIN_UPGRADE_URP_IMPORTED_GUI_PASS >"$O/native-result.txt"
