#!/usr/bin/env bash
# Resume the exact already imported private consumer; no new native archive.
set -euo pipefail
umask 077
N="$(cd "$(dirname "$0")/.." && pwd)"
E="$(dirname "$N")"; Q="$N/qa"
H="$E/wave213-CALTASK_ec7369880ced1eb3c882"
W=/data/tmp/hpr-private-native-candidate-lightmap-beee77b8-urp
B="$W/buyer";P="$N/native-urp";O="$N/native-urp-v2"
U=/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity
M="$H/LIGHTMAP_V011_MANIFEST.json";PIN=d78e2065cbe6cb0a72d74631237e4bde1a33b06725494c57cc17f8fb5ac62237
A="$H/native-6000-v011/HPR_Lightmap_Binding_Compare_PRIVATE.unitypackage"
[[ "$N" = /data/var/marketplace-account-setup/unity-producer-current/wave216-CALTASK_beee77b87c1da878ec75 && -d "$B" && ! -L "$W" && ! -e "$O" && ! -L "$O" ]]
grep -q 'selection changed before ready' "$P/FAIL.txt";test ! -f "$P/native-result.txt"
space(){ test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt "$((58*1024*1024*1024))"; }
space;mkdir "$O"
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$B" "$A" "$O/buyer-before.json"
cmp "$P/buyer-before.json" "$O/buyer-before.json"
cmp "$P/host-local-package-manifest.json" "$B/Packages/manifest.json"
python3 -B - "$P" "$B" <<'PY'
from pathlib import Path
import sys,json
p,b=map(Path,sys.argv[1:])
assert json.loads((b/'Packages/packages-lock.json').read_text())['dependencies']==json.loads((p/'actual-local-package-lock.json').read_text())
PY
# Original first graphical startup changed two private ProjectSettings files.
# Preserve their actual post-initialization bytes; do not claim first run
# preserved them. The corrected witness also hashes them within actual clicks.
mkdir "$O/pre-start-settings"
cp "$B/ProjectSettings/"{GraphicsSettings,QualitySettings}.asset "$O/pre-start-settings/"
sha256sum "$B/Packages/manifest.json" "$B/Packages/packages-lock.json" "$B/Assets/HprPrivateUrpLightmapQA/Renderer.asset" "$B/Assets/HprPrivateUrpLightmapQA/Pipeline.asset" "$B/Assets/HprPrivateLightA.asset" "$B/Assets/HprPrivateLightB.asset" "$B/Assets/HprPrivateLightmapQa.unity" >"$O/immutable-before.sha256"
cmp "$Q/HprLightmapBindingNativeQa.cs" "$B/Assets/Editor/HprLightmapBindingNativeQa.cs"
cp "$B/Assets/Editor/HprLightmapBindingNativeQa.cs" "$O/prior-private-qa.cs"
cp "$Q/HprLightmapBindingNativeQaV2.cs" "$B/Assets/Editor/HprLightmapBindingNativeQa.cs"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
unset DISPLAY XAUTHORITY
export HPR_LIGHTMAP_QA_OUT="$O" LIBGL_ALWAYS_SOFTWARE=1 GALLIUM_DRIVER=llvmpipe B U Q
xvfb-run -a -n 191 -f "$O/Xauthority" -s '-screen 0 1600x1200x24 -nolisten tcp' /usr/bin/bash -c '
 set -e
 timeout --signal=TERM --kill-after=20 230 "$U" -force-glcore -projectPath "$B" -executeMethod HprLightmapBindingNativeQa.Resume -logFile "$HPR_LIGHTMAP_QA_OUT/buyer-play.unity.log" >"$HPR_LIGHTMAP_QA_OUT/buyer-play.stdout" 2>&1 &
 pid=$!
 trap '"'"'if kill -0 "$pid" 2>/dev/null;then kill -TERM "$pid";wait "$pid" || true;fi'"'"' EXIT
 python3 -B "$Q/drive_gui.py" >"$HPR_LIGHTMAP_QA_OUT/driver.log" 2>&1
 wait "$pid"
' >"$O/xvfb.stdout" 2>"$O/xvfb.stderr"
grep -q 'HPR_LIGHTMAP_NATIVE_GUI_PASS' "$O/lightmap-cases.txt"
grep -Fx 'active native pipeline | UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset' "$O/lightmap-cases.txt"
cmp "$O/click-scope-before.sha256" "$O/click-scope-after.sha256"
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$B" "$A" "$O/buyer-after.json"
cmp "$O/buyer-before.json" "$O/buyer-after.json";sha256sum -c "$O/immutable-before.sha256"
mkdir "$O/post-exit-settings";cp "$B/ProjectSettings/"{GraphicsSettings,QualitySettings}.asset "$O/post-exit-settings/"
echo HPR_LIGHTMAP_NATIVE_URP_GUI_ACCEPTANCE_PASS >"$O/native-result.txt"
F="$N/fast-play";mkdir "$F"
cp "$Q/HprLightmapUrpFastPlayQaV2.cs" "$B/Assets/Editor/HprLightmapUrpFastPlayQa.cs"
export HPR_LIGHTMAP_FAST_OUT="$F"
space
xvfb-run -a -n 191 -f "$F/Xauthority" -s '-screen 0 1600x1200x24 -nolisten tcp' timeout --signal=TERM --kill-after=20 260 "$U" -force-glcore -projectPath "$B" -executeMethod HprLightmapUrpFastPlayQa.Start -logFile "$F/editor.unity.log" >"$F/editor.stdout" 2>&1
grep -Fx HPR_LIGHTMAP_FAST_PLAY_TWO_CYCLES_PASS "$F/native-result.txt"
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$B" "$A" "$F/buyer-after.json"
cmp "$O/buyer-before.json" "$F/buyer-after.json";sha256sum -c "$O/immutable-before.sha256"
echo HPR_LIGHTMAP_URP_FAST_PLAY_ACCEPTANCE_PASS >"$F/final-result.txt"
