"""Source, unchanged GUID and buyer-vendor root invariants, not native success claims."""
from pathlib import Path
import re

ROOT=Path(__file__).resolve().parents[1]
BASE=ROOT/'unity/tools/release/animation_release_gate'
BUYER=BASE/'Assets/HPRAnimationReleaseGate'
SRC=BUYER/'Editor/HprAnimationReleaseGate.cs'

def test_original_combined_product_has_stable_metadata_and_only_own_buyer_source():
    paths=[BUYER,*BUYER.rglob('*')]
    guids=set()
    for p in paths:
        if p.name.endswith('.meta'):continue
        meta=Path(str(p)+'.meta')
        assert meta.is_file(),str(meta)
        m=re.search(r'^guid: ([0-9a-f]{32})$',meta.read_text(),re.M)
        assert m and m.group(1) not in guids
        guids.add(m.group(1))
    assert len(guids)==6
    assert not any(p.name.startswith('HprPrivate') for p in paths)
    assert all((BUYER/name).is_file() for name in ('README.md','LICENSE.md','ThirdPartyNotices.md'))

def test_buyer_ui_runs_both_existing_first_party_scanners_and_no_editing():
    s=SRC.read_text()
    for marker in ('Tools/HPR/Animation Release Gate',
                   'HprAnimatorContractAudit.ScanProject()',
                   'HprEventReceiverScanner.Scan(eventPrefabFolder)',
                   'animatorScope = "All saved Animator Controllers under Assets/"',
                   'animator.definiteFindings > 0 || events.failures > 0',
                   'events.status == "INCOMPLETE"',
                   'return "ERRORS_FOUND"',
                   'return "REVIEW_REQUIRED"',
                   'return "CLEAR_WITH_LIMITS"',
                   'return "INCOMPLETE"',
                   'ExportFreshJson(',
                   'FileMode.CreateNew',
                   'Path.GetFullPath',
                   'report.animator.findings',
                   'report.events.findings'):
        assert marker in s
    for forbidden in ('AssetDatabase.DeleteAsset(', 'AssetDatabase.SaveAssets(',
                      'AssetDatabase.CreateAsset(', 'PrefabUtility.SaveAsPrefabAsset(',
                      'UnityWebRequest', 'HttpClient(', 'File.Delete('):
        assert forbidden not in s

def test_real_saved_fixture_acceptance_declared_but_not_shipped():
    qa=(BASE/'qa/HprAnimationReleaseGateNativeQa.cs').read_text()
    run=(BASE/'qa/run_native_acceptance.sh').read_text()
    export=(BASE/'qa/HprAnimationReleaseGateExport.cs').read_text()
    for name in ('HprEventAuditNativeQa.Run', 'HprAnimatorContractNativeQa.Run',
                 'HprAnimationReleaseGateNativeQa.Run', 'verify_archive.py',
                 'HprEventAuditFixtureReceiver.cs',
                 'HPR_ANIMATION_RELEASE_GATE_NATIVE_BUYER_ACCEPTANCE_PASS'):
        assert name in run
    for name in ('Assets/HPRAnimatorContract','Assets/HPRAnimationEventAudit','Assets/HPRAnimationReleaseGate'):
        assert name in export
    for name in ('UNSATISFIABLE_TRANSITION_CONDITIONS',
                 'HPR_ANIMATION_RELEASE_GATE_REAL_NATIVE_PASS',
                 'actual_animation_events=',
                 'HprAnimationReleaseGateWindow.ScanBoth(',
                 'incomplete_scope_takes_precedence_over_real_failures=PASS',
                 'all_original_source_assets_and_manifest_sha_unchanged=PASS'):
        assert name in qa
    assert not (BUYER/'Editor/HprAnimationReleaseGateNativeQa.cs').exists()

def test_real_combined_fast_playmode_qa_source_is_not_shipped():
    qa=(BASE/'qa/HprAnimationReleaseGateFastPlaymode.cs').read_text()
    for term in ('#if UNITY_EDITOR && UNITY_6000_6_OR_NEWER',
                 'EnterPlayModeOptions.DisableDomainReload',
                 'EditorApplication.EnterPlaymode()',
                 'EditorApplication.ExitPlaymode()',
                 'PlayModeStateChange.EnteredPlayMode',
                 'PlayModeStateChange.EnteredEditMode',
                 'HPR_ANIMATION_RELEASE_GATE_DOMAIN_RELOAD_DISABLED_PASS',
                 'original_28_saved_animation_assets_and_manifest_unchanged=PASS',
                 'FileMode.CreateNew'):
        assert term in qa
    assert not (BUYER/'Editor/HprAnimationReleaseGateFastPlaymode.cs').exists()
    runner=(BASE/'qa/run_fast_playmode.sh').read_text()
    assert 'HPR_ANIMATION_RELEASE_GATE_NATIVE_TRUE_FAST_PLAYMODE_PASS' in runner
    assert 'integration-native-receipt.txt' in runner

def test_buyer_discloses_scope_and_commercial_rights():
    s=(BUYER/'README.md').read_text().lower()
    for marker in ('read-only', 'animator', 'animation event', 'no automatic',
                   'incomplete', 'create', 'asset store', 'not published',
                   'nested prefab', 'provider'):
        assert marker in s


def test_saved_dispatch_revision_displays_exact_configuration_and_latent_receivers():
    s=SRC.read_text()
    assert 'FormatEventFinding(finding)' in s
    assert '"saved configuration" : finding.functionName' in s
    assert 'finding.animatorPath' in s and 'finding.explanation' in s
    guide=(BUYER/'README.md').read_text()
    assert 'dispatch revision 1' in guide
    assert 'Missing required receivers remain visible' in guide
    assert 'not a new product identity' in guide
    q=BASE/'qa/qualified_dispatch_r1/HprCombinedDispatchQa.cs'
    text=q.read_text()
    for term in ('HPR_COMBINED_OLD_DISPATCH_OMISSION_REPRODUCED',
                 'HPR_COMBINED_DISPATCH_R1_PASS', 'ANIMATOR_DISABLED_SAVED',
                 'ANIMATOR_INACTIVE_SAVED', 'both latent missing receivers retained',
                 'exact full animator scan', 'incomplete priority', 'create-only report',
                 'all saved nonvendor source preserved', 'actual scan read-only',
                 'HPR_COMBINED_DISPATCH_GUI_PASS'):
        assert term in text
    assert not (BUYER/'Editor/HprCombinedDispatchQa.cs').exists()
