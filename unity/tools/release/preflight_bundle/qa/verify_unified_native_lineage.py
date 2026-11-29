#!/usr/bin/env python3
"""Compare a one-root SOURCE STAGE with two genuine historical Unity exports.

Private seller evidence only. This verifies old Unity GUID and meta identity;
it NEVER confers native acceptance on a revised source file or new package.
"""
import argparse
import hashlib
import json
import re
import tarfile
from pathlib import Path
from typing import Any

NATIVE_MEMBER = re.compile(r"^(?:\./)?([0-9a-f]{32})/(pathname|asset|asset\.meta)$")
GUID = re.compile(rb"(?m)^guid:\s*([0-9a-f]{32})\s*$")
EXPECTED_BASELINE_ROOTS = {
    "HPRInputReadiness", "HPRAnimatorContract",
    "HPRRenderReadiness", "HPRProjectPreflight",
}
MAX_NATIVE_ARCHIVE = 8 * 1024 * 1024
MAX_MEMBER = 4 * 1024 * 1024
MAX_TOTAL = 32 * 1024 * 1024
EXPECTED_NATIVE_ASSETS = 20


class LineageError(ValueError):
    pass


def sha256(file: Path) -> str:
    h=hashlib.sha256()
    with file.open("rb") as source:
        while chunk := source.read(1024 * 1024):
            h.update(chunk)
    return h.hexdigest()


def ordinary(path: Path, max_size: int) -> bytes:
    if not path.is_file() or path.is_symlink():
        raise LineageError("Expected ordinary, existing evidence file: "+str(path))
    if path.stat().st_size < 1 or path.stat().st_size > max_size:
        raise LineageError("Evidence source outside bounded size")
    return path.read_bytes()


def read_original_archive(package: Path) -> dict[str, dict[str, Any]]:
    if not package.name.endswith(".unitypackage"):
        raise LineageError("Must compare a genuine .unitypackage")
    ordinary(package,MAX_NATIVE_ARCHIVE)
    by_guid: dict[str,dict[str,bytes]]={}
    total=0
    with tarfile.open(package,"r:gz") as input_file:
        for member in input_file:
            if member.isdir():
                if member.name in (".","./"):
                    continue
                if re.fullmatch(r"(?:\./)?[0-9a-f]{32}/?",member.name):
                    continue
                raise LineageError("Unexpected archive directory")
            match=NATIVE_MEMBER.fullmatch(member.name)
            if not match or not member.isfile() or member.size > MAX_MEMBER:
                raise LineageError("Unrecognized Unity archive member")
            guid,field=match.groups()
            if len(by_guid)>EXPECTED_NATIVE_ASSETS:
                raise LineageError("More assets than exact trusted original")
            entry=by_guid.setdefault(guid,{})
            if field in entry:
                raise LineageError("Duplicate Unity archive member")
            stream=input_file.extractfile(member)
            if stream is None:
                raise LineageError("Unreadable Unity archive member")
            raw=stream.read(MAX_MEMBER+1)
            if len(raw)!=member.size:
                raise LineageError("Truncated Unity archive member")
            total+=len(raw)
            if total>MAX_TOTAL:
                raise LineageError("Exceeded bounded historical export size")
            entry[field]=raw
    by_path={}
    for key,data in by_guid.items():
        if set(data) not in ({"pathname","asset.meta"},{"pathname","asset.meta","asset"}):
            raise LineageError("Native Unity archive item is missing exact original members")
        path=data["pathname"].decode("utf-8","strict").strip()
        if not path.startswith("Assets/") or len(path)>150 or ".." in Path(path).parts:
            raise LineageError("Malformed native Unity asset path")
        if path in by_path:
            raise LineageError("Duplicate native asset path")
        guids=GUID.findall(data["asset.meta"])
        if len(guids)!=1 or guids[0].decode()!=key:
            raise LineageError("Native .meta GUID does not match archive member identity")
        by_path[path]={"guid":key,"meta":data["asset.meta"],"asset":data.get("asset")}
    if len(by_path)!=EXPECTED_NATIVE_ASSETS:
        raise LineageError("Historical accepted package did not contain twenty original assets")
    roots={p.split("/")[1] for p in by_path}
    if roots!=EXPECTED_BASELINE_ROOTS:
        raise LineageError("Historical accepted package scope is not four original HPR roots")
    return by_path


def verify(stage: Path, native_packages: dict[str,Path]) -> dict[str,Any]:
    if not stage.is_dir() or stage.is_symlink():
        raise LineageError("Staged original root is missing or linked")
    manifest=stage/"SOURCE_ONLY_SINGLE_ROOT_PROVENANCE.json"
    content=ordinary(manifest,1024*1024)
    parsed=json.loads(content)
    if parsed.get("status")!="SOURCE_ONLY_STAGE_NOT_NATIVE_TESTED_NOT_PUBLISHED":
        raise LineageError("Unexpected stage provenance status")
    rows=parsed.get("original_source_rows")
    if not isinstance(rows,list) or len(rows)!=32:
        raise LineageError("Missing 32 original file/meta byte provenance entries")
    by_original={}
    current_guids=set()
    for row in rows:
        old=row.get("original")
        dest=row.get("staged")
        expected=row.get("sha256_original_and_staged")
        if not all(isinstance(x,str) for x in (old,dest,expected)):
            raise LineageError("Invalid source provenance record")
        if dest.startswith("/") or ".." in Path(dest).parts or "\\" in dest:
            raise LineageError("Untrusted staged source path")
        target=stage/dest
        actual=ordinary(target,MAX_MEMBER)
        if hashlib.sha256(actual).hexdigest()!=expected:
            raise LineageError("Staged original bytes differ from expected provenance")
        relative=old.split("/Assets/",1)
        if len(relative)!=2:
            raise LineageError("Original lineage path has no Assets root")
        oldname="Assets/"+relative[1]
        if oldname in by_original:
            raise LineageError("Duplicate original source name in manifest")
        by_original[oldname]={"staged":target,"bytes":actual,"guid":row.get("original_meta_guid")}
        if oldname.endswith(".meta"):
            meta=GUID.findall(actual)
            if len(meta)!=1 or meta[0].decode()!=row.get("original_meta_guid"):
                raise LineageError("Staged GUID differs from original meta")
            current_guids.add(meta[0].decode())
    if len(current_guids)!=20:
        raise LineageError("Original metadata identity missing or duplicated")
    root_meta=stage/"Assets/HPRProjectPreflightSuite.meta"
    root_raw=ordinary(root_meta,MAX_MEMBER)
    new_guid=GUID.findall(root_raw)
    if len(new_guid)!=1 or new_guid[0].decode()!=parsed.get("added_one_root_guid"):
        raise LineageError("New unified folder metadata cannot be matched")
    if new_guid[0].decode() in current_guids:
        raise LineageError("New root GUID collides with original buyer source")
    current_assets=list((stage/"Assets").iterdir())
    if {p.name for p in current_assets}!={"HPRProjectPreflightSuite","HPRProjectPreflightSuite.meta"}:
        raise LineageError("Staged product still has multiple vendor top-level roots")
    statuses={}
    for name, package in sorted(native_packages.items()):
        old=read_original_archive(package)
        matched=[]
        changed=[]
        for path, record in old.items():
            meta_path=path+".meta"
            if meta_path not in by_original:
                raise LineageError("Historical asset meta missing from stage: "+meta_path)
            current=by_original[meta_path]
            if current["guid"]!=record["guid"] or current["bytes"]!=record["meta"]:
                raise LineageError("Original native GUID or importer metadata changed: "+path)
            if record["asset"] is not None:
                if path not in by_original:
                    raise LineageError("Historical file source missing from stage")
                if by_original[path]["bytes"]==record["asset"]:
                    matched.append(path)
                else:
                    changed.append(path)
        statuses[name]={
            "native_export_package_sha256":sha256(package),
            "original_four_top_level_roots":sorted(EXPECTED_BASELINE_ROOTS),
            "assets_in_original_native_export":len(old),
            "original_guids_and_meta_bytes_identical":True,
            "unchanged_file_payloads":sorted(matched),
            "source_files_changed_since_native_acceptance":sorted(changed),
        }
    return {
        "status":"SINGLE_ROOT_SOURCE_PROVENANCE_PASS_NATIVE_REVIEW_REQUIRED",
        "source_stage_not_native_export_or_buyer_acceptance":True,
        "one_root":"Assets/HPRProjectPreflightSuite",
        "original_guid_meta_identity":20,
        "new_one_root_folder_guid":parsed["added_one_root_guid"],
        "native_archives":statuses,
        "seller_release_gates":[
            "New one-root staging is not a Unity Editor exported .unitypackage, original author import or independent clean buyer acceptance.",
            "Two changed first-party content files are not covered by earlier native consumer approval.",
            "Original READMEs still describe four Assets-level roots and must be updated in reviewed buyer-facing documentation.",
            "Original PRIVATE EVALUATION license forbids external distribution, even if technical checks pass.",
            "Current Unity submission guidelines require one root and human review of AI content, pipeline versions and authentic seller gallery.",
        ],
    }


def main() -> int:
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--stage",type=Path,required=True)
    parser.add_argument("--unity2022",type=Path,required=True)
    parser.add_argument("--unity6000",type=Path,required=True)
    parser.add_argument("--receipt",type=Path)
    args=parser.parse_args()
    try:
        result=verify(args.stage,{
            "unity2022_original_native_export":args.unity2022,
            "unity6000_original_native_export":args.unity6000,
        })
        if args.receipt:
            if args.receipt.parent!=args.stage:
                raise LineageError("Receipt must be a new file under original approved private stage")
            with args.receipt.open("x",encoding="utf-8") as file:
                json.dump(result,file,indent=2)
                file.write("\n")
    except (LineageError,FileExistsError,OSError,ValueError) as e:
        print("HPR_UNIFIED_NATIVE_ARCHIVE_LINEAGE_REJECTED",type(e).__name__,str(e))
        return 2
    for name,version in result["native_archives"].items():
        print(name,"historical assets",version["assets_in_original_native_export"],
              "native-updated sources",version["source_files_changed_since_native_acceptance"])
    print("HPR_SINGLE_ROOT_FIRSTPARTY_GUID_AND_ARCHIVE_LINEAGE_PASS")
    print("EXISTING_UNITY_EDITOR_EXPORTS_UNCHANGED; NEW_STAGE_NOT_NATIVE_ACCEPTED")
    return 0

if __name__=="__main__":
    raise SystemExit(main())
