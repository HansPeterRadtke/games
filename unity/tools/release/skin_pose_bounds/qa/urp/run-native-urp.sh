#!/usr/bin/env bash
set -euo pipefail
umask 077
T="$(cd "$(dirname "$0")/../../.." && pwd)";Q="$T/skin_pose_bounds_v011/qa";R="$Q/urp"
H="$(dirname "$T")/wave216-CALTASK_beee77b87c1da878ec75"
W=/data/tmp/hpr-private-native-candidate-pose-b008b59b-6000-v2;B="$W/buyer";O="$T/pose-native-urp"
U=/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity
A="$T/pose-v011-native-6000/HPR_Skin_Pose_Bounds_PRIVATE.unitypackage"
M="$T/POSE_BOUNDS_V011_MANIFEST.json";PIN=$(cat "$T/pose-v011-manifest-pin.txt")
PM=/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Data/Resources/PackageManager
[[ "$T" = /data/var/marketplace-account-setup/unity-producer-current/wave218-CALTASK_b008b59b296d13e49213 && -d "$B" && ! -L "$W" && ! -e "$O" ]]
space(){ test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt "$((58*1024*1024*1024))"; }
space;mkdir "$O"
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$B" "$A" "$O/buyer-before.json"
cmp "$T/pose-v011-native-6000/buyer-after.json" "$O/buyer-before.json"
python3 -B - "$T" "$W" <<'PY'
from pathlib import Path
import sys,hashlib,json,tarfile
t,w=map(Path,sys.argv[1:]);r=json.loads((t/(w.name+'-cleanup-precheck.json')).read_text());a=Path(r['snapshot'])
assert hashlib.sha256(a.read_bytes()).hexdigest()==r['snapshot_sha256']
with tarfile.open(a,'r:gz') as f:
 assert set(f.getnames())==set(r['source_files'])
 for m in f:
  size,digest=r['source_files'][m.name];assert m.size==size and hashlib.file_digest(f.extractfile(m),'sha256').hexdigest()==digest
  p=w/m.name;assert p.is_file() and (p.stat().st_size,hashlib.sha256(p.read_bytes()).hexdigest())==(size,digest)
PY
(cd "$B";sha256sum Assets/HprPrivatePoseBounds.unity{,.meta} Assets/HprPrivatePoseQuad.asset{,.meta} Assets/HprPrivateBoundsGarment.fbx{,.meta} >"$O/prior-fixture.sha256")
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
cp "$R/HprPosePipelinePrepare.cs" "$R/HprImportedPoseUrpQa.cs" "$B/Assets/Editor/"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
unset DISPLAY XAUTHORITY
export HPR_POSE_QA_OUT="$O"
timeout 450 "$U" -batchmode -nographics -quit -projectPath "$B" -executeMethod HprPosePipelinePrepare.Run -logFile "$O/prepare-pipeline.unity.log" >"$O/prepare-pipeline.stdout" 2>&1
grep -Fx UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset "$O/PIPELINE_PREPARED.txt"
python3 -B - "$H/native-urp" "$B" "$O" <<'PY'
import json,sys
from pathlib import Path
p,b,o=map(Path,sys.argv[1:]);d=json.loads((b/'Packages/packages-lock.json').read_text())['dependencies']
assert d==json.loads((p/'actual-local-package-lock.json').read_text()) and all(v.get('source') in ('builtin','local-tarball','local') for v in d.values())
(o/'actual-local-package-lock.json').write_text(json.dumps(d,indent=2)+'\n')
PY
export LIBGL_ALWAYS_SOFTWARE=1 GALLIUM_DRIVER=llvmpipe B U Q
space
xvfb-run -a -n 191 -f "$O/Xauthority" -s '-screen 0 1600x1200x24 -nolisten tcp' /usr/bin/bash -c '
 set -e
 timeout --signal=TERM --kill-after=20 230 "$U" -force-glcore -projectPath "$B" -executeMethod HprImportedPoseUrpQa.Start -logFile "$HPR_POSE_QA_OUT/buyer-play.unity.log" >"$HPR_POSE_QA_OUT/buyer-play.stdout" 2>&1 &
 pid=$!
 trap '"'"'if kill -0 "$pid" 2>/dev/null;then kill -TERM "$pid";wait "$pid" || true;fi'"'"' EXIT
 python3 -B "$Q/drive_gui.py" >"$HPR_POSE_QA_OUT/driver.log" 2>&1
 wait "$pid"
' >"$O/xvfb.stdout" 2>"$O/xvfb.stderr"
grep -Fx HPR_POSE_URP_IMPORTED_GUI_PASS "$O/pose-cases.txt"
cmp "$O/click-before.sha256" "$O/click-after.sha256"
(cd "$B";sha256sum -c "$O/prior-fixture.sha256";sha256sum -c "$O/click-after.sha256")
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$B" "$A" "$O/buyer-after.json"
cmp "$O/buyer-before.json" "$O/buyer-after.json"
echo HPR_POSE_ACTIVE_URP_IMPORTED_GUI_ACCEPTANCE_PASS >"$O/native-result.txt"
