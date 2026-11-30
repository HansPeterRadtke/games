#!/usr/bin/env bash
set -euo pipefail
test "$#" -eq 2
out=$(realpath "$1");buyer=$(realpath "$2");qa=$(cd "$(dirname "$0")" && pwd)
editor=/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity
[[ "$buyer" = /data/tmp/hpr-input-contract-native-*/buyer && -f "$out/../native-identity-after.json" && ! -e "$out/READY.txt" ]]
test ! -e "$buyer/Assets/Editor/HprInputActionNativeGuiQa.cs"
cp "$qa/HprInputActionNativeGuiQa.cs" "$buyer/Assets/Editor/"
export HPR_INPUT_ACTION_GUI_OUT="$out"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
for display in $(seq 181 199);do
 if [[ ! -e "/tmp/.X$display-lock" && ! -e "/tmp/.X11-unix/X$display" ]];then break;fi
done
[[ ! -e "/tmp/.X$display-lock" && ! -e "/tmp/.X11-unix/X$display" ]]
printf '%s\n' "$display" >"$out/x-display"
Xvfb ":$display" -screen 0 1600x1100x24 -nolisten tcp >"$out/xvfb.log" 2>&1 &
xpid=$!;upid=
cleanup(){
 if [ -n "$upid" ];then
  kill -TERM "$upid" 2>/dev/null || true
  for ((n=0;n<10;n++));do kill -0 "$upid" 2>/dev/null || break;sleep 1;done
  kill -KILL "$upid" 2>/dev/null || true;wait "$upid" 2>/dev/null || true
 fi
 kill -TERM "$xpid" 2>/dev/null || true;wait "$xpid" 2>/dev/null || true
}
trap cleanup EXIT
for ((n=0;n<15;n++));do test -S "/tmp/.X11-unix/X$display" && break;sleep 1;done
test -S "/tmp/.X11-unix/X$display"
export DISPLAY=":$display"
"$editor" -projectPath "$buyer" -executeMethod HprInputActionNativeGuiQa.Open -logFile "$out/editor.unity.log" >"$out/editor.stdout" 2>&1 &
upid=$!;win=
for ((n=0;n<120;n++));do
 kill -0 "$upid" 2>/dev/null || exit 4
 if test -s "$out/READY.txt";then
  win=$(xdotool search --onlyvisible --name '^Input Action Contracts$' 2>/dev/null | tail -n1 || true)
  if test -n "$win";then break;fi
 fi
 sleep 1
done
test -n "$win";xdotool windowraise "$win" 2>/dev/null || true;sleep 2
printf '%s\n' "$win" >"$out/window-id"
xdotool getwindowgeometry "$win" >"$out/window-geometry.txt"
import -window "$win" "$out/01-ready.png"
wait_capture(){
 for ((n=0;n<90;n++));do
  kill -0 "$upid" 2>/dev/null || exit 5
  if test -s "$out/$1.txt";then sleep 1;import -window "$win" "$out/$2";return;fi
  sleep 1
 done
 echo "Missing native interaction receipt $1";exit 6
}
wait_capture SCAN_PASS 02-findings.png
wait_capture SEARCH_PASS 03-search.png
wait_capture SELECT_PASS 04-selected.png
wait_capture CLEAR_PASS 05-clear.png
wait_capture RETYPE_PASS 06-retype.png
grep -q '^ACTUAL_GUI_PASS' "$out/ACTUAL_GUI_PASS.txt"
echo HPR_INPUT_ACTION_ACTUAL_GUI_PASS
