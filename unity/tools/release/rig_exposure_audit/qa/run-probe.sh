#!/usr/bin/env bash
set -euo pipefail
umask 077
T="$(cd "$(dirname "$0")/.." && pwd)";E="$(dirname "$T")";N="$E/wave217-CALTASK_6374633dd9f8f5cf9d55"
version="$1"
case "$version" in 2022.3.22f1) tag=2022;;6000.6.8f1)tag=6000;;*)exit 2;;esac
W="/data/tmp/hpr-private-native-candidate-rig-b2e15d69-$tag";B="$W/buyer";O="$T/probe-$tag"
U="/data/apps/Unity/Hub/Editor/$version/Editor/Unity"
A="$N/skin-v011-native-$tag/HPR_Skin_Binding_Delta_PRIVATE.unitypackage"
M="$N/SKIN_BINDING_V011_MANIFEST.json";PIN=$(cat "$N/skin-manifest-pin.txt")
[[ "$T" = /data/var/marketplace-account-setup/unity-producer-current/wave219-CALTASK_b2e15d6938b212d1a112 && ! -e "$W" && ! -L "$W" && ! -e "$O" ]]
test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt "$((58*1024*1024*1024))"
mkdir "$W" "$O";mkdir -p "$B/Assets" "$B/Packages" "$B/ProjectSettings"
printf 'm_EditorVersion: %s\n' "$version" >"$B/ProjectSettings/ProjectVersion.txt"
printf '{"dependencies":{}}\n' >"$B/Packages/manifest.json"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
unset DISPLAY XAUTHORITY
export HPR_RIG_OUT="$O"
run(){ local name=$1;shift;timeout 240 "$U" -batchmode -nographics -quit -projectPath "$B" "$@" -logFile "$O/$name.unity.log" >"$O/$name.stdout" 2>&1 || { grep -n -A3 -B2 -E 'error CS|Exception|HPR_.*FAIL' "$O/$name.unity.log" | tail -65 >&2 || true;return 5; }; }
run import -importPackage "$A"
python3 -B "$N/skin_binding_delta_v011/qa/verify.py" "$M" "$PIN" verify "$B" "$A" "$O/buyer-before.json"
cmp "$N/skin-v011-native-$tag/buyer-after.json" "$O/buyer-before.json"
mkdir "$B/Assets/Editor";cp "$T/qa/HprOptimizedRigProbe.cs" "$B/Assets/Editor/"
sha256sum -c "$N/fixture/author.sha256"
for n in Plain Optimized Exposed;do cp "$N/fixture/OriginalGarment.fbx" "$B/Assets/HprOriginal$n.fbx";done
run probe -executeMethod HprOptimizedRigProbe.Run
grep -Fx HPR_RIG_PROBE_PASS "$O/native-result.txt"
python3 -B "$N/skin_binding_delta_v011/qa/verify.py" "$M" "$PIN" verify "$B" "$A" "$O/buyer-after.json"
cmp "$O/buyer-before.json" "$O/buyer-after.json"
cat "$O/rig-probe.txt"
