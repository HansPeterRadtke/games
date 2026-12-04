#!/usr/bin/env bash
set -euo pipefail
umask 077
N="$(cd "$(dirname "$0")/.." && pwd)"
[[ "$N" = /data/var/marketplace-account-setup/unity-producer-current/wave217-CALTASK_6374633dd9f8f5cf9d55 ]]
test "$(df -PB1 /data | awk 'NR==2{print $4}')" -gt "$((58*1024*1024*1024))"
export HPR_GARMENT_OUT="$N/fixture"
test ! -e "$N/fixture/author.log"
timeout 120 /usr/bin/blender -b -t 2 -noaudio --factory-startup --python-exit-code 9 --python "$N/qa/create_garment.py" >"$N/fixture/author.log" 2>&1
grep -Fx HPR_ORIGINAL_GARMENT_FBX_PASS "$N/fixture/author.log"
sha256sum "$N/fixture/OriginalGarment.blend" "$N/fixture/OriginalGarment.fbx" "$N/fixture/author.json" >"$N/fixture/author.sha256"
