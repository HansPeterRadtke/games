"""Private source and identity checks; no native editor or store claim."""
from pathlib import Path
import re

REPO=Path(__file__).resolve().parents[1]
PRODUCT=REPO/"unity/tools/release/git_asset_identity_audit"
ROOT=PRODUCT/"Assets/HPRGitAssetIdentity"
CORE=ROOT/"Editor/HprGitAssetIdentityCore.cs"
WINDOW=ROOT/"Editor/HprGitAssetIdentityWindow.cs"

def test_one_root_exact_private_assets_and_unique_guid():
    assert sorted(p.name for p in ROOT.glob("*.md"))==["LICENSE.md","README.md","ThirdPartyNotices.md"]
    assert sorted(p.name for p in ROOT.rglob("*.cs"))==["HprGitAssetIdentityCore.cs","HprGitAssetIdentityWindow.cs"]
    paths=[ROOT]+[p for p in ROOT.rglob("*") if p.suffix!=".meta"]
    ids=[]
    for p in paths:
        meta=Path(str(p)+".meta")
        assert meta.is_file()
        ids.append(re.search(r"(?m)^guid: ([0-9a-f]{32})$",meta.read_text())[1])
    assert len(ids)==len(set(ids))==7
    for p in (REPO/"unity/tools/release").rglob("*.meta"):
        if PRODUCT in p.parents:continue
        assert not any("guid: "+guid in p.read_text(errors="replace") for guid in ids),p

def test_readonly_git_commands_and_bounded_failure():
    s=CORE.read_text()
    for marker in ("ls-tree -r -z ","ls-files --stage -z -- Assets/","cat-file blob ",
                   "rev-parse --verify HEAD","GIT_OPTIONAL_LOCKS","GIT_NO_LAZY_FETCH",
                   'GIT_ALLOW_PROTOCOL','UseShellExecute=false','MaxBlobReads=256',
                   "WORKING_GUID_DIFFERS_FROM_HEAD","WORKING_GUID_DIFFERS_FROM_INDEX",
                   "STAGED_GUID_DIFFERS_FROM_HEAD","DUPLICATE_HEAD_GUID","DUPLICATE_INDEX_GUID",
                   "INDEX_ASSET_META_MISSING","GIT_CHANGED_DURING_SCAN","EMPTY_SCOPE",
                   "UNSUPPORTED_GIT_ENTRY","CASE_COLLISION"):
        assert marker in s,marker
    for bad in ("File.WriteAllText(","File.Delete(","git add","git checkout","git push","git fetch","AssetDatabase."):
        assert bad not in s,bad

def test_editor_explicit_worker_cancellation_paging_and_create_only_export():
    s=WINDOW.read_text()
    for marker in ("Task.Run(","CancellationTokenSource","OnDisable()","OnInspectorUpdate()",
                   "FileMode.CreateNew","PageSize=30","EditorUtility.SaveFilePanel",
                   "AssetDatabase.LoadMainAssetAtPath","Keep the private report outside"):
        assert marker in s,marker
    for bad in ("AssetDatabase.SaveAssets(","AssetDatabase.ImportPackage(","AssetDatabase.DeleteAsset(","File.Delete("):
        assert bad not in s,bad
    assert "private evaluation" in (ROOT/"LICENSE.md").read_text()
    assert "OpenAI ChatGPT" in (ROOT/"ThirdPartyNotices.md").read_text()
    assert (PRODUCT/"qa/ContractTests.csproj").exists()

def test_preflight_unknown_status_fails_closed():
    src=(REPO/"unity/tools/release/preflight_bundle/Assets/HPRProjectPreflight/Editor/HprProjectPreflightWindow.cs").read_text()
    assert 'input.result != "NO_OBVIOUS_RISK_DETECTED"' in src
    assert 'animator.status != "NO_ISSUES_IN_CHECKED_CONTRACTS"' in src
    assert 'rendering.status != "CLEAR_WITH_LIMITS"' in src

def test_reference_impact_is_bounded_and_separate_from_identity_and_native_plugins():
    source=CORE.read_text()
    for token in ("ReferenceImpact(", "referenceImpactStatus", "NO_SAVED_SCENE_OR_PREFAB",
                  "MaxReferenceFileBytes", "MaxReferenceTotalBytes", "MaxReferenceMatches",
                  "referenceFilesSkipped", "priorMetadataPath", "savedMetadataPath",
                  "fileId==0", "PluginAncestor(", "CheckFolderMetadata(",
                  "GuidField.Matches(text).Count!=1", "MergeMarker.IsMatch(text)"):
        assert token in source,token
    window=WINDOW.read_text()
    for token in ("Saved reference impact", "Earlier ID not found in readable local metadata",
                  "Technical details and full asset identifiers", "StatusLabel(", "FindingTitle("):
        assert token in window,token
    fixture=(PRODUCT/"qa/HprGitIdentityNativeQa.cs").read_text()
    assert "PrefabUtility.InstantiatePrefab" in fixture
    assert "EditorSceneManager.SaveScene" in fixture
    assert "native_saved_scene_reference_impact=PASS" in fixture
