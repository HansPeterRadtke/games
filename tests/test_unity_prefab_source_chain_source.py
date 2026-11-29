"""Source/package invariants for original Prefab Source Chain Preflight.

Tests never run Unity Editor, import a project, or grant buyer licensing.
"""
from pathlib import Path
import re
import subprocess

ROOT=Path(__file__).resolve().parents[1]
PRODUCT=ROOT/'unity/tools/release/prefab_source_chain_preflight'
VENDOR=PRODUCT/'Assets/HPRPrefabSourceChain'
CORE=VENDOR/'Editor/HprPrefabSourceChainCore.cs'
WINDOW=VENDOR/'Editor/HprPrefabSourceChainWindow.cs'


def test_only_original_editor_sources_and_private_vendor_docs_are_shipped():
    all_files=[p for p in (PRODUCT/'Assets').rglob('*') if p.is_file()]
    assert {p.name for p in all_files if not p.name.endswith('.meta')}=={
        'HprPrefabSourceChainCore.cs','HprPrefabSourceChainWindow.cs',
        'README.md','LICENSE.md','ThirdPartyNotices.md',
    }
    assert not (VENDOR/'qa').exists()
    for p in all_files:
        if not p.name.endswith('.meta'):
            assert Path(str(p)+'.meta').is_file()


def test_original_meta_guids_are_stable_and_unique_across_release():
    metas=list((PRODUCT/'Assets').rglob('*.meta'))+[PRODUCT/'Assets.meta']
    assert len(metas)==8
    mine=set()
    for p in metas:
        m=re.search(r'(?m)^guid: ([0-9a-f]{32})$',p.read_text())
        assert m,p
        mine.add(m.group(1))
    assert len(mine)==len(metas)
    other=set()
    for p in PRODUCT.parent.rglob('*.meta'):
        if PRODUCT in p.parents:continue
        m=re.search(r'(?m)^guid: ([0-9a-f]{32})$',p.read_text(errors='replace'))
        if m:other.add(m.group(1))
    assert not mine.intersection(other)


def test_conservative_serialized_prefab_source_scanner_limits_and_categories():
    s=CORE.read_text()
    for marker in (
        'MaximumPrefabFiles','MaximumSceneFiles','MaximumSceneInstances',
        'MaximumSceneFileBytes','MaximumTotalSceneBytes',
        'MaximumMetadataFiles','MaximumFilesystemEntries',
        'MaximumInstances','MaximumLines','MaximumFindings',
        'MaximumTraversalSteps','MaximumPrefabBytes','MaximumTotalPrefabBytes',
        'MaximumMetaBytes','ReadMetaGuid','File.ReadLines','long.TryParse',
        'selectedAssetsFolder','SOURCE_NOT_SCANNED',
        'current.line=lineNumber','public bool sawParent;',
        'scannedScenes=includeSavedScenes','ResolveSceneInstance',
        'PrefabSourceSceneLink','SCENE_SOURCE_OUTSIDE_SELECTED_SCOPE',
        'SCENE_SOURCE_READ_INCOMPLETE','AffectedScenePaths(',
        'sceneFilesVisited','affectedSceneConsumers',
        '100100000','Source = new Regex','m_SourcePrefab:',
        'FileAttributes.ReparsePoint','DUPLICATE_META_GUID','PREFAB_META_MISSING_REVIEW',
        'UNRESOLVED_SOURCE_GUID_REVIEW','IMPORTED_SOURCE_ASSET_REVIEW',
        'POTENTIAL_PREFAB_SOURCE_CYCLE','UNKNOWN_INSTANCE_PARENT_REVIEW',
        'UNREADABLE_SOURCE_PREFAB_RECORD','NOT_UNITY_YAML_SOURCE',
        'SOURCE_CHANGED_DURING_SCAN','CLEAR_WITH_LIMITS','REVIEW_REQUIRED','INCOMPLETE'
    ):
        assert marker in s,marker
    for disallowed in (
        'File.WriteAllText(', 'File.WriteAllBytes(', 'Directory.Delete(',
        'AssetDatabase.DeleteAsset(', 'SaveAsPrefabAsset(', 'SavePrefabAsset(',
        'PrefabUtility.Apply', 'PrefabUtility.Revert', 'UnityWebRequest',
        'HttpClient(', 'Process.Start(', 'FileMode.Create,'
    ):
        assert disallowed not in s,disallowed


def test_editor_window_does_not_modify_customer_files_or_overwrite_reports():
    s=WINDOW.read_text()
    for marker in (
        'Tools/HPR/Prefab Source Chain Preflight','FileMode.CreateNew',
        'RequireOrdinaryFolder','FileAttributes.ReparsePoint',
        'EditorUtility.ClearProgressBar','GroupBy(f=>f.prefab',
        'Select source:','PrefabSourceScanner.Scan(',
        'Take(MaxVisible)','SaveFilePanel', 'Optional Assets folder',
        'AssetDatabase.GetAssetPath(selectedFolder)',
        'Include saved scene prefab references: YES',
        'Show affected scenes:','Select scene:',
        'PrefabSourceScanner.AffectedScenePaths(', 'sceneLinks.Count'
    ):
        assert marker in s,marker
    for banned in ('FileMode.Create,','Directory.Delete(', 'AssetDatabase.SaveAssets(',
                   'AssetDatabase.DeleteAsset(', 'SaveAsPrefabAsset('):
        assert banned not in s,banned


def test_rights_evidence_and_distinctness_do_not_overclaim_buyer_readiness():
    doc=(PRODUCT/'README.md').read_text().lower()
    for term in ('new', 'not published', 'not buyer-ready', 'not native-accepted',
                 'imported prefab state parity', 'prefab override risk gate',
                 'asset store', 'no verified sales', 'source only', 'nested'):
        assert term in doc,term
    assert 'Private evaluation only' in (VENDOR/'LICENSE.md').read_text()
    assert 'AI assistance' in (VENDOR/'ThirdPartyNotices.md').read_text()
    assert 'NOT PUBLISHED' in (VENDOR/'README.md').read_text()


def test_private_qa_projects_are_present_remotely_and_do_not_ship():
    qa=PRODUCT/'qa'
    assert '!/*.csproj' in (qa/'.gitignore').read_text()
    for file in ('ContractTests.csproj','CompileAgainstInstalledEditor.csproj'):
        assert (qa/file).is_file()
        r=subprocess.run(('git','ls-files','--error-unmatch','--',
                          str((qa/file).relative_to(ROOT))),
                         cwd=ROOT,stdout=subprocess.PIPE,stderr=subprocess.PIPE,text=True)
        assert r.returncode==0,r.stderr
    csproj=(qa/'CompileAgainstInstalledEditor.csproj').read_text()
    assert 'HprPrefabSourceNativeQa.cs' in csproj
    assert 'UNEXECUTED' in (qa/'HprPrefabSourceNativeQa.cs').read_text()
    assert 'ORIGINAL_PREFAB_SOURCE_SHA_UNCHANGED=PASS' in (qa/'HprPrefabSourceNativeQa.cs').read_text()
    assert not (VENDOR/'Editor/HprPrefabSourceNativeQa.cs').exists()
    assert '../../uxml_reference_preflight/qa/StubUnity.cs' in (qa/'ContractTests.csproj').read_text()


def test_actual_installed_unity_assembly_qa_source_has_two_versions_and_not_native_runner():
    run=(PRODUCT/'qa/run_installed_unity_compile.sh').read_text()
    project=(PRODUCT/'qa/CompileAgainstInstalledEditor.csproj').read_text()
    for ver in ('2022.3.22f1','6000.6.8f1'):
        assert ver in run
    for module in ('UnityEditor.CoreModule','UnityEngine.CoreModule',
                   'UnityEngine.IMGUIModule','UnityEngine.JSONSerializeModule'):
        assert module in project
    assert 'SOURCE_COMPILED_AGAINST_INSTALLED_UNITY_2022_AND_6_DLLS_NOT_NATIVE_ACCEPTANCE' in run
    assert 'dotnet build' in run
    assert 'Editor/Unity -batchmode' not in run

def test_authentic_first_party_prefab_fbx_sources_retain_expected_metas():
    # Existing first-party original sample package, not a synthetic fixture.
    source=ROOT/'unity/tools/release/fbx_source_take_visibility/Assets'
    prefabs=sorted(source.rglob('*.prefab'))
    assert len(prefabs)==2
    fbxs=sorted(source.rglob('*.fbx'))
    assert len(fbxs)==2
    from re import search
    meta_guids={}
    for p in source.rglob('*.meta'):
        m=search(r'(?m)^guid: ([0-9a-f]{32})$',p.read_text(errors='replace'))
        assert m,p
        assert m.group(1) not in meta_guids
        meta_guids[m.group(1)]=p
    assert len(meta_guids)>=14
    for p in prefabs:
        contents=p.read_text()
        link=search(
            r'm_SourcePrefab: \{fileID: 100100000, guid: ([0-9a-f]{32}), type: 3\}',
            contents)
        assert link,p
        assert link.group(1) in meta_guids,p
        assert str(meta_guids[link.group(1)]).endswith('.fbx.meta')
        assert contents[:15].startswith('%YAML 1.1')
        assert contents.splitlines()[190].lstrip().startswith('m_SourcePrefab:')


def test_real_first_party_saved_unity_scene_refs_original_local_prefabs():
    source=ROOT/'unity/tools/release/fbx_source_take_visibility/Assets'
    scene=source/'HPRFbxSourceTakes/Samples/Scenes/SourceTakeVisibilityDemo.unity'
    text=scene.read_text()
    assert text.startswith('%YAML 1.1')
    lines=text.splitlines()
    assert len(lines)>=439
    guids=[]
    for line_number in (182,439):
        match=re.search(
            r'm_SourcePrefab: \{fileID: 100100000, guid: ([0-9a-f]{32}), type: 3\}',
            lines[line_number-1])
        assert match,line_number
        guids.append(match.group(1))
    metas=sorted(source.rglob('*.prefab.meta'))
    assert len(metas)==2
    known=[]
    for path in metas:
        match=re.search(r'(?m)^guid: ([0-9a-f]{32})$',path.read_text())
        assert match,path
        known.append(match.group(1))
    assert set(guids)==set(known)
