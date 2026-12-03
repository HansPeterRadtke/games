#!/usr/bin/env python3
"""Read-only exact private source, native archive and buyer verification."""
import argparse
import hashlib
import json
import sys
import zipfile
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[2]/"native_candidate_qa"))
from verify_candidate import native_assets,check_native,check_buyer,ordinary,PRIVATE,WORK

ROOT="Assets/HPREventWiringImpact"
def sha(b):return hashlib.sha256(b).hexdigest()
def source(path,pin):
    m=ordinary(Path(path),PRIVATE)
    raw=m.read_bytes()
    if sha(raw)!=pin:raise ValueError("Pinned manifest differs")
    j=json.loads(raw)
    if j["version"] not in ("0.1.0","0.1.1","0.1.2") or j["commercial_distribution"] or j["public_listing"]:
        raise ValueError("Not exact private version")
    z=ordinary(Path(j["source_archive"]),PRIVATE)
    if sha(z.read_bytes())!=j["source_sha256"]:raise ValueError("Source archive differs")
    rows={r["path"]:(r["bytes"],r["sha256"]) for r in j["files"]}
    if len(rows)!=12:raise ValueError("Expected 12 source and meta files")
    with zipfile.ZipFile(z) as f:
        if len(f.namelist())!=len(rows) or set(f.namelist())!=set(rows):raise ValueError("Unexpected ZIP contents")
        files={}
        for i in f.infolist():
            if i.file_size!=rows[i.filename][0] or i.file_size>1024*1024:raise ValueError("Wrong bounded size")
            b=f.read(i)
            if (len(b),sha(b))!=rows[i.filename]:raise ValueError("Source mismatch")
            files[i.filename]=b
    assets=native_assets(files,ROOT,7)
    return j,files,assets
def main():
    p=argparse.ArgumentParser()
    p.add_argument("mode",choices=["materialize","verify"])
    p.add_argument("--manifest",required=True);p.add_argument("--pin",required=True)
    p.add_argument("--project",required=True);p.add_argument("--archive")
    p.add_argument("--receipt",required=True)
    a=p.parse_args()
    j,files,assets=source(a.manifest,a.pin)
    q=ordinary(Path(a.project),WORK,directory=True)
    out=Path(a.receipt)
    ordinary(out.parent,PRIVATE,directory=True)
    if out.exists() or out.is_symlink():raise ValueError("Receipt already exists")
    if a.mode=="materialize":
        for name,b in files.items():
            f=q/name
            f.parent.mkdir(parents=True,exist_ok=True)
            with f.open("xb") as h:h.write(b)
        check_buyer(q,ROOT,files,assets)
        r={"status":"AUTHOR_SOURCE_IDENTITY_PASS"}
    else:
        z=ordinary(Path(a.archive),PRIVATE)
        raw=z.read_bytes()
        if len(raw)>1024*1024:raise ValueError("Archive unexpectedly large")
        check_native(raw,assets);check_buyer(q,ROOT,files,assets)
        r={"status":"EXACT_NATIVE_ARCHIVE_AND_BUYER_IDENTITY_PASS","native_archive_sha256":sha(raw)}
    r.update(source_manifest_sha256=a.pin,source_zip_sha256=j["source_sha256"],files=len(files),asset_guids=len(assets),commercial_distribution=False)
    with out.open("x") as f:json.dump(r,f,indent=2);f.write("\n")
if __name__=="__main__":main()
