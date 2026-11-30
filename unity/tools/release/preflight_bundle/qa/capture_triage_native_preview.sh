#!/usr/bin/env bash
# Private actual Editor interaction in a dedicated virtual display; requires broker admission.
set -euo pipefail
test "$#" -eq 2
out=$(realpath "$1")
buyer=$(realpath "$2")
qa=$(cd "$(dirname "$0")" && pwd)
editor=/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity
test -f "$out/../exact-native-buyer-identity-after.json"
[[ "$buyer" = /data/tmp/hpr-preflight-one-root-native-*/buyer ]]
test ! -e "$out/READY.txt"
if test -e "$buyer/Assets/Editor/HprProjectPreflightTriageNativeQa.cs"; then
 cmp "$qa/HprProjectPreflightTriageNativeQa.cs" "$buyer/Assets/Editor/HprProjectPreflightTriageNativeQa.cs"
else
 cp "$qa/HprProjectPreflightTriageNativeQa.cs" "$buyer/Assets/Editor/"
fi
OBSERVED_LAYOUT="${HPR_TRIAGE_OBSERVED_1240:-0}"
export HPR_TRIAGE_GUI_OUT="$out"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
for display in $(seq 181 199); do
 if [[ ! -e "/tmp/.X$display-lock" && ! -e "/tmp/.X11-unix/X$display" ]]; then break; fi
done
[[ ! -e "/tmp/.X$display-lock" && ! -e "/tmp/.X11-unix/X$display" ]]
printf '%s\n' "$display" > "$out/x-display"
Xvfb ":$display" -screen 0 1600x1100x24 -nolisten tcp >"$out/xvfb.log" 2>&1 &
xpid=$!
upid=
cleanup(){
 if [ -n "$upid" ]; then
  kill -TERM "$upid" 2>/dev/null || true
  for ((n=0;n<10;n++));do kill -0 "$upid" 2>/dev/null || break;sleep 1;done
  kill -KILL "$upid" 2>/dev/null || true
  wait "$upid" 2>/dev/null || true
 fi
 kill -TERM "$xpid" 2>/dev/null || true
 wait "$xpid" 2>/dev/null || true
}
trap cleanup EXIT
for ((n=0;n<15;n++));do test -S "/tmp/.X11-unix/X$display" && break;sleep 1;done
test -S "/tmp/.X11-unix/X$display"
export DISPLAY=":$display"
"$editor" -projectPath "$buyer" -executeMethod HprProjectPreflightTriageNativeQa.Open -logFile "$out/editor.unity.log" >"$out/editor.stdout" 2>&1 &
upid=$!
win=
for ((n=0;n<100;n++));do
 kill -0 "$upid" 2>/dev/null || exit 4
 if test -s "$out/READY.txt";then
  win=$(xdotool search --onlyvisible --name 'HPR Project Preflight' 2>/dev/null | tail -n1 || true)
  if test -n "$win";then break;fi
 fi
 sleep 1
done
test -n "$win"
xdotool windowraise "$win" 2>/dev/null || true
sleep 1
printf '%s\n' "$win" > "$out/window-id"
xdotool getwindowgeometry "$win" > "$out/window-geometry.txt"
import -window "$win" "$out/01-ready.png"
wait_capture(){
 local step=$1 name=$2
 for ((n=0;n<90;n++));do
  kill -0 "$upid" 2>/dev/null || exit 5
  if test -s "$out/$step.txt";then sleep 1;import -window "$win" "$out/$name";return;fi
  sleep 1
 done
 echo "No real interaction receipt for $step";exit 6
}
if test "${HPR_TRIAGE_OBSERVED_1240:-0}" = 1; then
 grep -q 'Geometry: 1240x966' "$out/window-geometry.txt"
 xdotool mousemove --window "$win" 620 146 click 1
fi
wait_capture SCAN_PASS 02-grouped.png
if test "${HPR_TRIAGE_OBSERVED_1240:-0}" = 1; then
 xdotool mousemove --window "$win" 510 344 click 1
 xdotool type --clearmodifiers --delay 25 'TemporaryShader.mat'
fi
# Coordinates are the actual 1240x966 Unity6 v4 window controls observed
# in the prior protected screenshot workflow. Only opt in for that layout.
# Every input step must independently reach its expected real UI receipt;
# a shifted layout or changed buyer control fails rather than faking success.
observed_click(){
 test "$(xdotool getwindowname "$win")" = "HPR Project Preflight"
 xdotool getwindowgeometry "$win" | grep -q 'Geometry: 1240x966'
 xdotool mousemove --window "$win" "$1" "$2" click 1
}
wait_capture SEARCH_PASS 03-filtered.png
if test "${HPR_TRIAGE_OBSERVED_1240:-0}" = 1; then
 observed_click 620 532
fi
wait_capture DETAIL_PASS 04-detail.png
if test "${HPR_TRIAGE_OBSERVED_1240:-0}" = 1; then
 observed_click 620 513
fi
wait_capture SOURCE_SELECTION_PASS 05-selected.png
if test "${HPR_TRIAGE_OBSERVED_1240:-0}" = 1; then
 observed_click 620 425
fi
wait_capture BACK_PASS 06-back.png
if test "${HPR_TRIAGE_OBSERVED_1240:-0}" = 1; then
 observed_click 510 344
 xdotool key --clearmodifiers ctrl+a
 xdotool type --clearmodifiers --delay 25 'HPR-Private-no-such-asset-177'
fi
wait_capture NO_MATCH_PASS 07-no-match.png
if test "${HPR_TRIAGE_OBSERVED_1240:-0}" = 1; then
 observed_click 620 403
fi
wait_capture CLEAR_PASS 08-cleared.png
if test "$OBSERVED_LAYOUT" = 1; then
 observed_click 510 344
 # Deliberately no Ctrl+A: a stale focused buffer would append the query.
 xdotool type --clearmodifiers --delay 25 'TemporaryShader.mat'
fi
wait_capture RETYPE_AFTER_CLEAR_PASS 09-retyped.png
if test "$OBSERVED_LAYOUT" = 1; then
 observed_click 620 403
fi
wait_capture SECOND_CLEAR_PASS 10-cleared-again.png
test -s "$out/ACTUAL_MOUSE_KEYBOARD_TRIAGE_PASS.txt"
grep -q HPR_TRIAGE_NATIVE_ACTUAL_MOUSE_KEYBOARD_TRIAGE_PASS "$out/editor.unity.log"
echo HPR_PREFLIGHT_TRIAGE_ACTUAL_MOUSE_KEYBOARD_PASS
