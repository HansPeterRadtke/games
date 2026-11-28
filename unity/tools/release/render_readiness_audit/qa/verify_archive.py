"""Strict first-party native Unity .unitypackage to source bytes/GUID verification."""
import hashlib,json,re,sys,tarfile
from pathlib import Path
archive=Path(sys.argv[1]); source=Path(sys.argv[2]); assert archive.is_file() and source.is_dir()
expected={}
for p in (source,*sorted(source.rglob('*'))):
    if p.name.endswith('.meta'):continue
    meta=Path(str(p)+'.meta'); assert meta.is_file(),f'Missing source metadata: {meta}'
    m=re.search(rb'(?m)^guid: ([a-f0-9]{32})\s*$',meta.read_bytes());assert m
    guid=m.group(1).decode();assert guid not in expected
    pathname='Assets/'+str(p.relative_to(source.parent)).replace('\\','/')
    assert pathname.startswith('Assets/HPRRenderReadiness') and '/qa/' not in pathname
    expected[guid]={'pathname':pathname.encode(),'asset.meta':meta.read_bytes()}
    if p.is_file():expected[guid]['asset']=p.read_bytes()
actual={}
with tarfile.open(archive,'r:*') as tar:
    for member in tar:
        name=member.name[2:] if member.name.startswith('./') else member.name
        if member.isdir():
            assert name in ('','.') or re.fullmatch('[0-9a-f]{32}',name) and name in expected
            continue
        assert member.isfile() and re.fullmatch('[a-f0-9]{32}/(asset|asset.meta|pathname)',name),member.name
        guid,kind=name.split('/');assert guid in expected and kind not in actual.setdefault(guid,{})
        assert member.size<4*1024*1024
        actual[guid][kind]=tar.extractfile(member).read()
assert actual==expected,(set(actual)^set(expected))
print(json.dumps({'status':'PASS','source_meta_GUIDs':len(expected),
'exact_customer_payload_bytes_match_source':True,'no_qa_or_other_products':True,
'archive_sha256':hashlib.sha256(archive.read_bytes()).hexdigest()},indent=2))
