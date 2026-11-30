#!/usr/bin/env python3
"""Prepare exact private native authoring input from a verified one-root source stage.

No commercial rights or native acceptance are implied by this staging operation.
"""
import argparse
import hashlib
import json
import shutil
import tarfile
from pathlib import Path
import re

from stage_single_root_source import BUNDLE_ROOT, check_ordinary_directory, require_regular
from verify_single_root_buyer_docs import audit as audit_docs
from prepare_single_root_buyer_docs import ANIMATOR_NEW, RENDER_NEW, COMBINED_NEW, START_HERE

ROOT = "Assets/" + BUNDLE_ROOT
GUID = re.compile(rb"(?m)^guid: ([0-9a-f]{32})\r?$")
MEMBER = re.compile(r"^(?:\./)?([0-9a-f]{32})/(pathname|asset|asset\.meta)$")
LIMIT = 4 * 1024 * 1024
APPROVED = Path("/data/var/marketplace-account-setup/unity-producer-current")

def sha(data):
    return hashlib.sha256(data).hexdigest()

def replace_once(text, old, new):
    if text.count(old) != 1:
        raise ValueError("Expected unique pinned onboarding sentence")
    return text.replace(old, new, 1)

def guide():
    text = START_HERE
    text = replace_once(text,
        "PRIVATE EVALUATION ONLY. This single-root source has NOT been exported from\nUnity as a new package, accepted in a clean buyer project or licensed for sale.",
        "PRIVATE EVALUATION ONLY. This guide describes the exact single-root layout.\nNative version and acceptance evidence are in the separate release receipt.\nNo commercial licence or public distribution is granted.")
    text = replace_once(text,
        "## Proposed buyer installation\nAfter lawful commercial rights and independently tested native Editor export,\nimport the ONE approved Project Preflight Suite package into a clean Unity\nproject.",
        "## Private evaluation installation\nUse only the exact package and Editor version identified in its separate\nnative acceptance receipt. Import the ONE Project Preflight Suite package\ninto a clean private Unity project.")
    text = replace_once(text,
        "This revised source layout has no new genuine native GUI screenshot,\nno accepted Unity2022/Unity6 buyer import, no fresh fast Domain Reload\nPlay Mode acceptance, no verified URP/HDRP support and no seller rights.\nThe existing older native accepted four-root archives are separate and\ndo not certify this revision. Do not distribute until approved.",
        "Read the separate receipt for this exact archive before relying on native\nimport, GUI, fast Domain Reload or pipeline compatibility claims. Earlier\nfour-root archive acceptance does not certify this revision. Commercial\nrights, accurate marketing media and seller approval are separate gates.\nDo not distribute until approved.")
    text = replace_once(text,
        "summary and three collapsible source-finding sections. The separate\nindividual audit windows remain accessible through the combined view.\nWhere available, Select input source / animator source / rendering source\nhighlights the original saved asset. Only bounded findings are visible\nin the window; an explicit Export combined JSON to NEW file preserves\nthe complete bounded source report.",
        "summary and issue triage. Search by rule, asset, or finding details;\nfilter by area or severity. Inspect a group to page through every original\nfinding and Select source asset to highlight its saved asset. The three\nindividual audit windows remain available. A filter with no hits is not\na clean audit. Export combined JSON to NEW file preserves the full\noriginal bounded source report.")
    return text

def prepare(base, docs, output, approved=APPROVED):
    base, docs, output, approved = map(Path, (base, docs, output, approved))
    check_ordinary_directory(approved)
    check_ordinary_directory(output.parent)
    if not output.is_absolute() or ".." in output.parts or approved not in output.parents or output.exists() or output.is_symlink():
        raise ValueError("Use a new output below the private producer root")
    original = audit_docs(base, docs)
    if original["actual_staged_file_count"] != 35:
        raise ValueError("Incorrect exact source scope")
    updates = {
        ROOT + "/START_HERE.md": (START_HERE, guide()),
        ROOT + "/HPRAnimatorContract/README.md": (
            ANIMATOR_NEW,
            "1. For private evaluation, import only the exact Project Preflight Suite package identified in its native acceptance receipt. The Animator module is inside Assets/HPRProjectPreflightSuite/HPRAnimatorContract. Do not install the historical four-root package alongside it."),
        ROOT + "/HPRRenderReadiness/README.md": (
            RENDER_NEW,
            "In this private unified Suite, the Rendering module resides at Assets/HPRProjectPreflightSuite/HPRRenderReadiness"),
        ROOT + "/HPRProjectPreflight/README.md": (
            COMBINED_NEW,
            COMBINED_NEW.replace("The proposed single-root source candidate", "This private single-root package")),
    }
    files = {}
    for f in sorted((docs / "Assets").rglob("*")):
        if f.is_symlink():
            raise ValueError("Linked staging source")
        if f.is_file():
            rel = f.relative_to(docs).as_posix()
            before = require_regular(f)
            after = before
            if rel in updates:
                old,new = updates[rel]
                after = replace_once(before.decode("utf-8"), old, new).encode("utf-8")
            files[rel] = (before,after)
    if len(files) != 35 or set(updates) - set(files):
        raise ValueError("Incomplete exact staging inputs")
    created=False
    try:
        output.mkdir(mode=0o700)
        created=True
        rows=[]
        for rel,(before,after) in files.items():
            target=output/rel
            target.parent.mkdir(parents=True,exist_ok=True)
            target.write_bytes(after)
            rows.append({"path":rel,"before_sha256":sha(before),"sha256":sha(after),
                         "bytes":len(after),"documentation_changed":before!=after})
        record={"schema":"hpr-single-root-private-native-author-stage-v3",
                "source_stage":str(docs),"status":"PRIVATE_NATIVE_AUTHOR_INPUT_NOT_ACCEPTANCE",
                "source_docs_manifest_sha256":sha(require_regular(docs/"SOURCE_ONLY_DOCUMENTATION_PROVENANCE.json")),
                "files":rows,"changed_docs":sorted(updates)}
        (output/"NATIVE_AUTHOR_STAGE_MANIFEST.json").write_text(json.dumps(record,indent=2)+"\n")
        return record
    except BaseException:
        # Only the newly created private stage can be removed.
        if created and output.is_dir() and not output.is_symlink():
            shutil.rmtree(output)
        raise

def verify_package(stage, archive, buyer):
    stage,archive,buyer=map(Path,(stage,archive,buyer))
    check_ordinary_directory(stage)
    check_ordinary_directory(buyer)
    record=json.loads(require_regular(stage/"NATIVE_AUTHOR_STAGE_MANIFEST.json"))
    if record["schema"]!="hpr-single-root-private-native-author-stage-v3":
        raise ValueError("Unexpected private author input manifest")
    assets={}
    rows=record["files"]
    if len(rows)!=35 or len({x["path"] for x in rows})!=35:
        raise ValueError("Expected 35 exact staged files")
    for row in rows:
        rel=row["path"]
        if not (rel==ROOT+".meta" or rel.startswith(ROOT+"/")) or ".." in Path(rel).parts:
            raise ValueError("Unexpected source path")
        raw=require_regular(stage/rel)
        if sha(raw)!=row["sha256"] or len(raw)!=row["bytes"]:
            raise ValueError("Stage bytes changed")
        if rel.endswith(".meta"):
            target=rel[:-5];matches=GUID.findall(raw)
            if len(matches)!=1:
                raise ValueError("Missing original GUID")
            assets[target]={"guid":matches[0].decode(),"meta":raw,
                            "payload":None if (stage/target).is_dir() else require_regular(stage/target)}
    if len(assets)!=22 or len({x["guid"] for x in assets.values()})!=22:
        raise ValueError("Wrong exact one-root asset identities")
    expected_files={x["path"] for x in rows}
    observed={str(f.relative_to(stage)) for f in (stage/"Assets").rglob("*") if f.is_file()}
    if observed!=expected_files or any(f.is_symlink() for f in (stage/"Assets").rglob("*")):
        raise ValueError("Stage has unmanifested or linked files")
    vendor=buyer/ROOT
    if not vendor.is_dir() or vendor.is_symlink():
        raise ValueError("Buyer missing exact vendor root")
    buyer_files={str(f.relative_to(buyer)) for f in vendor.rglob("*") if f.is_file()}
    buyer_files.add(ROOT+".meta")
    if buyer_files!=expected_files or any(f.is_symlink() for f in vendor.rglob("*")):
        raise ValueError("Buyer root contains extra, missing or linked source")
    data={}
    if not archive.is_file() or archive.is_symlink() or archive.stat().st_size>8*1024*1024:
        raise ValueError("Invalid native export")
    with tarfile.open(archive,"r:gz") as f:
        for member in f:
            if member.isdir() and (member.name in (".","./") or re.fullmatch(r"(?:\./)?[0-9a-f]{32}/?",member.name)):
                continue
            match=MEMBER.fullmatch(member.name)
            if not member.isfile() or not match or member.size>LIMIT or len(data)>80:
                raise ValueError("Unexpected archive member")
            key=match.groups()
            if key in data:
                raise ValueError("Duplicate archive member")
            raw=f.extractfile(member).read(LIMIT+1)
            if len(raw)!=member.size:
                raise ValueError("Truncated native archive member")
            data[key]=raw
    expected={}
    for path,a in assets.items():
        guid=a["guid"]
        expected[(guid,"pathname")]=path.encode()
        expected[(guid,"asset.meta")]=a["meta"]
        if a["payload"] is not None:
            expected[(guid,"asset")]=a["payload"]
        else:
            if not (buyer/path).is_dir():
                raise ValueError("Imported folder missing: "+path)
        if (buyer/path).is_symlink() or (buyer/(path+".meta")).is_symlink():
            raise ValueError("Linked buyer import")
        if require_regular(buyer/(path+".meta"))!=a["meta"]:
            raise ValueError("Imported metadata differs: "+path)
        if a["payload"] is not None and require_regular(buyer/path)!=a["payload"]:
            raise ValueError("Imported source differs: "+path)
    if set(data)!=set(expected):
        raise ValueError("Native export contains unexpected or missing paths")
    for key,raw in expected.items():
        actual=data[key].strip() if key[1]=="pathname" else data[key]
        if actual!=raw:
            raise ValueError("Native archive differs from author stage: "+str(key))
    return {"status":"PASS","package_sha256":sha(archive.read_bytes()),
            "stage_manifest_sha256":sha(require_regular(stage/"NATIVE_AUTHOR_STAGE_MANIFEST.json")),
            "root":ROOT,"original_vendor_guids_preserved":20,"native_asset_identities":22,
            "exact_payloads":sum(a["payload"] is not None for a in assets.values()),
            "assets":{p:{"guid":a["guid"],"meta_sha256":sha(a["meta"]),
                        "payload_sha256":None if a["payload"] is None else sha(a["payload"])}
                      for p,a in assets.items()}}

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    sub=parser.add_subparsers(dest="action",required=True)
    a=sub.add_parser("prepare")
    for k in ("base","docs","output"):
        a.add_argument("--"+k,type=Path,required=True)
    a=sub.add_parser("verify")
    for k in ("stage","archive","buyer","receipt"):
        a.add_argument("--"+k,type=Path,required=True)
    args=parser.parse_args()
    if args.action=="prepare":
        result=prepare(args.base,args.docs,args.output)
        print(result["status"],len(result["files"]))
    else:
        result=verify_package(args.stage,args.archive,args.buyer)
        with args.receipt.open("x") as f:json.dump(result,f,indent=2)
        print(result["status"],result["native_asset_identities"],result["exact_payloads"])
if __name__=="__main__":
    main()
