#!/usr/bin/env bash
set -euo pipefail
umask 077
N="$(cd "$(dirname "$0")/../.." && pwd)"
Q="$N/skin_binding_delta_v011/qa"
M="$N/SKIN_BINDING_V011_MANIFEST.json";PIN=$(cat "$N/skin-manifest-pin.txt")
version=$1
case "$version" in 2022.3.22f1) tag=2022;;6000.6.8f1) tag=6000;;*)exit 2;;esac
W="/data/tmp/hpr-private-native-candidate-skin-6374633d-$tag"
O="$N/skin-v011-native-$tag"; A="$O/HPR_Skin_Binding_Delta_PRIVATE.unitypackage"
U="/data/apps/Unity/Hub/Editor/$version/Editor/Unity"
[[ "$N" = /data/var/marketplace-account-setup/unity-producer-current/wave217-CALTASK_6374633dd9f8f5cf9d55 && ! -e "$W" && ! -L "$W" && ! -e "$O" && ! -L "$O" ]]
space(){ test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt "$((58*1024*1024*1024))"; }
space;mkdir "$W" "$O"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
unset DISPLAY XAUTHORITY
export HPR_SKIN_QA_OUT="$O"
make_project(){ mkdir -p "$1/Assets" "$1/Packages" "$1/ProjectSettings";printf 'm_EditorVersion: %s\n' "$version" >"$1/ProjectSettings/ProjectVersion.txt";printf '{"dependencies":{}}\n' >"$1/Packages/manifest.json"; }
run(){ local name=$1;shift;space;timeout 240 "$U" -batchmode -nographics -quit "$@" -logFile "$O/$name.unity.log" >"$O/$name.stdout" 2>&1 || { grep -n -A3 -B2 -E 'error CS|Exception|HPR_.*FAIL' "$O/$name.unity.log" | tail -65 >&2 || true;return 5; }; }
qa(){ mkdir "$1/Assets/Editor";cp "$Q/HprSkinBindingNativeQa.cs" "$1/Assets/Editor/"; }
make_project "$W/author"
python3 -B "$Q/verify.py" "$M" "$PIN" materialize "$W/author" "$A" "$O/author-before.json"
qa "$W/author";run author-export -projectPath "$W/author" -executeMethod HprSkinBindingNativeQa.Export
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$W/author" "$A" "$O/author-after.json"
make_project "$W/buyer";run buyer-import -projectPath "$W/buyer" -importPackage "$A"
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$W/buyer" "$A" "$O/buyer-before.json"
cmp "$O/author-after.json" "$O/buyer-before.json";qa "$W/buyer"
sha256sum "$W/buyer/Packages/manifest.json" >"$O/manifest-before.sha256"
export LIBGL_ALWAYS_SOFTWARE=1 GALLIUM_DRIVER=llvmpipe W U Q
space
xvfb-run -a -n 191 -f "$O/Xauthority" -s '-screen 0 1600x1200x24 -nolisten tcp' /usr/bin/bash -c '
 set -e
 timeout --signal=TERM --kill-after=20 230 "$U" -force-glcore -projectPath "$W/buyer" -executeMethod HprSkinBindingNativeQa.Start -logFile "$HPR_SKIN_QA_OUT/buyer-play.unity.log" >"$HPR_SKIN_QA_OUT/buyer-play.stdout" 2>&1 &
 pid=$!
 trap '"'"'if kill -0 "$pid" 2>/dev/null;then kill -TERM "$pid";wait "$pid" || true;fi'"'"' EXIT
 python3 -B "$Q/drive_gui.py" >"$HPR_SKIN_QA_OUT/driver.log" 2>&1
 wait "$pid"
' >"$O/xvfb.stdout" 2>"$O/xvfb.stderr"
grep -Fx HPR_SKIN_NATIVE_GUI_PASS "$O/skin-cases.txt"
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$W/buyer" "$A" "$O/buyer-after.json"
cmp "$O/buyer-before.json" "$O/buyer-after.json"
sha256sum -c "$O/manifest-before.sha256"
echo HPR_SKIN_NATIVE_GUI_ACCEPTANCE_PASS >"$O/native-result.txt"
# Independent actual imported FBX workflow in the same exact verified consumer.
NATIVE="$O"; O="$N/skin-v011-imported-$tag";mkdir "$O"
export HPR_SKIN_QA_OUT="$O"
sha256sum -c "$N/fixture/author.sha256"
cp "$N/fixture/OriginalGarment.fbx" "$W/buyer/Assets/HprPrivateGarmentCustom.fbx"
cp "$N/fixture/OriginalGarment.fbx" "$W/buyer/Assets/HprPrivateGarmentStandard.fbx"
cp "$Q/HprImportedSkinNativeQa.cs" "$W/buyer/Assets/Editor/"
run prepare -projectPath "$W/buyer" -executeMethod HprImportedSkinNativeQa.Prepare
grep -Fx HPR_IMPORTED_SKIN_PREPARE_PASS "$O/imported-cases.txt"
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$W/buyer" "$A" "$O/buyer-before.json"
cmp "$NATIVE/buyer-after.json" "$O/buyer-before.json"
space
xvfb-run -a -n 191 -f "$O/Xauthority" -s '-screen 0 1600x1200x24 -nolisten tcp' /usr/bin/bash -c '
 set -e
 timeout --signal=TERM --kill-after=20 230 "$U" -force-glcore -projectPath "$W/buyer" -executeMethod HprImportedSkinNativeQa.Start -logFile "$HPR_SKIN_QA_OUT/buyer-play.unity.log" >"$HPR_SKIN_QA_OUT/buyer-play.stdout" 2>&1 &
 pid=$!
 trap '"'"'if kill -0 "$pid" 2>/dev/null;then kill -TERM "$pid";wait "$pid" || true;fi'"'"' EXIT
 python3 -B "$Q/drive_gui.py" >"$HPR_SKIN_QA_OUT/driver.log" 2>&1
 wait "$pid"
' >"$O/xvfb.stdout" 2>"$O/xvfb.stderr"
grep -Fx HPR_IMPORTED_SKIN_NATIVE_GUI_PASS "$O/imported-cases.txt"
cmp "$O/click-before.sha256" "$O/click-after.sha256"
(cd "$W/buyer";sha256sum -c "$O/click-after.sha256")
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$W/buyer" "$A" "$O/buyer-after.json"
cmp "$O/buyer-before.json" "$O/buyer-after.json"
echo HPR_IMPORTED_SKIN_NATIVE_GUI_ACCEPTANCE_PASS >"$O/native-result.txt"
