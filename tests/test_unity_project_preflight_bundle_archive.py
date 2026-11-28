"""Archive boundary regression: path normalization must not relax security.

Synthetic fixture is not a released package and is never sent to buyers.
"""
from pathlib import Path
import importlib.util
import io
import tarfile
from tempfile import TemporaryDirectory

BASE = Path(__file__).resolve().parents[1]
MOD = BASE/'unity/tools/release/preflight_bundle/qa/check_bundle_identity.py'
spec=importlib.util.spec_from_file_location('bundle_guard', MOD)
guard=importlib.util.module_from_spec(spec)
spec.loader.exec_module(guard)


def _fixture(tmp, prefix='./', invalid=False):
    tmp=Path(tmp)
    project=tmp/'project';project.mkdir()
    package=tmp/'vendor.unitypackage'
    with tarfile.open(package,'w:gz') as archive:
        for i, path in enumerate(sorted(guard.ALLOWED),1):
            guid=f'{i:032x}'
            file=project/path
            folder=path.endswith('/Editor') or path in {
                'Assets/HPRInputReadiness','Assets/HPRAnimatorContract','Assets/HPRRenderReadiness','Assets/HPRProjectPreflight'}
            if folder: file.mkdir(parents=True,exist_ok=True);payload=None
            else:
                file.parent.mkdir(parents=True,exist_ok=True)
                payload=('original vendor asset: '+path).encode();file.write_bytes(payload)
            meta=f'fileFormatVersion: 2\nguid: {guid}\n'.encode()
            Path(str(file)+'.meta').write_bytes(meta)
            for part, data in [('pathname',path.encode()),('asset.meta',meta),('asset',payload)]:
                if data is None:continue
                entry=tarfile.TarInfo(prefix+guid+'/'+part)
                entry.size=len(data)
                archive.addfile(entry,io.BytesIO(data))
        if invalid:
            guid='f'*32
            data=b'../../../../outside/hidden.txt'
            entry=tarfile.TarInfo(prefix+guid+'/pathname')
            entry.size=len(data)
            archive.addfile(entry,io.BytesIO(data))
    return package,project


def test_unity6_older_plain_guid_package_format():
    with TemporaryDirectory() as temp:
        package,project=_fixture(temp,prefix='')
        result=guard.verify(package,project)
        assert result['status']=='PASS',result
        assert result['paths_verified']==20 and result['source_scripts_verified']==4


def test_unity2022_dot_prefixed_package_format():
    with TemporaryDirectory() as temp:
        package,project=_fixture(temp)
        result=guard.verify(package,project)
        assert result['status']=='PASS',result


def test_reject_archive_member_outside_vendor_roots():
    with TemporaryDirectory() as temp:
        package,project=_fixture(temp,invalid=True)
        result=guard.verify(package,project)
        assert result['status']=='FAIL'
        assert any('Unexpected asset pathname' in x for x in result['issues'])


def test_reject_tampered_buyer_file():
    with TemporaryDirectory() as temp:
        package,project=_fixture(temp)
        file=project/'Assets/HPRProjectPreflight/README.md'
        file.write_text('tampered')
        result=guard.verify(package,project)
        assert result['status']=='FAIL'
        assert any('Asset bytes differ' in x for x in result['issues'])


def test_reject_tampered_private_bundle_licence():
    with TemporaryDirectory() as temp:
        package, project = _fixture(temp)
        licence = project/'Assets/HPRProjectPreflight/LICENSE.md'
        assert licence.is_file()
        licence.write_text('no rights metadata provided')
        result = guard.verify(package, project)
        assert result['status'] == 'FAIL'
        assert any('Asset bytes differ: Assets/HPRProjectPreflight/LICENSE.md' in x
                   for x in result['issues'])


def test_reject_missing_private_bundle_provenance_metadata():
    with TemporaryDirectory() as temp:
        package, project = _fixture(temp)
        meta = project/'Assets/HPRProjectPreflight/ThirdPartyNotices.md.meta'
        assert meta.is_file()
        meta.unlink()
        result = guard.verify(package, project)
        assert result['status'] == 'FAIL'
        assert any('Meta bytes differ: Assets/HPRProjectPreflight/ThirdPartyNotices.md' in x
                   for x in result['issues'])


def test_reject_tampered_guid_metadata():
    with TemporaryDirectory() as temp:
        package,project=_fixture(temp)
        file=project/'Assets/HPRAnimatorContract/README.md.meta'
        file.write_text('guid: 00000000000000000000000000000000\n')
        result=guard.verify(package,project)
        assert result['status']=='FAIL'
        assert any('Meta bytes differ' in x for x in result['issues'])


def _source_matched_four_module_package(folder, tamper=False):
    """Tiny private synthetic TAR, never used as an actual buyer package."""
    import re
    source = BASE/'unity/tools/release'
    paths = {
        'input_readiness_audit':'HPRInputReadiness',
        'animator_contract_audit':'HPRAnimatorContract',
        'render_readiness_audit':'HPRRenderReadiness',
        'preflight_bundle':'HPRProjectPreflight',
    }
    output = Path(folder)/('tampered.unitypackage' if tamper else 'exact.unitypackage')
    with tarfile.open(output, 'w:gz') as archive:
        for tool,root_name in paths.items():
            root = source/tool/'Assets'/root_name
            for file in (root,*sorted(root.rglob('*'))):
                if file.suffix == '.meta': continue
                meta = Path(str(file)+'.meta')
                match = re.search(rb'(?m)^guid: ([0-9a-f]{32})\s*$', meta.read_bytes())
                assert match is not None
                guid = match.group(1).decode()
                pathname = 'Assets/'+str(file.relative_to(root.parent)).replace('\\','/')
                parts = {'pathname':pathname.encode(), 'asset.meta':meta.read_bytes()}
                if file.is_file():
                    contents = file.read_bytes()
                    if tamper and file.name == 'HprRenderReadinessAudit.cs':
                        contents += b'\n// deliberately tampered private source fixture\n'
                    parts['asset'] = contents
                for field,data in parts.items():
                    item = tarfile.TarInfo(guid+'/'+field)
                    item.size=len(data)
                    archive.addfile(item,io.BytesIO(data))
    return output


def test_exact_four_module_current_source_payload_verifier(tmp_path):
    import json,subprocess,sys
    verifier=BASE/'unity/tools/release/preflight_bundle/qa/verify_exact_four_module_source.py'
    source=BASE/'unity/tools/release'
    archive=_source_matched_four_module_package(tmp_path)
    check=subprocess.run([sys.executable,str(verifier),str(archive),str(source)],
                         capture_output=True,text=True)
    assert check.returncode == 0,check.stderr
    result=json.loads(check.stdout)
    assert result['status'] == 'PASS'
    assert result['source_asset_guid_count'] == 20
    assert result['source_editor_scripts'] == 4


def test_four_module_source_verifier_rejects_in_place_tampered_vendor_script(tmp_path):
    import subprocess,sys
    verifier=BASE/'unity/tools/release/preflight_bundle/qa/verify_exact_four_module_source.py'
    archive=_source_matched_four_module_package(tmp_path,tamper=True)
    check=subprocess.run([sys.executable,str(verifier),str(archive),
                          str(BASE/'unity/tools/release')],capture_output=True,text=True)
    assert check.returncode != 0
    assert 'byte-identical' in check.stderr or 'AssertionError' in check.stderr
