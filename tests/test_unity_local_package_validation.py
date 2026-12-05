"""Source and synthetic Editor process contracts; never launches real Unity."""
import importlib.util
import json
import os
from pathlib import Path
import subprocess
import sys
import xml.etree.ElementTree as ET

import pytest

ROOT = Path(__file__).resolve().parents[1]
SCRIPT = ROOT / "unity/tools/packages/validate_local_packages.py"
spec = importlib.util.spec_from_file_location("local_validation", SCRIPT)
v = importlib.util.module_from_spec(spec)
spec.loader.exec_module(v)


def package(root, name="com.hpr.eventbus", *, version="1.0", deps=None):
    p = root / name
    p.mkdir(parents=True)
    (p / "package.json").write_text(json.dumps({"name": name, "version": version,
                                              "dependencies": deps or {}}))
    (p / "Runtime").mkdir()
    (p / "Runtime/A.cs").write_text("class A {}")
    (p / "Runtime/A.cs.meta").write_text("guid: original")
    (p / "Demo").mkdir()
    (p / "Demo/Scene.unity").write_text("saved scene")
    (p / "Tests").mkdir()
    (p / "Tests/Eventbus.asmdef").write_text(json.dumps(
        {"name": "HPR.Eventbus.Tests.EditMode", "includePlatforms": ["Editor"]}))
    return p


def xml_result(expected, mode="good"):
    n = sum(expected.values())
    root = ET.Element("test-run", result="Passed", total=str(n), passed=str(n),
                      failed="0", skipped="0", inconclusive="0")
    for name, count in expected.items():
        asm = ET.SubElement(root, "test-suite", type="Assembly", name=name + ".dll",
                            result="Passed")
        for i in range(count):
            ET.SubElement(asm, "test-case", fullname=f"{name}.Case({i})", result="Passed")
    if mode == "missing":
        root[0].remove(root[0][-1])
    elif mode == "duplicate":
        root[0][1].set("fullname", root[0][0].get("fullname"))
    elif mode == "skipped":
        root[0][0].set("result", "Skipped")
    elif mode == "wrong-assembly":
        root[0].set("name", "Other.dll")
    elif mode == "nested":
        root[0].append(root[1])
    return ET.tostring(root, encoding="unicode")


def test_actual_canonical_sellable_source_plan():
    config = json.loads((ROOT / "unity/tools/release/release_packages.json").read_text())
    names = [e["name"] for e in config["sellable_packages"]]
    result = v.source_plan(v.PACKAGE_ROOT, names, True)
    assert len(names) == 10
    assert result["expected_assemblies"] == v.EXPECTED
    assert sum(result["expected_assemblies"].values()) == 62
    assert len(result["testables"]) == 10
    assert v.original_unchanged(v.PACKAGE_ROOT, result)


@pytest.mark.parametrize("names", [[], ["../com.hpr.eventbus"],
                                  ["com.hpr.eventbus"] * 2, ["other.package"]])
def test_invalid_selections(tmp_path, names):
    package(tmp_path)
    with pytest.raises(ValueError):
        v.source_plan(tmp_path, names, True)


def test_dependency_mismatch(tmp_path):
    package(tmp_path)
    p = package(tmp_path, "com.hpr.stats", deps={"com.hpr.eventbus": "2.0"})
    with pytest.raises(ValueError, match="version mismatch"):
        v.source_plan(tmp_path, [p.name], True)


def test_cycle(tmp_path):
    package(tmp_path, deps={"com.hpr.stats": "1.0"})
    p = package(tmp_path, "com.hpr.stats", deps={"com.hpr.eventbus": "1.0"})
    with pytest.raises(ValueError, match="Cyclic"):
        v.source_plan(tmp_path, [p.name], True)


def test_source_symlink_refused(tmp_path):
    p = package(tmp_path)
    (p / "Runtime/foreign.cs").symlink_to(p / "Runtime/A.cs")
    with pytest.raises(OSError):
        v.source_plan(tmp_path, [p.name], True)


def test_independent_source_copy(tmp_path):
    p = package(tmp_path / "source")
    plan = v.source_plan(p.parent, [p.name], True)
    target = tmp_path / "copy"
    v.copy_source(p, target, plan["sources"][p.name])
    assert v.snapshot(target) == v.snapshot(p)
    assert (target / "Runtime/A.cs").stat().st_ino != (p / "Runtime/A.cs").stat().st_ino
    (target / "Runtime/A.cs").write_text("changed")
    assert v.original_unchanged(p.parent, plan)
    with pytest.raises(FileExistsError):
        v.copy_source(p, target, plan["sources"][p.name])


@pytest.mark.parametrize("mode", ["missing", "duplicate", "skipped", "wrong-assembly", "nested"])
def test_nunit_rejects_bad_coverage(mode):
    expected = {"A": 2, "B": 2}
    assert v.classify_xml(xml_result(expected), expected, 0)["passed"]
    assert not v.classify_xml(xml_result(expected, mode), expected, 0)["passed"]


def test_nunit_rejects_failed_process_and_malformed_receipt():
    expected = {"A": 2}
    assert not v.classify_xml(xml_result(expected), expected, 1)["passed"]
    assert not v.classify_xml("", expected, 0)["passed"]
    assert not v.classify_xml('<!DOCTYPE root><root/>', expected, 0)["passed"]
    assert not v.classify_xml(xml_result({}), {}, 0)["passed"]


@pytest.fixture
def fake_editor(tmp_path):
    # A synthetic process exercising orchestration, not Unity or NUnit.
    p = tmp_path / "fake-editor"
    p.write_text("#!" + sys.executable + "\n" + r'''
import json, os, sys
from pathlib import Path
import xml.etree.ElementTree as ET
args = sys.argv[1:]
def arg(name): return args[args.index(name)+1]
mode = os.environ.get("FAKE_MODE", "good")
log = Path(arg("-logFile"))
if "-createProject" in args:
    project = Path(arg("-createProject"))
    project.mkdir()
    (project / "Assets").mkdir()
    (project / "Packages").mkdir()
    (project / "Packages/manifest.json").write_text(json.dumps({"dependencies":{"com.unity.modules.physics":"1.0.0"}}))
else:
    project = Path(arg("-projectPath"))
    if "-runTests" in args:
        assert "-quit" not in args
        assert arg("-testPlatform") == "EditMode"
        assert arg("-assemblyNames") == "HPR.Eventbus.Tests.EditMode"
        if mode != "missing-xml":
            root = ET.Element("test-run", result="Passed", total="4", passed="4", failed="0", skipped="0", inconclusive="0")
            suite = ET.SubElement(root, "test-suite", name=arg("-assemblyNames")+".dll", type="Assembly", result="Passed")
            for i in range(3 if mode=="partial" else 4):
                ET.SubElement(suite, "test-case", fullname=f"Case({i})", result="Passed")
            ET.ElementTree(root).write(arg("-testResults"))
        if mode == "nonzero":
            log.write_text("synthetic process completed")
            raise SystemExit(1)
    if mode == "changed-stage" or (mode == "bad-demo-mutation" and "-executeMethod" in args):
        (project / "Packages/com.hpr.eventbus/Runtime/A.cs").write_text("changed")
    if mode == "demo-mutation" and "-executeMethod" in args:
        (project / "Packages/com.hpr.eventbus/Demo/Scene.unity").write_text("regenerated")
    if mode == "extra-source" and "-runTests" in args:
        (project / "Packages/com.hpr.eventbus/Runtime/Unreviewed.cs").write_text("class Unreviewed {}")
if mode != "missing-log":
    log.write_text("synthetic process completed")
''')
    p.chmod(0o700)
    return p


@pytest.mark.parametrize("mode", ["good", "missing-xml", "partial", "nonzero",
                                 "missing-log", "changed-stage", "demo-mutation", "bad-demo-mutation", "extra-source"])
def test_synthetic_native_orchestration(tmp_path, monkeypatch, fake_editor, mode):
    p = package(tmp_path / "source")
    plan = v.source_plan(p.parent, [p.name], True)
    monkeypatch.setenv("FAKE_MODE", mode)
    result = v.run_validation(p.parent, plan, fake_editor, tmp_path / "projects",
                              tmp_path / "logs", "fresh", "HPR.Example.Validate",
                              True, 30, "1.6.0")
    receipt = json.loads((tmp_path / "logs/fresh-validation/RESULT.json").read_text())
    assert (result == 0) == (mode in ("good", "demo-mutation"))
    assert receipt["original_source_unchanged"]
    assert receipt["commercial_release_approved"] is False
    if mode in ("good", "demo-mutation"):
        assert receipt["nunit"]["test_cases"] == 4
        assert receipt["staged_source_unchanged"]
        assert receipt["base_project_dependencies"] == {"com.unity.modules.physics": "1.0.0"}
        assert receipt["demo_method_completed"]
        assert receipt["demo_project"].endswith("-demo")
        assert (Path(receipt["project"]) / "Packages/com.hpr.eventbus/Runtime/A.cs").read_text() == "class A {}"
        if mode == "demo-mutation":
            assert receipt["demo_generated_file_changes"] == {"com.hpr.eventbus": ["Demo/Scene.unity"]}
            assert (Path(receipt["demo_project"]) / "Packages/com.hpr.eventbus/Demo/Scene.unity").read_text() == "regenerated"
            assert (Path(receipt["project"]) / "Packages/com.hpr.eventbus/Demo/Scene.unity").read_text() == "saved scene"


def test_existing_project_is_not_touched(tmp_path, fake_editor):
    p = package(tmp_path / "source")
    plan = v.source_plan(p.parent, [p.name], True)
    existing = tmp_path / "projects/old"
    existing.mkdir(parents=True)
    (existing / "valuable").write_text("preserve")
    with pytest.raises(FileExistsError):
        v.run_validation(p.parent, plan, fake_editor, existing.parent,
                         tmp_path / "logs", "old", "", True, 30, "1.6.0")
    assert (existing / "valuable").read_text() == "preserve"
    assert not (tmp_path / "logs").exists()


def test_release_selection_plan_without_native_execution(tmp_path, fake_editor):
    framework = fake_editor.parent / "Data/Resources/PackageManager/BuiltInPackages/com.unity.test-framework"
    framework.mkdir(parents=True)
    (framework / "package.json").write_text(json.dumps(
        {"name": "com.unity.test-framework", "version": "1.6.0"}))
    env = dict(os.environ, UNITY_BIN=str(fake_editor), TEMP_ROOT=str(tmp_path / "not-created"),
               LOG_DIR=str(tmp_path / "no-logs"))
    runner = ROOT / "unity/tools/release/validate_release_candidate.sh"
    cmd = ["bash", str(runner), "--plan"]
    res = subprocess.run(cmd + ["com.hpr.eventbus"], env=env, capture_output=True, text=True)
    assert res.returncode == 0, res.stderr
    result = json.loads(res.stdout)
    assert result["requested"] == ["com.hpr.eventbus"]
    assert result["expected_assemblies"] == {"HPR.Eventbus.Tests.EditMode": 4}
    for selection in (["nonexistent"], ["com.hpr.eventbus"] * 2, []):
        assert subprocess.run(cmd + selection, env=env, capture_output=True).returncode
    assert not (tmp_path / "not-created").exists()
    assert not (tmp_path / "no-logs").exists()


def test_legacy_export_refuses_existing_root_and_unknown_package(tmp_path, fake_editor):
    runner = ROOT / "unity/tools/release/prepare_sale_packages.sh"
    env = {k: value for k, value in os.environ.items()
           if k not in ("DIST_ARTIFACTS_ROOT", "LOG_DIR", "REPORT_PATH")}
    env["UNITY_BIN"] = str(fake_editor)
    old = tmp_path / "existing"
    old.mkdir()
    (old / "preserve").write_text("valuable")
    r = subprocess.run(["bash", str(runner), "com.hpr.eventbus"],
                       env=dict(env, WORK_ROOT=str(old)), capture_output=True)
    assert r.returncode != 0
    assert (old / "preserve").read_text() == "valuable"
    new = tmp_path / "new"
    r = subprocess.run(["bash", str(runner), "nonexistent"],
                       env=dict(env, WORK_ROOT=str(new)), capture_output=True)
    assert r.returncode != 0
    assert not new.exists()



def test_missing_package_test_assembly_cannot_pass_via_dependency(tmp_path):
    package(tmp_path)
    p = package(tmp_path, "com.hpr.stats", deps={"com.hpr.eventbus": "1.0"})
    (p / "Tests/Eventbus.asmdef").unlink()
    with pytest.raises(ValueError, match="Missing or unexpected qualified test assembly"):
        v.source_plan(tmp_path, [p.name], True)



def test_abilities_declares_ui_dependency_and_assembly_references():
    root = v.PACKAGE_ROOT / "com.hpr.abilities"
    assert json.loads((root / "package.json").read_text())["dependencies"]["com.unity.ugui"] == "2.0.0"
    for folder, source in (("Demo", "AbilitiesDemoController.cs"),
                           ("Editor", "AbilitiesDemoSceneBuilder.cs")):
        assert "using UnityEngine.UI;" in (root / folder / source).read_text()
        asm = next((root / folder).glob("*.asmdef"))
        assert "UnityEngine.UI" in json.loads(asm.read_text())["references"]
