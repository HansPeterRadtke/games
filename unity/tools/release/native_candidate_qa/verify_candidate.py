#!/usr/bin/env python3
"""Read-only, byte-exact private source/native/buyer identity gate.

No archive extraction, Unity execution, commercial authorization or runtime
compatibility claim is implied by a successful identity comparison.
"""
import argparse
import hashlib
import io
import json
import re
import stat
import tarfile
import zipfile
from pathlib import Path, PurePosixPath

PRIVATE = Path("/data/var/marketplace-account-setup/unity-producer-current")
WORK = Path("/data/tmp")
LIMIT = 4 * 1024 * 1024
TOTAL = 32 * 1024 * 1024
MAX_COMPRESSED = 8 * 1024 * 1024
GUID = re.compile(rb"(?m)^guid: ([0-9a-f]{32})\r?$")
DIGEST = re.compile(r"[0-9a-f]{64}")
NATIVE_MEMBER = re.compile(r"(?:\./)?([0-9a-f]{32})/(pathname|asset|asset\.meta)")
SCOPES = {
    "optional-preflight": ("Assets/HPRProjectPreflightSuite", 45, 28, "files"),
    "optional-preflight-v6": ("Assets/HPRProjectPreflightSuite", 45, 28, "files"),
    "production-flow": ("Assets/HPRProductionFlowLab", 12, 7, "source_files"),
    "production-flow-v011": ("Assets/HPRProductionFlowLab", 12, 7, "source_files"),
    "production-flow-v012": ("Assets/HPRProductionFlowLab", 12, 7, "source_files"),
    "production-flow-v013": ("Assets/HPRProductionFlowLab", 14, 8, "source_files"),
    "input-contracts-v5": ("Assets/HPRInputActionContracts", 10, 6, "files"),
    "input-contracts-v6": ("Assets/HPRInputActionContracts", 10, 6, "files"),
}


def sha(raw):
    return hashlib.sha256(raw).hexdigest()


def ordinary(path, root, *, directory=False):
    path, root = Path(path), Path(root)
    if not path.is_absolute() or not root.is_absolute() or ".." in path.parts:
        raise ValueError("Require an absolute scoped ordinary path")
    if path != root and root not in path.parents:
        raise ValueError("Path outside approved scope")
    # Refuse symlinks in ANY ancestor, including the approved scope.
    for parent in path.parents:
        if parent.is_symlink() or not parent.is_dir():
            raise ValueError("Linked or missing ancestor")
    if path.is_symlink() or not (path.is_dir() if directory else path.is_file()):
        raise ValueError("Linked or nonordinary path")
    return path


def read(path, root, cap=LIMIT):
    p = ordinary(path, root)
    before = p.stat()
    if not 0 < before.st_size <= cap:
        raise ValueError("Invalid bounded file length")
    with p.open("rb") as f:
        raw = f.read(cap + 1)
    after = p.stat()
    if len(raw) != before.st_size or (
        before.st_dev, before.st_ino, before.st_size, before.st_mtime_ns
    ) != (after.st_dev, after.st_ino, after.st_size, after.st_mtime_ns):
        raise ValueError("Source changed during read")
    return raw


def unique_json(raw):
    def pairs(items):
        result = {}
        for k, v in items:
            if k in result:
                raise ValueError("Duplicate JSON member")
            result[k] = v
        return result
    return json.loads(raw, object_pairs_hook=pairs)


def safe_asset_path(name, root):
    if not isinstance(name, str) or not re.fullmatch(r"[A-Za-z0-9_./-]+", name):
        raise ValueError("Unsafe asset path")
    p = PurePosixPath(name)
    if p.as_posix() != name or ".." in p.parts or p.is_absolute():
        raise ValueError("Noncanonical asset path")
    if name != root + ".meta" and not name.startswith(root + "/"):
        raise ValueError("Unexpected vendor root")
    return name


def native_assets(files, root, count):
    assets = {}
    seen = set()
    for path, raw in files.items():
        safe_asset_path(path, root)
        if path.endswith(".meta"):
            names = GUID.findall(raw)
            if len(names) != 1 or names[0] in seen:
                raise ValueError("Missing or repeated asset GUID")
            seen.add(names[0])
            target = path[:-5]
            payload = files.get(target)
            children = any(p.startswith(target + "/") for p in files)
            if (payload is None) != children:
                raise ValueError("Orphan metadata or file/folder collision")
            assets[target] = (names[0].decode(), raw, payload)
        elif path + ".meta" not in files:
            raise ValueError("Missing payload metadata")
    if len(assets) != count or root not in assets or assets[root][2] is not None:
        raise ValueError("Unexpected asset identity count or root")
    for path in files:
        for folder in PurePosixPath(path).parents:
            if folder.as_posix() in ("Assets", "."):
                continue
            if folder.as_posix() not in assets or assets[folder.as_posix()][2] is not None:
                raise ValueError("Missing directory metadata")
    return assets


def source(kind, manifest, pinned_sha, private=PRIVATE):
    root, file_count, guid_count, field = SCOPES[kind]
    raw = read(manifest, private)
    if not DIGEST.fullmatch(pinned_sha) or sha(raw) != pinned_sha:
        raise ValueError("Manifest pin mismatch")
    m = unique_json(raw)
    if m.get("commercial_distribution") is not False or m.get("public_listing") is not False:
        raise ValueError("Private source only; no commercial claim")
    if kind in ("optional-preflight", "optional-preflight-v6"):
        if (m.get("revision") != {"optional-preflight":"v6-base-plus-v4-optional",
                                  "optional-preflight-v6":"v6-base-plus-v6-optional"}[kind] or
                m.get("status") != "PRIVATE_SOURCE_ONLY_NOT_NATIVE_ACCEPTANCE_NOT_PUBLISHED" or
                m.get("native_revision_acceptance") is not False or m.get("asset_guids") != guid_count):
            raise ValueError("Unexpected optional revision")
    elif kind in ("input-contracts-v5", "input-contracts-v6"):
        if (m.get("revision") != {"input-contracts-v5":"v5-direct-prefab-fields",
                                  "input-contracts-v6":"v6-readable-opt-in"}[kind] or
                m.get("status") != "PRIVATE_SOURCE_ONLY_NOT_NATIVE_ACCEPTANCE_NOT_PUBLISHED" or
                m.get("native_revision_acceptance") is not False or m.get("asset_guids") != guid_count):
            raise ValueError("Unexpected input-contracts revision")
    elif (m.get("product") != "HPR Production Flow Lab" or
          m.get("version") != {"production-flow":"0.1.0","production-flow-v011":"0.1.1","production-flow-v012":"0.1.2","production-flow-v013":"0.1.3"}[kind] or
          m.get("source_status") != "PRIVATE_SOURCE_TESTED_NOT_NATIVE_ACCEPTED_NOT_PUBLISHED" or
          m.get("native_editor_acceptance") is not False):
        raise ValueError("Unexpected production-flow revision")
    if ("files" in m and "source_files" in m) or field not in m:
        raise ValueError("Ambiguous source file inventory")
    rows = m[field]
    if not isinstance(rows, list) or len(rows) != file_count:
        raise ValueError("Unexpected source file count")
    expected = {}
    lower = set()
    for row in rows:
        path = safe_asset_path(row["path"], root)
        size, digest = row["bytes"], row["sha256"]
        if (path.casefold() in lower or type(size) is not int or
                not 0 < size <= LIMIT or not isinstance(digest, str) or not DIGEST.fullmatch(digest)):
            raise ValueError("Duplicate or invalid source member")
        lower.add(path.casefold())
        expected[path] = (size, digest)
    if sum(x[0] for x in expected.values()) > TOTAL:
        raise ValueError("Source total limit")
    archive = Path(m["source_archive"])
    zipped = read(archive, private, MAX_COMPRESSED)
    if sha(zipped) != m["source_sha256"]:
        raise ValueError("Pinned source ZIP differs")
    files = {}
    with zipfile.ZipFile(io.BytesIO(zipped)) as z:
        members = z.infolist()
        if len(members) != file_count:
            raise ValueError("Unexpected ZIP member count")
        for item in members:
            name = safe_asset_path(item.filename, root)
            mode = (item.external_attr >> 16) & 0xFFFF
            if (name in files or name not in expected or item.is_dir() or
                    stat.S_IFMT(mode) not in (0, stat.S_IFREG) or item.flag_bits & 1 or
                    item.file_size != expected[name][0]):
                raise ValueError("Unsafe or unexpected ZIP member")
            with z.open(item) as f:
                content = f.read(LIMIT + 1)
            if (len(content), sha(content)) != expected[name]:
                raise ValueError("ZIP source payload mismatch")
            files[name] = content
    if set(files) != set(expected):
        raise ValueError("Missing ZIP source payload")
    assets = native_assets(files, root, guid_count)
    return root, files, assets, m["source_sha256"]


def check_buyer(buyer, root, files, assets, work=WORK):
    buyer = ordinary(buyer, work, directory=True)
    vendor = ordinary(buyer / root, work, directory=True)
    observed = set()
    directories = {root}
    for path in vendor.rglob("*"):
        if path.is_symlink():
            raise ValueError("Linked imported asset")
        name = path.relative_to(buyer).as_posix()
        if path.is_dir():
            directories.add(name)
        elif path.is_file():
            observed.add(name)
        else:
            raise ValueError("Special imported asset")
    observed.add(root + ".meta")
    if observed != set(files) or directories != {n for n, a in assets.items() if a[2] is None}:
        raise ValueError("Unexpected buyer asset tree")
    # Detect accidental duplicate standalone roots outside the combined suite.
    if root.endswith("/HPRProjectPreflightSuite"):
        for path in assets:
            p = PurePosixPath(path)
            if len(p.parts) == 3 and assets[path][2] is None:
                rogue = buyer / "Assets" / p.name
                if rogue.exists() or rogue.is_symlink() or Path(str(rogue)+".meta").exists():
                    raise ValueError("Duplicate standalone module")
    if root == "Assets/HPRInputActionContracts":
        suite = buyer / "Assets/HPRProjectPreflightSuite"
        # Both module copies share GUIDs and namespaces. Do not approve
        # a standalone import beside any combined suite, even an empty one.
        if suite.exists() or suite.is_symlink() or Path(str(suite)+".meta").exists():
            raise ValueError("Duplicate combined suite")
    for name, raw in files.items():
        if read(buyer / name, work) != raw:
            raise ValueError("Imported bytes differ: " + name)


def check_native(raw_archive, assets):
    expected = {}
    for path, (guid, meta, payload) in assets.items():
        expected[(guid, "pathname")] = path.encode("utf-8")
        expected[(guid, "asset.meta")] = meta
        if payload is not None:
            expected[(guid, "asset")] = payload
    seen = set()
    directory_names = set()
    total = 0
    with tarfile.open(fileobj=io.BytesIO(raw_archive), mode="r:gz") as t:
        for item in t:
            if item.isdir():
                name = item.name.removeprefix("./").rstrip("/")
                if name in directory_names or (name not in ("", ".") and name not in {g for g, _ in expected}):
                    raise ValueError("Unexpected archive directory")
                directory_names.add(name)
                continue
            match = NATIVE_MEMBER.fullmatch(item.name)
            if not item.isfile() or not match or item.size > LIMIT or item.size < 0:
                raise ValueError("Unsafe native archive member")
            key = match.groups()
            if key not in expected or key in seen:
                raise ValueError("Unexpected or duplicate native member")
            total += item.size
            if total > TOTAL:
                raise ValueError("Native archive expanded limit")
            f = t.extractfile(item)
            raw = f.read(LIMIT + 1)
            if len(raw) != item.size:
                raise ValueError("Truncated native member")
            if key[1] == "pathname":
                raw = raw.strip()
            if raw != expected[key]:
                raise ValueError("Native asset bytes differ: " + str(key))
            seen.add(key)
    if seen != set(expected):
        raise ValueError("Incomplete native archive")


def package_evidence(project, expected, local_tar=None, *, work=WORK, editor_root=Path("/data/apps/Unity/Hub/Editor")):
    """Verify exact local-package configuration without inventing a lock file.

    A dependency-free project can legitimately omit packages-lock.json.
    That absence is recorded, never interpreted as an observed resolved lock.
    The actual native missing-type scan remains a separate required check.
    """
    if expected not in ("absent", "present"):
        raise ValueError("Unknown optional dependency expectation")
    project = ordinary(project, work, directory=True)
    manifest_path = project / "Packages/manifest.json"
    manifest_bytes = read(manifest_path, work)
    manifest = unique_json(manifest_bytes)
    deps = manifest.get("dependencies")
    if not isinstance(deps, dict):
        raise ValueError("Missing package dependencies mapping")
    lock_path = project / "Packages/packages-lock.json"
    if lock_path.exists() or lock_path.is_symlink():
        lock_bytes = read(lock_path, work)
        lock = unique_json(lock_bytes).get("dependencies")
        if not isinstance(lock, dict):
            raise ValueError("Malformed resolved package lock")
    else:
        lock_bytes = None
        lock = {}
    if any(not isinstance(x, dict) or x.get("source") not in
           ("builtin", "local-tarball", "local") for x in lock.values()):
        raise ValueError("Unexpected network or unknown dependency source")
    name = "com.unity.inputsystem"
    if expected == "absent":
        if deps != {} or name in lock:
            raise ValueError("Optional package must actually be absent")
        if any(x.get("source") != "builtin" for x in lock.values()):
            raise ValueError("Unexpected nonbuiltin package in dependency-free project")
        if local_tar is not None:
            raise ValueError("Absent fixture cannot have a local input tarball")
        tar_sha = None
    else:
        if local_tar is None or lock_bytes is None:
            raise ValueError("Present fixture requires exact local tarball and resolved lock")
        local_tar = ordinary(local_tar, editor_root)
        uri = "file:" + str(local_tar)
        if deps != {name: uri, "com.unity.modules.uielements": "1.0.0"}:
            raise ValueError("Unexpected present fixture dependency manifest")
        record = lock.get(name, {})
        if record.get("source") != "local-tarball" or record.get("version") != uri or record.get("depth") != 0:
            raise ValueError("Resolved Input System is not the selected local tarball")
        if any(k != name and v.get("source") != "builtin" for k, v in lock.items()):
            raise ValueError("Unexpected nonbuiltin dependency")
        tar_sha = sha(read(local_tar, editor_root, TOTAL))
    return {"status": "PRIVATE_PACKAGE_CONFIGURATION_VERIFIED",
            "expected_optional_package": expected,
            "manifest_sha256": sha(manifest_bytes),
            "lock_observed": lock_bytes is not None,
            "lock_sha256": None if lock_bytes is None else sha(lock_bytes),
            "resolved_dependencies": lock if lock_bytes is not None else None,
            "local_tarball_sha256": tar_sha,
            "native_type_availability_certified": False}


def verify(kind, manifest, pinned_sha, archive, buyer, private=PRIVATE, work=WORK):
    root, files, assets, source_sha = source(kind, manifest, pinned_sha, private)
    raw = read(archive, private, MAX_COMPRESSED)
    check_native(raw, assets)
    check_buyer(buyer, root, files, assets, work)
    return {
        "status": "EXACT_NATIVE_ARCHIVE_AND_BUYER_IDENTITY_PASS",
        "candidate": kind, "source_manifest_sha256": pinned_sha,
        "source_zip_sha256": source_sha, "native_archive_sha256": sha(raw),
        "root": root, "files": len(files), "asset_guids": len(assets),
        "payloads": sum(a[2] is not None for a in assets.values()),
        "native_behavior_certified": False, "commercial_distribution": False,
    }


def materialize(kind, manifest, pinned_sha, project, private=PRIVATE, work=WORK):
    root, files, assets, source_sha = source(kind, manifest, pinned_sha, private)
    project = ordinary(project, work, directory=True)
    dest = ordinary(project / "Assets", work, directory=True)
    if any(dest.iterdir()):
        raise ValueError("Author Assets must be empty")
    # Exclusive fresh tree only. Never remove or overwrite another path.
    for name, raw in sorted(files.items()):
        target = project / name
        target.parent.mkdir(parents=True, exist_ok=True)
        ordinary(target.parent, work, directory=True)
        with target.open("xb") as f:
            f.write(raw)
    check_buyer(project, root, files, assets, work)
    return {"status": "PRIVATE_AUTHOR_SOURCE_MATERIALIZED", "source_zip_sha256": source_sha,
            "source_manifest_sha256": pinned_sha, "files": len(files), "asset_guids": len(assets)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action", choices=("materialize", "verify"))
    parser.add_argument("--kind", choices=SCOPES, required=True)
    parser.add_argument("--manifest", type=Path, required=True)
    parser.add_argument("--manifest-sha256", required=True)
    parser.add_argument("--project", type=Path, required=True)
    parser.add_argument("--archive", type=Path)
    parser.add_argument("--receipt", type=Path, required=True)
    args = parser.parse_args()
    receipt = args.receipt
    ordinary(receipt.parent, PRIVATE, directory=True)
    if receipt.exists() or receipt.is_symlink():
        raise ValueError("Refusing to overwrite receipt")
    if args.action == "materialize":
        result = materialize(args.kind, args.manifest, args.manifest_sha256, args.project)
    else:
        if args.archive is None:
            raise ValueError("Native archive required")
        result = verify(args.kind, args.manifest, args.manifest_sha256, args.archive, args.project)
    with receipt.open("x") as f:
        json.dump(result, f, indent=2)
        f.write("\n")
    print(json.dumps(result))


if __name__ == "__main__":
    main()
