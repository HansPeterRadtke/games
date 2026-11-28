#!/usr/bin/env bash
# Private true Unity6 Editor Enter Play Mode without domain reload; not shipped.
set -euo pipefail
out=${1:?Already-native-accepted private combined buyer project required}
[[ "$out" = /data/var/marketplace-account-setup/unity-producer-current/* &&
   -f "$out/integration-native-receipt.txt" &&
   ! -e "$out/native-fast-playmode-receipt.txt" &&
   ! -e "$out/native-fast-playmode.unity.log" ]]
qa=$(cd -- "$(dirname "$0")" && pwd)
unity=/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity
project="$out/buyer"
[[ -f "$project/Assets/HPRAnimationReleaseGate/Editor/HprAnimationReleaseGate.cs" && -x "$unity" ]]
[[ ! -e "$project/Assets/Editor/HprAnimationReleaseGateFastPlaymode.cs" ]]
if ps -eo comm | grep -qx Unity;then echo 'Unity Editor already running';exit 3;fi
mkdir -p "$project/Assets/Editor"
cp -- "$qa/HprAnimationReleaseGateFastPlaymode.cs" "$project/Assets/Editor/"
export HOME=/home/hans USER=hans LOGNAME=hans DISPLAY=:1 XAUTHORITY=/home/hans/.Xauthority XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
export HPR_ANIMATION_GATE_FAST_PLAY_RECEIPT="$out/native-fast-playmode-receipt.txt"
# Deliberately no -quit; private test quits only after actual Editor state
# change callbacks complete or return nonzero on a diagnostic failure.
timeout 300 "$unity" -batchmode -nographics -projectPath "$project" -executeMethod HprAnimationReleaseGateFastPlaymode.Run -logFile "$out/native-fast-playmode.unity.log" >"$out/native-fast-playmode.stdout" 2>&1 || {
 grep -E 'error CS[0-9]|HPR_ANIMATION_RELEASE_GATE_FAST_PLAY_QA_FAIL|InvalidOperationException' "$out/native-fast-playmode.unity.log" | tail -22 >&2 || true
 exit 5
}
receipt="$out/native-fast-playmode-receipt.txt"
[[ -s "$receipt" ]]
grep -q '^HPR_ANIMATION_RELEASE_GATE_DOMAIN_RELOAD_DISABLED_PASS' "$receipt"
grep -q '^entered_play=1' "$receipt"
grep -q '^returned_edit=1' "$receipt"
grep -q '^actual_two_module_scan_in_both_states=PASS' "$receipt"
grep -q '^original_28_saved_animation_assets_and_manifest_unchanged=PASS' "$receipt"
cat "$receipt"
echo HPR_ANIMATION_RELEASE_GATE_NATIVE_TRUE_FAST_PLAYMODE_PASS
