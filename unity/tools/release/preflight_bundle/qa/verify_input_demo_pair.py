#!/usr/bin/env python3
"""Private QA: exact paired input-risk fixture and exported-report oracle.

This does not launch Unity, execute input, import packages, validate screenshots
or certify native acceptance. A separate native run must prove package bytes,
settings, local dependency lock, genuine UI interaction and source preservation.
"""
import argparse
import json
from pathlib import Path
import stat

EDITORS = {"2022.3.22f1": "1.7.0", "6000.6.8f1": "1.20.1"}
ASSET = "Assets/HPRPrivateInputRiskDemo/HprPreflightInputRiskDemo.cs"
LEGACY_CALL = "        return UnityEngine.Input.GetKeyDown(KeyCode.B);"
SOURCE_HEAD = (
    "using UnityEngine;\n"
    "public sealed class HprPreflightInputRiskDemo : MonoBehaviour\n"
    "{\n"
    "    // Private QA only. No Update, callback, or attached scene object.\n"
    "    public bool Probe()\n"
    "    {\n"
)
SOURCE_TAIL = "    }\n}\n"
MAX_REPORT_BYTES = 4 * 1024 * 1024


def fixture_source(guarded):
    if type(guarded) is not bool:
        raise ValueError("Guard selection must be a Boolean")
    before = "#if ENABLE_LEGACY_INPUT_MANAGER\n" if guarded else "// Unguarded negative example.\n"
    after = "\n#else\n        return false;\n#endif\n" if guarded else "\n"
    return SOURCE_HEAD + before + LEGACY_CALL + after + SOURCE_TAIL


def risk_line():
    return fixture_source(False).splitlines().index(LEGACY_CALL) + 1


def local_dependency(editor):
    if editor not in EDITORS:
        raise ValueError("Only the two pinned native Editor versions are supported")
    return "file:/data/apps/Unity/Hub/Editor/{}/Editor/Data/Resources/PackageManager/Editor/com.unity.inputsystem-{}.tgz".format(
        editor, EDITORS[editor]
    )


def _need(condition, reason):
    if not condition:
        raise ValueError(reason)


def _mapping(value, name):
    _need(isinstance(value, dict), name + " is not an object")
    return value


def _integer(obj, key, expected):
    value = obj.get(key)
    _need(type(value) is int and value == expected, key + " differs from the minimal fixture")


def _equal(obj, key, expected):
    _need(obj.get(key) == expected, key + " differs from the minimal fixture")


def _false(obj, key):
    _need(obj.get(key) is False, key + " must explicitly be false")


def _check_input(report, editor, guarded):
    item = _mapping(report.get("input"), "input")
    _equal(item, "editorVersion", editor)
    _equal(item, "inputHandling", "New only")
    _equal(item, "inputSystemPackage", local_dependency(editor))
    _equal(item, "activeBuildProfile", "No custom build profile" if editor.startswith("6000.") else "Not available in this Unity version")
    _integer(item, "scriptsRead", 1)
    _integer(item, "definiteRisks", 0 if guarded else 1)
    _integer(item, "uncertainRisks", 0)
    _false(item, "findingsTruncated")
    _false(item, "scriptScanTruncated")
    _equal(item, "result", "NO_OBVIOUS_RISK_DETECTED" if guarded else "RISKS_FOUND")
    rows = item.get("findings")
    _need(isinstance(rows, list) and len(rows) == (0 if guarded else 1), "Unexpected input findings")
    if not guarded:
        finding = _mapping(rows[0], "input finding")
        _equal(finding, "severity", "RISK")
        _equal(finding, "rule", "LEGACY_API_IN_NEW_ONLY")
        _equal(finding, "asset", ASSET)
        _integer(finding, "line", risk_line())
        _need(isinstance(finding.get("detail"), str) and bool(finding["detail"].strip()), "Missing finding detail")


def _check_other_modules(report, editor):
    animator = _mapping(report.get("animator"), "animator")
    _equal(animator, "unityVersion", editor)
    _equal(animator, "status", "NO_ISSUES_IN_CHECKED_CONTRACTS")
    for key in ("controllersChecked", "transitionsChecked", "statesChecked", "definiteFindings"):
        _integer(animator, key, 0)
    _false(animator, "incomplete")
    _equal(animator, "findings", [])
    rendering = _mapping(report.get("rendering"), "rendering")
    _equal(rendering, "unityVersion", editor)
    _equal(rendering, "schema", "hpr-render-readiness-v1")
    _equal(rendering, "folder", "Assets")
    _equal(rendering, "pipeline", "BUILT_IN")
    _equal(rendering, "status", "REVIEW_REQUIRED")
    for key in ("materialPathsInspected", "materialSubassetsInspected", "prefabPathsInspected",
                "rendererSlotsInspected", "definiteFailures", "unverified"):
        _integer(rendering, key, 0)
    _integer(rendering, "reviews", 1)
    rows = rendering.get("findings")
    _need(isinstance(rows, list) and len(rows) == 1, "Expected only the explicit no-render-assets review")
    finding = _mapping(rows[0], "rendering finding")
    for key, expected in (("severity", "REVIEW"), ("code", "NO_RENDERING_ASSETS_IN_SCOPE"),
                          ("assetPath", "Assets"), ("host", ""), ("shader", "")):
        _equal(finding, key, expected)
    _need(isinstance(finding.get("explanation"), str) and bool(finding["explanation"].strip()), "Missing rendering review detail")
    _need(isinstance(rendering.get("scannedUtc"), str) and bool(rendering["scannedUtc"].strip()), "Missing rendering scan timestamp")


def validate_pair(positive, guarded, editor):
    """Check exact report semantics, never provenance or execution by itself."""
    local_dependency(editor)
    for report, is_guarded in ((positive, False), (guarded, True)):
        _mapping(report, "combined report")
        _equal(report, "unityVersion", editor)
        _equal(report, "status", "REVIEW_REQUIRED" if is_guarded else "ISSUES_FOUND")
        _check_input(report, editor, is_guarded)
        _check_other_modules(report, editor)
    _need(positive["animator"] == guarded["animator"], "Animator report changed")
    a = {k: v for k, v in positive["rendering"].items() if k != "scannedUtc"}
    b = {k: v for k, v in guarded["rendering"].items() if k != "scannedUtc"}
    _need(a == b, "Rendering report changed other than the timestamp")
    return {"status": "PAIRED_REPORT_CONTENT_PASS_NOT_NATIVE_ACCEPTANCE",
            "editor": editor, "fixture_asset": ASSET, "risk_line": risk_line(),
            "positive_definite_risks": 1, "guarded_definite_risks": 0,
            "positive_combined_status": "ISSUES_FOUND", "guarded_combined_status": "REVIEW_REQUIRED",
            "native_execution_verified": False, "actual_gui_verified": False,
            "commercial_distribution": False}


def _unique_pairs(pairs):
    out = {}
    for key, value in pairs:
        _need(key not in out, "Duplicate JSON key")
        out[key] = value
    return out


def _invalid_constant(value):
    raise ValueError("Nonstandard JSON constant: " + value)


def load_report(path):
    path = Path(path)
    path = path.absolute()
    _need(".." not in path.parts and all(parent.is_dir() and not parent.is_symlink()
          for parent in path.parents), "Linked or missing report ancestor")
    _need(path.is_file() and not path.is_symlink() and stat.S_ISREG(path.lstat().st_mode),
          "Expected an ordinary report file")
    before = path.stat()
    _need(0 < before.st_size <= MAX_REPORT_BYTES, "Report exceeds bounded size or is empty")
    with path.open("rb") as file:
        raw = file.read(MAX_REPORT_BYTES + 1)
    after = path.stat()
    _need(len(raw) == before.st_size and
          (before.st_dev, before.st_ino, before.st_size, before.st_mtime_ns) ==
          (after.st_dev, after.st_ino, after.st_size, after.st_mtime_ns),
          "Report changed during bounded read")
    return json.loads(raw, object_pairs_hook=_unique_pairs, parse_constant=_invalid_constant)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--positive", type=Path, required=True)
    parser.add_argument("--guarded", type=Path, required=True)
    parser.add_argument("--editor", choices=tuple(EDITORS), required=True)
    args = parser.parse_args()
    print(json.dumps(validate_pair(load_report(args.positive), load_report(args.guarded), args.editor), indent=2))


if __name__ == "__main__":
    main()
