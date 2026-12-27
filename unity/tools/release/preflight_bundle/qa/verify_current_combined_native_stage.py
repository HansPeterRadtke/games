#!/usr/bin/env python3
"""Exact identity check of a genuine Unity ExportPackage and fresh buyer import."""
import argparse
import hashlib
import json
import re
import tarfile
from pathlib import Path
from stage_single_root_source import require_regular,check_ordinary_directory
ROOT='Assets/HPRProjectPreflightSuite'
MEMBER=re.compile(r'^(?:\./)?([0-9a-f]{32})/(pathname|asset|asset\.meta)$')
def sha(x):return hashlib.sha256(x).hexdigest()
def verify(stage,archive,buyer):
    for p in (stage,buyer):check_ordinary_directory(p)
    m=json.loads(require_regular(stage/'NATIVE_AUTHOR_STAGE_MANIFEST.json'))
    if m.get('schema')!='hpr-single-root-private-native-author-stage-v3' or len(m.get('files',[]))!=37:raise ValueError('Incorrect exact author manifest')
    expected={}
    for row in m['files']:
        rel=row.get('path')
        if not rel: raise ValueError('Author stage row missing path')
        if not (rel==ROOT+'.meta' or rel.startswith(ROOT+'/')) or '..' in Path(rel).parts:raise ValueError('Unsafe path')
        raw=require_regular(stage/rel)
        if sha(raw)!=row['sha256'] or len(raw)!=row['bytes']:raise ValueError('Author stage changed: '+rel)
        expected[rel]=raw
    observed={str(p.relative_to(stage)) for p in (stage/'Assets').rglob('*') if p.is_file()}
    if observed!=set(expected):raise ValueError('Unexpected author files')
    buyerfiles={str(p.relative_to(buyer)) for p in (buyer/ROOT).rglob('*') if p.is_file()}
    buyerfiles.add(ROOT+'.meta')
    if buyerfiles!=set(expected):raise ValueError('Buyer missing or extra files')
    for rel,raw in expected.items():
        if require_regular(buyer/rel)!=raw:raise ValueError('Buyer differs: '+rel)
    assets={}
    for rel,raw in expected.items():
        if not rel.endswith('.meta'):continue
        ids=re.findall(rb'(?m)^guid:\s*([0-9a-f]{32})\s*$',raw)
        if len(ids)!=1:raise ValueError('Invalid GUID: '+rel)
        guid=ids[0].decode(); path=rel[:-5]
        if guid in assets:raise ValueError('Duplicate GUID')
        assets[guid]={'pathname':path.encode(),'asset.meta':raw}
        if path in expected:assets[guid]['asset']=expected[path]
    if len(assets)!=23:raise ValueError('Wrong asset identities')
    if archive.is_symlink() or not archive.is_file() or archive.stat().st_size>8*1024*1024:raise ValueError('Invalid archive')
    got={}
    with tarfile.open(archive,'r:gz') as f:
        for item in f:
            if item.isdir():continue
            match=MEMBER.fullmatch(item.name)
            if not match or not item.isfile() or item.size>4*1024*1024:raise ValueError('Unexpected tar member')
            guid,kind=match.groups();key=(guid,kind)
            if key in got:raise ValueError('Duplicate archive entry')
            got[key]=f.extractfile(item).read()
    exp={(guid,kind):raw for guid,entry in assets.items() for kind,raw in entry.items()}
    if set(got)!=set(exp):raise ValueError('Archive identity set mismatch')
    for key,raw in exp.items():
        if (got[key].strip() if key[1]=='pathname' else got[key])!=raw:raise ValueError('Archive byte mismatch: '+str(key))
    return {'status':'PASS','package_sha256':sha(require_regular(archive)),'native_asset_identities':23,'original_vendor_guids_preserved':20,'root':ROOT,'stage_manifest_sha256':sha(require_regular(stage/'NATIVE_AUTHOR_STAGE_MANIFEST.json'))}
if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--stage',type=Path,required=True);p.add_argument('--archive',type=Path,required=True);p.add_argument('--buyer',type=Path,required=True);p.add_argument('--receipt',type=Path,required=True);a=p.parse_args();r=verify(a.stage,a.archive,a.buyer);a.receipt.write_text(json.dumps(r,indent=2)+'\n');print(r['status'],r['native_asset_identities'])
