#!/usr/bin/env bash
set -euo pipefail
umask 077
T="$(cd "$(dirname "$0")/.." && pwd)";E="$(dirname "$T")";N="$E/wave217-CALTASK_6374633dd9f8f5cf9d55"
Q="$T/qa";P="$T/skin_binding_delta_v012";R="$T/rig_exposure_audit"
version="$1"
case "$version" in 2022.3.22f1) tag=2022;;6000.6.8f1)tag=6000;;*)exit 2;;esac
W="/data/tmp/hpr-private-native-candidate-rig-b2e15d69-$tag";B="$W/buyer";A="$W/author";O="$T/native-suite-$tag";O0="$O"
U="/data/apps/Unity/Hub/Editor/$version/Editor/Unity"
M="$T/SKIN_BINDING_V012_MANIFEST.json";PIN=$(cat "$T/SKIN_BINDING_V012.pin")
RM="$T/RIG_EXPOSURE_V010_MANIFEST.json";RPIN=$(cat "$T/RIG_EXPOSURE_V010.pin")
SA="$O/HPR_Skin_Binding_Delta_PRIVATE.unitypackage";RA="$O/HPR_Rig_Exposure_Audit_PRIVATE.unitypackage"
OLD="$N/skin-v011-native-$tag/HPR_Skin_Binding_Delta_PRIVATE.unitypackage"
OM="$N/SKIN_BINDING_V011_MANIFEST.json";OPIN=$(cat "$N/skin-manifest-pin.txt")
[[ "$T" = /data/var/marketplace-account-setup/unity-producer-current/wave219-CALTASK_b2e15d6938b212d1a112 && -d "$B" && ! -L "$W" && ! -e "$A" && ! -e "$O" ]]
space(){ test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt "$((58*1024*1024*1024))"; }
space;mkdir "$O"
python3 -B "$N/skin_binding_delta_v011/qa/verify.py" "$OM" "$OPIN" verify "$B" "$OLD" "$O/old-before.json"
cmp "$T/probe-$tag/buyer-after.json" "$O/old-before.json"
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
(cd "$B";sha256sum Assets/HprOriginal{Plain,Optimized,Exposed}.fbx{,.meta} Assets/HprPrivateRigProbe.unity{,.meta} >"$O/prior-fixture.sha256")
mkdir -p "$A/Assets" "$A/Packages" "$A/ProjectSettings"
printf 'm_EditorVersion: %s\n' "$version" >"$A/ProjectSettings/ProjectVersion.txt"
printf '{"dependencies":{}}\n' >"$A/Packages/manifest.json"
python3 -B "$P/qa/verify.py" "$M" "$PIN" materialize "$A" "$SA" "$O/skin-author-before.json"
python3 -B "$R/qa/verify.py" "$RM" "$RPIN" materialize "$A" "$RA" "$O/rig-author-before.json"
mkdir "$A/Assets/Editor";cp "$Q/HprRigSuiteNativeQa.cs" "$A/Assets/Editor/"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
unset DISPLAY XAUTHORITY
export HPR_RIG_OUT="$O"
run(){ local name=$1;shift;space;timeout 280 "$U" -batchmode -nographics -quit "$@" -logFile "$O/$name.unity.log" >"$O/$name.stdout" 2>&1 || { grep -n -A3 -B2 -E 'error CS|Exception|HPR_.*FAIL' "$O/$name.unity.log" | tail -65 >&2 || true;return 5; }; }
run author-export -projectPath "$A" -executeMethod HprRigSuiteNativeQa.Export
python3 -B "$P/qa/verify.py" "$M" "$PIN" verify "$A" "$SA" "$O/skin-author-after.json"
python3 -B "$R/qa/verify.py" "$RM" "$RPIN" verify "$A" "$RA" "$O/rig-author-after.json"
run skin-upgrade -projectPath "$B" -importPackage "$SA"
python3 -B "$P/qa/verify.py" "$M" "$PIN" verify "$B" "$SA" "$O/skin-buyer-before.json"
cmp "$O/skin-author-after.json" "$O/skin-buyer-before.json"
run rig-import -projectPath "$B" -importPackage "$RA"
python3 -B "$R/qa/verify.py" "$RM" "$RPIN" verify "$B" "$RA" "$O/rig-buyer-before.json"
cmp "$O/rig-author-after.json" "$O/rig-buyer-before.json"
(cd "$B";sha256sum -c "$O/prior-fixture.sha256")
cp "$Q/HprRigSuiteNativeQa.cs" "$B/Assets/Editor/"
run prepare -projectPath "$B" -executeMethod HprRigSuiteNativeQa.Prepare
grep -Fx HPR_RIG_SUITE_PREPARE_PASS "$O/rig-suite-cases.txt"
(cd "$B";sha256sum -c "$O/prior-fixture.sha256")
export LIBGL_ALWAYS_SOFTWARE=1 GALLIUM_DRIVER=llvmpipe B U Q
run_gui(){
 local sub=$1 method=$2 driver=$3
 O="$O0/$sub";mkdir "$O"
 export HPR_RIG_OUT="$O" HPR_SKIN_QA_OUT="$O" METHOD="$method" DRIVER="$driver"
 space
 xvfb-run -a -n 191 -f "$O/Xauthority" -s '-screen 0 1600x1200x24 -nolisten tcp' /usr/bin/bash -c '
 set -e
 timeout --signal=TERM --kill-after=20 230 "$U" -force-glcore -projectPath "$B" -executeMethod "$METHOD" -logFile "$HPR_RIG_OUT/buyer-play.unity.log" >"$HPR_RIG_OUT/buyer-play.stdout" 2>&1 &
 pid=$!
 trap '"'"'if kill -0 "$pid" 2>/dev/null;then kill -TERM "$pid";wait "$pid" || true;fi'"'"' EXIT
 python3 -B "$Q/$DRIVER" >"$HPR_RIG_OUT/driver.log" 2>&1
 wait "$pid"
 ' >"$O/xvfb.stdout" 2>"$O/xvfb.stderr"
}
run_gui skin-optimized HprRigSuiteNativeQa.StartSkin drive_skin_gui.py
grep -Fx HPR_RIG_SKIN_GUI_PASS "$O/rig-suite-cases.txt"
cmp "$O/click-before.sha256" "$O/click-after.sha256"
(cd "$B";sha256sum -c "$O/click-after.sha256")
run_gui exposure HprRigSuiteNativeQa.StartExposure drive_exposure_gui.py
grep -Fx HPR_RIG_EXPOSURE_GUI_PASS "$O/rig-suite-cases.txt"
cmp "$O/click-before.sha256" "$O/click-after.sha256"
(cd "$B";sha256sum -c "$O/click-after.sha256")
# Changed binding logic also runs the exact earlier ordinary synthetic regression.
cp "$Q/HprSkinBindingNativeQa.cs" "$B/Assets/Editor/"
run_gui skin-ordinary HprSkinBindingNativeQa.Start drive_skin_gui.py
grep -Fx HPR_SKIN_NATIVE_GUI_PASS "$O/skin-cases.txt"
O="$O0"
(cd "$B";sha256sum -c "$O/prior-fixture.sha256")
python3 -B "$P/qa/verify.py" "$M" "$PIN" verify "$B" "$SA" "$O/skin-buyer-after.json"
python3 -B "$R/qa/verify.py" "$RM" "$RPIN" verify "$B" "$RA" "$O/rig-buyer-after.json"
cmp "$O/skin-buyer-before.json" "$O/skin-buyer-after.json"
cmp "$O/rig-buyer-before.json" "$O/rig-buyer-after.json"
echo HPR_RIG_SUITE_NATIVE_GUI_ACCEPTANCE_PASS >"$O/native-result.txt"
