#!/usr/bin/env bash
# PRIVATE installed Unity GUI screenshot and verified actual mouse-click scan.
set -euo pipefail
out=${1:?Existing accepted native buyer project required}
visual=${2:-$out}
qa=$(cd -- "$(dirname "$0")" && pwd)
project="$out/buyer"
unity=${UNITY_BIN:-/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity}
[[ "$out" = /data/var/marketplace-account-setup/* &&
   "$visual" = /data/var/marketplace-account-setup/* &&
   -f "$out/integration-native-receipt.txt" &&
   -f "$project/Assets/HPRAnimationReleaseGate/Editor/HprAnimationReleaseGate.cs" &&
   ! -e "$visual/actual-animation-release-gate-editor.png" &&
   ! -e /tmp/.X148-lock && -x "$unity" ]]
[[ -d "$visual" && ! -L "$visual" && ! -e "$project/Assets/Editor/HprAnimationReleaseGatePreview.cs" ]]
cp "$qa/HprAnimationReleaseGatePreview.cs" "$project/Assets/Editor/"
export HOME=/home/hans USER=hans LOGNAME=hans DISPLAY=:148 XAUTHORITY=/home/hans/.Xauthority XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
Xvfb :148 -screen 0 1680x1050x24 -nolisten tcp >"$visual/native-gui-xvfb.log" 2>&1 &
xvfb_pid=$!
editor_pid=''
cleanup(){
 if [[ -n "$editor_pid" ]] && kill -0 "$editor_pid" 2>/dev/null; then
    kill -TERM "$editor_pid" 2>/dev/null || true
    for i in {1..10};do kill -0 "$editor_pid" 2>/dev/null || break; sleep 1;done
    if kill -0 "$editor_pid" 2>/dev/null;then kill -KILL "$editor_pid" 2>/dev/null || true;fi
 fi
 if [[ -n "$editor_pid" ]];then wait "$editor_pid" 2>/dev/null || true;fi
 kill -TERM "$xvfb_pid" 2>/dev/null || true
 wait "$xvfb_pid" 2>/dev/null || true
}
trap cleanup EXIT
for i in {1..15};do [[ -S /tmp/.X11-unix/X148 ]] && break;sleep 1;done
[[ -S /tmp/.X11-unix/X148 ]]
"$unity" -projectPath "$project" -executeMethod HprAnimationReleaseGatePreview.Open -logFile "$visual/native-gui-editor.unity.log" >"$visual/native-gui-editor.stdout" 2>&1 &
editor_pid=$!
window=''
for i in {1..130};do
 kill -0 "$editor_pid" 2>/dev/null || { echo 'Unity GUI closed before test';exit 5; }
 if grep -q 'HPR_ANIMATION_RELEASE_GATE_REAL_PREVIEW_READY' "$visual/native-gui-editor.unity.log" 2>/dev/null; then
    window=$(xdotool search --onlyvisible --name 'Animation Release Gate' 2>/dev/null | tail -1 || true)
    [[ -n "$window" ]] && break
 fi
 sleep 2
done
[[ -n "$window" ]] || { echo 'Actual editor window absent'; exit 6; }
xdotool windowraise "$window" 2>/dev/null || true
sleep 3
import -window "$window" "$visual/actual-animation-release-gate-editor.png"
[[ -s "$visual/actual-animation-release-gate-editor.png" ]]
# Actual button beneath heading/help/label/object field at window top;
# success depends on Unity's native scan timestamp and exact finding counts.
xdotool mousemove --window "$window" 500 137 click 1
for i in {1..16};do
 grep -q 'HPR_ANIMATION_RELEASE_GATE_REAL_MOUSE_RESCAN_PASS' "$visual/native-gui-editor.unity.log" && break
 sleep 1
done
if ! grep -q 'HPR_ANIMATION_RELEASE_GATE_REAL_MOUSE_RESCAN_PASS' "$visual/native-gui-editor.unity.log";then
 echo 'Authentic mouse-click rescan did not confirm Unity result';exit 7
fi
import -window "$window" "$visual/actual-animation-release-gate-after-click.png"
xdotool mousemove --window "$window" 500 520 click --repeat 8 --delay 100 5
sleep 2
import -window "$window" "$visual/actual-animation-release-gate-scrolled.png"
echo HPR_ANIMATION_RELEASE_GATE_GUI_AND_REAL_MOUSE_PASS
