#!/usr/bin/env bash
# Private Xvfb native Unity real Editor scan + screenshot (never buyer content).
set -euo pipefail
out=${1:?Existing exact native acceptance directory required}
qa=$(cd -- "$(dirname "$0")" && pwd)
project="$out/buyer"
unity=${UNITY_BIN:-/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity}
[[ "$out" = /data/var/marketplace-account-setup/* && -x "$unity" &&
   -f "$project/Assets/HPRManagedReferenceRisk/Editor/HprManagedReferenceRiskAudit.cs" &&
   -f "$out/native-verify-receipt.txt" && ! -e "$out/real-managed-reference-risk-editor.png" && ! -e /tmp/.X149-lock ]]
[[ -f "$qa/HprPrivateRiskPreview.cs" && ! -e "$project/Assets/Editor/HprPrivateRiskPreview.cs" ]]
export HOME=/home/hans USER=hans LOGNAME=hans DISPLAY=:149 XAUTHORITY=/home/hans/.Xauthority
export XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
cp "$qa/HprPrivateRiskPreview.cs" "$project/Assets/Editor/HprPrivateRiskPreview.cs"
Xvfb :149 -screen 0 1680x1050x24 -nolisten tcp >"$out/native-xvfb.log" 2>&1 &
xvfb_pid=$!
editor_pid=''
cleanup(){
 if [[ -n "$editor_pid" ]] && kill -0 "$editor_pid" 2>/dev/null; then
   kill -TERM "$editor_pid" 2>/dev/null || true
   for i in {1..10}; do kill -0 "$editor_pid" 2>/dev/null || break; sleep 1; done
   if kill -0 "$editor_pid" 2>/dev/null; then kill -KILL "$editor_pid" 2>/dev/null || true; fi
 fi
 if [[ -n "$editor_pid" ]]; then wait "$editor_pid" 2>/dev/null || true; fi
 kill -TERM "$xvfb_pid" 2>/dev/null || true
 wait "$xvfb_pid" 2>/dev/null || true
}
trap cleanup EXIT
for i in {1..15};do [[ -S /tmp/.X11-unix/X149 ]] && break;sleep 1;done
[[ -S /tmp/.X11-unix/X149 ]]
"$unity" -projectPath "$project" -executeMethod HprPrivateRiskPreview.Open -logFile "$out/native-gui-editor.log" >"$out/native-gui-editor.stdout" 2>&1 &
editor_pid=$!
window=''
for i in {1..140};do
 kill -0 "$editor_pid" 2>/dev/null || { echo 'Unity exited without showing native window'; exit 5; }
 if grep -q 'HPR_MANAGED_RISK_REAL_PREVIEW_READY' "$out/native-gui-editor.log" 2>/dev/null;then
  window=$(xdotool search --onlyvisible --name 'Managed Reference Risk' 2>/dev/null | tail -1 || true)
  [[ -z "$window" ]] || break
 fi
 sleep 2
done
[[ -n "$window" ]] || { echo 'Real Editor window not found'; exit 6; }
xdotool windowraise "$window" 2>/dev/null || true
sleep 2
import -window "$window" "$out/real-managed-reference-risk-editor.png"
[[ -s "$out/real-managed-reference-risk-editor.png" ]]
# Actual scan button is below header and optional folder ObjectField.
# Mouse click validated by the Editor's rescanned report timestamp/count.
xdotool mousemove --window "$window" 485 112 click 1
for i in {1..15};do
 grep -q 'HPR_MANAGED_RISK_REAL_MOUSE_RESCAN_PASS' "$out/native-gui-editor.log" && break
 sleep 1
done
if ! grep -q 'HPR_MANAGED_RISK_REAL_MOUSE_RESCAN_PASS' "$out/native-gui-editor.log";then
 echo 'Actual native button click unverified' >&2;exit 7
fi
import -window "$window" "$out/real-managed-reference-risk-after-click.png"
xdotool mousemove --window "$window" 500 500 click --repeat 6 --delay 100 5
sleep 2
import -window "$window" "$out/real-managed-reference-risk-scrolled.png"
echo HPR_MANAGED_RISK_NATIVE_EDITOR_GUI_AND_MOUSE_CLICK_PASS
