from pathlib import Path
ROOT = Path(__file__).resolve().parents[1]
runner = (ROOT / 'scripts/run_unity_world_slice_linux_managed.sh').read_text()
build = (ROOT / 'engine-unity/Assets/Editor/SharedCoreBuild.cs').read_text()
verifier = (ROOT / 'scripts/verify_unity_linux_evidence.py').read_text()
assert 'BuildTarget.StandaloneLinux64' in build
assert 'public static void BuildLinux()' in build
assert 'BuildTarget.StandaloneWindows64' in build
for marker in ('set -euo pipefail', 'uname -s', 'DISPLAY:-', 'WAYLAND_DISPLAY:-',
               'git -C "$root" status --porcelain', 'git -C "$root" ls-remote --heads origin main',
               'validate_unity_build_inputs.py', '-std=c++14 -O2 -fPIC -shared',
               'libGameCore.so', 'SharedCoreBuild.BuildLinux', '--world-slice-smoke',
               'verify_unity_linux_evidence.py'):
    assert marker in runner, marker
assert 'scripts/run_unity_world_slice_on_host.ps1' not in runner
assert 'NOT a broker admission' in runner
assert 'write_build_fingerprint.py\" \"$root\" --platform Linux' in runner
assert 'NOT VERIFIED HERE: broker controller must attach exact lease/PID/cgroup' in verifier
print('UNITY_LINUX_MANAGED_RUNNER_SOURCE_CONTRACT_PASS no host execution')
