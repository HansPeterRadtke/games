#!/usr/bin/env bash
# One additional combined consumer test, after the exact original Lightmap
# noncache fixture was independently archived. No new package acquisition.
set -euo pipefail
umask 077
N="$(cd "$(dirname "$0")/../../.." && pwd)"
E="$(dirname "$N")";Q="$N/skin_binding_delta/qa";R="$Q/urp"
W=/data/tmp/hpr-private-native-candidate-lightmap-beee77b8-urp
B="$W/buyer";O="$N/skin-native-urp"
U=/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity
A="$N/skin-native-6000/HPR_Skin_Binding_Delta_PRIVATE.unitypackage"
M="$N/SKIN_BINDING_V010_MANIFEST.json";PIN=$(cat "$N/skin-manifest-pin.txt")
H="$E/wave213-CALTASK_ec7369880ced1eb3c882"
LM="$H/LIGHTMAP_V011_MANIFEST.json";LPIN=d78e2065cbe6cb0a72d74631237e4bde1a33b06725494c57cc17f8fb5ac62237
LA="$H/native-6000-v011/HPR_Lightmap_Binding_Compare_PRIVATE.unitypackage"
[[ "$N" = /data/var/marketplace-account-setup/unity-producer-current/wave216-CALTASK_beee77b87c1da878ec75 && -d "$B" && ! -L "$W" && ! -e "$O" && ! -L "$O" ]]
space(){ test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt "$((58*1024*1024*1024))"; }
space;mkdir "$O"
python3 -B - "$N" "$W" <<'PY'
from pathlib import Path
import sys,json,hashlib,tarfile
n,w=map(Path,sys.argv[1:])
r=json.loads((n/(w.name+'-cleanup-precheck.json')).read_text());a=Path(r['snapshot'])
assert r['root']==str(w) and hashlib.sha256(a.read_bytes()).hexdigest()==r['snapshot_sha256']
with tarfile.open(a,'r:gz') as t:
 assert set(t.getnames())==set(r['source_files'])
 for m in t:
  size,digest=r['source_files'][m.name]
  assert m.size==size and hashlib.file_digest(t.extractfile(m),'sha256').hexdigest()==digest
  p=w/m.name;assert p.is_file() and not p.is_symlink() and (p.stat().st_size,hashlib.sha256(p.read_bytes()).hexdigest())==(size,digest)
PY
python3 -B "$N/qa/verify.py" "$LM" "$LPIN" verify "$B" "$LA" "$O/lightmap-before.json"
cmp "$N/fast-play/buyer-after.json" "$O/lightmap-before.json"
sha256sum "$B/Packages/manifest.json" "$B/Packages/packages-lock.json" "$B/Assets/HprPrivateUrpLightmapQA/Renderer.asset" "$B/Assets/HprPrivateUrpLightmapQA/Pipeline.asset" "$B/Assets/HprPrivateLightA.asset" "$B/Assets/HprPrivateLightB.asset" "$B/Assets/HprPrivateLightmapQa.unity" >"$O/prior-lightmap-scope.sha256"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
unset DISPLAY XAUTHORITY
timeout 240 "$U" -batchmode -nographics -quit -projectPath "$B" -importPackage "$A" -logFile "$O/buyer-import.unity.log" >"$O/buyer-import.stdout" 2>&1
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$B" "$A" "$O/buyer-before.json"
cmp "$N/skin-native-6000/buyer-after.json" "$O/buyer-before.json"
test ! -e "$B/Assets/Editor/HprSkinBindingNativeQa.cs";cp "$R/HprSkinBindingNativeQa.cs" "$B/Assets/Editor/"
export HPR_SKIN_QA_OUT="$O" LIBGL_ALWAYS_SOFTWARE=1 GALLIUM_DRIVER=llvmpipe B U Q
space
xvfb-run -a -n 191 -f "$O/Xauthority" -s '-screen 0 1600x1200x24 -nolisten tcp' /usr/bin/bash -c '
 set -e
 timeout --signal=TERM --kill-after=20 230 "$U" -force-glcore -projectPath "$B" -executeMethod HprSkinBindingNativeQa.Start -logFile "$HPR_SKIN_QA_OUT/buyer-play.unity.log" >"$HPR_SKIN_QA_OUT/buyer-play.stdout" 2>&1 &
 pid=$!
 trap '"'"'if kill -0 "$pid" 2>/dev/null;then kill -TERM "$pid";wait "$pid" || true;fi'"'"' EXIT
 python3 -B "$Q/drive_gui.py" >"$HPR_SKIN_QA_OUT/driver.log" 2>&1
 wait "$pid"
' >"$O/xvfb.stdout" 2>"$O/xvfb.stderr"
grep -Fx HPR_SKIN_NATIVE_GUI_PASS "$O/skin-cases.txt"
grep -Fx 'active native pipeline UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset' "$O/skin-cases.txt"
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$B" "$A" "$O/buyer-after.json"
cmp "$O/buyer-before.json" "$O/buyer-after.json"
python3 -B "$N/qa/verify.py" "$LM" "$LPIN" verify "$B" "$LA" "$O/lightmap-after.json"
cmp "$O/lightmap-before.json" "$O/lightmap-after.json";sha256sum -c "$O/prior-lightmap-scope.sha256"
echo HPR_SKIN_NATIVE_URP_GUI_ACCEPTANCE_PASS >"$O/native-result.txt"
F="$N/skin-fast-play";mkdir "$F"
cp "$R/HprSkinUrpFastPlayQa.cs" "$B/Assets/Editor/"
export HPR_SKIN_FAST_OUT="$F"
space
xvfb-run -a -n 191 -f "$F/Xauthority" -s '-screen 0 1600x1200x24 -nolisten tcp' timeout --signal=TERM --kill-after=20 260 "$U" -force-glcore -projectPath "$B" -executeMethod HprSkinUrpFastPlayQa.Start -logFile "$F/editor.unity.log" >"$F/editor.stdout" 2>&1
grep -Fx HPR_SKIN_FAST_PLAY_TWO_CYCLES_PASS "$F/native-result.txt"
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$B" "$A" "$F/buyer-after.json"
cmp "$O/buyer-before.json" "$F/buyer-after.json"
python3 -B "$N/qa/verify.py" "$LM" "$LPIN" verify "$B" "$LA" "$F/lightmap-after.json"
cmp "$O/lightmap-before.json" "$F/lightmap-after.json";sha256sum -c "$O/prior-lightmap-scope.sha256"
echo HPR_SKIN_URP_FAST_PLAY_ACCEPTANCE_PASS >"$F/final-result.txt"
