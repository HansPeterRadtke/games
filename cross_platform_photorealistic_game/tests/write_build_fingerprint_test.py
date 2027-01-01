import json
import shutil
import subprocess
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
with tempfile.TemporaryDirectory(prefix='gamecore-fingerprint-') as td:
    repo = Path(td) / 'repo'
    shutil.copytree(ROOT, repo, ignore=shutil.ignore_patterns('.git', 'Builds'))
    hashes = {}
    for platform, required, excluded in (
        ('Windows', 'scripts/run_unity_world_slice_on_host.ps1', 'scripts/run_unity_world_slice_linux_managed.sh'),
        ('Linux', 'scripts/run_unity_world_slice_linux_managed.sh', 'scripts/run_unity_world_slice_on_host.ps1'),
    ):
        result = subprocess.run(['python3', str(repo / 'scripts/write_build_fingerprint.py'),
                                 str(repo), '--platform', platform], capture_output=True, text=True)
        assert result.returncode == 0, result.stderr
        record = json.loads((repo / 'engine-unity/Builds' / platform / 'build-input-fingerprint.json').read_text())
        assert record['schema'] == 'cross-platform-build-input-fingerprint-v1'
        assert record['platform'] == platform
        assert len(record['canonical_input_hash']) == 64
        paths = {entry['path'] for entry in record['files']}
        assert required in paths and excluded not in paths
        assert 'core/game_core.cpp' in paths
        hashes[platform] = record['canonical_input_hash']
    assert hashes['Linux'] != hashes['Windows']
print('BUILD_FINGERPRINT_TEST_PASS platforms=Linux,Windows')
