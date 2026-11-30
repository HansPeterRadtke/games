#!/usr/bin/env bash
# PRIVATE real Unity Editor GUI + actual button screenshot for four-module bundle.
set -euo pipefail
out=${1:?Existing accepted four-module native buyer project required}
visual=${2:-$out}
qa=$(cd -- "$(dirname "$0")" && pwd)
project="${3:-$out/buyer}"
if [[ "$project" != "$out/buyer" ]]; then
  [[ "$project" = /data/tmp/hpr-preflight-one-root-native-*/buyer && -f "$out/exact-native-buyer-identity-after.json" ]]
fi
unity=${UNITY_BIN:-/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity}
# Native QA can legitimately use a new create-only receipt directory after
# recovering an interrupted earlier fixture (never overwrite stale outputs).
accepted="$out/combined-project-preflight-qa/receipt.txt"
if [[ ! -f "$accepted" ]];then
 accepted="$out/combined-project-preflight-qa-with-runtime-fixture/receipt.txt"
fi
[[ "$out" = /data/var/marketplace-account-setup/unity-producer-current/* &&
   "$visual" = /data/var/marketplace-account-setup/unity-producer-current/* &&
   -f "$accepted" &&
   $(grep -c '^real_saved_shader_and_empty_material_slot_in_combined_bundle=PASS' "$accepted") -eq 1 &&
   ( -f "$project/Assets/HPRProjectPreflight/Editor/HprProjectPreflightWindow.cs" ||
     -f "$project/Assets/HPRProjectPreflightSuite/HPRProjectPreflight/Editor/HprProjectPreflightWindow.cs" ) &&
   ! -e "$visual/actual-project-preflight-render-editor.png" &&
   ! -e /tmp/.X150-lock && -x "$unity" ]]
[[ -d "$visual" && ! -L "$visual" ]]
if [[ ! -e "$project/Assets/Editor/HprProjectPreflightRenderingPreview.cs" ]];then
  cp "$qa/HprProjectPreflightRenderingPreview.cs" "$project/Assets/Editor/"
else
  cmp "$qa/HprProjectPreflightRenderingPreview.cs" "$project/Assets/Editor/HprProjectPreflightRenderingPreview.cs"
fi
export HOME=/home/hans USER=hans LOGNAME=hans DISPLAY=:150 XAUTHORITY=/home/hans/.Xauthority XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
Xvfb :150 -screen 0 1680x1050x24 -nolisten tcp >"$visual/native-gui-xvfb.log" 2>&1 &
xvfb_pid=$!
editor_pid=''
cleanup(){
 if [[ -n "$editor_pid" ]] && kill -0 "$editor_pid" 2>/dev/null;then
   kill -TERM "$editor_pid" 2>/dev/null || true
   for i in {1..10};do kill -0 "$editor_pid" 2>/dev/null || break;sleep 1;done
   if kill -0 "$editor_pid" 2>/dev/null;then kill -KILL "$editor_pid" 2>/dev/null || true;fi
 fi
 if [[ -n "$editor_pid" ]];then wait "$editor_pid" 2>/dev/null || true;fi
 kill -TERM "$xvfb_pid" 2>/dev/null || true
 wait "$xvfb_pid" 2>/dev/null || true
}
trap cleanup EXIT
for i in {1..15};do [[ -S /tmp/.X11-unix/X150 ]] && break;sleep 1;done
[[ -S /tmp/.X11-unix/X150 ]]
"$unity" -projectPath "$project" -executeMethod HprProjectPreflightRenderingPreview.Open -logFile "$visual/native-gui-editor.unity.log" > "$visual/native-gui-editor.stdout" 2>&1 &
editor_pid=$!
window=''
for i in {1..130};do
 kill -0 "$editor_pid" 2>/dev/null || { echo 'Unity Editor closed before private GUI';exit 5; }
 if grep -q 'HPR_PROJECT_PREFLIGHT_RENDER_REAL_GUI_READY' "$visual/native-gui-editor.unity.log" 2>/dev/null;then
   window=$(xdotool search --onlyvisible --name 'HPR Project Preflight' 2>/dev/null | tail -1 || true)
   [[ -n "$window" ]] && break
 fi
 sleep 2
done
[[ -n "$window" ]] || { echo 'Real Project Preflight EditorWindow not found';exit 6; }
xdotool windowraise "$window" 2>/dev/null || true
sleep 3
import -window "$window" "$visual/actual-project-preflight-render-editor.png"
[[ -s "$visual/actual-project-preflight-render-editor.png" ]]
# Real combined scan button below header and informative help box.
# The actual native 1230x906 Editor screenshot places this button near
# Y=137, BELOW the optional rendering folder selector. Y=111 hit that field.
xdotool mousemove --window "$window" 500 137 click 1
for i in {1..18};do
 grep -q 'HPR_PROJECT_PREFLIGHT_RENDER_MOUSE_RESCAN_PASS' "$visual/native-gui-editor.unity.log" && break
 sleep 1
done
if ! grep -q 'HPR_PROJECT_PREFLIGHT_RENDER_MOUSE_RESCAN_PASS' "$visual/native-gui-editor.unity.log";then
 echo 'Native mouse click did not execute expected combined scan';exit 7
fi
import -window "$window" "$visual/actual-project-preflight-render-after-click.png"
xdotool mousemove --window "$window" 500 510 click --repeat 8 --delay 100 5
sleep 2
import -window "$window" "$visual/actual-project-preflight-render-scrolled.png"
echo HPR_PROJECT_PREFLIGHT_RENDERING_REAL_GUI_AND_MOUSE_PASS
