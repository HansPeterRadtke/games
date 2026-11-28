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
                     'status = "INCOMPLETE"', '"REVIEW_REQUIRED"',
                     '"CLEAR_WITH_LIMITS"', 'MaximumPrefabs', 'MaximumFindings']:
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
