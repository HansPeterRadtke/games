"""Private source and archive gates. Native author/buyer proof is separate."""
from pathlib import Path
import importlib.util
import io
import re
import tarfile
import pytest

ROOT=Path(__file__).resolve().parents[1]
PACKAGE=ROOT/'unity/tools/release/shader_variant_log_review'
VENDOR=PACKAGE/'Assets/HPRShaderVariantLogReview'
def verifier():
    spec=importlib.util.spec_from_file_location('shader_log_archive',PACKAGE/'qa/verify_archive.py')
    module=importlib.util.module_from_spec(spec);spec.loader.exec_module(module)
    return module

def fixture(p,tamper=False,extra=False):
    with tarfile.open(p,'w:gz') as a:
        for f in [VENDOR,*sorted(x for x in VENDOR.rglob('*') if x.suffix!='.meta')]:
            meta=Path(str(f)+'.meta').read_bytes()
            guid=re.search(rb'(?m)^guid: ([0-9a-f]{32})$',meta).group(1).decode()
            parts={'pathname':('Assets/'+f.relative_to(PACKAGE/'Assets').as_posix()).encode(),'asset.meta':meta}
            if f.is_file():parts['asset']=f.read_bytes()+(b'TAMPER' if tamper and f.name=='HprMissingVariantLog.cs' else b'')
            for n,b in parts.items():
                m=tarfile.TarInfo(guid+'/'+n);m.size=len(b);a.addfile(m,io.BytesIO(b))
        if extra:
            b=b'Assets/Injected.cs';m=tarfile.TarInfo('f'*32+'/pathname');m.size=len(b);a.addfile(m,io.BytesIO(b))

def test_exact_first_party_metadata_and_vendor_boundary():
    metas=[Path(str(VENDOR)+'.meta'),*VENDOR.rglob('*.meta')]
    guids=[re.search(r'(?m)^guid: ([a-f0-9]{32})$',p.read_text()).group(1) for p in metas]
    assert len(guids)==len(set(guids))==9
    assert {p.name for p in VENDOR.rglob('*.cs')}=={'HprMissingVariantLog.cs','HprMissingVariantWindow.cs'}
    assert not list(VENDOR.rglob('*.dll'))
    assert 'synthetic' in (VENDOR/'Samples/Current-example.txt').read_text()

def test_archive_rejects_source_tamper_and_unknown_members(tmp_path):
    verify=verifier().verify
    a=tmp_path/'good.unitypackage';fixture(a)
    assert verify(a)['vendor_paths']==9
    b=tmp_path/'changed.unitypackage';fixture(b,tamper=True)
    with pytest.raises(ValueError,match='exact source'):verify(b)
    c=tmp_path/'extra.unitypackage';fixture(c,extra=True)
    with pytest.raises(ValueError,match='unknown'):verify(c)

def test_source_and_user_contracts_are_read_only():
    core=(VENDOR/'Editor/HprMissingVariantLog.cs').read_text()
    window=(VENDOR/'Editor/HprMissingVariantWindow.cs').read_text()
    for x in ('MaxBytes','MaxLines','MaxLineLength','MaxSignatures','INCOMPLETE','NOT_OBSERVED_AGAIN','FileMode.CreateNew','OrdinaryDirectoryChain','sha256','identical bytes'):
        assert x in core
    for x in ('AssetDatabase.ImportPackage','AssetDatabase.DeleteAsset','PlayerSettings.strictShaderVariantMatching =','BuildPipeline.BuildPlayer','UnityWebRequest','File.Delete(','FileMode.Create,'):
        assert x not in core+window
    assert 'no proof' not in window or 'not proof' in window
    assert 'not proof of shader completeness or a fix' in window
    assert 'synthetic diagnostic messages' in window
    assert 'not a verified asset GUID' in (VENDOR/'README.md').read_text()

def test_native_fixture_stays_outside_vendor_package():
    runner=(PACKAGE/'qa/run_native_acceptance.sh').read_text()
    assert runner.index('author-export')<runner.index('buyer-import')<runner.index('buyer-qa')
    assert 'verified-buyer.json' in runner and 'actual-negative-before.sha256' in runner
    assert 'test ! -e "$base"' in runner

def test_gui_keeps_example_warning_and_distinguishing_stage_visible():
    window=(VENDOR/'Editor/HprMissingVariantWindow.cs').read_text()
    assert 'TeachingExampleSelected()' in window
    assert 'Teaching example: synthetic diagnostic messages, not an actual Player run.' in window
    assert window.index('if (TeachingExampleSelected())') > window.index('EditorGUI.EndDisabledGroup();\n            if (current == null)')
    row=window.split('void DrawRow(',1)[1]
    assert row.index('" | Stage: " + x.stage') < row.index('if (showDetails)')
    assert 'Show source line numbers' in window
