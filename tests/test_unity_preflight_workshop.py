"""Private Workshop source constraints; native proof is a separate receipt."""
from pathlib import Path
import re
ROOT=Path(__file__).resolve().parents[1]
Q=ROOT/"unity/tools/release/preflight_workshop"
V=Q/"Assets/HPRPreflightWorkshop"

def test_complete_unique_vendor_identities():
    ids=[]
    for p in (V,*V.rglob("*")):
        if p.suffix==".meta":continue
        m=re.search(r"^guid: ([0-9a-f]{32})$",Path(str(p)+".meta").read_text(),re.M)
        assert m and not p.is_symlink()
        ids.append(m.group(1))
    assert len(ids)==len(set(ids))==7

def test_create_only_and_real_scanner_integration():
    s=(V/"Editor/HprWorkshop.cs").read_text()
    for token in ("NewPath(root)","FileAttributes.ReparsePoint","AssetDatabase.CreateFolder","AssetDatabase.SaveAssetIfDirty(controller)","AssetDatabase.SaveAssetIfDirty(material)","AnimatorConditionMode.IfNot","HprAnimatorContractAudit.ScanController","HprRenderReadinessScanner.Scan","UNSATISFIABLE_TRANSITION_CONDITIONS","BROKEN_SHADER_REFERENCE"):
        assert token in s
    for forbidden in ("AssetDatabase.SaveAssets(","AssetDatabase.DeleteAsset(","File.Delete(","Directory.Delete(","EditorSceneManager.","new GameObject(","PlayerSettings.","GraphicsSettings.defaultRenderPipeline","UnityWebRequest"):
        assert forbidden not in s
    assert "EditorApplication.isPlayingOrWillChangePlaymode" in s
    w=(V/"Editor/HprWorkshopWindow.cs").read_text()
    assert "EditorUtility.DisplayDialog" in w and "Create new examples" in w
    assert "[InitializeOnLoad]" not in w+s

def test_readme_and_license_scope():
    r=(V/"README.md").read_text()
    assert "disposable" in r and "intentionally trigger" in r and "No assets" in r
    assert "No public Asset Store publication" in (V/"LICENSE.md").read_text()
    assert "OpenAI ChatGPT" in (V/"ThirdPartyNotices.md").read_text()


def test_reviewed_navigation_rechecks_saved_identity_and_invalidates():
    s=(V/'Editor/HprWorkshop.cs').read_text()
    w=(V/'Editor/HprWorkshopWindow.cs').read_text()
    for token in ('SavedIdentity','HashSaved(path+".meta")','AssetDatabase.GUIDToAssetPath(guid)!=path','AssetDatabase.LoadAllAssetsAtPath(path)','SHA256.Create()','SelectReviewedExample','review.savedIdentity!=SavedIdentity','review.pipeline!=PipelineName()'):
        assert token in s
    assert 'SelectReviewedExample(' in w
    assert 'playModeStateChanged' in w
    assert 'projectChanged' in w
    qa=(Q/'qa/HprWorkshopIdentityQa.cs').read_text()
    for token in ('HPR_WORKSHOP_OLD_STALE_SELECTION_REPRODUCED','HPR_WORKSHOP_IDENTITY_NATIVE_PASS','HPR_WORKSHOP_IDENTITY_REOPEN_PASS','dirty controller subasset refused','same-GUID changed bytes'):
        assert token in qa


def test_optional_input_lesson_is_separate_explicit_create_only_and_real_audit():
    s=(V/'Editor/HprWorkshop.cs').read_text()
    w=(V/'Editor/HprWorkshopWindow.cs').read_text()
    for token in ('InputPrefix="Assets/HPRPreflightInputLesson_"',
                  '#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER',
                  'UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages()',
                  'r.inputHandling!="New only"', 'HprInputReadinessAudit.Analyze',
                  'FileMode.CreateNew','WriteNewInputSource(root,"Unguarded.cs"',
                  'WriteNewInputSource(root,"Guarded.cs"', 'private static bool NeverCalled()',
                  'LEGACY_API_IN_NEW_ONLY','InputIdentity(suffix,r.resolvedPackageVersion)',
                  'review.savedIdentity!=now.savedIdentity','Load<MonoScript>'):
        assert token in s, token
    create=s.split('public static string CreateInputLesson(string suffix)',1)[1].split('static string InputIdentity',1)[0]
    assert create.index('ResolvedInputPackage();CurrentInputAudit()') < create.index('CreateFolder(')
    assert 'NewPath(root)' in create and 'AssetDatabase.Refresh' in create
    assert '[SerializeField] string suffix="FirstInputLesson"' in w
    assert 'Create optional input teaching source?' in w and 'Create paired scripts","Cancel"' in w
    assert 'Other project findings are not hidden.' in w
    assert 'EditorApplication.projectChanged+=MarkHistorical' in w
    qa=(Q/'qa/WorkshopInputLessonQa.cs').read_text()
    for token in ('HPR_WORKSHOP_INPUT_LESSON_NATIVE_PASS','Legacy mode must refuse creation',
                  'unrelated global finding retained','compiled private method never invoked',
                  'same GUID changed bytes','stale source navigation refused',
                  'same exact lesson files and metadata after restore'):
        assert token in qa
    assert 'HPR_OLD_EDITOR_INPUT_LESSON_DEFECT_REPRODUCED' in (Q/'qa/OldInputLessonQa.cs').read_text()


def test_input_lesson_native_gui_witness_retains_confirmation_and_identity_boundaries():
    s=(Q/'qa/WorkshopInputLessonGuiQa.cs').read_text()
    for token in ('actual Cancel creates nothing','selected lesson name survived actual script compilation',
                  'actual GUI review result and unrelated finding','Actual unguarded source selection verified',
                  'Actual guarded source selection verified','HPR_WORKSHOP_INPUT_LESSON_GUI_PASS'):
        assert token in s


def test_reference_overlay_has_complete_original_native_assets():
    demo=Q/'reference_demo/overlay'
    examples=demo/'Examples'
    names={'Amber.mat','Closed.anim','Neutral.mat','Raised.anim','ReferenceGate.controller',
           'ReferenceGate.prefab','Slate.mat','Teal.mat','WorkshopReference.shader','WorkshopReference.unity'}
    assert {p.name for p in examples.iterdir()}=={n+e for n in names for e in ('','.meta')}
    all_metas=[demo/'Examples.meta',*examples.glob('*.meta')]
    guids={p.name:re.search(r'^guid: ([0-9a-f]{32})$',p.read_text(),re.M).group(1) for p in all_metas}
    assert len(guids)==len(set(guids.values()))==11
    base_guids={re.search(r'^guid: ([0-9a-f]{32})$',p.read_text(),re.M).group(1) for p in [Path(str(V)+'.meta'),*V.rglob('*.meta')]}
    assert not base_guids.intersection(guids.values())
    for p in examples.iterdir():
        if p.suffix not in ('.meta','.shader'):
            for g in re.findall(r'guid: ([0-9a-f]{32})',p.read_text()):
                assert g in guids.values() or g.startswith('0000000000000000'), (p.name,g)
    c=(examples/'ReferenceGate.controller').read_text()
    assert c.count('m_ConditionEvent: Ready')==2 and 'm_ConditionMode: 1' in c and 'm_ConditionMode: 2' in c
    assert 'm_DefaultBool: 0' in c
    for name,height in [('Closed','0.75'),('Raised','2.45')]:
        clip=(examples/(name+'.anim')).read_text()
        assert 'path: MovingPanel' in clip and 'attribute: m_LocalPosition.y' in clip and 'value: '+height in clip
        assert guids[name+'.anim.meta'] in c
    prefab=(examples/'ReferenceGate.prefab').read_text()
    assert 'm_Name: MovingPanel' in prefab and guids['ReferenceGate.controller.meta'] in prefab
    scene=(examples/'WorkshopReference.unity').read_text()
    assert guids['ReferenceGate.prefab.meta'] in scene and 'm_Name: ReferenceCamera' in scene
    assert scene.count('m_Text: ')==5 and 'PREFLIGHT WORKSHOP' in scene
    assert 'm_Script:' not in scene+prefab
    shader=(examples/'WorkshopReference.shader').read_text()
    assert '"RenderPipeline"="UniversalPipeline"' in shader and '"LightMode"="SRPDefaultUnlit"' in shader
    assert shader.count('SubShader')==2
    assert not list(demo.rglob('*.cs')) and not list(demo.rglob('package.json'))


def test_reference_overlay_assembly_preserves_previous_exact_source_and_guards():
    d=Q/'reference_demo'
    s=(d/'qa/stage_workshop_reference.py').read_text()
    assert 'efeffe73992dd6e3a932c40f19342027f52742c558e1b19e06e3e487bdcc08b1' in s
    assert 'len(files)==68' in s and 'len(guids)==40' in s
    assert 'WORKSHOP+"/README.md",WORKSHOP+"/ThirdPartyNotices.md"' in s
    assert 'n.endswith("LICENSE.md")' in s
    assert 'V.native_assets(files,ROOT,40)' in (d/'qa/verify_workshop_reference.py').read_text()
    qa=(d/'qa/WorkshopReferenceBuyerQa.cs').read_text()
    for token in ('actual original saved closed state restored','Gate().SetBool("Ready",true)',
                  'Gate().SetBool("Ready",false)','HPR_WORKSHOP_REFERENCE_NATIVE_PLAY_PASS',
                  'before.SequenceEqual(Hashes())','RenderPipeline.SubmitRenderRequest',
                  'EditorSettings.enterPlayModeOptions=oldOptions'):
        assert token in qa
    assert 'private candidate 0.1.3' in (d/'overlay/README.md').read_text()
    assert 'OpenAI ChatGPT' in (d/'overlay/ThirdPartyNotices.md').read_text()

def test_practice_check_is_not_just_absence_of_findings():
    s=(V/'Editor/HprWorkshop.cs').read_text()
    for token in ('PracticeInventory','PracticeController(good,false)','ClearAnimation(r.animationReference)',
                  'goodMaterial.shader!=expectedShader','waiting[0].transitions.Length!=1',
                  'transition.destinationState!=ready[0]','c.Count(x=>x.mode==AnimatorConditionMode.If)==1',
                  'badMaterial.shader==expectedShader','practiceCompleted=r.animationPractice=="PASS"&&r.materialPractice=="PASS"',
                  'r.practiceAvailable&&!PracticeInventory(r.root)'):
        assert token in s,token
    gui=(V/'Editor/HprWorkshopWindow.cs').read_text()
    assert 'remove the Ready=false condition and keep Ready=true' in gui
    assert 'Click Review saved examples again' in gui
    assert 'r.practiceAvailable' in gui and '!stale&&Stable' in gui
    assert 'if(!r.incomplete&&!stale&&Stable&&r.practiceCompleted)' in gui
    assert 'EditorGUILayout.HelpBox(r.practiceReason,MessageType.Info);' in gui
    qa=(Q/'qa/WorkshopPracticeQa.cs').read_text()
    for token in ('stale baseline selection refused','no-findings false-pass counterexample','deleted-transition',
                  'different-shader','altered-reference','extra-asset','dirty subasset refused',
                  'HPR_WORKSHOP_PRACTICE_REOPEN_PASS'):
        assert token in qa
    stage=(Q/'qa/stage_workshop_practice.py').read_text()
    assert '78390e416b02bf1aa7abb424b96bdcb10cbf02ef5e3915c304904d1931a10b18' in stage
    assert 'len(files)==68' in stage and 'len(guids)==40' in stage
    assert 'private candidate 0.1.4' in (V/'README.md').read_text()

def test_manual_practice_witness_observes_native_edits_not_repair_api():
    s=(Q/'qa/WorkshopManualPracticeQa.cs').read_text()
    for token in ('Selection.activeObject==expected','expected.conditions.Length==1',
                  'AnimatorConditionMode.If','actual GUI condition edit',
                  'only saved Problem controller changed','only Problem material changed',
                  'exact two saved edits','HPR_WORKSHOP_MANUAL_NATIVE_GUI_PASS',
                  'baseline.SequenceEqual(Hashes())','afterMaterial.SequenceEqual(Hashes())'):
        assert token in s,token
    for forbidden in ('SaveAssetIfDirty(', 'SaveAssets(', 'SetDirty(', 'RemoveCondition(',
                      'AssetDatabase.DeleteAsset('):
        assert forbidden not in s,forbidden
    assert not re.search(r'\.\s*(?:conditions|shader)\s*=(?!=)',s)

def test_practice_fastplay_witness_exercises_both_saved_states():
    s=(Q/'qa/WorkshopPracticeFastPlayQa.cs').read_text()
    for token in ('CompletedFixture=>cycle==6||cycle%2==1',
                  'EnterPlayModeOptions.DisableDomainReload|EnterPlayModeOptions.DisableSceneReload',
                  'r.practiceCompleted==CompletedFixture',
                  'r.animationPractice==(CompletedFixture?"PASS":"REPAIR_REQUIRED")',
                  'r.materialPractice==(CompletedFixture?"PASS":"REPAIR_REQUIRED")',
                  'report.brokenIdentity!=report.repairedIdentity',
                  'HprWorkshop.Review(WorkshopName).incomplete',
                  'Refuse("in Play")','Refuse("after return")',
                  'Selected()==WorkshopPath','baseline.SequenceEqual(Hashes())',
                  'EditorApplication.EnterPlaymode()','EditorApplication.ExitPlaymode()',
                  'HPR_COMBINED_WORKSHOP_FASTPLAY_PASS'):
        assert token in s,token
    for forbidden in ('SaveAssetIfDirty(', 'SaveAssets(', 'SetDirty(', 'RemoveCondition('):
        assert forbidden not in s,forbidden
