#!/usr/bin/env bash
set -euo pipefail
umask 077
N="$(cd "$(dirname "$0")/.." && pwd)";Q="$N/qa"
H="$(dirname "$N")/wave216-CALTASK_beee77b87c1da878ec75"
W=/data/tmp/hpr-private-native-candidate-skin-6374633d-baseline;B="$W/buyer";O="$N/baseline"
U=/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Unity
A="$H/skin-native-6000/HPR_Skin_Binding_Delta_PRIVATE.unitypackage"
M="$H/SKIN_BINDING_V010_MANIFEST.json";PIN=$(cat "$H/skin-manifest-pin.txt")
[[ "$N" = /data/var/marketplace-account-setup/unity-producer-current/wave217-CALTASK_6374633dd9f8f5cf9d55 && ! -e "$W" && ! -L "$W" && ! -e "$O" ]]
test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt "$((58*1024*1024*1024))"
sha256sum -c "$N/fixture/author.sha256"
mkdir "$W" "$O";mkdir -p "$B/Assets" "$B/Packages" "$B/ProjectSettings"
printf 'm_EditorVersion: 6000.6.8f1\n' >"$B/ProjectSettings/ProjectVersion.txt"
printf '{"dependencies":{}}\n' >"$B/Packages/manifest.json"
export HOME=/home/hans USER=hans LOGNAME=hans XDG_RUNTIME_DIR=/run/user/1000 DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus LP_NUM_THREADS=2
unset DISPLAY XAUTHORITY
export HPR_SKIN_QA_OUT="$O"
run(){ local name=$1;shift;timeout 240 "$U" -batchmode -nographics -quit -projectPath "$B" "$@" -logFile "$O/$name.unity.log" >"$O/$name.stdout" 2>&1 || { grep -n -A3 -B2 -E 'error CS|Exception|HPR_.*FAIL' "$O/$name.unity.log" | tail -65 >&2 || true;return 5; }; }
run buyer-import -importPackage "$A"
python3 -B "$Q/verify-v010.py" "$M" "$PIN" verify "$B" "$A" "$O/buyer-before.json"
cp "$N/fixture/OriginalGarment.fbx" "$B/Assets/HprPrivateGarmentCustom.fbx"
cp "$N/fixture/OriginalGarment.fbx" "$B/Assets/HprPrivateGarmentStandard.fbx"
mkdir "$B/Assets/Editor";cp "$Q/HprImportedSkinBaseline.cs" "$B/Assets/Editor/"
run baseline -executeMethod HprImportedSkinBaseline.Run
grep -Fx HPR_IMPORTED_SKIN_BASELINE_PASS "$O/native-result.txt"
python3 -B "$Q/verify-v010.py" "$M" "$PIN" verify "$B" "$A" "$O/buyer-after.json"
cmp "$O/buyer-before.json" "$O/buyer-after.json"
cmp "$N/fixture/OriginalGarment.fbx" "$B/Assets/HprPrivateGarmentCustom.fbx"
cmp "$N/fixture/OriginalGarment.fbx" "$B/Assets/HprPrivateGarmentStandard.fbx"
