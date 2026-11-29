#!/usr/bin/env python3
"""Create a PRIVATE single-root Unity source staging tree from four original HPR modules.

This is NOT Unity ExportPackage, an imported Unity project, a buyer package,
an Asset Store submission, a validated commercial license or a scene render.
Source, .meta, GUID and README bytes are preserved; path-only mapping changes.
"""
import argparse
import hashlib
import json
import os
import re
import stat
from pathlib import Path
from typing import Any

REPO = Path(__file__).resolve().parents[5]
VENDOR_MODULES = (
    ("input_readiness_audit", "HPRInputReadiness"),
    ("animator_contract_audit", "HPRAnimatorContract"),
    ("render_readiness_audit", "HPRRenderReadiness"),
    ("preflight_bundle", "HPRProjectPreflight"),
)
BUNDLE_ROOT = "HPRProjectPreflightSuite"
NEW_ROOT_GUID = hashlib.sha256(
    b"multiverse-firstparty-hpr-project-preflight-single-root-folder-v1"
).hexdigest()[:32]
GUID_RE = re.compile(rb"(?m)^guid:\s*([0-9a-f]{32})\s*$")
MAX_FILES = 160
MAX_PER_FILE = 4 * 1024 * 1024
MAX_TOTAL_BYTES = 32 * 1024 * 1024
EXPECTED_ORIGINAL_FILE_PAYLOADS = 12
EXPECTED_ORIGINAL_META_FILES = 20

class StageError(ValueError):
    pass

def hash_bytes(content: bytes) -> str:
    return hashlib.sha256(content).hexdigest()

def require_regular(path: Path) -> bytes:
    if not path.is_file() or path.is_symlink():
        raise StageError("Source is not an ordinary original file: " + str(path))
    size = path.stat().st_size
    if size <= 0 or size > MAX_PER_FILE:
        raise StageError("Source size is missing or exceeds strict limit: " + str(path))
    with path.open("rb") as input_file:
        data = input_file.read(MAX_PER_FILE + 1)
    if len(data) != size:
        raise StageError("Source file changed while being read: " + str(path))
    return data

def check_ordinary_directory(directory: Path) -> None:
    if not directory.is_absolute():
        raise StageError("Require an absolute directory")
    cursor = directory
    while True:
        if cursor.is_symlink() or not cursor.is_dir():
            raise StageError("Linked or missing parent directory: " + str(cursor))
        if cursor.parent == cursor:
            break
        cursor = cursor.parent

def asset_file_list(source_root: Path) -> list[Path]:
    if source_root.is_symlink() or not source_root.is_dir():
        raise StageError("Source module root missing or linked")
    paths: list[Path] = []
    for dirpath, subdirs, filenames in os.walk(source_root,followlinks=False):
        directory=Path(dirpath)
        if directory.is_symlink():
            raise StageError("Cannot stage linked source directory")
        for dirname in subdirs:
            child=directory/dirname
            if child.is_symlink():
                raise StageError("Refuse source symlinked subdirectory")
            paths.append(Path(str(child)+".meta"))
        for name in filenames:
            item=directory/name
            if item.is_symlink():
                raise StageError("Refuse symlinked input file")
            paths.append(item)
    return paths

def stage_source(
    output: Path,
    *,
    repo: Path=REPO,
    approved_root: Path=Path("/data/var/marketplace-account-setup/unity-producer-current"),
) -> dict[str, Any]:
    output=Path(output)
    repo=Path(repo)
    approved_root=Path(approved_root)
    check_ordinary_directory(repo)
    check_ordinary_directory(approved_root)
    if not output.is_absolute() or output == approved_root or output.parent != approved_root:
        raise StageError("Destination must be a fresh direct child of approved private producer root")
    if output.exists() or output.is_symlink():
        raise StageError("Refusing to overwrite an existing private stage")
    if any(p in (".", "..") for p in output.parts):
        raise StageError("Unsafe destination path segments")
    original_rows: list[dict[str, Any]]=[]
    guids: set[str]=set()
    all_data: dict[str, bytes]={}
    total=0
    original_files=0
    original_meta=0
    for project, name in VENDOR_MODULES:
        module=repo/"unity/tools/release"/project/"Assets"/name
        # The root folder and every child folder need their exact Unity .meta.
        assert module.name == name
        targets=[Path(str(module)+".meta")]
        targets+=asset_file_list(module)
        for src in sorted(set(targets)):
            if src.is_symlink():
                raise StageError("Refuse symlinked original source or meta")
            data=require_regular(src)
            if src == Path(str(module)+".meta"):
                suffix=Path(name+".meta")
                dest=Path("Assets")/(BUNDLE_ROOT+"/"+name+".meta")
            else:
                rel=src.relative_to(module)
                dest=Path("Assets")/BUNDLE_ROOT/name/rel
            if str(dest) in all_data:
                raise StageError("Duplicate source path after one-root remapping")
            if src.name.endswith(".meta"):
                matches=GUID_RE.findall(data)
                if len(matches)!=1:
                    raise StageError("Original metadata does not have one Unity GUID")
                guid=matches[0].decode()
                if guid in guids:
                    raise StageError("Duplicate original vendor GUID: "+guid)
                guids.add(guid)
                original_meta+=1
                # Only original asset directories actually contain their .meta.
            else:
                original_files+=1
            total+=len(data)
            if total>MAX_TOTAL_BYTES or len(all_data)>=MAX_FILES:
                raise StageError("Private source staging input exceeds configured limits")
            all_data[str(dest)]=data
            original_rows.append({
                "original":str(src.relative_to(repo)),
                "staged":str(dest),
                "bytes":len(data),
                "sha256_original_and_staged":hash_bytes(data),
                "original_meta_guid":guid if src.name.endswith(".meta") else None,
            })
    if original_meta != EXPECTED_ORIGINAL_META_FILES or original_files != EXPECTED_ORIGINAL_FILE_PAYLOADS:
        # Folder Assets are counted as .meta, not as physical directories.
        # Four original roots, four original Editor folders and 12 authored files.
        raise StageError(
            f"Unexpected original module file layout: {original_meta} meta, {original_files} files")
    if NEW_ROOT_GUID in guids:
        raise StageError("New unified source root GUID collides with original vendor meta")
    # Scan other local first-party release GUIDs too: no accidental collision
    # with a different existing asset. Those source files are never altered.
    for existing in (repo/"unity/tools/release").rglob("*.meta"):
        if existing.is_symlink(): continue
        if ("guid: "+NEW_ROOT_GUID).encode() in require_regular(existing):
            raise StageError("Pinned new root GUID collides with a first-party release asset")
    new_meta=(
        "fileFormatVersion: 2\n"
        f"guid: {NEW_ROOT_GUID}\n"
        "folderAsset: yes\n"
        "DefaultImporter:\n  externalObjects: {}\n  userData:\n"
        "  assetBundleName:\n  assetBundleVariant:\n"
    ).encode()
    all_data[f"Assets/{BUNDLE_ROOT}.meta"]=new_meta
    # All other 20 Unity .meta GUIDs and non-meta file payloads are copied exactly.
    if len(all_data) != original_meta + original_files + 1:
        raise StageError("Unexpected staged asset count")
    # An atomic exclusive mkdir prevents replacement of an existing output.
    os.mkdir(output,0o700)
    try:
        for destination, data in sorted(all_data.items()):
            target=output/destination
            target.parent.mkdir(parents=True,exist_ok=True)
            # Read-only source artifacts for testing; never generate .unitypackage
            # by hand or present source staging as true Unity Editor output.
            with target.open("xb") as f:
                f.write(data)
            if require_regular(target) != data:
                raise StageError("Staged source differs from original")
        evidence={
            "schema":"hpr-four-module-unified-source-v1",
            "status":"SOURCE_ONLY_STAGE_NOT_NATIVE_TESTED_NOT_PUBLISHED",
            "one_package_root":f"Assets/{BUNDLE_ROOT}",
            "added_one_root_guid":NEW_ROOT_GUID,
            "original_vendor_roots":[name for _,name in VENDOR_MODULES],
            "original_asset_files":original_files,
            "original_meta_files":original_meta,
            "new_meta_files":1,
            "staged_file_total":len(all_data),
            "original_source_and_meta_bytes_unchanged":True,
            "original_source_rows":original_rows,
            "root_folder_meta_sha256":hash_bytes(new_meta),
            "known_unresolved_gates":[
                "Not exported using native Unity Editor ExportPackage; no install, GUI, domain reload or cross-pipeline acceptance.",
                "Some original READMEs reference their former Assets-level paths and require separately reviewed customer-facing edits.",
                "LICENSE.md grants PRIVATE EVALUATION only; seller and owner must approve lawful marketplace rights.",
                "Official Unity Asset Store review, AI-generated content disclosure, original screenshots and buyer acceptance not performed.",
                "Unity 6.5+ new package URP/HDRP support and other platform claims require actual independently observed Editor projects.",
            ],
        }
        receipt=output/"SOURCE_ONLY_SINGLE_ROOT_PROVENANCE.json"
        with receipt.open("x",encoding="utf-8") as dest:
            json.dump(evidence,dest,indent=2)
            dest.write("\n")
        if not (output/"Assets"/BUNDLE_ROOT).is_dir():
            raise StageError("Unified source directory missing")
        for row in original_rows:
            item=output/row["staged"]
            if hash_bytes(require_regular(item))!=row["sha256_original_and_staged"]:
                raise StageError("Original source identity changed after staging")
        return evidence
    except BaseException:
        # This exact output did not exist before the exclusive mkdir above,
        # so its incomplete files are owned by this stage operation.
        import shutil
        shutil.rmtree(output)
        raise

def main() -> int:
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output",type=Path,required=True)
    args=parser.parse_args()
    try:
        data=stage_source(args.output)
    except (StageError,FileExistsError,OSError) as ex:
        print("HPR_SINGLE_ROOT_SOURCE_STAGE_REJECTED",type(ex).__name__,str(ex))
        return 2
    print("HPR_SINGLE_ROOT_SOURCE_STAGE_CREATED",
        data["one_package_root"],"files",data["staged_file_total"],
        "original GUIDs",data["original_meta_files"],
        "new root GUID",data["added_one_root_guid"])
    print("NOT_NATIVE_PACKAGE_NOT_ASSET_STORE_ACCEPTANCE")
    return 0

if __name__=="__main__":
    raise SystemExit(main())
