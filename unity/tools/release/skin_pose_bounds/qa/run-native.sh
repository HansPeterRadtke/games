#!/usr/bin/env bash
set -euo pipefail
umask 077
T="$(cd "$(dirname "$0")/../.." && pwd)";Q="$T/skin_pose_bounds_v011/qa"
N="$(dirname "$T")/wave217-CALTASK_6374633dd9f8f5cf9d55"
M="$T/POSE_BOUNDS_V011_MANIFEST.json";PIN=$(cat "$T/pose-v011-manifest-pin.txt")
version=$1
case "$version" in 2022.3.22f1) tag=2022;;6000.6.8f1) tag=6000;;*)exit 2;;esac
W="/data/tmp/hpr-private-native-candidate-pose-b008b59b-$tag-v2"
O="$T/pose-v011-native-$tag"; A="$O/HPR_Skin_Pose_Bounds_PRIVATE.unitypackage"
U="/data/apps/Unity/Hub/Editor/$version/Editor/Unity"
[[ "$T" = /data/var/marketplace-account-setup/unity-producer-current/wave218-CALTASK_b008b59b296d13e49213 && ! -e "$W" && ! -L "$W" && ! -e "$O" ]]
space(){ test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt "$((58*1024*1024*1024))"; }
space;mkdir "$W" "$O"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
unset DISPLAY XAUTHORITY
export HPR_POSE_QA_OUT="$O"
make_project(){ mkdir -p "$1/Assets" "$1/Packages" "$1/ProjectSettings";printf 'm_EditorVersion: %s\n' "$version" >"$1/ProjectSettings/ProjectVersion.txt";printf '{"dependencies":{}}\n' >"$1/Packages/manifest.json"; }
run(){ local name=$1;shift;space;timeout 240 "$U" -batchmode -nographics -quit "$@" -logFile "$O/$name.unity.log" >"$O/$name.stdout" 2>&1 || { grep -n -A3 -B2 -E 'error CS|Exception|HPR_.*FAIL' "$O/$name.unity.log" | tail -65 >&2 || true;return 5; }; }
qa(){ mkdir "$1/Assets/Editor";cp "$Q/HprPoseBoundsNativeQa.cs" "$1/Assets/Editor/"; }
make_project "$W/author"
python3 -B "$Q/verify.py" "$M" "$PIN" materialize "$W/author" "$A" "$O/author-before.json"
qa "$W/author";run author-export -projectPath "$W/author" -executeMethod HprPoseBoundsNativeQa.Export
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$W/author" "$A" "$O/author-after.json"
make_project "$W/buyer";run buyer-import -projectPath "$W/buyer" -importPackage "$A"
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$W/buyer" "$A" "$O/buyer-before.json"
cmp "$O/author-after.json" "$O/buyer-before.json";qa "$W/buyer"
sha256sum -c "$N/fixture/author.sha256"
cp "$N/fixture/OriginalGarment.fbx" "$W/buyer/Assets/HprPrivateBoundsGarment.fbx"
run prepare -projectPath "$W/buyer" -executeMethod HprPoseBoundsNativeQa.Prepare
grep -Fx HPR_POSE_PREPARE_PASS "$O/pose-cases.txt"
export LIBGL_ALWAYS_SOFTWARE=1 GALLIUM_DRIVER=llvmpipe W U Q
space
xvfb-run -a -n 191 -f "$O/Xauthority" -s '-screen 0 1600x1200x24 -nolisten tcp' /usr/bin/bash -c '
 set -e
 timeout --signal=TERM --kill-after=20 230 "$U" -force-glcore -projectPath "$W/buyer" -executeMethod HprPoseBoundsNativeQa.Start -logFile "$HPR_POSE_QA_OUT/buyer-play.unity.log" >"$HPR_POSE_QA_OUT/buyer-play.stdout" 2>&1 &
 pid=$!
 trap '"'"'if kill -0 "$pid" 2>/dev/null;then kill -TERM "$pid";wait "$pid" || true;fi'"'"' EXIT
 python3 -B "$Q/drive_gui.py" >"$HPR_POSE_QA_OUT/driver.log" 2>&1
 wait "$pid"
' >"$O/xvfb.stdout" 2>"$O/xvfb.stderr"
grep -Fx HPR_POSE_NATIVE_GUI_PASS "$O/pose-cases.txt"
cmp "$O/click-before.sha256" "$O/click-after.sha256"
(cd "$W/buyer";sha256sum -c "$O/click-after.sha256")
python3 -B "$Q/verify.py" "$M" "$PIN" verify "$W/buyer" "$A" "$O/buyer-after.json"
cmp "$O/buyer-before.json" "$O/buyer-after.json"
echo HPR_POSE_NATIVE_GUI_ACCEPTANCE_PASS >"$O/native-result.txt"
