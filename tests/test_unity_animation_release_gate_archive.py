"""Independent native-style 3-module .unitypackage strict payload/GUID tests."""
from pathlib import Path
from tempfile import TemporaryDirectory
import io
import json
import subprocess
import sys
import tarfile

ROOT=Path(__file__).resolve().parents[1]
VERIFY=ROOT/'unity/tools/release/animation_release_gate/qa/verify_archive.py'
NAMES=('HPRAnimatorContract','HPRAnimationEventAudit','HPRAnimationReleaseGate')


def fixture(base, *, prefix=False, mutate=False, extra=False):
    source=[]
    content=[]
    for idx,name in enumerate(NAMES,1):
        folder=base/name
        folder.mkdir()
        source.append(folder)
        for suffix,asset in [('',None),('/Editor',None),('/Editor/HprOriginal.cs',b'// actual original independent asset')]:
            path=folder if not suffix else folder.joinpath(suffix.lstrip('/'))
            if asset is None:
                path.mkdir(parents=True,exist_ok=True)
            else:
                path.parent.mkdir(parents=True,exist_ok=True)
                path.write_bytes(asset)
            guid=f'{idx*10 + (0 if suffix=="" else 1 if suffix=="/Editor" else 2):032x}'
            meta=f'fileFormatVersion: 2\nguid: {guid}\n'.encode()
            Path(str(path)+'.meta').write_bytes(meta)
            namepath='Assets/'+str(path.relative_to(folder.parent)).replace('\\','/')
            content.append((guid, {'pathname':namepath.encode(),'asset.meta':meta,**({'asset':asset} if asset is not None else {})}))
    tar=base/'bundle.unitypackage'
    with tarfile.open(tar,'w:gz') as out:
        if prefix:
            directory=tarfile.TarInfo('.');directory.type=tarfile.DIRTYPE;out.addfile(directory)
        for guid,parts in content:
            if prefix:
                directory=tarfile.TarInfo('./'+guid)
                directory.type=tarfile.DIRTYPE
                out.addfile(directory)
            for kind,payload in parts.items():
                key=('./' if prefix else '')+guid+'/'+kind
                member=tarfile.TarInfo(key)
                if mutate and kind=='asset' and guid.endswith('0c'):
                    payload=b'wrong payload and not equal to own source'
                member.size=len(payload)
                out.addfile(member,io.BytesIO(payload))
        if extra:
            key=('./' if prefix else '')+'f'*32+'/pathname'
            payload=b'Assets/UnrelatedVendor/secret.cs'
            member=tarfile.TarInfo(key);member.size=len(payload)
            out.addfile(member,io.BytesIO(payload))
    return source,tar


def invoke(root,tar):
    return subprocess.run([sys.executable,str(VERIFY),str(tar),*[str(x) for x in root]],
                          capture_output=True,text=True)


def test_real_unity6_style_three_module_guid_and_content_fixture():
    with TemporaryDirectory() as tmp:
        roots,archive=fixture(Path(tmp))
        run=invoke(roots,archive)
        assert run.returncode==0,run.stderr
        result=json.loads(run.stdout)
        assert result['status']=='PASS' and result['source_guid_count']==9


def test_unity2022_tar_dot_prefix_and_guid_directory_entries_accepted():
    with TemporaryDirectory() as tmp:
        roots,archive=fixture(Path(tmp),prefix=True)
        run=invoke(roots,archive)
        assert run.returncode==0,run.stderr
        assert json.loads(run.stdout)['source_guid_count']==9


def test_rejects_modified_vendor_asset_bytes():
    with TemporaryDirectory() as tmp:
        roots,archive=fixture(Path(tmp),mutate=True)
        run=invoke(roots,archive)
        assert run.returncode!=0
        assert 'AssertionError' in run.stderr


def test_rejects_additional_vendor_or_secret_files_in_package():
    with TemporaryDirectory() as tmp:
        roots,archive=fixture(Path(tmp),extra=True)
        run=invoke(roots,archive)
        assert run.returncode!=0
        assert 'AssertionError' in run.stderr


def test_rejects_unexpected_parent_traversal_even_with_dot_prefix():
    with TemporaryDirectory() as tmp:
        roots,archive=fixture(Path(tmp),prefix=True)
        unsafe=Path(tmp)/'traversal.unitypackage'
        with tarfile.open(archive,'r:gz') as old,tarfile.open(unsafe,'w:gz') as new:
            for m in old:
                new.addfile(m,old.extractfile(m) if m.isfile() else None)
            payload=b'Injected'
            m=tarfile.TarInfo('./../'+'e'*32+'/asset')
            m.size=len(payload)
            new.addfile(m,io.BytesIO(payload))
        run=invoke(roots,unsafe)
        assert run.returncode!=0
        assert 'AssertionError' in run.stderr
