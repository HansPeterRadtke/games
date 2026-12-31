"""Verify checked-in GLB is byte-identical to current compiled C++ layout."""
import argparse
import hashlib
import json
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'assets/tools'))
from export_workshop_glb import export, load_layout
from validate_manifests import validate


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--layout-dump', required=True, type=Path)
    args = parser.parse_args()
    layout = load_layout(args.layout_dump)
    assert len(layout) == 45
    with tempfile.TemporaryDirectory(prefix='gamecore-glb-test-') as tmp:
        generated, manifest_path = export(args.layout_dump, Path(tmp) / 'workshop-blockout.glb')
        assert not validate(manifest_path)
        checked_in = ROOT / 'assets/export/workshop-blockout.glb'
        assert generated.read_bytes() == checked_in.read_bytes(), 'Checked-in GLB drifted from shared C++ geometry'
        record = json.loads(manifest_path.read_text())
        canonical = json.loads((ROOT / 'assets/export/workshop-blockout.manifest.json').read_text())
        assert record['provenance']['content_hash_sha256'] == canonical['provenance']['content_hash_sha256']
        assert record['provenance']['source_identity_sha256'] == canonical['provenance']['source_identity_sha256']
        assert record['geometry'] == canonical['geometry']
        assert record['materials'] == canonical['materials']
    print('WORKSHOP_GLB_NATIVE_ROUNDTRIP_PASS boxes=45')


if __name__ == '__main__':
    main()
