#!/usr/bin/env bash
set -euo pipefail
out=$(realpath "$1")
buyer=$(realpath "$2")
version="$3"
editor="/data/apps/Unity/Hub/Editor/$version/Editor/Unity"
test -f "$out/native-buyer-receipt.txt"
test -f "$buyer/Assets/Editor/HprGitIdentityNativeQa.cs"
test ! -e "$out/native-gui-click-receipt.txt"
if test ! -e "$buyer/.git"; then
test ! -e "$buyer/Assets/HprPrivateNativeIdentity.prefab"
cp "$out/original-native-prefab.prefab" "$buyer/Assets/HprPrivateNativeIdentity.prefab"
cp "$out/original-native-prefab.meta" "$buyer/Assets/HprPrivateNativeIdentity.prefab.meta"
cp "$out/original-native-consumer.unity" "$buyer/Assets/HprPrivateNativeConsumer.unity"
cp "$out/original-native-consumer.unity.meta" "$buyer/Assets/HprPrivateNativeConsumer.unity.meta"
git -C "$buyer" init -q
git -C "$buyer" config user.name 'Private QA'
git -C "$buyer" config user.email 'private-qa@example.invalid'
git -C "$buyer" config commit.gpgsign false
git -C "$buyer" config core.hooksPath /dev/null
git -C "$buyer" add -- Assets
git -C "$buyer" commit -qm 'Private native buyer preview baseline'
cp "$out/changed-native-prefab.meta" "$buyer/Assets/HprPrivateNativeIdentity.prefab.meta"
else
  cmp "$out/original-native-prefab.prefab" "$buyer/Assets/HprPrivateNativeIdentity.prefab"
  cmp "$out/changed-native-prefab.meta" "$buyer/Assets/HprPrivateNativeIdentity.prefab.meta"
  cmp "$out/original-native-consumer.unity" "$buyer/Assets/HprPrivateNativeConsumer.unity"
  test "$(git -C "$buyer" remote | wc -l)" -eq 0
fi
sha256sum "$buyer/Assets/HprPrivateNativeIdentity.prefab" "$buyer/Assets/HprPrivateNativeIdentity.prefab.meta" "$buyer/Assets/HprPrivateNativeConsumer.unity" "$buyer/Assets/HprPrivateNativeConsumer.unity.meta" > "$out/gui-before.sha256"
export HPR_GIT_NATIVE_OUT="$out"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
git -C "$buyer" ls-files --stage -z > "$out/gui-index-before"
display_file="$out/x-display"
test ! -e "$display_file"
# Use a distinct high-numbered display, never the owner display.
for display in $(seq 181 199); do
  if [[ ! -e /tmp/.X${display}-lock && ! -e /tmp/.X11-unix/X${display} ]]; then break; fi
done
[[ ! -e /tmp/.X${display}-lock && ! -e /tmp/.X11-unix/X${display} ]]
printf "%s\n" "$display" > "$display_file"
Xvfb ":$display" -screen 0 1600x1000x24 -nolisten tcp >"$out/xvfb.log" 2>&1 &
xpid=$!
upid=
cleanup() {
  if [ -n "$upid" ]; then
    kill -TERM "$upid" 2>/dev/null || true
    for ((n=0;n<10;n++)); do kill -0 "$upid" 2>/dev/null || break; sleep 1; done
    kill -KILL "$upid" 2>/dev/null || true
    wait "$upid" 2>/dev/null || true
  fi
  kill -TERM "$xpid" 2>/dev/null || true
  wait "$xpid" 2>/dev/null || true
}
trap cleanup EXIT
for ((n=0;n<15;n++)); do test -S "/tmp/.X11-unix/X$display" && break; sleep 1; done
test -S "/tmp/.X11-unix/X$display"
export DISPLAY=":$(cat "$display_file")"
"$editor" -projectPath "$buyer" -executeMethod HprGitIdentityNativeQa.Preview -logFile "$out/native-gui.unity.log" >"$out/native-gui.stdout" 2>&1 &
upid=$!
for ((n=0;n<100;n++)); do
  kill -0 "$upid" 2>/dev/null || exit 12
  if grep -q HPR_GIT_IDENTITY_REAL_GUI_READY "$out/native-gui.unity.log" 2>/dev/null; then
    win=$(xdotool search --onlyvisible --name "Git Asset Identity" 2>/dev/null | tail -n1 || true)
    if test -n "$win"; then break; fi
  fi
  sleep 1
done
grep -q HPR_GIT_IDENTITY_REAL_GUI_READY "$out/native-gui.unity.log"
win=${win:-}
test -n "$win"
xdotool windowraise "$win" 2>/dev/null || true
sleep 2
xdotool getwindowgeometry "$win" > "$out/gui-window-geometry.txt"
import -window "$win" "$out/native-gui-before.png"
# Coordinates refer to the observed native window, not an assumed screen position.
for ((n=0;n<60;n++)); do
  if test -s "$out/gui-click-coordinate.txt"; then break; fi
  sleep 1
done
read -r x y < "$out/gui-click-coordinate.txt"
[[ "$x" =~ ^[0-9]+$ && "$y" =~ ^[0-9]+$ ]]
xdotool mousemove --window "$win" "$x" "$y" click 1
for ((n=0;n<50;n++)); do
  if test -s "$out/native-gui-click-receipt.txt"; then break; fi
  sleep 1
done
grep -q HPR_GIT_IDENTITY_REAL_MOUSE_SCAN_PASS "$out/native-gui-click-receipt.txt"
sleep 1
import -window "$win" "$out/native-gui-findings.png"
sha256sum -c "$out/gui-before.sha256" > "$out/gui-unchanged-check.txt"
git -C "$buyer" ls-files --stage -z > "$out/gui-index-after"
cmp "$out/gui-index-before" "$out/gui-index-after"
echo "STAGED_IDENTITIES_UNCHANGED" >> "$out/gui-unchanged-check.txt"
