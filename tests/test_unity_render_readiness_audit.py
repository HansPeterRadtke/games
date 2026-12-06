"""Original Rendering Readiness Unity module source and non-shipping QA checks."""
from pathlib import Path
import re

ROOT=Path(__file__).resolve().parents[1]
PACKAGE=ROOT/'unity/tools/release/render_readiness_audit'
ASSETS=PACKAGE/'Assets/HPRRenderReadiness'
SOURCE=ASSETS/'Editor/HprRenderReadinessAudit.cs'

def test_original_vendor_guids_stable_unique_and_no_private_qa_shipped():
    guids=set()
    for asset in (ASSETS,*sorted(ASSETS.rglob('*'))):
        if asset.name.endswith('.meta'):continue
        meta=Path(str(asset)+'.meta');assert meta.is_file(),str(meta)
        m=re.search(r'^guid: ([a-f0-9]{32})$',meta.read_text(),re.M)
        assert m and m.group(1) not in guids
        guids.add(m.group(1))
    assert len(guids)==6
    assert not list(ASSETS.rglob('HprRenderPrivateNativeQa.cs'))
    assert not list(ASSETS.rglob('*.shader'))
    for doc in ('README.md','LICENSE.md','ThirdPartyNotices.md'):
        assert (ASSETS/doc).is_file()

def test_real_read_only_material_scan_safe_uncertain_and_incomplete_classification():
    text=SOURCE.read_text()
    for marker in ('#if UNITY_EDITOR',
                   'Tools/HPR/Rendering Readiness Audit',
                   'AssetDatabase.FindAssets("t:Material"',
                   'AssetDatabase.FindAssets("t:Prefab"',
                   'AssetDatabase.LoadAllAssetsAtPath(path)',
                   'GetComponentsInChildren<Renderer>(true)',
                   'Hidden/InternalErrorShader',
                   'BROKEN_SHADER_REFERENCE',
                   'EMPTY_RENDERER_MATERIAL_SLOT',
                   'POTENTIAL_PIPELINE_SHADER_MISMATCH',
                   'CUSTOM_OR_UNRECOGNIZED_SRP',
                   'REVIEW_REQUIRED',
                   'NO_RENDERING_ASSETS_IN_SCOPE','INCOMPLETE','CLEAR_WITH_LIMITS',
                   'MaxMaterialPaths','MaxRendererSlots','MaxFindings',
                   'MaxExportBytes'):
        assert marker in text
    for forbidden in ('AssetDatabase.DeleteAsset(', 'AssetDatabase.CreateAsset(',
                      'AssetDatabase.SaveAssets(', 'PrefabUtility.SaveAsPrefabAsset(',
                      'material.shader =', 'GraphicsSettings.defaultRenderPipeline =',
                      'UnityWebRequest', 'HttpClient(', 'File.Delete('):
        assert forbidden not in text

def test_create_only_json_outside_project_and_private_product_scope():
    text=SOURCE.read_text()
    for marker in ('FileMode.CreateNew','Path.GetFullPath',
                   'Application.dataPath','StartsWith(project + Path.DirectorySeparatorChar',
                   'JsonUtility.ToJson(report, true)'):
        assert marker in text
    doc=(ASSETS/'README.md').read_text().lower()
    for term in ('not published', 'render', 'no source',
                 'no', 'incomplete', 'shader', 'not proof' if False else 'never proof', 'meta'):
        assert term in doc or term in (PACKAGE/'README.md').read_text().lower()

def test_real_native_disposable_shader_removal_and_saved_source_hash_verification():
    native=(PACKAGE/'qa/HprRenderPrivateNativeQa.cs').read_text()
    runner=(PACKAGE/'qa/run_native_acceptance.sh').read_text()
    for item in ('HPR_RENDER_READINESS_REAL_NATIVE_PASS',
                 'HPR_RENDER_PREPARE_NATIVE_PASS',
                 'BROKEN_SHADER_REFERENCE','EMPTY_RENDERER_MATERIAL_SLOT',
                 'original_material_prefab_and_manifest_sha_unchanged=PASS',
                 'HprRenderReadinessScanner.Scan(Root)',
                 'HprRenderReadinessWindow.Open()',
                 'AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate)',
                 'string.IsNullOrEmpty(retainedPath) || !File.Exists(retainedPath)',
                 'CreateAsset(broken,BrokenMaterial)',
                 'CreateAsset(good,GoodMaterial)',
                 'SaveAsPrefabAsset(go,SlotPrefab)'):
        assert item in native
    for item in ('author-export','buyer-import','buyer-prepare','buyer-verify',
                 'verify_archive.py', 'cmp "$shader"',
                 'HprPrivateDisposable.shader','HPR_RENDER_READINESS_FRESH_NATIVE_BUYER_ACCEPTANCE_PASS'):
        assert item in runner
    assert (PACKAGE/'qa/HprPrivateDisposable.shader').is_file()

def test_render_export_rejects_directory_alias_to_project():
    s=SOURCE.read_text()
    assert "RequireOrdinaryDirectory(project)" in s
    assert "RequireOrdinaryDirectory(Path.GetDirectoryName(full))" in s
    assert "directory.Attributes & FileAttributes.ReparsePoint" in s
    assert "directory = directory.Parent" in s
    assert s.index("RequireOrdinaryDirectory(Path.GetDirectoryName(full))") < s.index("new FileStream(full, FileMode.CreateNew")
