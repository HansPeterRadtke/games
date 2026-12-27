"""Source/UI/asset identity contract for the separate original HPR bundle."""
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
BUNDLE = ROOT/'unity/tools/release/preflight_bundle'
SRC = BUNDLE/'Assets/HPRProjectPreflight/Editor/HprProjectPreflightWindow.cs'


def test_read_only_and_create_new_manual_export():
    text=SRC.read_text()
    for forbidden in ('AssetDatabase.SaveAssets(', 'AssetDatabase.DeleteAsset(',
                      'AssetDatabase.ImportPackage(', 'File.WriteAllText(',
                      'File.Delete(', 'PlayerSettings.activeInputHandler ='):
        assert forbidden not in text
    assert 'FileMode.CreateNew' in text
    assert 'EditorUtility.SaveFilePanel' in text
    assert 'Tools/HPR/Project Preflight Bundle' in text
    assert 'HprInputReadinessAudit.Analyze(project)' in text
    assert 'HprAnimatorContractAudit.ScanProject()' in text
    assert 'HprRenderReadinessScanner.Scan(renderingFolder)' in text
    assert 'report.rendering' in text
    assert 'rendering.status == "INCOMPLETE"' in text
    assert 'rendering.definiteFailures > 0' in text


def test_incomplete_or_uncertain_combined_report_never_looks_clean():
    text=SRC.read_text()
    for marker in ('input.result == "INCOMPLETE"', 'animator.status == "INCOMPLETE"',
                   'input.findingsTruncated', 'input.scriptScanTruncated',
                   'animator.incomplete', 'return "REVIEW_REQUIRED"', 'return "ISSUES_FOUND"'):
        assert marker in text


def test_product_meta_guid_unique_and_stable():
    base=BUNDLE/'Assets/HPRProjectPreflight'
    paths=[base,base/'Editor',base/'README.md',base/'LICENSE.md',base/'ThirdPartyNotices.md',base/'Editor/HprProjectPreflightWindow.cs']
    guids=[]
    for path in paths:
        meta=Path(str(path)+'.meta')
        assert meta.is_file(),meta
        m=re.search(r'(?m)^guid: ([0-9a-f]{32})$',meta.read_text())
        assert m is not None
        guids.append(m.group(1))
    assert len(set(guids))==6


def test_bundle_wide_private_rights_and_truthful_ai_provenance():
    bundle=BUNDLE/'Assets/HPRProjectPreflight'
    readme=(bundle/'README.md').read_text()
    license=(bundle/'LICENSE.md').read_text()
    notices=(bundle/'ThirdPartyNotices.md').read_text()
    assert "each audit's scope and safety limits" in readme
    for name in ('HPRInputReadiness','HPRAnimatorContract','HPRRenderReadiness','HPRProjectPreflight'):
        assert name in license and name in notices
    assert 'Extension license type' in license
    assert 'seat' in license.lower()
    assert 'Commercial Editor extension' in readme
    assert 'Assets/HPRProjectPreflightSuite' in readme
    assert 'private evaluation' not in readme.lower()
    assert 'commercial candidate' not in readme.lower()
    assert 'OpenAI Codex' in notices
    assert 'No outside paid shader' in notices


def test_exact_fixed_scope_exporter():
    text=(BUNDLE/'qa/HprProjectPreflightExporter.cs').read_text()
    for name in ('Assets/HPRInputReadiness','Assets/HPRAnimatorContract','Assets/HPRRenderReadiness','Assets/HPRProjectPreflight'):
        assert name in text
    assert 'ExportPackageOptions.Recurse' in text
    assert 'HPR_PREFLIGHT_BUNDLE_OUT' in text


def test_native_rendering_and_real_gui_proofs_are_private_not_buyer_assets():
    qa = BUNDLE/'qa'
    native = (qa/'HprProjectPreflightNativeQa.cs').read_text()
    preview = (qa/'HprProjectPreflightRenderingPreview.cs').read_text()
    capture = (qa/'capture_rendering_native_preview.sh').read_text()
    runner = (qa/'run_native_render_integration.sh').read_text()
    assert native.startswith('#if UNITY_EDITOR')
    for marker in ('BROKEN_SHADER_REFERENCE', 'EMPTY_RENDERER_MATERIAL_SLOT',
                   'material_scope_does_not_narrow_input_animator=PASS',
                   'invalid_material_scope_fails_closed=PASS',
                   'combined_json_create_only_outside_project=PASS'):
        assert marker in native
    for marker in ('HPR_PROJECT_PREFLIGHT_RENDER_MOUSE_RESCAN_PASS',
                   'HprProjectPreflightWindow.ScanBoth()',
                   'System.Object.ReferenceEquals(readback, before)'):
        assert marker in preview
    assert (qa/'HprPrivateRuntimeInputProbe.cs').is_file()
    assert 'HprPrivateRuntimeInputProbe.cs' in runner
    assert 'trap cleanup EXIT' in capture
    assert 'actual-project-preflight-render-after-click.png' in capture
    for marker in ('buyer-render-prepare', 'buyer-render-verify',
                   'buyer-animator-native','buyer-combined-native',
                   'check_bundle_identity.py',
                   'HPR_PROJECT_PREFLIGHT_FOUR_MODULE_REAL_NATIVE_BUYER_ACCEPTANCE_PASS'):
        assert marker in runner
    vendor = BUNDLE/'Assets/HPRProjectPreflight'
    for private in ('HprProjectPreflightNativeQa.cs',
                    'HprProjectPreflightRenderingPreview.cs'):
        assert not list(vendor.rglob(private))


def test_rendering_fast_playmode_native_private_fixture_not_shipped():
    qa=BUNDLE/'qa'
    source=(qa/'HprProjectPreflightRenderingFastPlaymode.cs').read_text()
    shell=(qa/'run_native_render_fast_playmode.sh').read_text()
    for marker in ('#if UNITY_EDITOR && UNITY_6000_6_OR_NEWER',
                   'EnterPlayModeOptions.DisableDomainReload',
                   'EditorApplication.EnterPlaymode()',
                   'EditorApplication.ExitPlaymode()',
                   'HPR_PROJECT_PREFLIGHT_RENDER_DOMAIN_RELOAD_DISABLED_PASS',
                   'actual_three_module_rendering_input_animator_scan_in_both_states=PASS',
                   'original_7_saved_rendering_animator_assets_and_manifest_unchanged=PASS'):
        assert marker in source
    for marker in ('-batchmode -nographics',
                   'HPR_PROJECT_PREFLIGHT_RENDER_FAST_PLAY_RECEIPT',
                   'HPR_PROJECT_PREFLIGHT_REAL_UNITY6_DOMAIN_RELOAD_DISABLED_ACCEPTANCE_PASS'):
        assert marker in shell
    assert not (BUNDLE/'Assets/HPRProjectPreflight/Editor/HprProjectPreflightRenderingFastPlaymode.cs').exists()


def test_combined_preflight_includes_pipeline_compatibility_feature_in_existing_root():
 source=(ROOT/'unity/tools/release/preflight_bundle/Assets/HPRProjectPreflight/Editor/HprProjectPreflightWindow.cs').read_text()
 readme=(ROOT/'unity/tools/release/preflight_bundle/Assets/HPRProjectPreflight/README.md').read_text()
 assert 'HprPipelineCompatibilityReport' in source
 assert 'HprPipelineCompatibilityScanner' in source
 assert 'PIPELINE_LOCK_FORMAT' in source and 'PRE_1_PIPELINE' in source and 'STABLE_1X_POLICY' in source
 assert 'Classify(report.input, report.animator, report.rendering, report.pipeline, report.unity7)' in source
 assert 'Pipeline compatibility' in readme


def test_unity7_classification_does_not_recurse_into_itself():
    src=(BUNDLE/"Assets/HPRProjectPreflight/Editor/HprProjectPreflightWindow.cs").read_text()
    start=src.index("internal static string Classify(InputAuditReport input, AnimatorContractReport animator,\n            HprRenderReadinessReport rendering, HprPipelineCompatibilityReport pipeline, HprUnity7MigrationReport unity7)")
    end=src.index("private static bool IsReviewSeverity",start)
    body=src[start:end]
    assert 'string previous = Classify(input, animator);' in body
    assert 'string previous = Classify(input, animator, rendering);' not in body


def test_commercial_rights_are_consistent_across_included_module_notices():
    base=ROOT/'unity/tools/release'
    render=(base/'render_readiness_audit/Assets/HPRRenderReadiness/LICENSE.md').read_text()
    product=(base/'preflight_bundle/Assets/HPRProjectPreflight/LICENSE.md').read_text()
    notices=(base/'preflight_bundle/Assets/HPRProjectPreflight/ThirdPartyNotices.md').read_text()
    render_notice=(base/'render_readiness_audit/Assets/HPRRenderReadiness/ThirdPartyNotices.md').read_text()
    assert 'private evaluation only' not in render.lower()
    assert 'HPRProjectPreflight/LICENSE.md' in render
    assert 'Extension license type' in product
    assert 'OpenAI Codex' in notices and 'OpenAI Codex' in render_notice
    assert 'No outside paid shader' in notices
