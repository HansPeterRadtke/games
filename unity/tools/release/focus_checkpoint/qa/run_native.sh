#!/usr/bin/env bash
set -euo pipefail
umask 077
test "$#" -eq 5 || test "$#" -eq 6
manifest=$1;pin=$2;out=$3;work=$4;version=$5
q="$(cd "$(dirname "$0")" && pwd)"
case "$version" in 2022.3.22f1|6000.6.8f1);;*)exit 2;;esac
unity="/data/apps/Unity/Hub/Editor/$version/Editor/Unity"
[[ "$manifest" = /data/var/marketplace-account-setup/unity-producer-current/wave207-CALTASK_3538f5a25c0644a715bb/* &&
 "$out" = /data/var/marketplace-account-setup/unity-producer-current/wave207-CALTASK_3538f5a25c0644a715bb/* &&
 "$work" = /data/tmp/hpr-private-native-candidate-focus-checkpoint-3538f5a2-* &&
 ! -e "$out" && ! -L "$out" && ! -e "$work" && ! -L "$work" ]]
space(){ test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt "$(($1*1024*1024*1024))"; }
space 58
mkdir "$out" "$work"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
unset DISPLAY XAUTHORITY
export HPR_FOCUS_QA_OUT="$out"
a="$out/HPR_Focus_Checkpoints_PRIVATE.unitypackage"
if [[ "$#" -eq 6 ]]; then
 a="$6";test -f "$a" && test ! -L "$a";[[ "$a" = /data/var/marketplace-account-setup/unity-producer-current/wave207-CALTASK_3538f5a25c0644a715bb/native-2022/HPR_Focus_Checkpoints_PRIVATE.unitypackage ]];
fi
make_project(){
 mkdir -p "$1/Assets" "$1/Packages" "$1/ProjectSettings"
 printf 'm_EditorVersion: %s\n' "$version" >"$1/ProjectSettings/ProjectVersion.txt"
 printf '{"dependencies":{}}\n' >"$1/Packages/manifest.json"
}
run(){
 local name=$1;shift;space 50
 timeout 240 "$unity" -batchmode -nographics -quit "$@" -logFile "$out/$name.unity.log" >"$out/$name.stdout" 2>&1 || {
 grep -n -A3 -B2 -E 'error CS|Exception|HPR_.*FAIL' "$out/$name.unity.log" | tail -65 >&2 || true;return 5;}
}
qa(){ mkdir "$1/Assets/Editor";cp "$q/HprFocusCheckpointNativeQa.cs" "$1/Assets/Editor/";}
identity(){ python3 -B "$q/verify.py" "$manifest" "$pin" "$1" "$2" "$a" "$out/$3.json";}
if [[ "$#" -eq 5 ]]; then
 make_project "$work/author";identity materialize "$work/author" author-source;qa "$work/author"
 run author-export -projectPath "$work/author" -executeMethod HprFocusCheckpointNativeQa.Export
 grep -q HPR_FOCUS_AUTHOR_PASS "$out/author-export.unity.log"
fi
make_project "$work/buyer";run buyer-import -projectPath "$work/buyer" -importPackage "$a"
identity verify "$work/buyer" buyer-before;qa "$work/buyer"
sha256sum "$work/buyer/Packages/manifest.json" >"$out/manifest-before.txt"
export LIBGL_ALWAYS_SOFTWARE=1 GALLIUM_DRIVER=llvmpipe W="$work" U="$unity" Q="$q"
space 50
xvfb-run -a -n 191 -f "$out/Xauthority" -s '-screen 0 1600x1200x24 -nolisten tcp' /usr/bin/bash -c '
 set -e
 timeout --signal=TERM --kill-after=20 230 "$U" -force-glcore -projectPath "$W/buyer" -executeMethod HprFocusCheckpointNativeQa.Start -logFile "$HPR_FOCUS_QA_OUT/buyer-play.unity.log" >"$HPR_FOCUS_QA_OUT/buyer-play.stdout" 2>&1 &
 pid=$!
 trap '"'"'if kill -0 "$pid" 2>/dev/null;then kill -TERM "$pid";wait "$pid" || true;fi'"'"' EXIT
 set +e
 python3 -B "$Q/drive_gui.py" >"$HPR_FOCUS_QA_OUT/driver.log" 2>&1
 driver_rc=$?
 wait "$pid"
 unity_rc=$?
 test "$driver_rc" -eq 0 && test "$unity_rc" -eq 0
' >"$out/xvfb.stdout" 2>"$out/xvfb.stderr"
grep -q 'HPR_FOCUS_NATIVE_GUI_PASS' "$out/focus-cases.txt"
identity verify "$work/buyer" buyer-after;cmp "$out/buyer-before.json" "$out/buyer-after.json"
sha256sum -c "$out/manifest-before.txt"
echo HPR_FOCUS_NATIVE_GUI_ACCEPTANCE_PASS >"$out/native-result.txt"
