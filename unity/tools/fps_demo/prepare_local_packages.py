#!/usr/bin/env python3
"""Create-only preparation of the first-party FPS demo package links.

This is not a general package resolver. The caller must own exclusive access
to the project; never use this to clear Unity's locks or repair customer data.
Default is a read-only plan. --apply creates only missing links after the
entire plan is validated. Existing manifests, locks, files and links are
never rewritten, removed or replaced.
"""
import argparse
import json
import os
from pathlib import Path
import stat
import sys

NAMES = tuple("com.hpr." + n for n in (
    "abilities", "ai", "bootstrap", "composition", "core", "eventbus",
    "foundation", "fpsdemo", "input", "interaction", "inventory", "save",
    "stats", "ui", "weapons", "world",
))
LIMIT = 1 << 20


def ordinary_dir(path):
    path = Path(os.path.abspath(path))
    for p in (path, *path.parents):
        if not stat.S_ISDIR(p.lstat().st_mode):
            raise ValueError("Nonordinary directory: " + str(p))
    return path


def unique_object(items):
    result = {}
    for key, value in items:
        if key in result:
            raise ValueError("Duplicate JSON field")
        result[key] = value
    return result


def bad_constant(_):
    raise ValueError("Invalid JSON constant")


def read_json(path):
    # Linux preparation tool: refuse symlinks, pipes, devices and oversized files.
    fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK)
    with os.fdopen(fd, "rb") as f:
        info = os.fstat(f.fileno())
        if not stat.S_ISREG(info.st_mode) or not 0 < info.st_size <= LIMIT:
            raise ValueError("Invalid input file: " + str(path))
        data = f.read(LIMIT + 1)
        if len(data) != info.st_size or len(data) > LIMIT:
            raise ValueError("Input changed or exceeds limit")
    obj = json.loads(data.decode("utf-8-sig"), object_pairs_hook=unique_object,
                     parse_constant=bad_constant)
    if not isinstance(obj, dict):
        raise ValueError("Expected object")
    return obj, data


def deps(obj):
    d = obj.get("dependencies", {})
    if not isinstance(d, dict) or any(
        not isinstance(k, str) or not isinstance(v, str) or not v
        for k, v in d.items()
    ):
        raise ValueError("Invalid dependency map")
    return d


def check_lock(project):
    temp = project / "Temp"
    if os.path.lexists(temp):
        ordinary_dir(temp)
        if os.path.lexists(temp / "UnityLockfile"):
            raise ValueError("UnityLockfile exists; close the editor and establish exclusive access. No lock removed.")


def plan(project, source_root):
    project = ordinary_dir(project)
    packages = ordinary_dir(project / "Packages")
    source_root = ordinary_dir(source_root)
    check_lock(project)
    manifest, manifest_bytes = read_json(packages / "manifest.json")
    direct = deps(manifest)
    if "com.unity.ugui" not in direct:
        raise ValueError("Required com.unity.ugui request absent. Configure it through supported Unity package management; no manifest was rewritten.")
    lock_path = packages / "packages-lock.json"
    lock_bytes = read_json(lock_path)[1] if os.path.lexists(lock_path) else None
    sources = {}
    for name in NAMES:
        source = ordinary_dir(source_root / name)
        obj, raw = read_json(source / "package.json")
        if obj.get("name") != name or not isinstance(obj.get("version"), str) or not obj["version"]:
            raise ValueError("Unexpected first-party manifest identity: " + name)
        missing = {n for n in deps(obj) if n.startswith("com.hpr.") and n not in NAMES}
        if missing:
            raise ValueError("Unknown first-party dependency: " + name)
        sources[name] = (source, raw)
    # Detect additional directories declaring the same package name. Unknown linked
    # entries are not followed: refuse rather than infer their package identity.
    entries = []
    with os.scandir(packages) as scan:
        for entry in scan:
            if len(entries) >= 1024:
                raise ValueError("Too many Packages entries")
            entries.append(entry.name)
    conflicts = []
    for name in sorted(entries):
        if name in NAMES:
            continue
        p = packages / name
        if p.is_symlink():
            conflicts.append("Unknown linked entry: " + name)
        elif p.is_dir():
            meta = p / "package.json"
            if os.path.lexists(meta):
                obj, _ = read_json(meta)
                if obj.get("name") in NAMES:
                    conflicts.append("Duplicate embedded identity in another folder: " + name)
    rows = []
    for name, (source, _) in sources.items():
        target = packages / name
        if not os.path.lexists(target):
            state = "create"
        elif target.is_symlink() and target.resolve(strict=False) == source:
            state = "keep"
        else:
            state = "conflict"
            conflicts.append("Existing package path will not be replaced: " + name)
        rows.append((name, source, target, state))
    if conflicts:
        raise ValueError("; ".join(conflicts))
    return project, packages, manifest_bytes, lock_bytes, sources, rows


def prepare(project, source_root, apply=False):
    project, packages, manifest, lock, sources, rows = plan(project, source_root)
    if apply:
        # Revalidate the complete plan before changing anything. Exclusive access
        # is still required: this is not a transaction against hostile concurrent edits.
        second = plan(project, source_root)
        if second[2:] != (manifest, lock, sources, rows):
            raise ValueError("Preparation inputs changed")
        created = []
        try:
            for name, source, target, state in rows:
                check_lock(project)
                if state == "create":
                    # symlink creation fails if anything appeared at this path.
                    target.symlink_to(os.path.relpath(source, packages))
                    created.append(name)
                elif not target.is_symlink() or target.resolve(strict=False) != source:
                    raise ValueError("Existing correct link changed: " + name)
        except (OSError, ValueError) as exc:
            # Do not try to remove paths after an uncertain concurrent change.
            # A subsequent plan can safely resume the exact correct links.
            raise ValueError("Preparation stopped; created links retained: " +
                             ", ".join(created) + "; " + str(exc)) from exc
        final = plan(project, source_root)
        if final[2:5] != (manifest, lock, sources) or any(r[3] != "keep" for r in final[5]):
            raise ValueError("Post-creation verification failed; no existing data removed")
    return {"mode": "apply" if apply else "plan",
            "packages": [{"name": n, "action": "created" if apply and s == "create" else s}
                         for n, _, _, s in rows],
            "manifest_and_lock_unchanged": True, "native_resolution_verified": False}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project", required=True, type=Path)
    parser.add_argument("--source-root", required=True, type=Path)
    parser.add_argument("--apply", action="store_true")
    args = parser.parse_args()
    try:
        print(json.dumps(prepare(args.project, args.source_root, args.apply), indent=2))
    except (OSError, ValueError, RuntimeError) as exc:
        print("Package preparation refused: " + str(exc), file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    sys.exit(main())
