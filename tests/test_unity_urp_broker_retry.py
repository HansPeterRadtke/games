"""Regression gates for broker-managed, retry-on-capacity Unity QA.

Only synthetic temporary projects are created by these tests; Unity and the
resource broker are never started during unit tests.
"""
from pathlib import Path
import importlib.util
import tempfile
import sys
import unittest
import hashlib
import json
import os
import signal
import time

QA = Path(__file__).resolve().parents[1] / "unity/tools/release/gameplay_suite/qa"
sys.path.insert(0, str(QA))
SPEC = importlib.util.spec_from_file_location("unity_urp_broker_retry", QA / "unity_urp_broker_retry.py")
worker = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(worker)


class RetryAdmission(unittest.TestCase):
    def test_overloaded_host_waits_and_does_not_fake_cpu_allocation(self):
        result = worker.admission_snapshot(8, 31.0, 71.0)
        self.assertEqual("wait_for_cpu", result["decision"])
        self.assertEqual(0, result["cpu_reservations_made"])
        self.assertTrue(result["reasons"])

    def test_healthy_host_candidate_requires_multiple_samples(self):
        first = worker.admission_snapshot(8, 4.0, 18.0)
        self.assertEqual("can_request_lease", first["decision"])
        self.assertFalse(worker.should_attempt([first], 2))
        self.assertTrue(worker.should_attempt([first, first], 2))
        self.assertFalse(worker.should_attempt([first, worker.admission_snapshot(8, 39.0, 81.0)], 2))

    def test_invalid_sample_fails_closed(self):
        for values in ((0, 1.0, 5.0), (8, -1.0, 5.0), (8, 1.0, 120.0)):
            with self.subTest(values=values), self.assertRaises(ValueError):
                worker.admission_snapshot(*values)

    def test_archive_checksum_is_pinned_and_never_mutated(self):
        with tempfile.TemporaryDirectory() as td:
            archive = Path(td) / "candidate.unitypackage"
            archive.write_bytes(b"fake immutable candidate")
            digest = hashlib.sha256(archive.read_bytes()).hexdigest()
            self.assertEqual(digest, worker.verify_archive(archive, digest))
            with self.assertRaises(ValueError):
                worker.verify_archive(archive, "0"*64)
            self.assertEqual(b"fake immutable candidate", archive.read_bytes())

    def test_prepare_new_project_only_writes_disposable_copy(self):
        with tempfile.TemporaryDirectory() as td:
            root = Path(td)
            source = root/"source"
            for name in ("ProjectSettings/ProjectVersion.txt",
                         "ProjectSettings/GraphicsSettings.asset",
                         "ProjectSettings/ProjectSettings.asset",
                         "Packages/manifest.json",
                         "Packages/packages-lock.json",
                         "Assets/HprPrivateUrpQA/HprTestUrp.asset",
                         "Assets/HprPrivateUrpQA/HprTestUrp.asset.meta",
                         "Assets/HprPrivateUrpQA.meta",
                         "Assets/UniversalRenderPipelineGlobalSettings.asset",
                         "Assets/DefaultVolumeProfile.asset"):
                f=source/name
                f.parent.mkdir(parents=True,exist_ok=True)
                f.write_text("fixture file " + name)
            (source/"ProjectSettings/ProjectVersion.txt").write_text("m_EditorVersion: 6000.6.7f1")
            (source/"ProjectSettings/ProjectSettings.asset").write_text("activeInputHandler: 1")
            (source/"Packages/manifest.json").write_text(json.dumps({"dependencies": {
                "com.unity.render-pipelines.universal": "17.6.0",
                "com.unity.inputsystem": "1.20.1"}}))
            snap={p.relative_to(source):p.read_bytes() for p in source.rglob("*") if p.is_file()}
            result = worker.prepare_project(source, root/"attempt-001")
            self.assertGreaterEqual(result["original_file_count"], 9)
            self.assertFalse((root/"attempt-001/Library").exists())
            self.assertFalse((root/"attempt-001/Assets/HPRGameplaySuite").exists())
            self.assertTrue((root/"attempt-001/Assets/HprPrivateUrpQA/HprTestUrp.asset").is_file())
            self.assertEqual(snap, {p.relative_to(source):p.read_bytes() for p in source.rglob("*") if p.is_file()})
            with self.assertRaises(FileExistsError):
                worker.prepare_project(source, root/"attempt-001")

    def test_skip_symlinked_source_and_never_overwrite_attempt(self):
        with tempfile.TemporaryDirectory() as td:
            root=Path(td)
            src=root/"fixture"; (src/"ProjectSettings").mkdir(parents=True)
            (src/"Packages").mkdir()
            (src/"Assets/HprPrivateUrpQA").mkdir(parents=True)
            (src/"ProjectSettings/ProjectVersion.txt").write_text("m_EditorVersion: 6000.6.7f1")
            (src/"ProjectSettings/GraphicsSettings.asset").write_text("sample render pipeline")
            (src/"ProjectSettings/ProjectSettings.asset").write_text("activeInputHandler: 1")
            (src/"Packages/manifest.json").write_text('{"dependencies":{"com.unity.inputsystem":"1.20.1","com.unity.render-pipelines.universal":"17.6.0"}}')
            (src/"Assets/HprPrivateUrpQA/HprTestUrp.asset").symlink_to(root/"external")
            with self.assertRaises(ValueError):
                worker.prepare_project(src,root/"output")

    def test_clean_fake_unity_exit_does_not_get_misreported(self):
        with tempfile.TemporaryDirectory(prefix="hpr-unity-clean-exit-") as td:
            root=Path(td)
            editor=root/"fake_editor"
            editor.write_text("#!/usr/bin/python3\n"
                              "from pathlib import Path\nimport sys\n"
                              "Path(sys.argv[-1]).write_text('Editor completed successfully')\n")
            editor.chmod(0o700)
            log=root/"editor.log"
            result=worker.run_unity(editor,root/"project",log,timeout=4)
            self.assertEqual(0,result["exit_code"])
            self.assertTrue(result["phase_success"])
            self.assertTrue(result["process_group_terminated"])
            self.assertFalse(result["orphaned_owned_compiler_detected"])
            self.assertIn("Editor completed successfully",log.read_text())

    def test_timeout_terminates_only_own_unity_compiler_process_group(self):
        with tempfile.TemporaryDirectory(prefix="hpr-owned-unity-child-group-") as td:
            root=Path(td)
            fake=root/"fake_editor"
            fake.write_text("#!/usr/bin/python3\n"
                            "import subprocess,os,time,sys\n"
                            "child=subprocess.Popen(['/usr/bin/python3','-c','import time;time.sleep(40)'])\n"
                            "open(sys.argv[-1]+'.pids','w').write(str(os.getpid())+' '+str(child.pid))\n"
                            "time.sleep(40)\n")
            fake.chmod(0o700)
            result=None
            try:
                result=worker.run_unity(fake,root/"project",root/"editor.log",timeout=1)
                self.assertEqual(124,result["exit_code"])
                self.assertTrue(result["process_group_terminated"])
                self.assertTrue((root/"editor.log.pids").exists())
                direct,descendant=map(int,(root/"editor.log.pids").read_text().split())
                for pid in (direct,descendant):
                    state=Path("/proc")/str(pid)/"stat"
                    if state.is_file():
                        self.assertEqual("Z",state.read_text().split(") ",1)[1].split()[0],
                                         "Test-owned Unity simulation left a running child")
            finally:
                # Test-only cleanup of the exact child created by this fixture;
                # never target another user's or an unmanaged process.
                pids=root/"editor.log.pids"
                if pids.exists():
                    for raw in pids.read_text().split():
                        pid=int(raw)
                        state=Path("/proc")/str(pid)/"stat"
                        if state.is_file() and state.read_text().split(") ",1)[1].split()[0]!="Z":
                            try: os.kill(pid,signal.SIGTERM)
                            except ProcessLookupError: pass

    def test_successful_editor_exit_with_live_compiler_is_not_a_clean_success(self):
        with tempfile.TemporaryDirectory(prefix="hpr-owned-orphan-compiler-") as td:
            root=Path(td)
            fake=root/"fake_editor"
            fake.write_text("#!/usr/bin/python3\n"
                            "import subprocess,os,sys\n"
                            "child=subprocess.Popen(['/usr/bin/python3','-c','import time;time.sleep(40)'])\n"
                            "open(sys.argv[-1]+'.pids','w').write(str(child.pid))\n"
                            "sys.exit(0)\n")
            fake.chmod(0o700)
            try:
                result=worker.run_unity(fake,root/"project",root/"editor.log",timeout=5)
                self.assertFalse(result["phase_success"])
                self.assertTrue(result["orphaned_owned_compiler_detected"])
                self.assertTrue(result["process_group_terminated"])
                self.assertEqual(125,result["exit_code"])
                orphan=int((root/"editor.log.pids").read_text())
                info=Path("/proc")/str(orphan)/"stat"
                if info.exists():
                    self.assertEqual("Z",info.read_text().split(") ",1)[1].split()[0])
            finally:
                # Explicitly remove ONLY this test's recorded child if its
                # own process did not perform proper group termination yet.
                pids=root/"editor.log.pids"
                if pids.exists():
                    orphan=int(pids.read_text())
                    info=Path("/proc")/str(orphan)/"stat"
                    if info.exists() and info.read_text().split(") ",1)[1].split()[0]!="Z":
                        try:os.kill(orphan,signal.SIGTERM)
                        except ProcessLookupError:pass

    def test_buyer_integrity_scan_refuses_symlink_to_unrelated_file(self):
        with tempfile.TemporaryDirectory(prefix="hpr-private-symlink-check-") as td:
            root=Path(td);customer=root/"customer";customer.mkdir()
            outside=root/"unrelated-private-data.txt"
            outside.write_text("unrelated owner file; never read as Unity buyer data")
            (customer/"Config.asset").symlink_to(outside)
            with self.assertRaises(ValueError):
                worker.original_files_integrity(customer,{"Config.asset":"0"*64})
            self.assertEqual("unrelated owner file; never read as Unity buyer data",outside.read_text())

    def test_buyer_integrity_scan_rejects_parent_escape_absolute_and_intermediate_symlink(self):
        with tempfile.TemporaryDirectory(prefix="hpr-private-path-check-") as td:
            root=Path(td);project=root/"buyer";project.mkdir()
            (root/"unrelated.txt").write_text("independent")
            (project/"LinkedAssets").symlink_to(root)
            for bad in ("../unrelated.txt",str(root/"unrelated.txt"),
                        "LinkedAssets/unrelated.txt"):
                with self.subTest(path=bad),self.assertRaises(ValueError):
                    worker.original_files_integrity(project,{bad:"0"*64})
            self.assertEqual("independent",(root/"unrelated.txt").read_text())

    def test_buyer_integrity_scan_accepts_only_valid_relative_hashes(self):
        with tempfile.TemporaryDirectory(prefix="hpr-private-hash-check-") as td:
            project=Path(td)
            original=project/"Original.asset"
            original.write_text("original buyer file")
            digest=hashlib.sha256(original.read_bytes()).hexdigest()
            self.assertEqual([],worker.original_files_integrity(project,{"Original.asset":digest}))
            self.assertEqual(["Original.asset"],worker.original_files_integrity(project,{
                "Original.asset":"0"*64}))
            with self.assertRaises(ValueError):
                worker.original_files_integrity(project,{"Original.asset":"invalid-digest"})

    def test_new_urp_customer_file_baseline_snapshots_only_whitelisted_folders(self):
        with tempfile.TemporaryDirectory(prefix="hpr-private-manifest-check-") as td:
            root=Path(td)
            for dirname in ("Assets", "Packages", "ProjectSettings", "Library"):
                (root/dirname).mkdir()
            expected={"Assets/OriginalPlayer.cs":"player",
                      "Assets/OriginalPlayer.cs.meta":"guid: "+"f"*32,
                      "Packages/manifest.json":"{}",
                      "ProjectSettings/ProjectVersion.txt":"6000.6.7f1"}
            for name,contents in expected.items():
                (root/name).write_text(contents)
            (root/"Library/unrelated-private-cache.bin").write_bytes(b"not buyer source")
            result=worker.capture_original_files(root)
            self.assertEqual(set(expected),set(result))
            self.assertEqual([],worker.original_files_integrity(root,result))
            (root/"Assets/OriginalPlayer.cs").write_text("damaged buyer source")
            self.assertEqual(["Assets/OriginalPlayer.cs"],
                             worker.original_files_integrity(root,result))

    def test_import_baseline_scan_never_follows_new_symlink_escape(self):
        with tempfile.TemporaryDirectory(prefix="hpr-private-baseline-symlink-") as td:
            root=Path(td);project=root/"Unity";project.mkdir()
            for dirname in ("Assets","Packages","ProjectSettings"):
                (project/dirname).mkdir()
            secret=root/"unrelated-owner-data.txt";secret.write_text("private owner data")
            (project/"Assets/Untrusted.asset").symlink_to(secret)
            with self.assertRaises(ValueError):
                worker.capture_original_files(project)
            self.assertEqual("private owner data",secret.read_text())

    def test_protected_buyer_hash_refuses_fifo_and_linked_project_parent(self):
        with tempfile.TemporaryDirectory() as td:
            root=Path(td)
            project=root/"actual";project.mkdir()
            os.mkfifo(project/"Pipe.asset")
            with self.assertRaises(ValueError):
                worker.original_files_integrity(project,{"Pipe.asset":"0"*64})
            (project/"Safe.asset").write_text("ordinary")
            (root/"link").symlink_to(project, target_is_directory=True)
            with self.assertRaises(ValueError):
                worker.original_files_integrity(root/"link",{"Safe.asset":"0"*64})

    def test_default_qa_is_current_source_not_historical_worktree(self):
        self.assertEqual(QA.resolve(), worker.DEFAULT_QA)

    def test_status_write_is_atomic_and_does_not_touch_sources(self):
        with tempfile.TemporaryDirectory() as td:
            file=Path(td)/"private"/"state.json"
            worker.atomic_status(file,{"phase":"waiting","attempts":0})
            self.assertEqual("waiting",json.loads(file.read_text())["phase"])
            self.assertEqual(0o600, file.stat().st_mode & 0o777)
            self.assertFalse(file.with_suffix(".tmp").exists())


if __name__ == "__main__":
    unittest.main()
