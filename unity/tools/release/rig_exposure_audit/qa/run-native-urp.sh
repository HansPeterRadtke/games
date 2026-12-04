#!/usr/bin/env bash
set -euo pipefail
umask 077
T="$(cd "$(dirname "$0")/.." && pwd)";E="$(dirname "$T")";Q="$T/qa"
H="$E/wave216-CALTASK_beee77b87c1da878ec75/native-urp"
W=/data/tmp/hpr-private-native-candidate-rig-b2e15d69-6000;B="$W/buyer";O0="$T/native-urp";O="$O0"
U=/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity
PM=/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Data/Resources/PackageManager
N="$T/native-suite-6000";P="$T/skin_binding_delta_v012";R="$T/rig_exposure_audit"
M="$T/SKIN_BINDING_V012_MANIFEST.json";PIN=$(cat "$T/SKIN_BINDING_V012.pin")
RM="$T/RIG_EXPOSURE_V010_MANIFEST.json";RPIN=$(cat "$T/RIG_EXPOSURE_V010.pin")
SA="$N/HPR_Skin_Binding_Delta_PRIVATE.unitypackage";RA="$N/HPR_Rig_Exposure_Audit_PRIVATE.unitypackage"
[[ "$T" = /data/var/marketplace-account-setup/unity-producer-current/wave219-CALTASK_b2e15d6938b212d1a112 && -d "$B" && ! -L "$W" && ! -e "$O" ]]
space(){ test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt "$((58*1024*1024*1024))"; }
space;mkdir "$O"
grep -Fx HPR_RIG_SUITE_NATIVE_GUI_ACCEPTANCE_PASS "$N/native-result.txt"
python3 -B "$P/qa/verify.py" "$M" "$PIN" verify "$B" "$SA" "$O/skin-before.json"
python3 -B "$R/qa/verify.py" "$RM" "$RPIN" verify "$B" "$RA" "$O/rig-before.json"
cmp "$N/skin-buyer-after.json" "$O/skin-before.json";cmp "$N/rig-buyer-after.json" "$O/rig-before.json"
python3 -B - "$T" "$W" <<'PY'
from pathlib import Path
import sys,hashlib,json,tarfile
t,w=map(Path,sys.argv[1:]);r=json.loads((t/(w.name+'-after-suite-cleanup-precheck.json')).read_text());a=Path(r['snapshot'])
assert hashlib.sha256(a.read_bytes()).hexdigest()==r['snapshot_sha256']
with tarfile.open(a,'r:gz') as f:
 assert set(f.getnames())==set(r['source_files'])
 for m in f:
  size,digest=r['source_files'][m.name];assert m.size==size and hashlib.file_digest(f.extractfile(m),'sha256').hexdigest()==digest
  p=w/m.name;assert p.is_file() and (p.stat().st_size,hashlib.sha256(p.read_bytes()).hexdigest())==(size,digest)
PY
(cd "$B";sha256sum Assets/HprOriginal{Plain,Optimized,Exposed}.fbx{,.meta} Assets/HprPrivateRigProbe.unity{,.meta} Assets/HprPrivateRigQualified.unity{,.meta} Assets/HprPrivateRigVariant.prefab{,.meta} >"$O/prior-fixture.sha256")
python3 -B - "$PM" "$H" "$B" "$O" <<'PY'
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
assert local==json.loads((p/'local-dependencies.json').read_text())
(b/'Packages/manifest.json').write_bytes(raw)
(o/'host-local-package-manifest.json').write_bytes(raw);(o/'local-dependencies.json').write_text(json.dumps(local,indent=2)+'\n')
PY
cp "$Q/HprRigPipelinePrepare.cs" "$B/Assets/Editor/"
cmp "$Q/HprRigSuiteNativeQa.cs" "$B/Assets/Editor/HprRigSuiteNativeQa.cs"
cp "$Q/HprRigSuiteNativeQaUrp.cs" "$B/Assets/Editor/HprRigSuiteNativeQa.cs"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
unset DISPLAY XAUTHORITY
export HPR_RIG_OUT="$O" HPR_RIG_EXPECT_URP=1
space
timeout 450 "$U" -batchmode -nographics -quit -projectPath "$B" -executeMethod HprRigPipelinePrepare.Run -logFile "$O/prepare-pipeline.unity.log" >"$O/prepare-pipeline.stdout" 2>&1
grep -Fx UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset "$O/PIPELINE_PREPARED.txt"
python3 -B - "$H" "$B" "$O" <<'PY'
import json,sys
from pathlib import Path
p,b,o=map(Path,sys.argv[1:]);d=json.loads((b/'Packages/packages-lock.json').read_text())['dependencies']
assert d==json.loads((p/'actual-local-package-lock.json').read_text())
assert all(v.get('source') in ('builtin','local-tarball','local') for v in d.values())
(o/'actual-local-package-lock.json').write_text(json.dumps(d,indent=2)+'\n')
PY
(cd "$B";sha256sum -c "$O/prior-fixture.sha256";sha256sum Packages/{manifest,packages-lock}.json Assets/HprPrivateUrpRigQA/{Renderer,Pipeline}.asset ProjectSettings/{GraphicsSettings,QualitySettings}.asset >"$O/pipeline-scope.sha256")
export LIBGL_ALWAYS_SOFTWARE=1 GALLIUM_DRIVER=llvmpipe B U Q
run_gui(){
 local sub=$1 method=$2 driver=$3
 O="$O0/$sub";mkdir "$O";export HPR_RIG_OUT="$O" METHOD="$method" DRIVER="$driver"
 space
 xvfb-run -a -n 191 -f "$O/Xauthority" -s '-screen 0 1600x1200x24 -nolisten tcp' /usr/bin/bash -c '
 set -e
 timeout --signal=TERM --kill-after=20 230 "$U" -force-glcore -projectPath "$B" -executeMethod "$METHOD" -logFile "$HPR_RIG_OUT/buyer-play.unity.log" >"$HPR_RIG_OUT/buyer-play.stdout" 2>&1 &
 pid=$!
 trap '"'"'if kill -0 "$pid" 2>/dev/null;then kill -TERM "$pid";wait "$pid" || true;fi'"'"' EXIT
 python3 -B "$Q/$DRIVER" >"$HPR_RIG_OUT/driver.log" 2>&1
 wait "$pid"
 ' >"$O/xvfb.stdout" 2>"$O/xvfb.stderr"
 grep -Fx 'actual pipeline UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset' "$O/rig-suite-cases.txt"
 cmp "$O/click-before.sha256" "$O/click-after.sha256"
 (cd "$B";sha256sum -c "$O/click-after.sha256";sha256sum -c "$O0/pipeline-scope.sha256")
}
run_gui skin-optimized HprRigSuiteNativeQa.StartSkin drive_skin_gui.py
grep -Fx HPR_RIG_SKIN_GUI_PASS "$O/rig-suite-cases.txt"
run_gui exposure HprRigSuiteNativeQa.StartExposure drive_exposure_gui.py
grep -Fx HPR_RIG_EXPOSURE_GUI_PASS "$O/rig-suite-cases.txt"
O="$O0"
(cd "$B";sha256sum -c "$O/prior-fixture.sha256";sha256sum -c "$O/pipeline-scope.sha256")
python3 -B "$P/qa/verify.py" "$M" "$PIN" verify "$B" "$SA" "$O/skin-after.json"
python3 -B "$R/qa/verify.py" "$RM" "$RPIN" verify "$B" "$RA" "$O/rig-after.json"
cmp "$O/skin-before.json" "$O/skin-after.json";cmp "$O/rig-before.json" "$O/rig-after.json"
echo HPR_RIG_URP_GUI_ACCEPTANCE_PASS >"$O/native-result.txt"
