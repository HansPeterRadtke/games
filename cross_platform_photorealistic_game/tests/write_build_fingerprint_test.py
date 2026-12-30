import json, subprocess, tempfile
from pathlib import Path
import shutil
ROOT=Path(__file__).resolve().parents[1]
SCRIPT=ROOT/'scripts'/'write_build_fingerprint.py'
with tempfile.TemporaryDirectory() as td:
    repo=Path(td)/'repo'; shutil.copytree(ROOT,repo,ignore=shutil.ignore_patterns('.git','Builds'))
    r=subprocess.run(['python3',str(repo/'scripts'/'write_build_fingerprint.py'),str(repo)],capture_output=True,text=True)
    assert r.returncode==0, r.stderr
    f=repo/'engine-unity'/'Builds'/'Windows'/'build-input-fingerprint.json'
    data=json.loads(f.read_text())
    assert data['schema']=='cross-platform-build-input-fingerprint-v1'
    assert len(data['files'])==12
    assert len(data['canonical_input_hash'])==64
print('BUILD_FINGERPRINT_TEST_PASS cases=1')
