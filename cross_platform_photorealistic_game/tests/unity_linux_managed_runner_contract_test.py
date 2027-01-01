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

proposal = (ROOT / 'docs/target_host_managed_execution_proposal.md').read_text()
assert 'Nitro — Linux-only staged route' in proposal
assert 'unity-linux-prerequisite-inventory-v1' in proposal
assert 'unity-linux-world-slice-acceptance-v1' in proposal
assert 'Do not register, submit or execute `scripts/run_unity_world_slice_on_host.ps1` on Nitro.' in proposal
thinkstation = proposal.split('## ThinkStation — separate Windows host enrollment prerequisite',1)[1]
assert 'scripts/run_unity_world_slice_on_host.ps1' in thinkstation
assert 'No automatic transfer of a Nitro grant' in thinkstation
print('HOST_RUNNER_OS_SEPARATION_CONTRACT_PASS Nitro Linux vs ThinkStation Windows')

fingerprint = (ROOT / 'scripts/write_build_fingerprint.py').read_text()
assert "'platform':args.platform" in fingerprint
assert "'Linux': ['scripts/run_unity_world_slice_linux_managed.sh'" in fingerprint
assert "'Windows': ['scripts/build_unity_native.ps1'" in fingerprint
print('HOST_FINGERPRINT_PLATFORM_SOURCE_COVERAGE_PASS')
