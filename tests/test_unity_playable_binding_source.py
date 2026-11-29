"""Original HPR Playable Director Binding Audit: source and package-only guards.

These checks are deliberately not evidence of a native Unity Editor import.
"""
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
PRODUCT = ROOT / 'unity/tools/release/playable_director_binding_audit'
VENDOR = PRODUCT / 'Assets/HPRPlayableBindingAudit'
SOURCE = VENDOR / 'Editor/HprPlayableBindingAudit.cs'


def metadata_guids(folder):
    keys = []
    for f in folder.rglob('*.meta'):
        m = re.search(r'(?m)^guid: ([0-9a-f]{32})$', f.read_text())
        assert m, f
        keys.append(m.group(1))
    return keys


def test_private_vendor_only_with_exact_meta_identity():
    files = sorted(p for p in (PRODUCT/'Assets').rglob('*') if p.is_file())
    assert len(files) == 10  # four source/docs files + six GUID metadata files
    assert all('qa/' not in str(p) for p in files)
    assert sorted(p.name for p in files if not p.name.endswith('.meta')) == [
        'HprPlayableBindingAudit.cs', 'LICENSE.md', 'README.md',
        'ThirdPartyNotices.md']
    for p in files:
        if not p.name.endswith('.meta'):
            assert Path(str(p)+'.meta').is_file(), p
    keys = metadata_guids(PRODUCT/'Assets')
    assert len(keys) == 6 and len(set(keys)) == 6


def test_original_meta_guids_do_not_collide_with_other_first_party_release():
    owned = set(metadata_guids(PRODUCT/'Assets'))
    elsewhere = set()
    for p in PRODUCT.parent.rglob('*.meta'):
        if PRODUCT in p.parents:
            continue
        m = re.search(r'(?m)^guid: ([0-9a-f]{32})$', p.read_text(errors='replace'))
        if m:
            elsewhere.add(m.group(1))
    assert not (owned & elsewhere)


def test_buyer_editor_script_read_only_and_conservative():
    code = SOURCE.read_text()
    for expected in (
        'GetGenericBinding(', 'PlayableDirector', 'playable.outputs',
        'LoadPrefabContents(', 'UnloadPrefabContents(', 'DisplayCancelableProgressBar(',
        'ClearProgressBar()', 'FileMode.CreateNew', 'MaximumPrefabs',
        'MaximumDirectors', 'MaximumOutputs', 'MaximumFindings',
        'MISSING_TRACK_BINDING_REVIEW', 'BINDING_TYPE_REVIEW',
        'UNINSPECTABLE_OUTPUT_KEY', 'REUSED_OUTPUT_BINDING_KEY_REVIEW',
        'INCOMPLETE', 'REVIEW_REQUIRED',
        'CLEAR_WITH_LIMITS', 'Math.Min(MaxVisible', 'GroupBy(x => x.prefab',
    ):
        assert expected in code, expected
    for disallowed in (
        'SetGenericBinding(', 'ClearGenericBinding(', 'AssetDatabase.SaveAssets(',
        'AssetDatabase.DeleteAsset(', 'SaveAsPrefabAsset(', 'PrefabUtility.Apply',
        'PrefabUtility.Revert', '.Play(', '.Evaluate(', '.RebuildGraph(',
        'FileMode.Create,',
    ):
        assert disallowed not in code, disallowed


def test_private_rights_scope_and_buyer_expectations():
    assert 'Private evaluation only' in (VENDOR/'LICENSE.md').read_text()
    assert 'no redistribution' in (VENDOR/'LICENSE.md').read_text()
    assert 'AI assistance' in (VENDOR/'ThirdPartyNotices.md').read_text()
    doc = (PRODUCT/'README.md').read_text()
    for term in ('NEW private Editor candidate', 'NOT PUBLISHED',
                 'NO NATIVE EDITOR IMPORT', 'Addressables',
                 'Enhanced Timeline', 'conversion', 'NOT buyer-ready'.lower()):
        assert term.lower() in doc.lower()


def test_reproducible_source_only_qa_tracks_real_installed_api_versions():
    runner = (PRODUCT/'qa/run_installed_unity_compile.sh').read_text()
    csproj = (PRODUCT/'qa/CompileAgainstInstalledEditor.csproj').read_text()
    for ver in ('2022.3.22f1', '6000.6.8f1'):
        assert ver in runner
    for module in ('UnityEditor.CoreModule', 'UnityEngine.CoreModule',
                   'UnityEngine.DirectorModule', 'UnityEngine.IMGUIModule',
                   'UnityEngine.JSONSerializeModule'):
        assert module in csproj
    assert 'REAL_SOURCE_CSHARP_BOTH_UNITY_API_ASSEMBLIES_COMPILE_PASS_NOT_EDITOR_INSTALL' in runner
    assert 'dotnet build' in runner
    assert 'Editor/Unity -batchmode' not in runner
    assert (PRODUCT/'qa/ContractTests.csproj').is_file()


def test_original_private_native_author_qa_fixture_is_not_packaged():
    native = (PRODUCT/'qa/HprPlayableBindingNativeQa.cs').read_text()
    support = (PRODUCT/'qa/HprBindingQaAsset.cs').read_text()
    for required in ('SaveAsPrefabAsset(', 'SetGenericBinding(', 'CreateAsset(',
                     'MISSING_TRACK_BINDING_REVIEW', 'PREFAB_AND_PLAYABLE_ASSET',
                     'BindingScanner.Scan("Assets")', 'Hash(GoodPath)',
                     'Hash(BrokenPath)', 'NOT executed'):
        if required == 'NOT executed':
            assert 'not been executed' in (PRODUCT/'qa/README.md').read_text().lower()
        else:
            assert required in native, required
    assert 'ScriptPlayableBinding.Create' in support
    assert not (VENDOR/'Editor/HprPlayableBindingNativeQa.cs').exists()
    assert not (VENDOR/'HprBindingQaAsset.cs').exists()
    assert (PRODUCT/'qa/CompileAgainstInstalledEditor.csproj').is_file()
    assert (PRODUCT/'qa/ContractTests.csproj').is_file()


def test_real_installed_unity_compile_includes_original_native_qa_source():
    runner = (PRODUCT/'qa/run_installed_unity_compile.sh').read_text()
    csproj = (PRODUCT/'qa/CompileAgainstInstalledEditor.csproj').read_text()
    for required in ('CandidateNativeQA', 'CandidateNativeAsset'):
        assert required in runner and required in csproj
