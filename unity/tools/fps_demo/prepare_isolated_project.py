#!/usr/bin/env python3
"""Prepare a fresh, independently writable, bounded FPS demo source copy.

No deletion, overwrite, network, cache seeding, symlink creation or native
Unity invocation. Only explicit selected local art packs are copied. The
caller owns exclusive access to both sources and the fresh destination.
This is a cooperative saved-source check, not a hostile filesystem sandbox,
rights certificate, import/build acceptance or general backup system.
"""
import argparse
import hashlib
import json
import os
import re
from pathlib import Path
import shutil
import stat
import sys
from dataclasses import dataclass

import prepare_local_packages as local

BASE_ASSETS = ("Data", "Scenes")
LOCAL_PACKS = (
    "ALP_Assets", "Brick Project Studio", "DoubleL", "Flooded_Grounds",
    "Free Wood Door Pack", "FurnishedCabin", "Furniture Mega Pack",
    "Kevin Iglesias", "Low Poly Weapons VOL.1", "NatureStarterKit2",
    "POLYGON city pack", "Starter Assets", "Survivalist",
    "TerrainDemoScene_URP", "_TerrainAutoUpgrade", "nappin",
    "npc_casual_set_00",
)
RECEIPT = "HPR_ISOLATION_RECEIPT.json"
SCHEMA = "hpr-fps-isolated-source-v1"
DEFAULT_LIMIT = 128 * 1024**2
HARD_LIMIT = 8 * 1024**3
MAX_ENTRIES = 100_000
# An additional local floor, not a replacement for broker disk policy.
MIN_FREE = 32 * 1024**3


@dataclass(frozen=True)
class Member:
    path: str
    source: Path
    stamp: tuple
    is_dir: bool


def stamp(st):
    return (st.st_dev, st.st_ino, st.st_mode, st.st_size, st.st_mtime_ns, st.st_ctime_ns, st.st_nlink)


def children(path):
    # Limit enumeration before allocating an arbitrary list.
    with os.scandir(path) as iterator:
        rows = []
        for e in iterator:
            if len(rows) >= MAX_ENTRIES:
                raise ValueError("Too many directory entries")
            rows.append(Path(e.path))
    return sorted(rows, key=lambda x: x.name)


def disjoint(a, b):
    return not (a == b or a in b.parents or b in a.parents)


def checked_destination(destination, project, source_root):
    dest = Path(os.path.abspath(destination))
    local.ordinary_dir(dest.parent)
    if os.path.lexists(dest):
        raise ValueError("Destination already exists; preserve it and select a fresh path.")
    if not disjoint(dest, project) or not disjoint(dest, source_root):
        raise ValueError("Source and destination must be disjoint")
    return dest


def selected_names(value):
    if not value:
        return ()
    names = tuple(value.split(","))
    if len(set(names)) != len(names) or any(x not in LOCAL_PACKS for x in names):
        raise ValueError("Unknown, empty or duplicate local pack selection")
    return tuple(sorted(names))


def inventory(roots, max_bytes, independent_files=False):
    if type(max_bytes) is not int or not 1 <= max_bytes <= HARD_LIMIT:
        raise ValueError("Invalid source byte budget")
    result = []
    total = 0

    def visit(src, rel, device):
        nonlocal total
        if len(result) >= MAX_ENTRIES:
            raise ValueError("Source entry bound exceeded")
        if len(rel.split("/")) > 64 or len(rel) > 4096:
            raise ValueError("Source path bound exceeded")
        st = src.lstat()
        if st.st_dev != device:
            raise ValueError("Nested filesystem outside copy scope: " + rel)
        if stat.S_ISDIR(st.st_mode):
            result.append(Member(rel, src, stamp(st), True))
            for child in children(src):
                if child.name in (".git", ".svn", ".hg"):
                    raise ValueError("Nested version control metadata is outside this clone scope")
                visit(child, rel + "/" + child.name, device)
        elif stat.S_ISREG(st.st_mode):
            if independent_files and st.st_nlink != 1:
                raise ValueError("Linked destination file is not independent: " + rel)
            total += st.st_size
            if total > max_bytes:
                raise ValueError("Source byte budget exceeded before copying")
            result.append(Member(rel, src, stamp(st), False))
        else:
            raise ValueError("Nonordinary source member: " + rel)

    for src, rel in roots:
        visit(src, rel, src.lstat().st_dev)
    paths = [m.path for m in result]
    if len(paths) != len(set(paths)):
        raise ValueError("Duplicate output path")
    return tuple(sorted(result, key=lambda m: m.path)), total


VERSION = re.compile(r"[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?\Z")


def check_saved_requests(obj):
    # Strict FPS scope: only saved exact registry/builtin version strings.
    # A local path or tarball may reach outside the otherwise independent copy.
    if any(not VERSION.fullmatch(v) for v in local.deps(obj).values()):
        raise ValueError("Non-version package request outside isolated FPS scope")


def source_plan(project, source_root, selected=(), max_bytes=DEFAULT_LIMIT):
    # Reuse the actual first-party manifest and link-identity preflight.
    project, packages, manifest, lock, sources, rows = local.plan(project, source_root)
    source_root = local.ordinary_dir(source_root)
    if not disjoint(project, source_root):
        raise ValueError("Project and first-party sources must be disjoint")
    check_saved_requests(json.loads(manifest))
    if lock is None:
        raise ValueError("Saved package lock required for this exact copy")
    locked = json.loads(lock).get("dependencies")
    if not isinstance(locked, dict):
        raise ValueError("Invalid saved lock")
    for name, row in locked.items():
        if not isinstance(row, dict):
            raise ValueError("Invalid lock row")
        source, version = row.get("source"), row.get("version")
        if source == "embedded":
            if name not in local.NAMES or version != "file:" + name:
                raise ValueError("Unsupported embedded lock identity")
        elif source not in ("registry", "builtin") or not isinstance(version, str) or not VERSION.fullmatch(version):
            raise ValueError("External local or unqualified package source outside FPS scope")
        check_saved_requests(row)
    for name, (source, raw) in sources.items():
        check_saved_requests(json.loads(raw))
    package_entries = children(packages)
    if {p.name for p in package_entries} - set(local.NAMES) - {"manifest.json", "packages-lock.json"}:
        raise ValueError("Unclassified Packages entry; no implicit package omission")
    if tuple(sorted(set(selected))) != tuple(selected) or any(x not in LOCAL_PACKS for x in selected):
        raise ValueError("Invalid local pack selection")
    assets = local.ordinary_dir(project / "Assets")
    settings = local.ordinary_dir(project / "ProjectSettings")
    chosen = set(BASE_ASSETS) | set(selected)
    known = set(BASE_ASSETS) | set(LOCAL_PACKS)
    names = {p.name for p in children(assets)}
    # Unknown top-level assets are not silently dropped or imported.
    allowed = known | {n + ".meta" for n in known}
    if names - allowed:
        raise ValueError("Unclassified FPS Assets entries: " + ", ".join(sorted(names-allowed)))
    roots = []
    for name in sorted(chosen):
        directory = local.ordinary_dir(assets / name)
        meta = assets / (name + ".meta")
        if not stat.S_ISREG(meta.lstat().st_mode):
            raise ValueError("Missing or nonordinary root metadata: " + name)
        roots += [(directory, "Assets/" + name), (meta, "Assets/" + name + ".meta")]
    roots.append((settings, "ProjectSettings"))
    for p in package_entries:
        if p.name not in local.NAMES:
            roots.append((p, "Packages/" + p.name))
    # Materialize actual first-party package content as ordinary independent
    # copies, regardless of which exact canonical links existed in source.
    for name, (source, _) in sorted(sources.items()):
        roots.append((source, "Packages/" + name))
    readme = project / "README.md"
    if os.path.lexists(readme):
        if not stat.S_ISREG(readme.lstat().st_mode):
            raise ValueError("Nonordinary project README")
        roots.append((readme, "README.md"))
    members, total = inventory(roots, max_bytes)
    # Preserve missing/orphan metadata as explicit observations, not repairs.
    amap = {m.path: m for m in members if m.path.startswith("Assets/")}
    missing = sorted(n for n in amap if not n.endswith(".meta") and n + ".meta" not in amap)
    orphan = sorted(n for n in amap if n.endswith(".meta") and n[:-5] not in amap)
    omitted = sorted(n for n in LOCAL_PACKS if n not in chosen and (n in names or n+".meta" in names))
    return {
        "project": project, "package_root": source_root,
        "members": members, "bytes": total, "selected": tuple(selected),
        "omitted_present_packs": omitted,
        "asset_metadata_missing": missing, "asset_metadata_orphan": orphan,
        "package_source_link_states": {n: state for n, _, _, state in rows},
    }


def plan(project, source_root, destination, selected=(), max_bytes=DEFAULT_LIMIT):
    p = source_plan(project, source_root, selected, max_bytes)
    p["destination"] = checked_destination(destination, p["project"], p["package_root"])
    return p


def file_hash(path, expected=None, target=None):
    """Hash exact bounded ordinary member; optionally create a private copy."""
    digest = hashlib.sha256()
    local.ordinary_dir(path.parent)
    fd = os.open(path, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK)
    with os.fdopen(fd, "rb") as src:
        initial = os.fstat(src.fileno())
        if not stat.S_ISREG(initial.st_mode) or (expected is not None and stamp(initial) != expected):
            raise ValueError("Source member changed: " + path.name)
        out = None
        try:
            if target is not None:
                local.ordinary_dir(target.parent)
                mode = 0o600 | (initial.st_mode & 0o100)
                out = os.fdopen(os.open(target, os.O_WRONLY | os.O_CREAT | os.O_EXCL | os.O_NOFOLLOW, mode), "wb")
            count = 0
            remaining = initial.st_size
            while remaining:
                data = src.read(min(1024**2, remaining))
                if not data:
                    raise ValueError("Source ended before expected size")
                digest.update(data)
                if out is not None:
                    out.write(data)
                remaining -= len(data)
                count += len(data)
            if src.read(1) or stamp(os.fstat(src.fileno())) != stamp(initial) or stamp(path.lstat()) != stamp(initial):
                raise ValueError("Source changed during read")
            if out is not None:
                out.flush()
                os.fsync(out.fileno())
        finally:
            if out is not None:
                out.close()
    return {"bytes": count, "sha256": digest.hexdigest()}


def public_plan(p):
    return {
        "schema": SCHEMA, "source_bytes": p["bytes"],
        "source_files": sum(not m.is_dir for m in p["members"]),
        "selected_local_packs": list(p["selected"]),
        "omitted_present_packs": p["omitted_present_packs"],
        "asset_metadata_missing": p["asset_metadata_missing"],
        "asset_metadata_orphan": p["asset_metadata_orphan"],
        "first_party_packages": len(local.NAMES),
        "package_source_link_states": p["package_source_link_states"],
        "native_resolution_verified": False,
    }


def compare_tree(destination, receipt):
    """Read actual ordinary saved-source tree and compare to exact receipt.

    Refuses any extra path, missing or changed member, symlink, special file,
    or changed receipt schema. A copied receipt is not a trust signature.
    """
    if receipt.get("schema") != SCHEMA or receipt.get("native_resolution_verified") is not False:
        raise ValueError("Unknown receipt scope")
    expected = receipt.get("files")
    directories = receipt.get("directories")
    if not isinstance(expected, dict) or not isinstance(directories, list):
        raise ValueError("Invalid receipt members")
    total = receipt.get("source_bytes")
    if type(total) is not int or not 1 <= total <= HARD_LIMIT:
        raise ValueError("Invalid receipt byte count")
    dest = local.ordinary_dir(destination)
    binding = receipt.get("private_isolation_binding")
    if not isinstance(binding, dict) or set(binding) != {"source_project", "source_package_root", "destination"}:
        raise ValueError("Missing private isolation binding")
    if any(not isinstance(v, str) or not v or not os.path.isabs(v) or os.path.abspath(v) != v
           for v in binding.values()):
        raise ValueError("Invalid isolation path binding")
    if binding["destination"] != str(dest) or not all(
        disjoint(dest, Path(binding[k])) for k in ("source_project", "source_package_root")
    ):
        raise ValueError("Receipt does not bind this independent destination")
    roots = [(p, p.name) for p in children(dest) if p.name != RECEIPT]
    members, actual_total = inventory(roots, max_bytes=total, independent_files=True)
    actual_dirs = [m.path for m in members if m.is_dir]
    actual_files = {m.path: m for m in members if not m.is_dir}
    if actual_dirs != directories or set(actual_files) != set(expected) or actual_total != total:
        raise ValueError("Destination member set or byte count differs")
    for rel, member in actual_files.items():
        if file_hash(member.source, member.stamp) != expected[rel]:
            raise ValueError("Destination content differs: " + rel)
    again, again_total = inventory(roots, max_bytes=total, independent_files=True)
    if again != members or again_total != total or {p.name for p in children(dest)} - {RECEIPT} != {rel for _, rel in roots}:
        raise ValueError("Destination changed during verification")
    return {"schema": SCHEMA, "verified_files": len(actual_files), "verified_bytes": total,
            "matches_saved_copy_receipt": True, "native_resolution_verified": False}


def create(project, source_root, destination, selected=(), max_bytes=DEFAULT_LIMIT):
    p = plan(project, source_root, destination, selected, max_bytes)
    dest = p["destination"]
    # Include allocation overhead and exact byte budget; retain independent
    # host-level broker reserve as a prerequisite to large copies.
    overhead = 8192 * (len(p["members"]) + 4)
    if shutil.disk_usage(dest.parent).free < MIN_FREE + p["bytes"] + overhead:
        raise ValueError("Destination disk reserve insufficient")
    dest.mkdir(mode=0o700)  # refuses existing paths, including a racing creation
    files = {}
    directories = {"Assets", "Packages"}
    directories.update(m.path for m in p["members"] if m.is_dir)
    try:
        for rel in sorted(directories, key=lambda s: (s.count("/"), s)):
            (dest / rel).mkdir(mode=0o700)
        for member in p["members"]:
            if not member.is_dir:
                files[member.path] = file_hash(member.source, member.stamp, dest/member.path)
        # Re-evaluate the exact selected scope, including link identity and
        # directory entries. No reuse of partially written destination.
        verify_source = source_plan(p["project"], p["package_root"], selected, max_bytes)
        for key in ("members", "bytes", "selected", "omitted_present_packs",
                    "asset_metadata_missing", "asset_metadata_orphan", "package_source_link_states"):
            if p[key] != verify_source[key]:
                raise ValueError("Saved source scope changed during copy")
        for member in verify_source["members"]:
            if not member.is_dir and file_hash(member.source, member.stamp) != files[member.path]:
                raise ValueError("Saved source content changed during copy")
        receipt = public_plan(p)
        receipt["private_isolation_binding"] = {"source_project": str(p["project"]),
                                                "source_package_root": str(p["package_root"]),
                                                "destination": str(dest)}
        receipt["files"] = files
        receipt["directories"] = sorted(directories)
        report = compare_tree(dest, receipt)
        # Create completion marker last. A failed/interrupted copy is retained
        # for ownership review, and can never be treated as a finished clone.
        encoded = (json.dumps(receipt, sort_keys=True, indent=2) + "\n").encode()
        with (dest/RECEIPT).open("xb") as f:
            f.write(encoded)
            f.flush()
            os.fsync(f.fileno())
        report["original_source_bytes_verified_at_creation"] = True
        return report
    except (OSError, ValueError, RuntimeError) as exc:
        raise ValueError("Copy incomplete; existing data untouched, private destination retained for review: " + str(exc)) from exc


def verify(destination):
    dest = local.ordinary_dir(destination)
    # Receipt can be larger than package JSON but is still strictly bounded.
    file = dest / RECEIPT
    fd = os.open(file, os.O_RDONLY | os.O_NOFOLLOW | os.O_NONBLOCK)
    with os.fdopen(fd, "rb") as f:
        info = os.fstat(f.fileno())
        if not stat.S_ISREG(info.st_mode) or info.st_nlink != 1 or not 0 < info.st_size <= 64 * 1024**2:
            raise ValueError("Invalid saved receipt")
        data = f.read(info.st_size + 1)
        if len(data) != info.st_size or stamp(os.fstat(f.fileno())) != stamp(info) or stamp(file.lstat()) != stamp(info):
            raise ValueError("Saved receipt changed")
    receipt = json.loads(data, object_pairs_hook=local.unique_object, parse_constant=local.bad_constant)
    if not isinstance(receipt, dict):
        raise ValueError("Invalid receipt")
    return compare_tree(dest, receipt)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("operation", choices=("plan", "create", "verify"))
    parser.add_argument("--destination", required=True, type=Path)
    parser.add_argument("--project", type=Path)
    parser.add_argument("--source-root", type=Path)
    parser.add_argument("--local-packs", default="")
    parser.add_argument("--max-bytes", type=int, default=DEFAULT_LIMIT)
    args = parser.parse_args()
    try:
        if args.operation == "verify":
            if args.project is not None or args.source_root is not None or args.local_packs:
                raise ValueError("Verify accepts only the completed destination")
            result = verify(args.destination)
        else:
            if args.project is None or args.source_root is None:
                raise ValueError("Project and first-party package root are required")
            names = selected_names(args.local_packs)
            if args.operation == "plan":
                result = public_plan(plan(args.project, args.source_root, args.destination, names, args.max_bytes))
            else:
                result = create(args.project, args.source_root, args.destination, names, args.max_bytes)
        print(json.dumps(result, indent=2, sort_keys=True))
    except (OSError, ValueError, RuntimeError) as exc:
        print("Isolated project refused: " + str(exc), file=sys.stderr)
        return 2
    return 0


if __name__ == "__main__":
    sys.exit(main())
