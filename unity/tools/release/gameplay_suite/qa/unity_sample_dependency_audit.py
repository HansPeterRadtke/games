#!/usr/bin/env python3
"""Read-only static HPR ScriptableObject sample GUID dependency audit.

Sample .asset references may point only to sample .asset definitions
that the copier can duplicate, or to the vendor .cs runtime scripts.
Unknown GUIDs or other vendor material/prefab/scene assets are flagged.
Lexical GUID candidates only; not a Unity YAML parser, local-ID resolver,
AssetDatabase.GetDependencies call, or proof of safe cloning.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path
import re
import tarfile

from unity_archive_policy import read_package_members

GUID_REFERENCE = re.compile(rb"guid:\s*([a-fA-F0-9]{32})\b")
SAMPLE_PREFIX = "Assets/HPRGameplaySuite/Samples/"


def inspect(archive: Path, sha256: str) -> dict:
    archive=Path(archive)
    if not archive.is_file() or archive.is_symlink():
        raise ValueError("Expected a real non-symlink private Unity archive")
    if not isinstance(sha256,str) or re.fullmatch(r"[0-9a-f]{64}",sha256) is None:
        raise ValueError("An exact lowercase source archive SHA-256 is required")
    # The canonical reader verifies and returns one bounded snapshot. Never
    # hash/inspect then reopen a different archive for the sample graph.
    contents=read_package_members(archive, expected_sha=sha256)
    actual=sha256
    guid_paths={}
    for entry,data in contents.items():
        if entry.endswith("/pathname"):
            guid_paths[entry.split("/",1)[0]]=data.decode("utf-8").rstrip("\r\n")
    samples=sorted((guid,path) for guid,path in guid_paths.items()
                   if path.startswith(SAMPLE_PREFIX) and path.endswith(".asset"))
    issues=[];edges=[];resolved=0
    if not samples:issues.append("No HPR customer-copyable ScriptableObject sample assets")
    for guid,path in samples:
        source=contents.get(guid+"/asset")
        if source is None:
            issues.append("Missing sample .asset source bytes: "+path)
            continue
        for used_guid in set(x.decode("ascii").lower() for x in GUID_REFERENCE.findall(source)):
            destination=guid_paths.get(used_guid)
            if destination is None:
                issues.append("Unresolved sample reference: "+path+" -> "+used_guid)
                continue
            resolved+=1
            if re.fullmatch(r"Assets/HPRGameplaySuite/Modules/[^/]+/Runtime/.+\.cs",destination):
                edge_type="runtime_script_not_cloned"
            elif destination.startswith(SAMPLE_PREFIX) and destination.endswith(".asset"):
                edge_type="copyable_sample_dependency"
            else:
                edge_type="unexpected_vendor_reference"
                issues.append("Sample points outside supported copy graph: "+path+" -> "+destination)
            edges.append({"source":path,"destination":destination,"type":edge_type})
    return {
        "status":"PASS" if not issues else "FAIL",
        "archive_sha256":actual,
        "sample_assets":len(samples),
        "resolved_sample_guid_references":resolved,
        "dependency_edges":sorted(edges,key=lambda e:(e["source"],e["destination"])),
        "issues":sorted(set(issues)),
        "actual_unity_editor_dependency_scan":False,
        "read_only":True,
        "not_evidence_of_safe_uninstall_or_purchase_value":True,
    }


def main() -> int:
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--archive",type=Path,required=True)
    p.add_argument("--expected-sha256",required=True)
    p.add_argument("--output",type=Path)
    args=p.parse_args()
    try:
        report=inspect(args.archive,args.expected_sha256)
        text=json.dumps(report,indent=2,sort_keys=True)+"\n"
        if args.output is not None:
            target=args.output.resolve(strict=False)
            if target==args.archive.resolve() or target.is_relative_to(args.archive.resolve().parent):
                raise ValueError("Do not write a QA result inside the original archive folder")
            if not target.parent.is_dir():
                raise ValueError("Use an existing private output directory")
            if args.output.absolute() != target:
                raise ValueError("Refusing linked or noncanonical output path")
            with target.open("x",encoding="utf-8") as out:out.write(text)
            target.chmod(0o600)
        print(text,end="")
        return 0 if report["status"]=="PASS" else 2
    except (OSError,ValueError,tarfile.TarError) as exc:
        print(json.dumps({"status":"ERROR","type":type(exc).__name__,
                          "message":str(exc)[:220],"no_unity_editor_started":True}))
        return 3


if __name__=="__main__":
    raise SystemExit(main())
