"""Private combined Project Preflight buyer UX and source export safety.

This tests source and synthetic Editor semantics, NOT a new native import.
"""
from pathlib import Path
import re
import subprocess

ROOT = Path(__file__).resolve().parents[1]
VENDOR = ROOT/'unity/tools/release/preflight_bundle/Assets/HPRProjectPreflight'
SRC = VENDOR/'Editor/HprProjectPreflightWindow.cs'
QA = ROOT/'unity/tools/release/preflight_bundle/qa'


def test_structured_three_category_gui_with_independent_export():
    s=SRC.read_text()
    for part in ('GroupFindings(', 'FilterGroups(', 'GroupPageSize = 6, DetailPageSize = 8',
                 'Search findings', 'Severity', 'Clear filters', 'Inspect group ',
                 'Back to matching groups', 'Select source asset', 'original findings',
                 'No groups match these filters', 'original audit outcome has not changed',
                 'EditorGUILayout.Popup', 'EditorGUILayout.TextField',
                 'EditorStyles.boldLabel', 'EditorStyles.wordWrappedLabel'):
        assert part in s, part
    assert 'FileMode.CreateNew' in s
    for banned in ('AssetDatabase.DeleteAsset(', 'AssetDatabase.SaveAssets(',
                   'PrefabUtility.SaveAsPrefabAsset(', 'File.Delete(',
                   'File.WriteAllText(', 'EditorApplication.EnterPlaymode('):
        assert banned not in s, banned


def test_export_path_guard_rejects_linked_directories_and_caps_bytes():
    s=SRC.read_text()
    for part in ('RequireOrdinaryDirectory(', 'FileAttributes.ReparsePoint',
                 'MaximumCombinedJsonBytes = 4 * 1024 * 1024',
                 'path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)',
                 'FileMode.CreateNew', 'Report not written: ',
                 'IsSelectableAssetPath(', 'Selection.activeObject = asset;',
                 'AssetDatabase.LoadMainAssetAtPath(path)'):
        assert part in s,part


def test_original_buyer_roots_and_meta_guids_preserved():
    paths = [VENDOR,VENDOR/'Editor',VENDOR/'README.md',VENDOR/'LICENSE.md',
             VENDOR/'ThirdPartyNotices.md',SRC]
    ids=[]
    for f in paths:
        m=Path(str(f)+'.meta')
        assert m.is_file(),m
        match=re.search(r'(?m)^guid: ([0-9a-f]{32})$',m.read_text())
        assert match,m
        ids.append(match.group(1))
    assert len(ids)==len(set(ids))==6
    assert set(f.name for f in VENDOR.rglob('*.cs')) == {'HprProjectPreflightWindow.cs'}
    assert not any((VENDOR/'Editor'/n).exists() for n in
                   ['ContractTests.cs','StubPreflightEditor.cs','StubPreflightReports.cs'])


def test_private_simulated_editor_and_real_unity_api_qa_sources_are_tracked():
    assert (QA/'.gitignore').is_file()
    for n in ('ContractTests.csproj','CompileAgainstInstalledEditor.csproj'):
        p=QA/n
        assert p.is_file()
        r=subprocess.run(['git','ls-files','--error-unmatch','--',str(p.relative_to(ROOT))],
                         cwd=ROOT,capture_output=True,text=True)
        assert r.returncode==0,r.stderr
    q=(QA/'run_source_gui_installed_apis.sh').read_text()
    for ver in ('2022.3.22f1','6000.6.8f1'):
        assert ver in q
    assert 'NOT_NATIVE_IMPORT' in q
    assert 'PRIVATE_PROJECT_PREFLIGHT_UI_AND_EXPORT_CONTRACT_PASS' in (QA/'ContractTests.cs').read_text()


def test_original_accepted_four_module_native_buyer_packages_not_being_mislabeled():
    docs=(VENDOR/'README.md').read_text()
    assert 'separate receipt for this exact archive' in docs
    assert 'source-only buyer UX revision' not in docs.lower()
    assert 'Historical acceptance of another archive' in docs or 'another archive' in docs
    assert 'not yet published' in docs.lower() or 'not published' in docs.lower()


def test_navigation_is_bound_to_bounded_saved_identity_and_audit_scope():
    s=SRC.read_text()
    for part in ('MaximumNavigationAssets = 256','MaximumIdentityFileBytes = 8L * 1024 * 1024',
                 'MaximumIdentityScanBytes = 32L * 1024 * 1024','TrySavedIdentity(path, ref remaining',
                 'AssetDatabase.GUIDToAssetPath(guid) != path','AssetDatabase.LoadAllAssetsAtPath(path)',
                 'EditorUtility.IsDirty(asset)','HashSavedFile(absolute + ".meta", ref remaining)',
                 'RequireOrdinaryDirectory(Path.GetDirectoryName(absolute))',
                 'reviewed != current','savedNavigation.TryGetValue(path',
                 'EditorApplication.projectChanged += MarkHistorical','Undo.undoRedoPerformed += MarkHistorical',
                 'EditorApplication.playModeStateChanged += PlayModeChanged',
                 'string.Equals(auditedRenderingScope, RenderingScope(), StringComparison.Ordinal)',
                 'EditorGUI.BeginDisabledGroup(!CurrentAudit',
                 'Displayed results are historical or the Editor is busy'):
        assert part in s,part
    select=s.split('private void SelectAssetIfPresent(string path)',1)[1].split('internal sealed class TriageItem',1)[0]
    assert select.index('reviewed != current') < select.index('Selection.activeObject = asset;')
    assert select.index('!CurrentAudit') < select.index('Selection.activeObject = asset;')
    export=s.split('private void ExportManually()',1)[1].split('private void OnGUI()',1)[0]
    assert export.count('!CurrentAudit')==2
    assert 'FileMode.CreateNew' in s
    qa=(QA/'CombinedStaleQa.cs').read_text()
    assert all(t in qa for t in ('HPR_COMBINED_OLD_STALE_SELECTION_REPRODUCED',
        'actual same-GUID changed saved bytes','dirty controller subasset',
        'missed notification replaced identity','historical export refused before dialog',
        'HPR_COMBINED_STALE_REOPEN_PASS'))
    gui=(QA/'CombinedStaleGuiQa.cs').read_text()
    assert 'Actual project-change notification invalidated audit' in gui
    assert 'HPR_COMBINED_STALE_MOUSE_REFUSED' in gui
    assert 'actual selected reviewed replacement' in gui
