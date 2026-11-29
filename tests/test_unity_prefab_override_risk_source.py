"""Private source boundary checks; these are NOT native Unity acceptance."""
from pathlib import Path
import re

PRODUCT = Path(__file__).resolve().parents[1] / 'unity/tools/release/prefab_override_risk_gate'
VENDOR = PRODUCT / 'Assets/HPRPrefabOverrideRisk'
SOURCE = VENDOR / 'Editor/HprPrefabOverrideRiskGate.cs'


def test_buyer_root_only_and_unique_unity_guids():
    files = sorted(p for p in (PRODUCT / 'Assets').rglob('*') if p.is_file())
    assert len(files) == 10
    assert all('qa/' not in str(p) for p in files)
    assert all(f.with_suffix(f.suffix + '.meta').is_file() for f in files
               if not f.name.endswith('.meta'))
    meta = list((PRODUCT / 'Assets').rglob('*.meta'))
    guids = [re.search(r'(?m)^guid: ([0-9a-f]{32})$', p.read_text()).group(1) for p in meta]
    assert len(guids) == len(set(guids))
    assert len(meta) == 6


def test_vendor_source_guards_mutating_apis_and_reports_explicitly():
    code = SOURCE.read_text()
    for expected in ['LoadPrefabContents', 'UnloadPrefabContents',
                     'GetPropertyModifications', 'IsDefaultOverride',
                     'SerializedObject', 'FileMode.CreateNew',
                     'GetAddedComponents', 'GetRemovedComponents',
                     'GetAddedGameObjects', 'GetRemovedGameObjects',
                     'HasIndexedCollectionProperty', 'MaximumStructuralRecords',
                     'STRUCTURAL_OVERRIDE_REVIEW', 'INDEXED_COLLECTION_OVERRIDE_REVIEW',
                     'status = "INCOMPLETE"', '"REVIEW_REQUIRED"',
                     '"CLEAR_WITH_LIMITS"', 'MaximumPrefabs', 'MaximumTransforms', 'MaximumFindings']:
        assert expected in code, expected
    for banned in ['SaveAsPrefabAsset(', 'SetPropertyModifications(',
                   'RemoveUnusedOverrides(', 'RevertPrefabInstance(',
                   'ApplyPrefabInstance(', 'AssetDatabase.DeleteAsset(',
                   'AssetDatabase.MoveAsset(', 'FileMode.Create,']:
        assert banned not in code, banned


def test_rights_and_candidate_scope_are_not_misrepresented():
    assert 'Private evaluation only' in (VENDOR / 'LICENSE.md').read_text()
    assert 'No buyer distribution' in (VENDOR / 'LICENSE.md').read_text()
    assert 'AI assistance' in (VENDOR / 'ThirdPartyNotices.md').read_text()
    info = (PRODUCT / 'README.md').read_text()
    assert 'NOT NATIVE-ACCEPTED' in info
    assert 'NOT PUBLISHED' in info
    assert 'competition' not in info.lower() or 'Prefab Override Panel' in info


def test_vendor_docs_disclose_read_only_coverage_and_native_limitations():
    source = (VENDOR / 'README.md').read_text()
    for text in ('added and removed components', 'array or list positions',
                 'not errors', 'SOURCE-LEVEL TESTED', 'still pending'):
        assert text in source
    assert 'Asset Store' in source
    code = SOURCE.read_text()
    assert 'r.instancesWithStructuralOverrides++' in code
    assert 'if (addedComponents == null || removedComponents == null' in code
    assert 'if (structural == 0 && nonDefaultPropertyRecords == 0' in code
    assert 'FileMode.CreateNew' in code
    assert 'EditorUtility.ClearProgressBar()' in code


def test_vendor_guids_do_not_reuse_other_first_party_release_metadata():
    def guids(files):
        result = set()
        for f in files:
            found = re.search(r'(?m)^guid: ([0-9a-f]{32})$', f.read_text())
            if found:
                result.add(found.group(1))
        return result
    owner = guids((PRODUCT / 'Assets').rglob('*.meta'))
    other = guids(p for p in (PRODUCT.parent).rglob('*.meta') if PRODUCT not in p.parents)
    assert len(owner) == 6
    assert not (owner & other), 'An original Unity asset GUID must never collide with another release.'


def test_private_dual_unity_assembly_compile_contract_is_source_only():
    runner = (PRODUCT / 'qa/run_installed_unity_compile.sh').read_text()
    project = (PRODUCT / 'qa/CompileAgainstInstalledEditor.csproj').read_text()
    for version in ('2022.3.22f1', '6000.6.8f1'):
        assert version in runner
    for assembly in ('UnityEditor.CoreModule', 'UnityEngine.CoreModule',
                     'UnityEngine.IMGUIModule', 'UnityEngine.JSONSerializeModule',
                     'UnityEngine.PhysicsModule'):
        assert assembly in project
    assert 'NOT_A_NATIVE_UNITY_EDITOR_RUN_OR_BUYER_ACCEPTANCE' in runner
    assert 'dotnet build' in runner
    assert 'Unity -batchmode' not in runner


def test_private_future_native_fixture_covers_real_saved_prefab_variants():
    native = (PRODUCT / 'qa/HprPrefabOverrideRiskNativeQa.cs').read_text()
    sample = (PRODUCT / 'qa/HprOverrideQaBehaviour.cs').read_text()
    guide = (PRODUCT / 'qa/README.md').read_text()
    for term in ('StructuralPath', 'SaveAsPrefabAsset', 'RecordPrefabInstancePropertyModifications',
                 'report.addedComponents', 'report.removedComponents',
                 'report.addedGameObjects', 'report.removedGameObjects',
                 'report.indexedCollectionOverrides', 'ORIGINAL_PREFAB_BYTES_UNCHANGED'):
        assert term in native, term
    assert 'HprOverrideQaBehaviour : MonoBehaviour' in sample
    assert 'speedMultipliers' in sample
    assert 'to `Assets/' in guide and 'Assets/Editor/' in guide
    assert 'UNEXECUTED' in native
    assert not (VENDOR / 'Editor/HprPrefabOverrideRiskNativeQa.cs').exists()
    assert not (VENDOR / 'HprOverrideQaBehaviour.cs').exists()
