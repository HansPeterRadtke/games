#!/usr/bin/env bash
# Linux-specific managed-job payload. NOT a broker admission or launcher.
# The broker maintainer must separately approve an exact eligible identity,
# template, lease, host, PID/cgroup verification and graphical session.
set -euo pipefail
if [[ $# -ne 3 ]]; then
  echo 'Usage: managed-linux-runner REPO_ROOT UNITY_EDITOR_PATH OUTPUT_ROOT' >&2
  exit 64
fi
root=$(realpath "$1")
editor=$(realpath "$2")
out=$(realpath -m "$3")
[[ -f "$root/engine-unity/Assets/Editor/SharedCoreBuild.cs" ]] || { echo 'Unity project missing' >&2; exit 65; }
[[ -x "$editor" ]] || { echo 'No executable Linux Unity Editor' >&2; exit 66; }
[[ "$(uname -s)" == Linux ]] || { echo 'Linux-only managed runner' >&2; exit 67; }
[[ -n "${DISPLAY:-}${WAYLAND_DISPLAY:-}" ]] || { echo 'No graphical session' >&2; exit 68; }
command -v c++ >/dev/null || { echo 'Missing native C++ compiler' >&2; exit 69; }
command -v python3 >/dev/null || { echo 'Missing Python' >&2; exit 70; }
[[ -d "$out" && -w "$out" ]] || { echo 'Managed output directory missing or not writable' >&2; exit 71; }
[[ -z "$(git -C "$root" status --porcelain)" ]] || { echo 'Refusing dirty checkout' >&2; exit 72; }
head=$(git -C "$root" rev-parse HEAD)
remote=$(git -C "$root" ls-remote --heads origin main | awk '{print $1}')
[[ -n "$remote" && "$head" == "$remote" ]] || { echo 'Checkout does not match canonical remote main' >&2; exit 73; }
python3 "$root/scripts/validate_unity_build_inputs.py" "$root"
plugin="$root/engine-unity/Assets/Plugins/x86_64/libGameCore.so"
mkdir -p "$(dirname "$plugin")"
c++ -std=c++14 -O2 -fPIC -shared -I "$root/core" \
    "$root/core/game_core.cpp" "$root/adapters/unity/native/game_core_c.cpp" -o "$plugin"
python3 "$root/scripts/write_build_fingerprint.py" "$root" --platform Linux
project="$root/engine-unity"
"$editor" -batchmode -nographics -quit -projectPath "$project" \
    -executeMethod SharedCoreBuild.BuildLinux -logFile "$out/unity-linux-build.log"
player="$project/Builds/Linux/Workshop.x86_64"
[[ -x "$player" ]] || { echo 'Linux player missing or not executable' >&2; exit 74; }
# The player must be run in the broker-approved interactive graphical session.
# An exit code and a screenshot marker alone are insufficient for acceptance;
# evidence validation is performed separately by the managed controller.
set +e
"$player" -logFile "$out/unity-linux-player.log" --world-slice-smoke
exit_code=$?
set -e
printf 'PLAYER_EXIT_CODE=%s\n' "$exit_code" > "$out/unity-linux-player-exit.txt"
[[ "$exit_code" == 0 ]] || exit "$exit_code"
python3 "$root/scripts/verify_unity_linux_evidence.py" \
    --repo "$root" --output "$out" --player "$player" --source "$head"
