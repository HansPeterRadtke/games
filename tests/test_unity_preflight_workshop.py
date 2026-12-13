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
