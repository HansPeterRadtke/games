#!/usr/bin/env python3
"""Verify exact permitted buyer documentation changes; source-only, not Unity acceptance."""
import argparse
import json
from pathlib import Path
from prepare_single_root_buyer_docs import HERE_GUID, START_HERE, REVISIONS
from stage_single_root_source import BUNDLE_ROOT,NEW_ROOT_GUID,GUID_RE,StageError,require_regular,hash_bytes,check_ordinary_directory
from verify_unified_native_lineage import read_original_archive

class VerifyError(ValueError):
    pass

def audit(base:Path,stage:Path,native:dict|None=None)->dict:
    base=Path(base);stage=Path(stage)
    check_ordinary_directory(base);check_ordinary_directory(stage)
    braw=require_regular(base/"SOURCE_ONLY_SINGLE_ROOT_PROVENANCE.json")
    original=json.loads(braw)
    version=json.loads(require_regular(stage/"SOURCE_ONLY_DOCUMENTATION_PROVENANCE.json"))
    if original.get("schema")!="hpr-four-module-unified-source-v1":
        raise VerifyError("Source is not exact verified single-root v1")
    if (version.get("schema")!="hpr-four-module-unified-buyer-documentation-v2" or
        version.get("status")!="PRIVATE_SOURCE_NOT_NATIVE_ACCEPTED_NOT_PUBLISHED" or
        version.get("one_root")!="Assets/"+BUNDLE_ROOT or
        version.get("base_stage")!=str(base) or
        version.get("base_manifest_sha256")!=hash_bytes(braw) or
        version.get("new_root_guid")!=NEW_ROOT_GUID or
        version.get("new_guide_guid")!=HERE_GUID):
        raise VerifyError("Second-stage provenance altered")
    rows=original.get("original_source_rows",[])
    current=version.get("source_rows",[])
    if len(rows)!=32 or len(current)!=32:
        raise VerifyError("Original source not complete")
    expected={};guids=set();scripts=0;changed=[]
    if len({r["staged"] for r in current})!=32:
        raise VerifyError("Duplicate source manifest row")
    changed_keys={"Assets/"+BUNDLE_ROOT+"/"+k for k in REVISIONS}
    if set(version.get("changed_original_readmes",{}))!=changed_keys:
        raise VerifyError("Unapproved changed README list")
    for row,entry in zip(rows,current):
        path=row["staged"]
        if (path!=entry["staged"] or row["original"]!=entry["original"] or
            path.startswith("/") or ".." in Path(path).parts or "\\" in path or
            not path.startswith("Assets/"+BUNDLE_ROOT+"/")):
            raise VerifyError("Altered original asset path/order")
        before=require_regular(base/path);after=require_regular(stage/path)
        if (hash_bytes(before)!=row["sha256_original_and_staged"] or
            entry["source_sha256"]!=hash_bytes(before) or
            entry["staged_sha256"]!=hash_bytes(after) or
            entry["meta_guid"]!=row["original_meta_guid"]):
            raise VerifyError("Original source identity or staged hash changed")
        if path.endswith(".meta"):
            ids=GUID_RE.findall(after)
            if (len(ids)!=1 or ids[0].decode()!=entry["meta_guid"] or
                after!=before):
                raise VerifyError("Unity metadata GUID or original bytes changed")
            guids.add(ids[0].decode())
        elif path in changed_keys:
            old,new=REVISIONS[path.split("/"+BUNDLE_ROOT+"/",1)[1]]
            text=before.decode("utf-8")
            if (text.count(old)!=1 or after!=text.replace(old,new,1).encode() or
                version["changed_original_readmes"][path]!={"source_sha256":hash_bytes(before),"new_sha256":hash_bytes(after)}):
                raise VerifyError("Incorrect exact buyer README replacement")
            changed.append(path)
        elif after!=before:
            raise VerifyError("An original source changed outside allowed README set")
        if path.endswith(".cs"):scripts+=1
        if len(path)>=150:raise VerifyError("Unity submission path too long")
        expected[path]=after
    if len(guids)!=20 or scripts!=4 or len(changed)!=3:
        raise VerifyError("Missing original 20 GUIDs, four scripts or exactly three README fixes")
    parent="Assets/"+BUNDLE_ROOT+".meta"
    if (require_regular(base/parent)!=require_regular(stage/parent) or
        GUID_RE.findall(require_regular(stage/parent))!=[NEW_ROOT_GUID.encode()]):
        raise VerifyError("One-root parent metadata changed")
    expected[parent]=require_regular(stage/parent)
    guide="Assets/"+BUNDLE_ROOT+"/START_HERE.md"
    gmeta=guide+".meta"
    g=require_regular(stage/guide);graw=require_regular(stage/gmeta)
    if (g!=START_HERE.encode() or GUID_RE.findall(graw)!=[HERE_GUID.encode()] or
        HERE_GUID in guids or HERE_GUID==NEW_ROOT_GUID or
        version.get("new_guide_sha256")!=hash_bytes(g) or
        version.get("new_guide_meta_sha256")!=hash_bytes(graw)):
        raise VerifyError("Buyer quickstart or metadata is not exact original")
    expected[guide]=g;expected[gmeta]=graw
    observed={}
    for file in (stage/"Assets").rglob("*"):
        if file.is_symlink():raise VerifyError("Symlink in buyer stage")
        if file.is_file():observed[str(file.relative_to(stage))]=file
    if set(observed)!=set(expected) or len(observed)!=35 or version.get("staged_assets_and_metas")!=35:
        raise VerifyError("Extra or missing buyer-stage source file")
    if {x.name for x in (stage/"Assets").iterdir()}!={BUNDLE_ROOT,BUNDLE_ROOT+".meta"}:
        raise VerifyError("Stage violates single-root layout")
    native_results={}
    for label,pkg in sorted((native or {}).items()):
        from_native=read_original_archive(Path(pkg))
        different=[]
        for original_path,row in from_native.items():
            rel="Assets/"+BUNDLE_ROOT+"/"+original_path.removeprefix("Assets/")
            if rel+".meta" not in observed or require_regular(observed[rel+".meta"])!=row["meta"]:
                raise VerifyError("Historical native asset GUID/meta identity not preserved")
            if row["asset"] is not None and require_regular(observed[rel])!=row["asset"]:
                different.append(original_path)
        native_results[label]={
            "historical_assets":len(from_native),
            "old_native_archive_sha256":hash_bytes(require_regular(Path(pkg))),
            "original_guid_meta_unchanged":True,
            "changed_content_since_native_acceptance":sorted(different),
        }
    return {
        "status":"ONE_ROOT_BUYER_DOCS_SOURCE_PASS_NATIVE_ACCEPTANCE_UNVERIFIED",
        "original_unity_guid_count":len(guids),
        "original_editor_sources_byte_identical":scripts,
        "revised_readmes":sorted(changed),
        "new_start_guide_meta_guid":HERE_GUID,
        "actual_staged_file_count":len(observed),
        "largest_unity_path":max(len(k) for k in observed),
        "native_archive_lineage":native_results,
        "rights_and_native_buyer_acceptance":"NOT_GRANTED_OR_VERIFIED",
    }

def main():
    p=argparse.ArgumentParser()
    p.add_argument("--base-stage",type=Path,required=True)
    p.add_argument("--new-stage",type=Path,required=True)
    p.add_argument("--unity2022",type=Path)
    p.add_argument("--unity6000",type=Path)
    p.add_argument("--receipt",type=Path)
    args=p.parse_args()
    native={}
    if args.unity2022 and args.unity6000:
        native={"unity2022":args.unity2022,"unity6000":args.unity6000}
    try:
        result=audit(args.base_stage,args.new_stage,native)
        if args.receipt:
            if args.receipt.parent!=args.new_stage or args.receipt.suffix!=".json":
                raise VerifyError("New JSON receipt must be inside owned private stage")
            with args.receipt.open("x",encoding="utf-8") as f:
                json.dump(result,f,indent=2);f.write("\n")
    except (OSError,ValueError,StageError) as e:
        print("PRIVATE_DOCUMENTATION_STAGE_VERIFY_FAILED",type(e).__name__,str(e))
        return 2
    print("ONE_ROOT_BUYER_DOCUMENTATION_SOURCE_QA_PASS",result["original_unity_guid_count"],"original GUIDs",len(result["revised_readmes"]),"corrected READMEs",result["actual_staged_file_count"],"asset and metadata files")
    print("NOT_NATIVE_UNITY_ACCEPTED_NOT_PUBLISHED")
    return 0
if __name__=="__main__":
    raise SystemExit(main())
