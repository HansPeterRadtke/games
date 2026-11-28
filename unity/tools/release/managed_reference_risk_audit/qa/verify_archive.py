"""Private exact Unity .unitypackage member/payload/GUID check (no extraction)."""
import hashlib
import json
from pathlib import Path
import re
import sys
import tarfile

archive=Path(sys.argv[1]); assets=Path(sys.argv[2])
root=assets/'HPRManagedReferenceRisk'
assert archive.is_file() and root.is_dir()
known={}
for f in (root,*root.rglob('*')):
    if f.name.endswith('.meta'):continue
    meta=Path(str(f)+'.meta')
    assert meta.is_file(),f'Missing GUID metadata: {f}'
    match=re.search(rb'(?m)^guid: ([0-9a-f]{32})\s*$',meta.read_bytes())
    assert match, f'Missing stable GUID: {meta}'
    guid=match.group(1).decode()
    assert guid not in known, f'Duplicate GUID: {guid}'
    pathname='Assets/'+str(f.relative_to(assets)).replace('\\','/')
    assert len(pathname)<150,'Path too long for Asset Store'
    known[guid]={'pathname':pathname.encode(),'asset.meta':meta.read_bytes()}
    if f.is_file():known[guid]['asset']=f.read_bytes()
record={}
with tarfile.open(archive,'r:*') as tf:
    for item in tf:
        n=item.name[2:] if item.name.startswith('./') else item.name
        if item.isdir():
            assert n in ('','.') or re.fullmatch(r'[a-f0-9]{32}',n) and n in known
            continue
        assert item.isfile() and re.fullmatch(r'[a-f0-9]{32}/(asset|asset.meta|pathname)',n),f'Unapproved archive member {item.name}'
        guid,kind=n.split('/')
        assert guid in known,f'Undeclared member GUID {guid}'
        assert kind not in record.setdefault(guid,{}),f'Duplicate member {n}'
        record[guid][kind]=tf.extractfile(item).read()
assert known==record,f'Unity archive contents not identical to the canonical buyer source: {set(known)^set(record)}'
assert not any('qa/' in val['pathname'].decode() or 'HprPrivateRisk' in val['pathname'].decode() for val in record.values())
print(json.dumps({'status':'PASS','guids':len(known),'archive_sha256':hashlib.sha256(archive.read_bytes()).hexdigest(),
                  'exact_source_payload_match':True,'root':'Assets/HPRManagedReferenceRisk'},indent=2))
