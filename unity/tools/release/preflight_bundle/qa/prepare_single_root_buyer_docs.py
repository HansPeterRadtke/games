#!/usr/bin/env python3
"""Safely create NEW source-only buyer-docs v2 stage from authenticated v1.

Never changes original stage, canonical source, old native packages or rights.
Only three pinned README transformations and one new guide/meta are allowed.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
from stage_single_root_source import (
    BUNDLE_ROOT, NEW_ROOT_GUID, GUID_RE, StageError, hash_bytes,
    require_regular, check_ordinary_directory,
)
HERE_GUID=hashlib.sha256(b"hpr-project-preflight-suite-original-start-here-v1").hexdigest()[:32]
README_PATCHES={
    "HPRAnimatorContract/README.md": [
        ("1. Import the HPR Animator Contract Audit .unitypackage",None),
    ],
}
# Exact source strings, deliberately verified with one_match.
ANIMATOR_OLD="1. Import the HPR Animator Contract Audit "+chr(96)+".unitypackage"+chr(96)+" into a Unity project. The tool adds only this "+chr(96)+"Assets/HPRAnimatorContract"+chr(96)+" folder."
ANIMATOR_NEW="1. After separately approved Unity Editor packaging and clean buyer acceptance, import the HPR Project Preflight Suite as ONE package. The bundled Animator module is inside Assets/HPRProjectPreflightSuite/HPRAnimatorContract, alongside Input, Rendering and the combined Editor window. Do not install the historical four-root private package alongside the new suite."
RENDER_OLD="Only files in "+chr(96)+"Assets/HPRRenderReadiness"+chr(96)+" are buyer-facing"
RENDER_NEW="In the unified Suite, only this module at Assets/HPRProjectPreflightSuite/HPRRenderReadiness is intended as future buyer source"
COMBINED_OLD="The package contains exactly four namespaced first-party vendor folders: "+", ".join(chr(96)+"Assets/"+v+"/"+chr(96) for v in ("HPRInputReadiness","HPRAnimatorContract","HPRRenderReadiness"))+", and "+chr(96)+"Assets/HPRProjectPreflight/"+chr(96)+"."
COMBINED_NEW="The proposed single-root source candidate contains ONE Assets/HPRProjectPreflightSuite folder, with the four original namespaced first-party modules beneath it: HPRInputReadiness, HPRAnimatorContract, HPRRenderReadiness and HPRProjectPreflight. Do not install the historical four-root package alongside this suite; original Unity GUIDs would then appear at different paths."
REVISIONS={
    "HPRAnimatorContract/README.md":(ANIMATOR_OLD,ANIMATOR_NEW),
    "HPRRenderReadiness/README.md":(RENDER_OLD,RENDER_NEW),
    "HPRProjectPreflight/README.md":(COMBINED_OLD,COMBINED_NEW),
}
START_HERE="""# HPR Project Preflight Suite — original first-party source guide

PRIVATE EVALUATION ONLY. This single-root source has NOT been exported from
Unity as a new package, accepted in a clean buyer project or licensed for sale.

## Proposed buyer installation
After lawful commercial rights and independently tested native Editor export,
import the ONE approved Project Preflight Suite package into a clean Unity
project. The complete source lives under Assets/HPRProjectPreflightSuite.
Four module folders are HPRInputReadiness, HPRAnimatorContract,
HPRRenderReadiness and HPRProjectPreflight. All original source asset GUIDs
and module Editor scripts are preserved. Do not install the old four-root
private package alongside this new suite: GUID/path collisions or unexpected
moves can occur. Back up a project before attempting any future migration.

## Read-only workflow
In the Unity Editor choose Tools > HPR > Project Preflight Bundle, then
Run Input + Animator + Rendering audits (read only). Review the combined
summary and three collapsible source-finding sections. The separate
individual audit windows remain accessible through the combined view.
Where available, Select input source / animator source / rendering source
highlights the original saved asset. Only bounded findings are visible
in the window; an explicit Export combined JSON to NEW file preserves
the complete bounded source report. Choose a NEW external JSON filename,
not a linked or in-project path. No scan automatically changes assets.

ISSUES_FOUND means observed source problems, REVIEW_REQUIRED requires
human or native importer inspection, INCOMPLETE means scanning was
insufficient, and NO_ISSUES_IN_CHECKED_CONTRACTS only covers the checks
actually performed. No scan is a guarantee of Play Mode, shader variants,
input, animation, pipeline compatibility, source permissions or sale.

## Known private release requirements
The current license under HPRProjectPreflight allows private evaluation
only. The original module READMEs document exact scope limits and
ThirdPartyNotices documents first-party AI-assisted source provenance.
This revised source layout has no new genuine native GUI screenshot,
no accepted Unity2022/Unity6 buyer import, no fresh fast Domain Reload
Play Mode acceptance, no verified URP/HDRP support and no seller rights.
The existing older native accepted four-root archives are separate and
do not certify this revision. Do not distribute until approved.
"""
EXPECTED_ROOT_FILES=33

def one_replace(data:bytes,old:str,new:str,name:str)->bytes:
    value=data.decode("utf-8","strict")
    if value.count(old)!=1:
        raise StageError("Expected one exact original customer instruction in "+name)
    return value.replace(old,new,1).encode("utf-8")

def verify_direct_child(path:Path,root:Path,must_exist:bool):
    if not path.is_absolute() or path.parent!=root or path==root:
        raise StageError("Stage must be direct child of approved private producer root")
    if must_exist:
        check_ordinary_directory(path)
    elif path.exists() or path.is_symlink():
        raise StageError("Refusing overwrite of original/other-owned destination")

def create_stage(
    base:Path, output:Path,
    *, approved_root:Path=Path("/data/var/marketplace-account-setup/unity-producer-current"),
    repo:Path=None,
):
    base=Path(base);output=Path(output);approved_root=Path(approved_root)
    repo=Path(repo) if repo else Path(__file__).resolve().parents[5]
    check_ordinary_directory(approved_root)
    check_ordinary_directory(repo)
    verify_direct_child(base,approved_root,True)
    verify_direct_child(output,approved_root,False)
    raw=require_regular(base/"SOURCE_ONLY_SINGLE_ROOT_PROVENANCE.json")
    v1=json.loads(raw)
    if (v1.get("schema")!="hpr-four-module-unified-source-v1" or
        v1.get("status")!="SOURCE_ONLY_STAGE_NOT_NATIVE_TESTED_NOT_PUBLISHED" or
        v1.get("one_package_root")!="Assets/"+BUNDLE_ROOT or
        v1.get("original_meta_files")!=20 or
        v1.get("original_asset_files")!=12 or
        v1.get("added_one_root_guid")!=NEW_ROOT_GUID or
        len(v1.get("original_source_rows",[]))!=32):
        raise StageError("Unrecognized original one-root source stage")
    approved={}
    revisions={}
    original_guid=set()
    original_sha=set()
    for row in v1["original_source_rows"]:
        rel=row["staged"];src=row["original"]
        if not isinstance(rel,str) or not isinstance(src,str) or not rel.startswith("Assets/"+BUNDLE_ROOT+"/"):
            raise StageError("Unexpected original asset scope")
        if ".." in Path(rel).parts or ".." in Path(src).parts or "\\" in rel:
            raise StageError("Unsafe original source path")
        content=require_regular(base/rel)
        git_content=require_regular(repo/src)
        if content!=git_content or hash_bytes(content)!=row["sha256_original_and_staged"]:
            raise StageError("Original stage diverges from protected source")
        if rel in approved:raise StageError("Duplicate source pathname")
        if rel.endswith(".meta"):
            matched=GUID_RE.findall(content)
            if len(matched)!=1 or matched[0].decode()!=row["original_meta_guid"]:
                raise StageError("Original Unity .meta identity mismatch")
            original_guid.add(matched[0].decode())
        else:
            original_sha.add(rel)
        for ending,(old,new) in REVISIONS.items():
            if rel.endswith("/"+ending):
                newcontent=one_replace(content,old,new,rel)
                revisions[rel]={"source_sha256":hash_bytes(content),
                                "new_sha256":hash_bytes(newcontent)}
                content=newcontent
        approved[rel]=content
    if len(original_guid)!=20 or len(original_sha)!=12 or len(revisions)!=3:
        raise StageError("Original roots/GUIDs or required README changes incomplete")
    root_meta=require_regular(base/("Assets/"+BUNDLE_ROOT+".meta"))
    if GUID_RE.findall(root_meta)!=[NEW_ROOT_GUID.encode()]:
        raise StageError("Original one-root folder GUID mismatch")
    if HERE_GUID in original_guid or HERE_GUID==NEW_ROOT_GUID:
        raise StageError("Guide GUID collides with original")
    for meta in (repo/"unity/tools/release").rglob("*.meta"):
        if meta.is_symlink():raise StageError("Symlink in original release metadata tree")
        if ("guid: "+HERE_GUID).encode() in require_regular(meta):
            raise StageError("New first-party guide GUID collides")
    seen=set()
    for item in (base/"Assets").rglob("*"):
        if item.is_symlink():raise StageError("Symlink in original source stage")
        if item.is_file():seen.add(str(item.relative_to(base)))
    expected=set(approved)|{"Assets/"+BUNDLE_ROOT+".meta"}
    if seen!=expected:raise StageError("Original stage contains unverified extra/missing files")
    approved["Assets/"+BUNDLE_ROOT+".meta"]=root_meta
    guide="Assets/"+BUNDLE_ROOT+"/START_HERE.md"
    guidemeta=guide+".meta"
    approved[guide]=START_HERE.encode()
    approved[guidemeta]=(
        "fileFormatVersion: 2\n"
        "guid: "+HERE_GUID+"\n"
        "TextScriptImporter:\n  externalObjects: {}\n"
        "  userData:\n  assetBundleName:\n  assetBundleVariant:\n"
    ).encode()
    created=False
    try:
        os.mkdir(output,0o700);created=True
        for path,data in sorted(approved.items()):
            file=output/path
            file.parent.mkdir(parents=True,exist_ok=True)
            with file.open("xb") as handle:handle.write(data)
            if require_regular(file)!=data:raise StageError("Source changed while writing new stage")
        manifest={
            "schema":"hpr-four-module-unified-buyer-documentation-v2",
            "status":"PRIVATE_SOURCE_NOT_NATIVE_ACCEPTED_NOT_PUBLISHED",
            "one_root":"Assets/"+BUNDLE_ROOT,
            "base_stage":str(base),
            "base_manifest_sha256":hash_bytes(raw),
            "original_guids_unchanged":20,
            "new_root_guid":NEW_ROOT_GUID,
            "new_guide_guid":HERE_GUID,
            "new_guide_sha256":hash_bytes(approved[guide]),
            "new_guide_meta_sha256":hash_bytes(approved[guidemeta]),
            "original_editor_scripts_byte_identical":True,
            "changed_original_readmes":revisions,
            "source_rows":[
                {"original":row["original"],"staged":row["staged"],
                 "source_sha256":row["sha256_original_and_staged"],
                 "staged_sha256":hash_bytes(approved[row["staged"]]),
                 "meta_guid":row["original_meta_guid"]}
                for row in v1["original_source_rows"]],
            "staged_assets_and_metas":len(approved),
            "limits":[
                "Source staging is not a genuine Unity Editor ExportPackage or independent buyer acceptance.",
                "Original LICENSE.md remains PRIVATE EVALUATION only and does not permit external sale.",
                "A fresh Unity Editor native GUI, screenshots, Play Mode, URP/HDRP and buyer package test are required.",
                "Old four-root and new one-root packages sharing GUIDs must not be installed together without migration verification.",
            ],
        }
        with (output/"SOURCE_ONLY_DOCUMENTATION_PROVENANCE.json").open("x",encoding="utf-8") as handle:
            json.dump(manifest,handle,indent=2);handle.write("\n")
        return manifest
    except BaseException:
        if created:shutil.rmtree(output)
        raise

def main()->int:
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--base-stage",type=Path,required=True)
    parser.add_argument("--output",type=Path,required=True)
    args=parser.parse_args()
    try:result=create_stage(args.base_stage,args.output)
    except (OSError,StageError,ValueError) as exc:
        print("BUYER_DOCS_PRIVATE_STAGE_REJECTED",type(exc).__name__,str(exc))
        return 2
    print("ONE_ROOT_CUSTOMER_DOCUMENTATION_SOURCE_STAGE",result["one_root"],
          "original GUID count",result["original_guids_unchanged"],
          "corrected readmes",len(result["changed_original_readmes"]),
          "staged asset/meta files",result["staged_assets_and_metas"])
    print("NOT_NATIVE_ACCEPTED_NOT_PUBLISHED")
    return 0
if __name__=="__main__":
    raise SystemExit(main())
