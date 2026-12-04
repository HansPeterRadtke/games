#!/usr/bin/env bash
set -euo pipefail
umask 077
T="$(cd "$(dirname "$0")/../.." && pwd)";Q="$T/skin_pose_bounds/qa"
W=/data/tmp/hpr-private-native-candidate-pose-b008b59b-2022;B="$W/buyer";O="$T/pose-scale-probe"
U=/data/apps/Unity/Hub/Editor/2022.3.22f1/Editor/Unity
[[ "$T" = /data/var/marketplace-account-setup/unity-producer-current/wave218-CALTASK_b008b59b296d13e49213 && -d "$B" && ! -L "$W" && ! -e "$O" ]]
test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt "$((58*1024*1024*1024))"
mkdir "$O"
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
test ! -e "$B/Assets/Editor/HprPoseScaleProbe.cs"
cp "$Q/HprPoseScaleProbe.cs" "$B/Assets/Editor/"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
unset DISPLAY XAUTHORITY
export HPR_POSE_QA_OUT="$O"
timeout 180 "$U" -batchmode -nographics -quit -projectPath "$B" -executeMethod HprPoseScaleProbe.Run -logFile "$O/probe.unity.log" >"$O/probe.stdout" 2>&1
grep -Fx HPR_POSE_SCALE_PROBE_PASS "$O/native-result.txt"
cat "$O/scale-probe.txt"
