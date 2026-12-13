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
    assert len(guids)==19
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
    assert 'same existing product identity, not a second paid product' in guide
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


def test_guided_practice_has_original_saved_references_and_no_intentional_broken_examples():
    ex=BUYER/'Examples'
    names={'Blue.mat','Green.mat','Orange.mat','Steel.mat','BlueController.prefab',
           'OrangeReceiver.prefab','GreenNested.prefab','ReadyController.controller',
           'PracticePulse.anim','AnimationGatePractice.unity','HprGatePracticeReceiver.cs',
           'PracticeColor.shader'}
    assert {p.name for p in ex.iterdir()}==names|{n+'.meta' for n in names}
    def guid(name):
        return re.search(r'(?m)^guid: ([0-9a-f]{32})$',(ex/(name+'.meta')).read_text()).group(1)
    scene=(ex/'AnimationGatePractice.unity').read_text()
    for name in ('BlueController','OrangeReceiver','GreenNested'):
        prefab=ex/(name+'.prefab')
        assert 'm_SourcePrefab: {fileID: 100100000, guid: '+guid(prefab.name) in scene
        text=prefab.read_text()
        assert guid('ReadyController.controller') in text
        assert guid('HprGatePracticeReceiver.cs') in text
        assert 'm_Name: Indicator' in text
    ctrl=(ex/'ReadyController.controller').read_text()
    assert ctrl.count('m_ConditionEvent: Ready')==2
    assert ctrl.count('m_ConditionMode: 1')==1 and ctrl.count('m_ConditionMode: 2')==1
    assert guid('PracticePulse.anim') in ctrl
    clip=(ex/'PracticePulse.anim').read_text()
    assert 'functionName: OnPracticePulse' in clip
    assert 'public void OnPracticePulse()' in (ex/'HprGatePracticeReceiver.cs').read_text()
    guide=(BUYER/'README.md').read_text()
    for token in ('deliberately **valid**','CLEAR_WITH_LIMITS','copied controller',
                  'NO_RECEIVER_METHOD','ANIMATOR_DISABLED_SAVED','ANIMATOR_INACTIVE_SAVED'):
        assert token in guide
    qa=(BASE/'qa/qualified_practice_r1/HprGatePracticeQa.cs').read_text()
    for token in ('only the three deliberate copies changed','originals stay valid',
                  'diagnostics preserve sample, copied assets and scene',
                  'fresh editor reopen read-only','HPR_GATE_PRACTICE_GUI_PASS'):
        assert token in qa

def test_single_root_assembly_reconstructs_pinned_native_payload(tmp_path):
    import importlib.util
    import hashlib
    import json
    import pytest
    qa = BASE / "qa/qualified_single_root"
    spec = importlib.util.spec_from_file_location("gate_assembly", qa / "assemble_bundle.py")
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    layout = json.loads((qa / "layout.json").read_text())
    output = tmp_path / "buyer"
    observed = mod.assemble(BASE.parent, output)
    assert observed == {x["path"]: x["sha256"] for x in layout["files"]}
    assert len(observed) == 51 and len([n for n in observed if n.endswith(".meta")]) == 29
    assert {p.name for p in (output / "Assets").iterdir()} == {
        "HPRAnimationReleaseGate", "HPRAnimationReleaseGate.meta"}
    for row in layout["files"]:
        assert hashlib.sha256((output / row["path"]).read_bytes()).hexdigest() == row["sha256"]
    with pytest.raises(FileExistsError):
        mod.assemble(BASE.parent, output)
    layout["files"][0]["source_sha256"] = "0"*64
    with pytest.raises(ValueError):
        mod.assemble(BASE.parent, tmp_path / "wrong", layout)
    assert not (tmp_path / "wrong").exists()

def test_original_schematic_shader_and_native_lifecycle_fixture():
    ex = BUYER / "Examples"
    shader = (ex / "PracticeColor.shader").read_text()
    assert '"RenderPipeline"="UniversalPipeline"' in shader
    assert '"LightMode"="SRPDefaultUnlit"' in shader
    assert "UnityObjectToClipPos" in shader and shader.count("SubShader") == 2
    guid = re.search(r"(?m)^guid: ([0-9a-f]{32})$", (ex / "PracticeColor.shader.meta").read_text()).group(1)
    for name in ("Blue", "Green", "Orange", "Steel"):
        assert "m_Shader: {fileID: 4800000, guid: " + guid in (ex / (name + ".mat")).read_text()
    qa = BASE / "qa/qualified_single_root"
    text = (qa / "HprGateUrpLifecycleQa.cs").read_text()
    for token in ("UniversalRenderPipelineAsset", "DisableDomainReload", "ReferenceEquals(originalDomain,Domain)",
                  "entered==2&&returned==2&&scanCount==5", "baseline.SequenceEqual(Hashes())",
                  "HPR_GATE_URP_FAST_PLAY_PASS"):
        assert token in text
    assert "AssetDatabase.MoveAsset(a,b)" in (qa / "HprGateSingleRootExportQa.cs").read_text()
    assert len((qa / "migration-guid-paths.tsv").read_text().splitlines()) == 28


def test_external_export_refuses_linked_or_missing_directory_ancestors():
    s=SRC.read_text()
    guard=s.split("private static void RequireOrdinaryDirectory",1)[1].split("public static void ExportFreshJson",1)[0]
    assert "current.Exists" in guard and "FileAttributes.ReparsePoint" in guard
    assert "current = current.Parent" in guard
    export=s.split("public static void ExportFreshJson",1)[1].split("private static string FormatEventFinding",1)[0]
    assert export.index("RequireOrdinaryDirectory(projectRoot)") < export.index("FileMode.CreateNew")
    assert export.index("RequireOrdinaryDirectory(Path.GetDirectoryName(target))") < export.index("FileMode.CreateNew")
    q=(BASE/"qa/qualified_single_root/AnimationExportPathQa.cs").read_text()
    for marker in ("HPR_ANIMATION_LINKED_EXPORT_DEFECT_REPRODUCED",
                   "linked ancestor refused","dangling target link refused",
                   "existing report preserved","all saved vendor files unchanged",
                   "HPR_ANIMATION_LINKED_EXPORT_FIXED_PASS"):
        assert marker in q
