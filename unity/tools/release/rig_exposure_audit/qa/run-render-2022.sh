#!/usr/bin/env bash
set -euo pipefail
umask 077
T="$(cd "$(dirname "$0")/.." && pwd)";Q="$T/qa"
W=/data/tmp/hpr-private-native-candidate-rig-b2e15d69-2022;B="$W/buyer";O="$T/render-2022"
U=/data/apps/Unity/Hub/Editor/2022.3.22f1/Editor/Unity
[[ "$T" = /data/var/marketplace-account-setup/unity-producer-current/wave219-CALTASK_b2e15d6938b212d1a112 && -d "$B" && ! -L "$W" && ! -e "$O" ]]
test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt "$((58*1024*1024*1024))"
mkdir "$O"
N="$T/native-suite-2022";P="$T/skin_binding_delta_v012";R="$T/rig_exposure_audit"
grep -Fx HPR_RIG_SUITE_NATIVE_GUI_ACCEPTANCE_PASS "$N/native-result.txt"
python3 -B "$P/qa/verify.py" "$T/SKIN_BINDING_V012_MANIFEST.json" "$(cat "$T/SKIN_BINDING_V012.pin")" verify "$B" "$N/HPR_Skin_Binding_Delta_PRIVATE.unitypackage" "$O/skin-before.json"
python3 -B "$R/qa/verify.py" "$T/RIG_EXPOSURE_V010_MANIFEST.json" "$(cat "$T/RIG_EXPOSURE_V010.pin")" verify "$B" "$N/HPR_Rig_Exposure_Audit_PRIVATE.unitypackage" "$O/rig-before.json"
cmp "$N/skin-buyer-after.json" "$O/skin-before.json";cmp "$N/rig-buyer-after.json" "$O/rig-before.json"
(cd "$B";sha256sum -c "$N/exposure/click-after.sha256")
test ! -e "$B/Assets/Editor/HprRigRenderQa.cs";cp "$Q/HprRigRenderQa.cs" "$B/Assets/Editor/"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
export HPR_RIG_OUT="$O" LIBGL_ALWAYS_SOFTWARE=1 GALLIUM_DRIVER=llvmpipe
unset DISPLAY XAUTHORITY
xvfb-run -a -n 191 -f "$O/Xauthority" -s '-screen 0 1600x1200x24 -nolisten tcp' timeout --signal=TERM --kill-after=20 180 "$U" -force-glcore -projectPath "$B" -executeMethod HprRigRenderQa.Start -logFile "$O/render.unity.log" >"$O/render.stdout" 2>"$O/render.stderr"
grep -Fx HPR_RIG_EDIT_MODE_PIXEL_OBSERVATION_PASS "$O/native-result.txt"
cmp "$O/before.sha256" "$O/after.sha256"
(cd "$B";sha256sum -c "$O/after.sha256")
python3 -B "$P/qa/verify.py" "$T/SKIN_BINDING_V012_MANIFEST.json" "$(cat "$T/SKIN_BINDING_V012.pin")" verify "$B" "$N/HPR_Skin_Binding_Delta_PRIVATE.unitypackage" "$O/skin-after.json"
python3 -B "$R/qa/verify.py" "$T/RIG_EXPOSURE_V010_MANIFEST.json" "$(cat "$T/RIG_EXPOSURE_V010.pin")" verify "$B" "$N/HPR_Rig_Exposure_Audit_PRIVATE.unitypackage" "$O/rig-after.json"
cmp "$O/skin-before.json" "$O/skin-after.json";cmp "$O/rig-before.json" "$O/rig-after.json"
echo HPR_RIG_RENDER_EXACT_SCOPE_PASS >"$O/final-result.txt"
