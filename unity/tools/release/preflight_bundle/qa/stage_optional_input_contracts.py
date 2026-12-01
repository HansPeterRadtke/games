#!/usr/bin/env python3
"""Create-only private five-module SOURCE candidate from a verified base.

No Unity import, native export, buyer acceptance or licence change is claimed.
"""
import argparse
import hashlib
import json
import re
import shutil
from pathlib import Path, PurePosixPath

from stage_single_root_source import check_ordinary_directory, require_regular

ROOT = "Assets/HPRProjectPreflightSuite"
APPROVED = Path("/data/var/marketplace-account-setup/unity-producer-current")
MODULE = "HPRInputActionContracts"
REPO = Path(__file__).resolve().parents[5]
OPTIONAL_SOURCE = REPO / "unity/tools/release/input_action_contract_audit/Assets"
GUID = re.compile(rb"(?m)^guid: ([0-9a-f]{32})\r?$")
OPTIONAL_FILES = {
    MODULE + ".meta", MODULE + "/Editor.meta",
    *{MODULE + "/" + n + suffix for n in (
        "Editor/HprInputActionContractAudit.cs", "README.md", "LICENSE.md",
        "ThirdPartyNotices.md") for suffix in ("", ".meta")},
}


def sha(data):
    return hashlib.sha256(data).hexdigest()


def read_tree(root):
    check_ordinary_directory(root)
    files = {}
    for p in root.rglob("*"):
        if p.is_symlink() or not (p.is_file() or p.is_dir()):
            raise ValueError("Nonordinary staged input")
        if p.is_file():
            files[p.relative_to(root).as_posix()] = require_regular(p)
        if len(files) > 160:
            raise ValueError("Too many staged files")
    return files


def identities(files):
    guids = {}
    for rel, data in files.items():
        p = PurePosixPath(rel)
        if p.is_absolute() or ".." in p.parts or p.as_posix() != rel:
            raise ValueError("Unsafe path")
        if not rel.endswith(".meta"):
            if rel + ".meta" not in files:
                raise ValueError("Missing Unity payload metadata")
            continue
        found = GUID.findall(data)
        if len(found) != 1 or found[0] in guids:
            raise ValueError("Missing or duplicate Unity GUID")
        asset = rel[:-5]
        if asset not in files and not any(x.startswith(asset + "/") for x in files):
            raise ValueError("Orphan Unity metadata")
        guids[found[0]] = rel
    # Every nested folder must retain its own metadata.
    for rel in files:
        for folder in PurePosixPath(rel).parents:
            if folder.as_posix() not in ("Assets", ".") and folder.as_posix() + ".meta" not in files:
                raise ValueError("Missing Unity folder metadata")
    return guids


def guide(raw):
    text = raw.decode("utf-8")
    changes = (
        ("Native version and acceptance evidence are in the separate release receipt.",
         "This optional five-module SOURCE candidate has not passed native Editor acceptance. Earlier receipts apply only to their exact archives."),
        ("Four module folders are HPRInputReadiness, HPRAnimatorContract,",
         "The original four module folders are HPRInputReadiness, HPRAnimatorContract,"),
        ("## Known private release requirements",
         "## Optional saved Input System contracts\n"
         "Open Tools > HPR > Input Action Contracts separately. The optional module is\n"
         "included under the same vendor root; do not install the standalone copy\n"
         "alongside it. It does not install Input System. In a project without the\n"
         "official package, its own scan is INCOMPLETE. The main three-audit\n"
         "summary and JSON do not incorporate this optional scan. Use its own\n"
         "read-only findings and separate external JSON. It checks saved action\n"
         "references, prefab PlayerInput defaults, action routes and connected\n"
         "callback method names; it does not certify signatures or runtime behavior.\n\n"
         "## Known private release requirements"),
    )
    for old, new in changes:
        if text.count(old) != 1:
            raise ValueError("Unexpected base quickstart")
        text = text.replace(old, new, 1)
    return text.encode("utf-8")


def stage(base, manifest_sha, optional, output, approved=APPROVED):
    base, optional, output, approved = map(Path, (base, optional, output, approved))
    for folder in (approved, base, optional, output.parent):
        check_ordinary_directory(folder)
    if (approved not in base.parents or approved not in output.parents
            or ".." in output.parts or ".." in base.parts
            or output.exists() or output.is_symlink()):
        raise ValueError("Use approved private paths and a fresh destination")
    raw_manifest = require_regular(base / "NATIVE_AUTHOR_STAGE_MANIFEST.json")
    if sha(raw_manifest) != manifest_sha:
        raise ValueError("Base manifest differs from independently pinned receipt")
    record = json.loads(raw_manifest)
    if record.get("schema") != "hpr-single-root-private-native-author-stage-v3":
        raise ValueError("Unexpected base stage schema")
    old = {"Assets/" + k: v for k, v in read_tree(base / "Assets").items()}
    rows = record["files"]
    if (len(rows) != 35 or len(old) != 35 or {r["path"] for r in rows} != set(old)
            or any(not (p == ROOT + ".meta" or p.startswith(ROOT + "/")) for p in old)
            or any(sha(old[r["path"]]) != r["sha256"] or len(old[r["path"]]) != r["bytes"] for r in rows)
            or len(identities(old)) != 22):
        raise ValueError("Base exact file or identity mismatch")
    extra = read_tree(optional)
    if set(extra) != OPTIONAL_FILES:
        raise ValueError("Unexpected optional module files")
    mapped = {ROOT + "/" + p: b for p, b in extra.items()}
    if set(mapped) & set(old):
        raise ValueError("Optional module path collision")
    files = dict(old)
    files[ROOT + "/START_HERE.md"] = guide(old[ROOT + "/START_HERE.md"])
    files.update(mapped)
    if len(files) != 45 or len(identities(files)) != 28:
        raise ValueError("Unexpected merged file or identity count")
    result = {
        "status": "PRIVATE_OPTIONAL_SOURCE_ONLY_NOT_NATIVE_ACCEPTANCE",
        "base_manifest_sha256": manifest_sha,
        "base_stage": str(base),
        "root": ROOT,
        "assets": 28,
        "files": [{"path": p, "bytes": len(b), "sha256": sha(b)} for p, b in sorted(files.items())],
        "changed_base_files": [ROOT + "/START_HERE.md"],
        "combined_summary_includes_optional": False,
    }
    # Never remove a pre-existing directory; only our exclusive fresh output.
    output.mkdir(mode=0o700)
    try:
        for rel, data in files.items():
            dest = output / rel
            dest.parent.mkdir(parents=True, exist_ok=True)
            with dest.open("xb") as f:
                f.write(data)
        (output / "OPTIONAL_SOURCE_MANIFEST.json").write_text(json.dumps(result, indent=2) + "\n")
        if {"Assets/" + k: v for k, v in read_tree(output / "Assets").items()} != files:
            raise ValueError("Staged byte readback mismatch")
        return result
    except BaseException:
        shutil.rmtree(output)
        raise


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base", type=Path, required=True)
    parser.add_argument("--base-manifest-sha256", required=True)
    parser.add_argument("--output", type=Path, required=True)
    a = parser.parse_args()
    print(json.dumps(stage(a.base, a.base_manifest_sha256, OPTIONAL_SOURCE, a.output), indent=2))


if __name__ == "__main__":
    main()
