"""Strict private three-product Unity .unitypackage payload/meta/GUID acceptance."""
from pathlib import Path
import hashlib
import json
import re
import sys
import tarfile

archive=Path(sys.argv[1]); source_roots=[Path(p) for p in sys.argv[2:]]
assert archive.is_file() and len(source_roots)==3
source={}
for product in source_roots:
    assert product.is_dir() and product.name in {'HPRAnimatorContract','HPRAnimationEventAudit','HPRAnimationReleaseGate'}
    for item in (product,*product.rglob('*')):
        if item.name.endswith('.meta'):continue
        meta=Path(str(item)+'.meta')
        assert meta.is_file(),f'Missing Unity meta GUID: {meta}'
        match=re.search(rb'(?m)^guid: ([0-9a-f]{32})\s*$',meta.read_bytes())
        assert match,f'Invalid source GUID: {meta}'
        guid=match.group(1).decode()
        assert guid not in source,f'Duplicate first-party vendor GUID: {guid}'
        rel='Assets/'+str(item.relative_to(product.parent)).replace('\\','/')
        assert rel.startswith('Assets/HPR') and '/qa/' not in rel and len(rel)<250
        record={'pathname':rel.encode(),'asset.meta':meta.read_bytes()}
        if item.is_file():record['asset']=item.read_bytes()
        source[guid]=record
result={}
with tarfile.open(archive,'r:*') as data:
    for m in data:
        name=m.name[2:] if m.name.startswith('./') else m.name
        if m.isdir():
            assert name in ('','.') or re.fullmatch(r'[a-f0-9]{32}',name) and name in source
            continue
        assert m.isfile() and re.fullmatch(r'([a-f0-9]{32})/(pathname|asset|asset.meta)',name),m.name
        guid,kind=name.split('/')
        assert guid in source
        assert kind not in result.setdefault(guid,{})
        assert m.size <= 4*1024*1024
        result[guid][kind]=data.extractfile(m).read()
assert result==source,('Mismatch',set(source)^set(result))
assert sum(1 for x in source.values() if 'Editor/' in x['pathname'].decode() and x['pathname'].endswith(b'.cs')) == 3
print(json.dumps({'status':'PASS','source_guid_count':len(source),
    'exact_three_buyer_vendor_asset_roots':True,'original_guid_and_payload_bytes_identical_to_source':True,
    'sha256':hashlib.sha256(archive.read_bytes()).hexdigest()},indent=2))
