"""Independent byte-level package guard fixtures for a newly created Unity product."""
import importlib.util
import io
from pathlib import Path
import tarfile
from tempfile import TemporaryDirectory
import unittest

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / 'unity/tools/release/animator_contract_audit/qa/check_animator_archive.py'
spec = importlib.util.spec_from_file_location('hpr_animator_archive_guard', SOURCE)
mod = importlib.util.module_from_spec(spec)
spec.loader.exec_module(mod)


class AnimatorContractPackageIdentityTests(unittest.TestCase):
    def fixture(self, base, *, alter=None, unity2022=False):
        project = base / 'project'
        project.mkdir()
        package = base / 'product.unitypackage'
        paths = {
            'Assets/HPRAnimatorContract': None,
            'Assets/HPRAnimatorContract/Editor': None,
            'Assets/HPRAnimatorContract/README.md': b'Animator buyer instructions',
            'Assets/HPRAnimatorContract/Editor/HprAnimatorContractAudit.cs': b'// original animator tool source',
        }
        with tarfile.open(package, 'w:gz') as out:
            if unity2022:
                directory = tarfile.TarInfo('.')
                directory.type = tarfile.DIRTYPE
                out.addfile(directory)
            for i, (name, data) in enumerate(paths.items(), 1):
                guid = f'{i:032x}'
                if unity2022:
                    directory = tarfile.TarInfo('./' + guid)
                    directory.type = tarfile.DIRTYPE
                    out.addfile(directory)
                p = project / name
                if data is None: p.mkdir(parents=True, exist_ok=True)
                else:
                    p.parent.mkdir(parents=True, exist_ok=True)
                    p.write_bytes(data)
                meta = f'fileFormatVersion: 2\nguid: {guid}\n'.encode()
                Path(str(p) + '.meta').write_bytes(meta)
                for part, content in [('pathname', name.encode()), ('asset.meta', meta)]:
                    m = tarfile.TarInfo(('./' if unity2022 else '') + guid + '/' + part)
                    m.size = len(content)
                    out.addfile(m, io.BytesIO(content))
                if data is not None:
                    m = tarfile.TarInfo(('./' if unity2022 else '') + guid + '/asset');m.size = len(data)
                    out.addfile(m, io.BytesIO(data))
        if alter == 'file': (project / 'Assets/HPRAnimatorContract/README.md').write_text('modified')
        if alter == 'guid': Path(str(project / 'Assets/HPRAnimatorContract/README.md') + '.meta').write_text('guid: abcd\n')
        return package, project

    def test_exact_archive_and_import(self):
        with TemporaryDirectory() as tmp:
            a, p = self.fixture(Path(tmp))
            self.assertEqual(mod.check(a, p)['status'], 'PASS')

    def test_real_unity2022_dot_prefix_and_guid_directories_are_accepted(self):
        with TemporaryDirectory() as tmp:
            archive, project = self.fixture(Path(tmp), unity2022=True)
            verified = mod.check(archive, project)
            self.assertEqual(verified['status'], 'PASS', verified)
            self.assertEqual(verified['paths_verified'], 4)

    def test_unity2022_prefix_does_not_allow_traversal_or_extraneous_paths(self):
        with TemporaryDirectory() as tmp:
            archive, project = self.fixture(Path(tmp), unity2022=True)
            bad = Path(tmp) / 'unsafe-dot-prefix.unitypackage'
            with tarfile.open(archive, 'r:gz') as src, tarfile.open(bad, 'w:gz') as out:
                for member in src:
                    out.addfile(member, src.extractfile(member) if member.isfile() else None)
                payload = b'outside-the-original-buyer-root'
                item = tarfile.TarInfo('./../f' + 'f'*31 + '/asset')
                item.size = len(payload)
                out.addfile(item, io.BytesIO(payload))
            verified = mod.check(bad, project)
            self.assertEqual(verified['status'], 'FAIL', verified)
            self.assertTrue(any('Unexpected Unity package member' in msg for msg in verified['issues']))

    def test_missing_packaged_file_payload_does_not_pass_as_folder(self):
        with TemporaryDirectory() as tmp:
            a, p = self.fixture(Path(tmp))
            bad = Path(tmp) / 'missing-readme-payload.unitypackage'
            with tarfile.open(a, 'r:gz') as src, tarfile.open(bad, 'w:gz') as out:
                for member in src:
                    if member.name == f'{3:032x}/asset':
                        continue
                    out.addfile(member, src.extractfile(member) if member.isfile() else None)
            readme = p / 'Assets/HPRAnimatorContract/README.md'
            readme.unlink()
            readme.mkdir()
            result = mod.check(bad, p)
            self.assertEqual(result['status'], 'FAIL', result)
            self.assertTrue(any('Missing packaged file payload' in x for x in result['issues']), result)

    def test_folder_disguised_as_file_is_rejected_even_with_payload(self):
        with TemporaryDirectory() as tmp:
            a, p = self.fixture(Path(tmp))
            bad = Path(tmp) / 'folder-with-file-payload.unitypackage'
            with tarfile.open(a, 'r:gz') as src, tarfile.open(bad, 'w:gz') as out:
                for member in src:
                    out.addfile(member, src.extractfile(member) if member.isfile() else None)
                payload = b'unexpected folder payload'
                member = tarfile.TarInfo(f'{1:032x}/asset')
                member.size = len(payload)
                out.addfile(member, io.BytesIO(payload))
            result = mod.check(bad, p)
            self.assertEqual(result['status'], 'FAIL', result)
            self.assertTrue(any('Expected product folder differs' in x for x in result['issues']), result)

    def test_changed_customer_asset_fails(self):
        with TemporaryDirectory() as tmp:
            a, p = self.fixture(Path(tmp), alter='file')
            self.assertEqual(mod.check(a, p)['status'], 'FAIL')

    def test_changed_imported_meta_fails(self):
        with TemporaryDirectory() as tmp:
            a, p = self.fixture(Path(tmp), alter='guid')
            self.assertEqual(mod.check(a, p)['status'], 'FAIL')

    def test_unknown_archive_root_fails(self):
        with TemporaryDirectory() as tmp:
            a, p = self.fixture(Path(tmp))
            bad = Path(tmp) / 'unexpected.unitypackage'
            with tarfile.open(a, 'r:gz') as src, tarfile.open(bad, 'w:gz') as out:
                for m in src:
                    out.addfile(m, src.extractfile(m) if m.isfile() else None)
                payload = b'Assets/OtherVendor/Unwanted.cs'
                m = tarfile.TarInfo('f' * 32 + '/pathname')
                m.size = len(payload)
                out.addfile(m, io.BytesIO(payload))
            result = mod.check(bad, p)
            self.assertEqual(result['status'], 'FAIL')
            self.assertTrue(any('outside' in err for err in result['issues']), result)


if __name__ == '__main__':
    unittest.main()
