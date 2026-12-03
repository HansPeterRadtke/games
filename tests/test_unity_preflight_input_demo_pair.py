"""Private paired input demo source/report oracle: no Unity process is launched."""
import copy
import importlib.util
import json
from pathlib import Path
import tempfile
import subprocess
import sys
import unittest

QA = Path(__file__).resolve().parents[1] / "unity/tools/release/preflight_bundle/qa/verify_input_demo_pair.py"
SPEC = importlib.util.spec_from_file_location("verify_input_demo_pair", QA)
Q = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(Q)


def example(editor, guarded=False):
    # Independent expected contract of the minimal fixture. No material/renderer
    # or controller is present: the combined guard case must remain REVIEW.
    version = {"2022.3.22f1": "1.7.0", "6000.6.8f1": "1.20.1"}[editor]
    return {
        "unityVersion": editor, "status": "REVIEW_REQUIRED" if guarded else "ISSUES_FOUND",
        "input": {
            "editorVersion": editor, "inputHandling": "New only",
            "inputSystemPackage": f"file:/data/apps/Unity/Hub/Editor/{editor}/Editor/Data/Resources/PackageManager/Editor/com.unity.inputsystem-{version}.tgz",
            "activeBuildProfile": "No custom build profile" if editor.startswith("6000.") else "Not available in this Unity version",
            "result": "NO_OBVIOUS_RISK_DETECTED" if guarded else "RISKS_FOUND",
            "scriptsRead": 1, "definiteRisks": 0 if guarded else 1, "uncertainRisks": 0,
            "findingsTruncated": False, "scriptScanTruncated": False,
            "findings": [] if guarded else [
                {"severity": "RISK", "rule": "LEGACY_API_IN_NEW_ONLY",
                 "asset": "Assets/HPRPrivateInputRiskDemo/HprPreflightInputRiskDemo.cs",
                 "line": 8, "detail": "Old input API in New-only mode"}],
        },
        "animator": {"unityVersion": editor, "status": "NO_ISSUES_IN_CHECKED_CONTRACTS",
                     "controllersChecked": 0, "transitionsChecked": 0, "statesChecked": 0,
                     "definiteFindings": 0, "incomplete": False, "findings": []},
        "rendering": {"schema": "hpr-render-readiness-v1", "status": "REVIEW_REQUIRED",
                      "unityVersion": editor, "scannedUtc": "2026-12-03T20:00:00Z",
                      "folder": "Assets", "pipeline": "BUILT_IN", "materialPathsInspected": 0,
                      "materialSubassetsInspected": 0, "prefabPathsInspected": 0, "rendererSlotsInspected": 0,
                      "definiteFailures": 0, "reviews": 1, "unverified": 0, "findings": [
                          {"severity": "REVIEW", "code": "NO_RENDERING_ASSETS_IN_SCOPE",
                           "assetPath": "Assets", "host": "", "shader": "", "explanation": "No inspected render assets"}]},
    }


class PairedInputDemoTests(unittest.TestCase):
    def setUp(self):
        self.editor = "2022.3.22f1"
        self.bad, self.good = example(self.editor), example(self.editor, True)

    def test_exact_source_pair_and_risk_line(self):
        positive, guarded = Q.fixture_source(False), Q.fixture_source(True)
        self.assertEqual(Q.risk_line(), 8)
        self.assertEqual(positive.splitlines()[7], "        return UnityEngine.Input.GetKeyDown(KeyCode.B);")
        self.assertEqual(guarded.splitlines()[6:11], [
            "#if ENABLE_LEGACY_INPUT_MANAGER", positive.splitlines()[7],
            "#else", "        return false;", "#endif"])
        self.assertEqual(positive.replace("// Unguarded negative example.\n", "#if ENABLE_LEGACY_INPUT_MANAGER\n").replace(
            positive.splitlines()[7] + "\n", positive.splitlines()[7] + "\n#else\n        return false;\n#endif\n"), guarded)
        with self.assertRaises(ValueError):
            Q.fixture_source(1)

    def test_both_versions_and_timestamp_difference(self):
        for version in ("2022.3.22f1", "6000.6.8f1"):
            with self.subTest(version=version):
                a, b = example(version), example(version, True)
                b["rendering"]["scannedUtc"] = "2026-12-03T20:02:00Z"
                result = Q.validate_pair(a, b, version)
                self.assertEqual(result["positive_definite_risks"], 1)
                self.assertEqual(result["guarded_definite_risks"], 0)
                self.assertEqual(result["guarded_combined_status"], "REVIEW_REQUIRED")
                self.assertFalse(result["native_execution_verified"])
                self.assertFalse(result["actual_gui_verified"])
                self.assertFalse(result["commercial_distribution"])
        with self.assertRaises(ValueError):
            Q.local_dependency("6000.7.0f1")

    def test_wrong_mode_dependency_profile_version_and_unverified_coverage(self):
        cases = [
            ("inputHandling", "Both"), ("inputSystemPackage", "1.7.0"),
            ("activeBuildProfile", "Assets/CustomProfile.asset"), ("editorVersion", "6000.6.8f1"),
            ("scriptsRead", 2), ("scriptsRead", True), ("findingsTruncated", True),
            ("scriptScanTruncated", None), ("uncertainRisks", 1), ("definiteRisks", 0),
        ]
        for key, value in cases:
            with self.subTest(key=key, value=value):
                changed = copy.deepcopy(self.bad)
                changed["input"][key] = value
                with self.assertRaises(ValueError):
                    Q.validate_pair(changed, self.good, self.editor)

    def test_exact_finding_and_negative_control(self):
        for key, value in (("asset", "Assets/Another.cs"), ("line", 9),
                           ("rule", "UNKNOWN_INPUT_MODE"), ("severity", "REVIEW"), ("detail", "")):
            with self.subTest(key=key):
                changed = copy.deepcopy(self.bad)
                changed["input"]["findings"][0][key] = value
                with self.assertRaises(ValueError):
                    Q.validate_pair(changed, self.good, self.editor)
        for report in (self.bad, self.good):
            with self.subTest(guarded=report is self.good):
                changed = copy.deepcopy(report)
                changed["input"]["findings"].append(copy.deepcopy(self.bad["input"]["findings"][0]))
                with self.assertRaises(ValueError):
                    Q.validate_pair(changed if report is self.bad else self.bad,
                                    changed if report is self.good else self.good, self.editor)

    def test_other_modules_cannot_hide_or_create_false_clean_result(self):
        for area, key, value in (("animator", "incomplete", True),
                                 ("animator", "definiteFindings", 1),
                                 ("rendering", "unverified", 1),
                                 ("rendering", "pipeline", "URP"),
                                 ("rendering", "reviews", 0)):
            with self.subTest(area=area, key=key):
                changed = copy.deepcopy(self.good)
                changed[area][key] = value
                with self.assertRaises(ValueError):
                    Q.validate_pair(self.bad, changed, self.editor)
        changed = copy.deepcopy(self.good)
        changed["status"] = "NO_ISSUES_IN_CHECKED_CONTRACTS"
        with self.assertRaises(ValueError):
            Q.validate_pair(self.bad, changed, self.editor)
        changed = copy.deepcopy(self.good)
        changed["rendering"]["findings"][0]["explanation"] = "Different result"
        with self.assertRaises(ValueError):
            Q.validate_pair(self.bad, changed, self.editor)

    def test_report_reader_rejects_duplicate_constants_links_and_oversize(self):
        with tempfile.TemporaryDirectory() as folder:
            p = Path(folder) / "report.json"
            p.write_text(json.dumps(self.bad))
            self.assertEqual(Q.load_report(p), self.bad)
            for raw in ('{"input": {}, "input": {}}', '{"a": NaN}', 'not JSON'):
                p.write_text(raw)
                with self.assertRaises(ValueError):
                    Q.load_report(p)
            p.write_bytes(b" " * (Q.MAX_REPORT_BYTES + 1))
            with self.assertRaises(ValueError):
                Q.load_report(p)
            link = p.with_name("link")
            link.symlink_to(p)
            with self.assertRaises(ValueError):
                Q.load_report(link)
            p.write_text(json.dumps(self.bad))
            child = p.parent / "real-dir"
            child.mkdir()
            (child / "report.json").write_text(json.dumps(self.bad))
            alias = p.parent / "directory-link"
            alias.symlink_to(child, target_is_directory=True)
            with self.assertRaises(ValueError):
                Q.load_report(alias / "report.json")

    def test_cli_reports_content_only_and_exits_nonzero_for_reversed_pair(self):
        with tempfile.TemporaryDirectory() as folder:
            a = Path(folder) / "positive.json"
            b = Path(folder) / "guarded.json"
            a.write_text(json.dumps(self.bad))
            b.write_text(json.dumps(self.good))
            args = [sys.executable, "-B", str(QA), "--positive", str(a),
                    "--guarded", str(b), "--editor", self.editor]
            run = subprocess.run(args, capture_output=True, text=True, timeout=5)
            self.assertEqual(run.returncode, 0, run.stderr)
            self.assertEqual(json.loads(run.stdout)["status"],
                             "PAIRED_REPORT_CONTENT_PASS_NOT_NATIVE_ACCEPTANCE")
            a.write_text(json.dumps(self.good))
            b.write_text(json.dumps(self.bad))
            run = subprocess.run(args, capture_output=True, text=True, timeout=5)
            self.assertNotEqual(run.returncode, 0)
            self.assertNotIn("PAIRED_REPORT_CONTENT_PASS", run.stdout)


if __name__ == "__main__":
    unittest.main()
