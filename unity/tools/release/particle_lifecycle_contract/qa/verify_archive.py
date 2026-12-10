#!/usr/bin/env python3
"""Verify the exact original vendor tree against a classic native export; no extraction."""
from pathlib import Path
import argparse,tarfile,hashlib,re,json
ROOT=Path(__file__).resolve().parents[1]
ASSETS=ROOT/'Assets'
VENDOR=ASSETS/'HPRParticleLifecycleContract'
def verify(p, buyer=None):
    if not p.is_file() or p.is_symlink() or p.stat().st_size>4*1024*1024:raise ValueError('Missing or unsupported archive')
    expected={}
    for f in [VENDOR,*sorted(x for x in VENDOR.rglob('*') if x.suffix!='.meta')]:
        meta=Path(str(f)+'.meta');raw=meta.read_bytes()
        m=re.search(rb'(?m)^guid: ([0-9a-f]{32})$',raw)
        if not m:raise ValueError('missing source meta GUID')
        g=m.group(1).decode();path='Assets/'+f.relative_to(ASSETS).as_posix()
        if g in expected:raise ValueError('duplicate GUID')
        expected[g]={'pathname':path.encode(),'asset.meta':raw}
        if f.is_file():expected[g]['asset']=f.read_bytes()
        if buyer:
            target=Path(buyer)/path
            if target.is_symlink() or Path(str(target)+'.meta').is_symlink() or Path(str(target)+'.meta').read_bytes()!=raw:raise ValueError('buyer meta mismatch')
            if f.is_file() and target.read_bytes()!=expected[g]['asset']:raise ValueError('buyer source mismatch')
    found={}
    total=0
    with tarfile.open(p,'r:gz') as archive:
        for i in archive:
            name=i.name.removeprefix('./')
            if i.isdir() and (name=='.' or name.rstrip('/') in expected):continue
            if not i.isfile() or not re.fullmatch(r'[0-9a-f]{32}/(?:pathname|asset|asset.meta)',name):raise ValueError('unexpected member')
            g,k=name.split('/')
            if g not in expected or k not in expected[g] or name in found or i.size>2*1024*1024:raise ValueError('unknown, oversized or duplicate member')
            total+=i.size
            if total>8*1024*1024:raise ValueError('payload bound')
            raw=archive.extractfile(i).read()
            if k=='pathname':raw=raw.strip()
            if raw!=expected[g][k]:raise ValueError('exact source or metadata mismatch: '+expected[g]['pathname'].decode())
            found[name]=True
    if set(found)!={g+'/'+k for g,d in expected.items() for k in d}:raise ValueError('missing vendor members')
    return {'result':'PASS','vendor_paths':len(expected),'archive_bytes':p.stat().st_size,'sha256':hashlib.sha256(p.read_bytes()).hexdigest(),'buyer_source_and_meta':buyer is not None}
if __name__=='__main__':
    a=argparse.ArgumentParser();a.add_argument('archive',type=Path);a.add_argument('--buyer',type=Path);x=a.parse_args();print(json.dumps(verify(x.archive,x.buyer),indent=2))
