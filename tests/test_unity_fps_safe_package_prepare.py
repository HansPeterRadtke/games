"""Actual offline filesystem contract tests; never launch Unity."""
import importlib.util
import json
from pathlib import Path
import os
import unittest
import tempfile

ROOT = Path(__file__).resolve().parents[1]
SCRIPT = ROOT / "unity/tools/fps_demo/prepare_local_packages.py"
spec = importlib.util.spec_from_file_location("fps_prepare", SCRIPT)
prep = importlib.util.module_from_spec(spec)
spec.loader.exec_module(prep)


class PreparePackageTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.project = self.root / "project"
        self.packages = self.project / "Packages"
        self.packages.mkdir(parents=True)
        self.sources = self.root / "source"
        self.sources.mkdir()
        self.manifest = self.packages / "manifest.json"
        self.lock = self.packages / "packages-lock.json"
        self.manifest.write_bytes(b'{"dependencies":{"com.unity.ugui":"2.0.0","com.hpr.customerbridge":"1.0.0"}}\n')
        self.lock.write_bytes(b'{"dependencies":{}}\n')
        for n in prep.NAMES:
            p = self.sources / n
            p.mkdir()
            (p / "package.json").write_text(json.dumps({"name": n, "version": "0.1.0"}))
            (p / "preserve.txt").write_text(n)
        self.saved = self.manifest.read_bytes(), self.lock.read_bytes()
        self.name = prep.NAMES[-1]
        self.target = self.packages / self.name

    def snapshot(self):
        return {p.name: (os.readlink(p) if p.is_symlink() else "dir" if p.is_dir() else p.read_bytes())
                for p in self.packages.iterdir()}

    def assert_refused(self):
        before = self.snapshot()
        with self.assertRaises((ValueError, OSError, RuntimeError)):
            prep.prepare(self.project, self.sources, True)
        self.assertEqual(self.snapshot(), before)

    def test_plan_and_apply_idempotent_preserve_config(self):
        before = self.snapshot()
        result = prep.prepare(self.project, self.sources)
        self.assertEqual(self.snapshot(), before)
        self.assertEqual(sum(r["action"] == "create" for r in result["packages"]), 16)
        result = prep.prepare(self.project, self.sources, True)
        self.assertEqual(sum(r["action"] == "created" for r in result["packages"]), 16)
        for n in prep.NAMES:
            q = self.packages / n
            self.assertTrue(q.is_symlink())
            self.assertEqual(q.resolve(), self.sources / n)
            self.assertFalse(Path(os.readlink(q)).is_absolute())
            self.assertEqual((q / "preserve.txt").read_text(), n)
        self.assertEqual((self.manifest.read_bytes(), self.lock.read_bytes()), self.saved)
        again = prep.prepare(self.project, self.sources, True)
        self.assertTrue(all(r["action"] == "keep" for r in again["packages"]))
        self.assertFalse(again["native_resolution_verified"])

    def test_conflicting_directory_preserved_before_any_other_creation(self):
        self.target.mkdir()
        sentinel = self.target / "customer.txt"
        sentinel.write_bytes(b"customer-owned content")
        self.assert_refused()
        self.assertEqual(sentinel.read_bytes(), b"customer-owned content")

    def test_conflicting_file(self):
        self.target.write_bytes(b"preserve")
        self.assert_refused()

    def test_wrong_and_dangling_links(self):
        self.target.symlink_to(self.sources / prep.NAMES[0])
        self.assert_refused()
        self.target.unlink()
        self.target.symlink_to(self.root / "absent")
        self.assert_refused()

    def test_duplicate_identity_other_folder(self):
        p = self.packages / "renamed"
        p.mkdir()
        (p / "package.json").write_text(json.dumps({"name": self.name, "version": "0.1.0"}))
        self.assert_refused()

    def test_unknown_link(self):
        (self.packages / "unknown").symlink_to(self.root / "absent")
        self.assert_refused()

    def test_active_or_stale_editor_lock_not_deleted(self):
        (self.project / "Temp").mkdir()
        lock = self.project / "Temp/UnityLockfile"
        lock.write_text("owner lock")
        self.assert_refused()
        self.assertEqual(lock.read_text(), "owner lock")

    def test_missing_source_and_wrong_identity(self):
        f = self.sources / self.name / "package.json"
        f.write_text('{"name":"com.hpr.wrong","version":"0.1.0"}')
        self.assert_refused()
        f.unlink()
        self.assert_refused()

    def test_missing_ugui_does_not_rewrite_manifest(self):
        self.manifest.write_text('{"dependencies":{}}')
        self.assert_refused()

    def test_duplicate_json_and_linked_manifest(self):
        self.manifest.write_text('{"dependencies":{},"dependencies":{"com.unity.ugui":"2.0.0"}}')
        self.assert_refused()
        self.manifest.unlink()
        self.manifest.symlink_to(self.lock)
        self.assert_refused()

    def test_actual_repo_plan_no_mutation(self):
        project = ROOT / "unity/projects/fps_demo"
        before = (project / "Packages/manifest.json").read_bytes()
        lock = (project / "Packages/packages-lock.json").read_bytes()
        state = prep.prepare(project, ROOT / "unity/packages")
        self.assertEqual(len(state["packages"]), 16)
        self.assertEqual((project / "Packages/manifest.json").read_bytes(), before)
        self.assertEqual((project / "Packages/packages-lock.json").read_bytes(), lock)

    def test_launcher_wiring_no_lock_deletion_or_replacement(self):
        for name in ("setup_project.sh", "run_unity_batch.sh"):
            text = (SCRIPT.parent / name).read_text()
            self.assertIn("prepare_local_packages.py", text)
            self.assertIn("--apply", text)
            self.assertNotIn("shutil.rmtree", text)
            self.assertNotIn("target.unlink", text)
            self.assertNotIn("cleanup_locks", text)
            self.assertNotIn("rm -f", text)


    def test_actual_saved_embedded_lock_matches_manifests(self):
        packages = ROOT / "unity/packages"
        lock = json.loads((ROOT / "unity/projects/fps_demo/Packages/packages-lock.json").read_text())["dependencies"]
        names = {name for name, row in lock.items() if row.get("source") == "embedded"}
        self.assertEqual(names, set(prep.NAMES))
        manifests = {name: json.loads((packages / name / "package.json").read_text()) for name in names}
        embedded_overrides = {}
        for name, manifest in manifests.items():
            with self.subTest(package=name):
                row = lock[name]
                self.assertEqual(manifest["name"], name)
                self.assertEqual(row["version"], "file:" + name)
                self.assertEqual(row["depth"], 0)
                self.assertEqual(row["dependencies"], manifest.get("dependencies", {}))
                for dep, version in row["dependencies"].items():
                    self.assertIn(dep, lock)
                    if dep in manifests and manifests[dep]["version"] != version:
                        embedded_overrides[(name, dep)] = (version, manifests[dep]["version"])
        # Unity's native embedded resolution intentionally uses these existing
        # local 0.2.0 packages despite the two consumers' older declarations.
        # This is not a claim that arbitrary versions are interchangeable.
        self.assertEqual(embedded_overrides, {
            (consumer, dependency): ("0.1.0", "0.2.0")
            for consumer in ("com.hpr.bootstrap", "com.hpr.fpsdemo")
            for dependency in ("com.hpr.weapons", "com.hpr.ai")
        })
        self.assertEqual(lock["com.unity.ugui"]["version"], "2.0.0")
