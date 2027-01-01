from pathlib import Path
import hashlib
import subprocess
import sys
import tempfile
import zipfile
root=Path(__file__).resolve().parents[1]
with tempfile.TemporaryDirectory() as d:
    a,b=Path(d)/'a.zip',Path(d)/'b.zip'
    for out in (a,b):
        subprocess.run([sys.executable,str(root/'scripts/package_workshop_review.py'),str(out)],check=True,capture_output=True)
    assert a.read_bytes()==b.read_bytes()
    with zipfile.ZipFile(a) as z:
        names=z.namelist()
        assert len(names)==6
        sums=z.read('SHA256SUMS.txt').decode().splitlines()
        assert len(sums)==4
        for line in sums:
            digest,name=line.split('  ',1)
            assert hashlib.sha256(z.read(name)).hexdigest()==digest
        assert b'not engine screenshots' in z.read('REVIEW.txt')
print('WORKSHOP_REVIEW_PACKAGE_PASS deterministic=1 provenance=original')
