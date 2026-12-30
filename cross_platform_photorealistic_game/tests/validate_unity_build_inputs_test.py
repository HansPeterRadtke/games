import json
import subprocess
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SCRIPT = ROOT / 'scripts' / 'validate_unity_build_inputs.py'

def run(root):
    return subprocess.run(['python3', str(SCRIPT), str(root)], text=True, capture_output=True)

def copy_tree(tmp):
    dst = Path(tmp) / 'repo'
    import shutil
    shutil.copytree(ROOT / 'engine-unity', dst / 'engine-unity')
    (dst / 'docs').mkdir(parents=True, exist_ok=True)
    shutil.copy2(ROOT / 'docs' / 'release_provenance_audit.json', dst / 'docs' / 'release_provenance_audit.json')
    return dst

with tempfile.TemporaryDirectory() as td:
    good = copy_tree(td)
    r = run(good)
    assert r.returncode == 0, r.stderr
    assert 'UNITY_BUILD_INPUTS_PASS' in r.stdout

with tempfile.TemporaryDirectory() as td:
    bad = copy_tree(td)
    p = bad / 'engine-unity' / 'Packages' / 'manifest.json'
    data = json.loads(p.read_text())
    del data['dependencies']['com.unity.modules.ui']
    p.write_text(json.dumps(data))
    r = run(bad)
    assert r.returncode != 0
    assert 'UNITY_BUILD_INPUTS_FAIL' in r.stderr

print('UNITY_BUILD_INPUTS_TEST_PASS cases=2')

# The host runner must validate fetched main, not a stale local checkout.
runner = (ROOT / 'scripts' / 'run_unity_world_slice_on_host.ps1').read_text()
assert runner.index('git pull --ff-only origin $Branch') < runner.index('& python.exe $preflight $root')
assert runner.index('& python.exe $preflight $root') < runner.index("'build_unity_native.ps1'")
print('UNITY_HOST_PREFLIGHT_ORDER_PASS')

runner = (ROOT / 'scripts' / 'run_unity_world_slice_on_host.ps1').read_text()
assert 'git rev-parse HEAD' in runner
assert 'git rev-parse "origin/$Branch"' in runner
assert 'Checkout is not at origin/$Branch' in runner
print('UNITY_CANONICAL_REVISION_ASSERT_PASS')
