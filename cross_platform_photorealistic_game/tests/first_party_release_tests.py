import importlib.util
import json
import tempfile
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'assets/tools'))
SPEC = importlib.util.spec_from_file_location('release_check', ROOT / 'assets/tools/check_first_party_release.py')
MODULE = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(MODULE)


class FirstPartyReleaseTests(unittest.TestCase):
    def test_existing_procedural_blockout_is_cleared_by_local_gate(self):
        self.assertEqual(MODULE.check(ROOT / 'assets'), [])

    def test_unknown_license_not_cleared(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            (root / 'schema').mkdir()
            data = json.loads((ROOT / 'assets/schema/primitive-workshop.manifest.json').read_text())
            data['license'] = {'name': 'unknown', 'status': 'unknown'}
            (root / 'schema/sample.manifest.json').write_text(json.dumps(data))
            self.assertTrue(any('not cleared' in x for x in MODULE.check(root)))

    def test_unmanifested_import_not_cleared(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            (root / 'source').mkdir()
            (root / 'source/borrowed.glb').write_bytes(b'unknown')
            self.assertTrue(any('lacks adjacent' in x for x in MODULE.check(root)))


if __name__ == '__main__':
    unittest.main()
