#!/usr/bin/env python3
"""Create-only validation of canonical first-party Unity packages.

The plan is read-only. Native execution requires an already licensed, admitted
Editor job and exclusive access to the selected source checkout. Never use an
existing buyer project or reuse an earlier test result.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import stat
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[3]
PACKAGE_ROOT = ROOT / "unity/packages"
EDITOR = "/data/apps/Unity/Hub/Editor/6000.4.0f1/Editor/Unity"
NAME = re.compile(r"com\.hpr\.[a-z][a-z0-9-]*\Z")
SAFE_NAME = re.compile(r"[A-Za-z0-9][A-Za-z0-9_.-]{0,119}\Z")
METHOD = re.compile(r"[A-Za-z_][A-Za-z0-9_.]*\.[A-Za-z_][A-Za-z0-9_]*\Z")
# Qualified by the existing Gameplay Suite native NUnit receipt. Deliberately
# explicit, so adding a new test or assembly requires updating coverage.
EXPECTED = {
    "HPR.Abilities.Tests.EditMode": 29, "HPR.Ai.Tests.EditMode": 6,
    "HPR.Composition.Tests.EditMode": 6, "HPR.Eventbus.Tests.EditMode": 4,
    "HPR.Interaction.Tests.EditMode": 3, "HPR.Inventory.Tests.EditMode": 4,
    "HPR.Save.Tests.EditMode": 2, "HPR.Stats.Tests.EditMode": 2,
    "HPR.Weapons.Tests.EditMode": 5, "HPR.World.Tests.EditMode": 1,
}
PACKAGE_TESTS = {
    "com.hpr." + name.split(".")[1].lower(): name for name in EXPECTED
}
MAX_FILE = 16 * 1024 * 1024
MAX_BYTES = 64 * 1024 * 1024
MAX_ENTRIES = 10000
ERROR_LINE = re.compile(r"error CS\d+|: error\b|Aborting batchmode|Unhandled exception|NullReferenceException|Exception:|no valid Unity Editor license|No valid Unity Editor license|No valid license", re.I)
PACKAGE_WARNING = re.compile(r"^(Packages|Assets)/com\.hpr\.[^:]+.*\bwarning\s", re.I)


def ordinary_dir(path):
    path = Path(os.path.abspath(path))
    for part in (path, *path.parents):
        if not stat.S_ISDIR(part.lstat().st_mode):
            raise ValueError(f"Nonordinary directory: {part}")
    return path


def ensure_directory(path):
    # Check every existing ancestor before making a directory; no symlink
    # traversal or reuse of an existing non-directory.
    path = Path(os.path.abspath(path))
    missing = []
    current = path
    while not os.path.lexists(current):
        missing.append(current)
        current = current.parent
    ordinary_dir(current)
    for entry in reversed(missing):
        entry.mkdir(mode=0o700)
    return ordinary_dir(path)


def read_file(path, limit=MAX_FILE):
    fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK)
    with os.fdopen(fd, "rb") as stream:
        info = os.fstat(stream.fileno())
        if not stat.S_ISREG(info.st_mode) or info.st_size > limit:
            raise ValueError(f"Nonordinary or oversized file: {path}")
        data = stream.read(limit + 1)
        if len(data) != info.st_size or len(data) > limit:
            raise ValueError(f"File changed or exceeded size limit: {path}")
    return data


def unique_object(items):
    result = {}
    for key, value in items:
        if key in result:
            raise ValueError(f"Duplicate JSON key: {key}")
        result[key] = value
    return result


def read_json(path):
    obj = json.loads(read_file(path, 1024 * 1024).decode("utf-8-sig"),
                     object_pairs_hook=unique_object,
                     parse_constant=lambda x: (_ for _ in ()).throw(ValueError(f"Invalid JSON number: {x}")))
    if not isinstance(obj, dict):
        raise ValueError(f"Expected JSON object: {path}")
    return obj


def write_json(path, value):
    with path.open("x", encoding="utf-8") as stream:
        json.dump(value, stream, indent=2, sort_keys=True)
        stream.write("\n")


def digest(data):
    return hashlib.sha256(data).hexdigest()


def snapshot(root):
    root = ordinary_dir(root)
    dirs, files, size = [], {}, 0
    for parent, subdirs, names in os.walk(root, followlinks=False):
        for name in sorted(subdirs):
            p = Path(parent) / name
            if not stat.S_ISDIR(p.lstat().st_mode):
                raise ValueError(f"Linked or nonordinary package directory: {p}")
            dirs.append(p.relative_to(root).as_posix())
        for name in sorted(names):
            p = Path(parent) / name
            data = read_file(p)
            size += len(data)
            files[p.relative_to(root).as_posix()] = digest(data)
            if size > MAX_BYTES or len(dirs) + len(files) > MAX_ENTRIES:
                raise ValueError("Package source exceeds bounded validation limits")
        if len(dirs) + len(files) > MAX_ENTRIES:
            raise ValueError("Too many package entries")
    return {"directories": sorted(dirs), "files": files, "bytes": size}


def dependencies(manifest):
    obj = manifest.get("dependencies", {})
    if not isinstance(obj, dict) or any(
        not isinstance(k, str) or not isinstance(v, str) or not v for k, v in obj.items()
    ):
        raise ValueError("Invalid manifest dependencies")
    return obj


def source_plan(package_root, requested, run_tests):
    package_root = ordinary_dir(package_root)
    if not requested or len(requested) != len(set(requested)) or len(requested) > 16:
        raise ValueError("Select distinct first-party packages")
    resolved, visiting, manifests, sources = [], set(), {}, {}
    expected, testables = {}, []
    def visit(name, required=None):
        if not NAME.fullmatch(name):
            raise ValueError(f"Unsupported first-party package identity: {name}")
        if name in visiting:
            raise ValueError(f"Cyclic first-party dependency: {name}")
        if name not in manifests:
            path = ordinary_dir(package_root / name)
            manifest = read_json(path / "package.json")
            if manifest.get("name") != name or not isinstance(manifest.get("version"), str) or not manifest["version"]:
                raise ValueError(f"Unexpected manifest identity: {name}")
            manifests[name] = manifest
        manifest = manifests[name]
        if required is not None and manifest["version"] != required:
            raise ValueError(f"Local dependency version mismatch: {name} requires {required}, found {manifest['version']}")
        if name in resolved:
            return
        visiting.add(name)
        for dep, version in dependencies(manifest).items():
            if dep.startswith("com.hpr."):
                visit(dep, version)
            elif version.startswith(("file:", "git+", "http:", "https:")):
                raise ValueError(f"Unsupported external package source: {dep}")
        visiting.remove(name)
        source = package_root / name
        sources[name] = snapshot(source)
        if read_json(source / "package.json") != manifest:
            raise ValueError(f"Source manifest changed: {name}")
        tests = [f for f in sources[name]["files"] if f.startswith("Tests/") and f.endswith(".asmdef")]
        package_assemblies = set()
        for rel in tests:
            asm = read_json(source / rel)
            ident = asm.get("name")
            if not isinstance(ident, str) or ident not in EXPECTED or ident in expected or asm.get("includePlatforms") != ["Editor"]:
                raise ValueError(f"Unqualified or duplicate native test assembly: {name}/{rel}")
            expected[ident] = EXPECTED[ident]
            package_assemblies.add(ident)
        required_assembly = PACKAGE_TESTS.get(name)
        if run_tests and required_assembly and package_assemblies != {required_assembly}:
            raise ValueError(f"Missing or unexpected qualified test assembly: {name}")
        if tests:
            testables.append(name)
        resolved.append(name)
    for name in requested:
        visit(name)
    if sum(s["bytes"] for s in sources.values()) > MAX_BYTES:
        raise ValueError("Combined package sources exceed byte limit")
    if run_tests and not expected:
        raise ValueError("No qualified EditMode test assemblies for selection")
    return {"requested": list(requested), "resolved": resolved,
            "versions": {n: manifests[n]["version"] for n in resolved},
            "sources": sources, "testables": testables, "expected_assemblies": expected}


def framework_version(editor):
    path = editor.parent / "Data/Resources/PackageManager/BuiltInPackages/com.unity.test-framework/package.json"
    manifest = read_json(path)
    if manifest.get("name") != "com.unity.test-framework" or not isinstance(manifest.get("version"), str) or not manifest["version"]:
        raise ValueError("Installed bundled Unity Test Framework required")
    return manifest["version"]


def classify_xml(text, expected, exit_code):
    errors, counts = [], {}
    cases = []
    try:
        # The receipt is bounded and generated locally. Reject DTD/entity
        # declarations rather than attempting to resolve or expand them.
        if "<!DOCTYPE" in text.upper() or "<!ENTITY" in text.upper():
            raise ValueError("XML declarations not supported")
        root = ET.fromstring(text)
        cases = list(root.iter("test-case"))
        total = sum(expected.values())
        if root.tag != "test-run" or root.get("result") != "Passed" or not total:
            errors.append("Native NUnit run did not pass")
        if len(cases) != total or int(root.get("total", "-1")) != total or int(root.get("passed", "-1")) != total:
            errors.append("Missing or inconsistent test count")
        if any(int(root.get(k, "-1")) != 0 for k in ("failed", "skipped", "inconclusive")):
            errors.append("Failed, skipped or inconclusive tests")
        ids = [c.get("fullname") for c in cases]
        if any(not ident for ident in ids) or len(set(ids)) != len(ids):
            errors.append("Missing or duplicated test identities")
        if any(c.get("result") != "Passed" for c in cases):
            errors.append("A test case did not pass")
        covered = []
        for asm in root.iter("test-suite"):
            if asm.get("type") != "Assembly":
                continue
            name = asm.get("name", "").removesuffix(".dll")
            contained = list(asm.iter("test-case"))
            if name in counts or asm.get("result") != "Passed":
                errors.append("Duplicate or failing assembly receipt")
            counts[name] = len(contained)
            covered.extend(c.get("fullname") for c in contained)
        if counts != expected or sorted(str(x) for x in covered) != sorted(str(x) for x in ids):
            errors.append("Missing, unexpected or overlapping assembly coverage")
    except (ET.ParseError, ValueError, TypeError):
        errors.append("Invalid NUnit XML")
    if exit_code != 0:
        errors.append("Native Editor exit was not zero")
    return {"passed": not errors, "test_cases": len(cases),
            "assembly_counts": counts, "errors": errors}


def copy_source(source, target, recorded):
    target.mkdir(mode=0o700)
    for rel in sorted(recorded["directories"], key=lambda p: (p.count("/"), p)):
        (target / rel).mkdir()
    for rel, expected in recorded["files"].items():
        data = read_file(source / rel)
        if digest(data) != expected:
            raise ValueError(f"Source changed during copy: {source.name}/{rel}")
        with (target / rel).open("xb") as stream:
            stream.write(data)
    if snapshot(target) != recorded:
        raise ValueError(f"Copied package differs: {source.name}")


def original_unchanged(package_root, plan):
    return all(snapshot(package_root / n) == record for n, record in plan["sources"].items())


def staged_unchanged(project, plan):
    packages = ordinary_dir(project / "Packages")
    for n, record in plan["sources"].items():
        current = snapshot(packages / n)
        if any(current["files"].get(rel) != sha for rel, sha in record["files"].items()):
            return False
        if current["directories"] != record["directories"]:
            return False
        # Permit only generated metadata for an existing saved file/folder.
        original_paths = set(record["files"]) | set(record["directories"])
        if any(not rel.endswith(".meta") or rel[:-5] not in original_paths
               for rel in set(current["files"]) - set(record["files"])):
            return False
    return True


def run_validation(package_root, plan, editor, temp_root, log_root, project_name,
                   execute_method, run_tests, timeout, framework):
    if not editor.is_file() or editor.is_symlink() or not os.access(editor, os.X_OK):
        raise ValueError("Installed ordinary Unity Editor executable required")
    if execute_method and not METHOD.fullmatch(execute_method):
        raise ValueError("Invalid execute method")
    if project_name and (not SAFE_NAME.fullmatch(project_name) or project_name in (".", "..")):
        raise ValueError("Project name must be a single safe directory name")
    temp_root = Path(os.path.abspath(temp_root))
    log_root = Path(os.path.abspath(log_root))
    if temp_root.is_relative_to(package_root) or log_root.is_relative_to(package_root):
        raise ValueError("Validation output cannot be inside package source")
    # Check explicitly named existing paths before creating anything.
    if project_name and os.path.lexists(temp_root / project_name):
        raise FileExistsError("Existing validation project refused; no files removed")
    temp_root = ensure_directory(temp_root)
    log_root = ensure_directory(log_root)
    if project_name:
        project = temp_root / project_name
        logs = log_root / (project_name + "-validation")
        if os.path.lexists(logs):
            raise FileExistsError("Existing validation evidence refused")
        # A separate exclusive run directory reserves the name. The project
        # itself must remain absent for Unity's -createProject.
        logs.mkdir(mode=0o700)
    else:
        logs = Path(tempfile.mkdtemp(prefix="package-validation-", dir=log_root))
        project = temp_root / logs.name
    demo_project = temp_root / (project.name + "-demo") if execute_method else None
    if os.path.lexists(project) or (demo_project and os.path.lexists(demo_project)):
        raise FileExistsError("Existing validation or demo project refused")
    receipt = {"status": "FAIL", "requested": plan["requested"], "resolved": plan["resolved"],
               "versions": plan["versions"], "project": str(project),
               "native_editor_launched": False, "native_test_framework": framework,
               "expected_assemblies": plan["expected_assemblies"] if run_tests else {},
               "native_commands": [], "commercial_release_approved": False,
               "rendered_usability_tested": False, "original_source_unchanged": False,
               "staged_source_unchanged": False}
    write_json(logs / "SOURCE_PLAN.json", plan)

    def invoke(label, args, check_exit=True):
        logfile = logs / (label + ".log")
        stdout = logs / (label + ".stdout")
        if os.path.lexists(logfile):
            raise FileExistsError("Existing native log refused")
        command = [str(editor), "-batchmode", "-nographics", *args, "-logFile", str(logfile)]
        receipt["native_commands"].append({"stage": label, "argv": command})
        environment = os.environ.copy()
        if environment.get("USER") == "hans" or environment.get("HOME") == "/home/hans":
            environment.setdefault("DISPLAY", ":1")
            environment.setdefault("XAUTHORITY", "/home/hans/.Xauthority")
            environment.setdefault("XDG_RUNTIME_DIR", "/run/user/1000")
            environment.setdefault("DBUS_SESSION_BUS_ADDRESS", "unix:path=/run/user/1000/bus")
        with stdout.open("xb") as out:
            try:
                status = subprocess.run(command, stdout=out, stderr=subprocess.STDOUT,
                                        timeout=timeout, check=False, env=environment).returncode
                receipt["native_editor_launched"] = True
            except subprocess.TimeoutExpired:
                receipt["native_editor_launched"] = True
                status = -999
        receipt["native_commands"][-1]["exit_code"] = status
        text = read_file(logfile).decode("utf-8", errors="replace")
        if not text.strip() or any(ERROR_LINE.search(line) or PACKAGE_WARNING.search(line) for line in text.splitlines()):
            raise ValueError(f"Missing, empty or failing native log: {label}")
        if check_exit and status != 0:
            raise ValueError(f"Native Editor failed: {label}, exit {status}")
        return status

    def create_staged(label, destination):
        if not original_unchanged(package_root, plan):
            raise ValueError("Original package sources changed before launch")
        if os.path.lexists(destination):
            raise FileExistsError("Existing project refused before launch")
        invoke(label, ["-quit", "-createProject", str(destination)])
        destination = ordinary_dir(destination)
        ordinary_dir(destination / "Assets")
        packages = ordinary_dir(destination / "Packages")
        manifest_path = packages / "manifest.json"
        manifest = read_json(manifest_path)
        deps = dependencies(manifest)
        if any(n.startswith("com.hpr.") for n in deps) or any(p.name.startswith("com.hpr.") for p in packages.iterdir()):
            raise ValueError("Unexpected existing first-party package in newly created project")
        base = dict(deps)
        if run_tests:
            deps["com.unity.test-framework"] = framework
            manifest["testables"] = list(plan["testables"])
        manifest["dependencies"] = deps
        manifest_path.write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
        for name in plan["resolved"]:
            copy_source(package_root / name, packages / name, plan["sources"][name])
        if not original_unchanged(package_root, plan):
            raise ValueError("Original package sources changed during staging")
        return base

    try:
        receipt["base_project_dependencies"] = create_staged("create", project)
        invoke("import", ["-quit", "-projectPath", str(project)])
        if run_tests:
            results = logs / "test-results.xml"
            status = invoke("editmode", ["-projectPath", str(project), "-runTests",
                                        "-testPlatform", "EditMode", "-assemblyNames",
                                        ";".join(sorted(plan["expected_assemblies"])),
                                        "-testResults", str(results)], check_exit=False)
            verdict = classify_xml(read_file(results).decode("utf-8"), plan["expected_assemblies"], status)
            receipt["nunit"] = verdict
            if not verdict["passed"]:
                raise ValueError("Native NUnit result failed exact coverage")
        receipt["staged_source_unchanged"] = staged_unchanged(project, plan)
        if not receipt["staged_source_unchanged"]:
            raise ValueError("Native validation changed a staged original package file")
        if execute_method:
            # Package-owned methods may regenerate demo scenes. Never run them
            # in the saved import/test project that could later be exported.
            receipt["demo_project"] = str(demo_project)
            receipt["demo_base_project_dependencies"] = create_staged("demo-create", demo_project)
            invoke("package-method", ["-quit", "-projectPath", str(demo_project),
                                      "-executeMethod", execute_method])
            changes = {}
            for name, old in plan["sources"].items():
                current = snapshot(demo_project / "Packages" / name)
                changed = sorted(k for k in set(old["files"]) | set(current["files"])
                                 if old["files"].get(k) != current["files"].get(k))
                if changed:
                    changes[name] = changed
            receipt["demo_generated_file_changes"] = changes
            if any(not (rel.startswith("Demo/") or
                        (rel.endswith(".meta") and rel[:-5] in
                         (set(plan["sources"][name]["files"]) | set(plan["sources"][name]["directories"]))))
                   or (rel in plan["sources"][name]["files"] and not rel.startswith("Demo/"))
                   for name, paths in changes.items() for rel in paths):
                raise ValueError("Demo method changed files outside its owned demo assets")
            receipt["demo_method_completed"] = True
            if not staged_unchanged(project, plan):
                receipt["staged_source_unchanged"] = False
                raise ValueError("Saved import/test project changed during separate demo method")
        receipt["status"] = "PASS"
    except (OSError, ValueError, RuntimeError) as exc:
        receipt["error"] = str(exc)
    finally:
        try:
            receipt["original_source_unchanged"] = original_unchanged(package_root, plan)
        except (OSError, ValueError, RuntimeError):
            receipt["original_source_unchanged"] = False
        if not receipt["original_source_unchanged"]:
            receipt["status"] = "FAIL"
            receipt["source_error"] = "Original package source changed or could not be verified; no restoration attempted"
        write_json(logs / "RESULT.json", receipt)
    print(f"Validation {receipt['status']}: {logs / 'RESULT.json'}")
    return 0 if receipt["status"] == "PASS" else 1


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--plan", action="store_true", help="Read source plan; no Editor or output creation")
    parser.add_argument("packages", nargs="+")
    args = parser.parse_args()
    run_tests_flag = os.environ.get("RUN_TESTS", "0")
    if run_tests_flag not in ("0", "1"):
        raise ValueError("RUN_TESTS must be 0 or 1")
    run_tests = run_tests_flag == "1"
    plan = source_plan(PACKAGE_ROOT, args.packages, run_tests)
    editor = Path(os.environ.get("UNITY_BIN", EDITOR)).absolute()
    framework = framework_version(editor) if run_tests else None
    if args.plan:
        print(json.dumps({**plan, "native_test_framework": framework, "native_editor_launched": False}, indent=2))
        return 0
    if os.geteuid() == 0:
        raise ValueError("Run as the licensed project owner, not root")
    timeout = int(os.environ.get("UNITY_VALIDATION_STAGE_SECONDS", "600"))
    if not 30 <= timeout <= 1200:
        raise ValueError("Bound each native stage to 30–1200 seconds")
    return run_validation(PACKAGE_ROOT, plan, editor,
        Path(os.environ.get("TEMP_ROOT", "/data/tmp/hpr_package_validation")),
        Path(os.environ.get("LOG_DIR", "/data/tmp/hpr_package_validation/logs")),
        os.environ.get("PROJECT_NAME", ""), os.environ.get("EXECUTE_METHOD", ""),
        run_tests, timeout, framework)


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (OSError, ValueError, RuntimeError) as exc:
        print(f"Package validation refused: {exc}", file=sys.stderr)
        raise SystemExit(2)
