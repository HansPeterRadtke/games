"""Source and product boundary checks; NOT real Unity Editor or buyer acceptance."""
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parents[1]
PRODUCT = ROOT / 'unity/tools/release/uxml_reference_preflight'
VENDOR = PRODUCT / 'Assets/HPRUxmlReferencePreflight'
CORE = VENDOR / 'Editor/HprUxmlReferenceCore.cs'
WINDOW = VENDOR / 'Editor/HprUxmlReferenceWindow.cs'


def test_vendor_root_contains_only_original_buyer_assets_and_meta_identity():
    payload = sorted(p for p in (PRODUCT / 'Assets').rglob('*') if p.is_file())
    expect = {'HprUxmlReferenceCore.cs', 'HprUxmlReferenceWindow.cs',
              'README.md', 'LICENSE.md', 'ThirdPartyNotices.md'}
    assert {p.name for p in payload if not p.name.endswith('.meta')} == expect
    assert all('qa/' not in str(p) for p in payload)
    for p in payload:
        if not p.name.endswith('.meta'):
            assert Path(str(p)+'.meta').is_file(), p
    all_meta = list((PRODUCT/'Assets').rglob('*.meta')) + [PRODUCT/'Assets.meta']
    assert len(all_meta) == 8
    guids = []
    for p in all_meta:
        m = re.search(r'(?m)^guid: ([0-9a-f]{32})$',p.read_text())
        assert m, p
        guids.append(m.group(1))
    assert len(set(guids)) == len(guids)


def test_guid_identity_unique_against_every_other_original_release():
    current = set()
    for p in list((PRODUCT/'Assets').rglob('*.meta')) + [PRODUCT/'Assets.meta']:
        current.add(re.search(r'(?m)^guid: ([0-9a-f]{32})$',p.read_text()).group(1))
    other = set()
    for p in PRODUCT.parent.rglob('*.meta'):
        if PRODUCT in p.parents:
            continue
        m = re.search(r'(?m)^guid: ([0-9a-f]{32})$',p.read_text(errors='replace'))
        if m: other.add(m.group(1))
    assert not (current & other)


def test_readonly_uxml_core_guards_and_supported_reference_paths():
    s = CORE.read_text()
    for required in ('DtdProcessing.Prohibit','XmlResolver = null',
                     'MaximumUxmlBytes', 'MaximumDirectories', 'MaximumUxmlFiles',
                     'MaximumReferences', 'MaximumFindings', 'MaxCharactersInDocument',
                     'LinkedPath(', 'FileAttributes.ReparsePoint',
                     'MISSING_REFERENCE_PATH_REVIEW','REFERENCE_ESCAPES_ASSETS_REVIEW',
                     'PATH_DIFFERS_FROM_GUID_REVIEW', 'SCAN_CANCELLED',
                     'LEGACY_RESOURCES_REFERENCE_REVIEW', 'GUID_ONLY_REFERENCE_REVIEW',
                     'POSSIBLE_SELF_TEMPLATE_REFERENCE_REVIEW',
                     'project://database/','/Packages/','.uxml','.uss','.tss',
                     'INCOMPLETE','REVIEW_REQUIRED','CLEAR_WITH_LIMITS'):
        assert required in s, required
    for prohibited in ('File.WriteAllText(', 'File.WriteAllBytes(', 'Directory.Delete(',
                       'AssetDatabase.DeleteAsset(', 'SaveAsPrefabAsset(',
                       'SetPropertyModifications(', 'UnityWebRequest', 'HttpClient(',
                       'WebClient(', 'Process.Start('):
        assert prohibited not in s, prohibited


def test_gui_export_create_only_and_native_boundary_is_explicit():
    source = WINDOW.read_text()
    for required in ('Tools/HPR/UI Toolkit UXML Reference Preflight',
                     'FileMode.CreateNew','VerifyOrdinaryPath(',
                     'FileAttributes.ReparsePoint', 'Math.Min(MaxVisible',
                     'GroupBy(x => x.uxml', 'EditorUtility.ClearProgressBar()'):
        assert required in source, required
    for banned in ('FileMode.Create,','Directory.Delete(',
                   'AssetDatabase.SaveAssets(', 'AssetDatabase.DeleteAsset('):
        assert banned not in source
    doc = (PRODUCT/'README.md').read_text()
    vendor_doc = (VENDOR/'README.md').read_text()
    for required in ('NOT PUBLISHED','no new Unity Editor process','2026','UXML','USS'):
        assert required.lower() in doc.lower(), required
    for required in ('NOT NATIVE-ACCEPTED','NOT BUYER-READY','NOT PUBLISHED',
                     'does NOT parse all USS/TSS'):
        assert required.lower() in vendor_doc.lower(), required
    assert 'AI assistance' in (VENDOR/'ThirdPartyNotices.md').read_text()
    assert 'Private evaluation only' in (VENDOR/'LICENSE.md').read_text()


def test_reproducible_private_qa_and_source_compiles_only():
    script = (PRODUCT/'qa/run_installed_unity_compile.sh').read_text()
    project = (PRODUCT/'qa/CompileAgainstInstalledEditor.csproj').read_text()
    native = (PRODUCT/'qa/HprUxmlNativeQa.cs').read_text()
    for version in ('2022.3.22f1','6000.6.8f1'):
        assert version in script
    for assembly in ('UnityEditor.CoreModule','UnityEngine.CoreModule',
                     'UnityEngine.IMGUIModule','UnityEngine.JSONSerializeModule'):
        assert assembly in project
    assert 'HprUxmlNativeQa.cs' in project
    assert 'UNEXECUTED' in native
    assert 'File.WriteAllText' in native
    assert not (VENDOR/'Editor/HprUxmlNativeQa.cs').exists()
    assert 'NOT_NATIVE_UNITY_EDITOR_IMPORT_OR_BUYER_ACCEPTANCE' in (PRODUCT/'qa/ContractTests.cs').read_text()
    for name in ('ContractTests.csproj','CompileAgainstInstalledEditor.csproj'):
        p=PRODUCT/'qa'/name
        assert p.is_file()
        tracked = subprocess.run(['git','ls-files','--error-unmatch','--',str(p.relative_to(ROOT))],
                                 cwd=ROOT,capture_output=True,text=True)
        assert tracked.returncode == 0, tracked.stderr
