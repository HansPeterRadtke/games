"""Private source-copy contracts. No Unity launch or shared tree mutation."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[1]
TOOLS = ROOT / "unity/tools/fps_demo"
sys.path.insert(0, str(TOOLS))
import prepare_isolated_project as isolate
import prepare_local_packages as local
sys.path.remove(str(TOOLS))


def put(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(data)
    return path


def json_file(path, data):
    return put(path, json.dumps(data).encode())


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


class IsolatedProjectTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.project = self.root / "source-project"
        self.packages = self.project / "Packages"
        self.sources = self.root / "first-party"
        self.dest = self.root / "fresh"
        self.asset = put(self.project / "Assets/Data/Asset.asset", b"asset")
        self.meta = put(self.project / "Assets/Data/Asset.asset.meta", b"guid: preserved")
        put(self.project / "Assets/Data.meta", b"data-folder-meta")
        put(self.project / "Assets/Scenes/Gameplay.unity", b"scene")
        put(self.project / "Assets/Scenes/Gameplay.unity.meta", b"scene-meta")
        put(self.project / "Assets/Scenes.meta", b"scenes-folder-meta")
        self.orphan = put(self.project / "Assets/Data/EmptyFolder.meta", b"empty-folder-meta")
        put(self.project / "ProjectSettings/ProjectVersion.txt", b"m_EditorVersion: 6000.4.0f1")
        self.request = json_file(self.packages / "manifest.json", {"dependencies":{"com.unity.ugui":"2.0.0"}})
        self.lock = json_file(self.packages / "packages-lock.json", {"dependencies":{
            name: {"source":"embedded", "version":"file:"+name, "dependencies":{}}
            for name in local.NAMES}})
        for name in local.NAMES:
            p = self.sources / name
            json_file(p / "package.json", {"name":name, "version":"0.1.0"})
            put(p / "Runtime/example.cs", name.encode())
            put(p / "Runtime/example.cs.meta", ("meta:"+name).encode())
        self.first_link = self.packages / local.NAMES[0]
        self.first_link.symlink_to(os.path.relpath(self.sources / local.NAMES[0], self.packages))
        self.cache = put(self.project / "Library/source-cache", b"must not copy")
        self.user_settings = put(self.project / "UserSettings/private.settings", b"must not copy")
        self.pack = "Free Wood Door Pack"
        self.pack_file = put(self.project / "Assets" / self.pack / "door.prefab", b"private art")
        put(self.project / "Assets" / self.pack / "door.prefab.meta", b"door-meta")
        put(self.project / "Assets" / (self.pack + ".meta"), b"pack-meta")
        self.disk = patch.object(isolate.shutil, "disk_usage", return_value=shutil._ntuple_diskusage(10**12, 0, 10**12))
        self.disk.start()
        self.addCleanup(self.disk.stop)

    def plan(self, **kw):
        return isolate.plan(self.project, self.sources, self.dest, **kw)

    def create(self, **kw):
        return isolate.create(self.project, self.sources, self.dest, **kw)

    def refusal(self, **kw):
        with self.assertRaises((ValueError, OSError, RuntimeError)):
            self.create(**kw)
        self.assertFalse(os.path.lexists(self.dest))

    def test_exact_independent_copy_and_plan(self):
        p = self.plan()
        self.assertFalse(self.dest.exists())
        self.assertIn(self.pack, p["omitted_present_packs"])
        self.assertEqual(p["asset_metadata_orphan"], ["Assets/Data/EmptyFolder.meta"])
        self.assertEqual(p["asset_metadata_missing"], [])
        original = self.asset.read_bytes(), self.meta.read_bytes(), self.request.read_bytes(), self.lock.read_bytes()
        result = self.create()
        self.assertTrue(result["original_source_bytes_verified_at_creation"])
        self.assertFalse(result["native_resolution_verified"])
        self.assertTrue(isolate.verify(self.dest)["matches_saved_copy_receipt"])
        self.assertEqual((self.dest/"Assets/Data/Asset.asset.meta").read_bytes(), self.meta.read_bytes())
        self.assertEqual((self.dest/"Assets/Data/EmptyFolder.meta").read_bytes(), self.orphan.read_bytes())
        for name in local.NAMES:
            a = self.sources/name/"Runtime/example.cs"
            b = self.dest/"Packages"/name/"Runtime/example.cs"
            self.assertEqual(a.read_bytes(), b.read_bytes())
            self.assertNotEqual(a.stat().st_ino, b.stat().st_ino)
            self.assertEqual(b.stat().st_nlink, 1)
            self.assertFalse((b.parents[1]).is_symlink())
        self.assertTrue(self.first_link.is_symlink())
        self.assertFalse((self.dest/"Library").exists())
        self.assertFalse((self.dest/"UserSettings").exists())
        self.assertFalse((self.dest/"Assets"/self.pack).exists())
        self.assertEqual(original, (self.asset.read_bytes(), self.meta.read_bytes(), self.request.read_bytes(), self.lock.read_bytes()))
        (self.dest/"Assets/Data/Asset.asset").write_bytes(b"other")
        self.assertEqual(self.asset.read_bytes(), b"asset")
        with self.assertRaises(ValueError):
            isolate.verify(self.dest)

    def test_selected_pack_copy_does_not_link_original(self):
        self.create(selected=(self.pack,))
        copy = self.dest/"Assets"/self.pack/"door.prefab"
        self.assertEqual(copy.read_bytes(), self.pack_file.read_bytes())
        self.assertNotEqual(copy.stat().st_ino, self.pack_file.stat().st_ino)
        self.assertEqual((self.dest/"Assets"/(self.pack+".meta")).read_bytes(), b"pack-meta")
        copy.write_bytes(b"changed")
        self.assertEqual(self.pack_file.read_bytes(), b"private art")

    def test_existing_destination_preserved(self):
        sentinel = put(self.dest/"customer.txt", b"must survive")
        with self.assertRaises(ValueError):
            self.create()
        self.assertEqual(sentinel.read_bytes(), b"must survive")
        self.assertEqual(list(self.dest.iterdir()), [sentinel])

    def test_source_destination_overlap(self):
        self.dest = self.project/"new"
        self.refusal()
        self.dest = self.sources/"new"
        self.refusal()

    def test_missing_selected_pack_or_invalid_selection(self):
        self.refusal(selected=("ALP_Assets",))
        self.refusal(selected=("not an asset",))
        self.refusal(selected=(self.pack,self.pack))
        for selection in ("../escape", self.pack+",", self.pack+","+self.pack):
            with self.assertRaises(ValueError):
                isolate.selected_names(selection)

    def test_unknown_asset_root_and_unknown_package(self):
        p = put(self.project/"Assets/Unclassified/keep.txt", b"not silently omitted")
        self.refusal()
        self.assertEqual(p.read_bytes(), b"not silently omitted")
        p.unlink()
        p.parent.rmdir()
        p = put(self.packages/"external-package.tgz", b"unclassified")
        self.refusal()
        self.assertEqual(p.read_bytes(), b"unclassified")

    def test_external_local_requests(self):
        json_file(self.request, {"dependencies":{"com.unity.ugui":"2.0.0","com.example":"file:../../other"}})
        self.refusal()

    def test_external_lock_source(self):
        json_file(self.lock, {"dependencies":{"com.example":{"source":"local","version":"file:../../other","dependencies":{}}}})
        self.refusal()

    def test_nested_external_package_request(self):
        json_file(self.sources/local.NAMES[0]/"package.json", {"name":local.NAMES[0],"version":"0.1.0","dependencies":{"com.example":"file:../../other"}})
        self.refusal()

    def test_unknown_embedded_lock_identity(self):
        json_file(self.lock, {"dependencies":{"com.example":{"source":"embedded","version":"file:com.example","dependencies":{}}}})
        self.refusal()

    def test_missing_lock_or_root_metadata(self):
        self.lock.unlink()
        self.refusal()
        json_file(self.lock, {"dependencies":{}})
        (self.project/"Assets/Data.meta").unlink()
        self.refusal()

    def test_source_link_outside_expected_roots(self):
        (self.project/"Assets/Data/linked.asset").symlink_to(self.pack_file)
        self.refusal()

    def test_source_package_conflict_and_active_lock(self):
        conflict = self.packages/local.NAMES[-1]
        conflict.mkdir()
        original = put(conflict/"keep", b"original")
        self.refusal()
        self.assertEqual(original.read_bytes(), b"original")
        original.unlink()
        conflict.rmdir()
        lock = put(self.project/"Temp/UnityLockfile", b"active or stale")
        self.refusal()
        self.assertEqual(lock.read_bytes(), b"active or stale")

    def test_budget_and_disk_refusal(self):
        self.refusal(max_bytes=1)
        with patch.object(isolate.shutil, "disk_usage", return_value=shutil._ntuple_diskusage(100, 0, 100)):
            self.refusal()

    def test_receipt_refuses_extra_paths_and_hardlinks(self):
        self.create()
        extra = put(self.dest/"extra.txt", b"x")
        with self.assertRaises(ValueError):
            isolate.verify(self.dest)
        extra.unlink()
        target = self.dest/"Assets/Data/Asset.asset"
        target.unlink()
        os.link(self.asset, target)
        with self.assertRaises(ValueError):
            isolate.verify(self.dest)
        self.assertEqual(self.asset.read_bytes(), b"asset")

    def test_receipt_bound_to_exact_destination(self):
        self.create()
        moved = self.root/"moved"
        self.dest.rename(moved)
        with self.assertRaises(ValueError):
            isolate.verify(moved)

    def test_partial_copy_has_no_success_receipt(self):
        original = isolate.file_hash
        count = [0]
        def fail_second(path, expected=None, target=None):
            if target is not None:
                count[0] += 1
                if count[0] == 2:
                    raise OSError("fixture copy interruption")
            return original(path, expected, target)
        with patch.object(isolate, "file_hash", side_effect=fail_second):
            with self.assertRaises(ValueError):
                self.create()
        self.assertTrue(self.dest.is_dir())
        self.assertFalse((self.dest/isolate.RECEIPT).exists())
        self.assertEqual(self.asset.read_bytes(), b"asset")
        with self.assertRaises((ValueError,OSError)):
            isolate.verify(self.dest)

    def test_source_change_after_copy_refused(self):
        original = isolate.file_hash
        def change(path, expected=None, target=None):
            value = original(path, expected, target)
            if path == self.asset and target is not None:
                self.asset.write_bytes(b"changed by fixture")
            return value
        with patch.object(isolate, "file_hash", side_effect=change):
            with self.assertRaises(ValueError):
                self.create()
        self.assertFalse((self.dest/isolate.RECEIPT).exists())

    def test_legacy_reset_and_native_implicit_invocation_refused(self):
        env = os.environ.copy()
        env.update({"TEMP_PROJECT":str(self.dest),"RESET_TEMP_ROOT":"1","MAIN_PROJECT":str(self.project),"PACKAGE_ROOT":str(self.sources)})
        p = subprocess.run(["bash",str(TOOLS/"sync_temp_project.sh")],env=env,capture_output=True,text=True)
        self.assertNotEqual(p.returncode,0)
        self.assertFalse(self.dest.exists())
        p = subprocess.run(["bash",str(TOOLS/"temp_apply_and_build.sh")],env=env,capture_output=True,text=True)
        self.assertNotEqual(p.returncode,0)
        self.assertFalse(self.dest.exists())


if __name__ == "__main__":
    unittest.main()
