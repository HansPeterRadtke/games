#!/usr/bin/env python3
"""Compare actual native archive, original source and independent imported buyer."""
import argparse
import hashlib
import json
import re
import tarfile
from pathlib import Path

def verify(package, original, buyer):
    original=original.resolve()
    allowed={str(p.relative_to(original.parent.parent)) for p in [original]+list(original.rglob("*")) if p.suffix!=".meta"}
    assert len(allowed)==6,allowed
    raw={}
    with tarfile.open(package,"r:gz") as t:
        for m in t:
            n=m.name.removeprefix("./")
            if m.isdir() and (n in (".","") or re.fullmatch(r"[0-9a-f]{32}/?",n)):continue
            if not m.isfile() or not re.fullmatch(r"[0-9a-f]{32}/(pathname|asset|asset.meta)",n):
                raise ValueError("Unexpected archive member "+n)
            if n in raw or m.size>2*1024*1024 or len(raw)>30:raise ValueError("Duplicate/oversized archive member")
            raw[n]=t.extractfile(m).read()
    found={}
    for n,b in raw.items():
        if not n.endswith("/pathname"):continue
        guid=n.split("/")[0];path=b.decode("utf-8").strip()
        if path not in allowed or path in found:raise ValueError("Unexpected path "+path)
        src=original.parent.parent/path;dest=buyer/path
        srcmeta=Path(str(src)+".meta").read_bytes()
        meta=raw[guid+"/asset.meta"]
        destmeta=Path(str(dest)+".meta").read_bytes()
        for content in (srcmeta,meta,destmeta):
            if not re.search(rb"(?m)^guid:\s*"+guid.encode()+rb"\s*$",content):
                raise ValueError("GUID differs "+path)
        if meta!=destmeta:raise ValueError("Archive/import metadata bytes differ "+path)
        if srcmeta!=meta:raise ValueError("Source/archive metadata bytes differ "+path)
        if src.is_dir():
            if not dest.is_dir() or guid+"/asset" in raw:raise ValueError("Folder identity differs "+path)
        elif raw[guid+"/asset"]!=src.read_bytes() or dest.read_bytes()!=src.read_bytes():
            raise ValueError("Source/import payload differs "+path)
        found[path]={"guid":guid,"meta_bytes_same_as_authored_source":srcmeta==meta,
            "payload_sha256":None if src.is_dir() else hashlib.sha256(src.read_bytes()).hexdigest()}
    if set(found)!=allowed:raise ValueError("Incomplete package identity")
    expected_members=set()
    for path,rec in found.items():
        guid=rec["guid"]
        expected_members.update((guid+"/pathname",guid+"/asset.meta"))
        if rec["payload_sha256"] is not None:expected_members.add(guid+"/asset")
    if set(raw)!=expected_members:raise ValueError("Extra unbound archive data")
    return {"status":"PASS","package_sha256":hashlib.sha256(package.read_bytes()).hexdigest(),
        "exact_assets":found,"source_payloads_verified":4,"guids_verified":6}

if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument("--archive",type=Path,required=True);p.add_argument("--original",type=Path,required=True)
    p.add_argument("--buyer",type=Path,required=True);p.add_argument("--receipt",type=Path,required=True)
    args=p.parse_args()
    result=verify(args.archive,args.original,args.buyer)
    with args.receipt.open("x") as f:json.dump(result,f,indent=2)
    print(json.dumps(result,indent=2))
