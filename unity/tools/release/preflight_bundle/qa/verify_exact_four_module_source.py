"""Read-only fixed-scope native Unity package/source GUID and payload equality.

Unlike import verification, source verification also protects canonical publisher
files from an older archive with different bytes. No extraction or mutation.
"""
import hashlib
import json
from pathlib import Path
import re
import sys
import tarfile

archive=Path(sys.argv[1])
release=Path(sys.argv[2])
roots={
    'input_readiness_audit':'HPRInputReadiness',
    'animator_contract_audit':'HPRAnimatorContract',
    'render_readiness_audit':'HPRRenderReadiness',
    'preflight_bundle':'HPRProjectPreflight',
}
expected={}
for tool,name in roots.items():
    product=release/tool/'Assets'/name
    assert product.is_dir(),f'Missing original first-party source: {product}'
    for item in (product,*sorted(product.rglob('*'))):
        if item.name.endswith('.meta'):continue
        meta=Path(str(item)+'.meta')
        assert meta.is_file(),f'Missing source Unity GUID metadata {meta}'
        match=re.search(rb'(?m)^guid: ([0-9a-f]{32})\s*$',meta.read_bytes())
        assert match,meta
        guid=match.group(1).decode()
        assert guid not in expected,('Duplicate GUID',guid,item)
        pathname='Assets/'+str(item.relative_to(product.parent)).replace('\\','/')
        assert pathname.startswith('Assets/'+name) and '/qa/' not in pathname
        rec={'pathname':pathname.encode(),'asset.meta':meta.read_bytes()}
        if item.is_file():
            assert item.stat().st_size<4*1024*1024
            rec['asset']=item.read_bytes()
        expected[guid]=rec
assert len(expected)==18,(len(expected),'Expected precisely eighteen original first-party buyer asset paths')
actual={}
with tarfile.open(archive,'r:*') as opened:
    for item in opened:
        member=item.name[2:] if item.name.startswith('./') else item.name
        if item.isdir():
            assert member in ('','.') or re.fullmatch(r'[0-9a-f]{32}',member) and member in expected,item.name
            continue
        assert item.isfile() and re.fullmatch(r'[0-9a-f]{32}/(pathname|asset|asset.meta)',member),item.name
        guid,kind=member.split('/')
        assert guid in expected,(guid,item.name)
        assert kind not in actual.setdefault(guid,{}),('duplicate archive member',member)
        assert item.size<4*1024*1024
        actual[guid][kind]=opened.extractfile(item).read()
assert actual==expected,('Buyer archive not byte-identical to current four first-party module sources',set(expected)^set(actual))
source_scripts=sum(1 for x in expected.values() if x['pathname'].endswith(b'.cs'))
assert source_scripts==4,source_scripts
print(json.dumps({'status':'PASS','exact_first_party_vendor_roots':list(roots.values()),
                   'source_asset_guid_count':len(expected),'source_editor_scripts':source_scripts,
                   'exact_source_meta_and_asset_payload_match':True,
                   'QA_scripts_and_disposable_native_fixtures_not_bundled':True,
                   'archive_sha256':hashlib.sha256(archive.read_bytes()).hexdigest()},indent=2))
