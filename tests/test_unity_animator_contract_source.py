"""Source and GUID invariants for the original standalone Animator contract tool."""
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
BASE = ROOT / 'unity/tools/release/animator_contract_audit'
SRC = BASE / 'Assets/HPRAnimatorContract/Editor/HprAnimatorContractAudit.cs'


def test_editor_only_read_only_no_automatic_fixes():
    s = SRC.read_text()
    for forbidden in ('AssetDatabase.DeleteAsset(', 'AssetDatabase.ImportPackage(',
                      'AssetDatabase.SaveAssets(', 'File.WriteAllText(', 'File.Delete(',
                      'Undo.DestroyObjectImmediate(', 'AnimatorController.CreateAnimatorControllerAtPath('):
        assert forbidden not in s
    assert '#if UNITY_EDITOR' in s
    assert 'MenuItem("Tools/HPR/Animator Contract Audit")' in s
    assert 'AssetDatabase.FindAssets(' in s


def test_reference_checks_present():
    s = SRC.read_text()
    for marker in ('MISSING_PARAMETER', 'PARAMETER_TYPE_MISMATCH', 'DUPLICATE_PARAMETER',
                   'EMPTY_PARAMETER', 'INCOMPLETE', 'ScanController', 'anyStateTransitions',
                   'entryTransitions', 'GetStateMachineTransitions',
                   'STATE_PARAMETER_TYPE_MISMATCH', 'ValidateStateValue'):
        assert marker in s


def test_condition_feasibility_proof_is_conservative_and_covered_by_native_cases():
    source = SRC.read_text()
    for term in ('CheckImpossibleTransitionConditions',
                 'UNSATISFIABLE_TRANSITION_CONDITIONS',
                 'AnimatorConditionMode.IfNot', 'AnimatorConditionMode.If',
                 'AnimatorConditionMode.Greater', 'AnimatorConditionMode.Less',
                 'AnimatorConditionMode.Equals', 'AnimatorConditionMode.NotEqual',
                 'type == AnimatorControllerParameterType.Bool',
                 'type == AnimatorControllerParameterType.Int',
                 'type == AnimatorControllerParameterType.Float',
                 'float.IsNaN(c.threshold)',
                 'matches.Length != 1',
                 'last - first < 32',
                 'scope + "/Transition "'):
        assert term in source
    native = (BASE/'qa/HprAnimatorContractNativeQa.cs').read_text()
    for term in ('MakeConditionLogicController',
                 'six_native_bool_float_int_contradictions=PASS',
                 'four_native_feasible_bool_float_int_trigger_controls=PASS',
                 'thirdHash == Hash(LogicBrokenPath)',
                 'fourthHash == Hash(LogicGoodPath)',
                 'contradicted.definiteFindings == 6',
                 'validLogic.definiteFindings == 0'):
        assert term in native
    docs = (BASE/'Assets/HPRAnimatorContract/README.md').read_text()
    assert 'UNSATISFIABLE_TRANSITION_CONDITIONS' in docs
    assert 'not a runtime animator simulator' in docs


def test_asset_guids_stable_unique():
    p = BASE / 'Assets/HPRAnimatorContract'
    paths = [p, p/'Editor', p/'README.md', p/'Editor/HprAnimatorContractAudit.cs']
    found = []
    for a in paths:
        meta = Path(str(a)+'.meta')
        assert meta.is_file(), meta
        m = re.search(r'(?m)^guid: ([0-9a-f]{32})$', meta.read_text())
        assert m
        found.append(m.group(1))
    assert len(set(found)) == len(paths)


def test_commercial_suite_animator_quick_start_uses_exact_one_root():
    docs=(BASE/"Assets/HPRAnimatorContract/README.md").read_text()
    assert "Import the HPR Project Preflight Suite" in docs
    assert "Assets/HPRProjectPreflightSuite/HPRAnimatorContract" in docs
    assert "Import the HPR Animator Contract Audit" not in docs
