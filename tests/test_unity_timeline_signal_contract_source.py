"""Private source-only Unity Timeline Signal Contract candidate release guard.

Does not invoke real Unity Editor or certify Player/runtime signal behavior.
"""
from pathlib import Path
import hashlib
import re
import subprocess

REPO=Path(__file__).resolve().parents[1]
ROOT=REPO/"unity/tools/release/timeline_signal_contract_audit"
ASSETS=ROOT/"Assets"
BUYER=ASSETS/"HPRTimelineSignalContract"
QA=ROOT/"qa"
SOURCE=BUYER/"Editor/HprTimelineSignalContractAudit.cs"
CORE=BUYER/"Editor/HprTimelineSignalContractCore.cs"


def test_one_original_folder_meta_guids_complete_and_unique():
    assert BUYER.is_dir() and len(list(BUYER.rglob("*.cs")))==2
    assert {p.name for p in BUYER.glob("*.md")}=={
        "README.md","LICENSE.md","ThirdPartyNotices.md"}
    metas=list(ASSETS.rglob("*.meta"))+[ROOT/"Assets.meta"]
    assert len(metas)==8
    guids=[]
    for file in metas:
        assert file.is_file(),file
        a=re.findall(r"(?m)^guid: ([0-9a-f]{32})$",file.read_text())
        assert len(a)==1,file
        guids.append(a[0])
    assert len(set(guids))==8
    all_foreign=set()
    for meta in ROOT.parent.rglob("*.meta"):
        if ROOT in meta.parents:
            continue
        found=re.findall(r"(?m)^guid: ([0-9a-f]{32})$",
                         meta.read_text(errors="replace"))
        all_foreign.update(found)
    assert not (set(guids)&all_foreign)
    for file in BUYER.rglob("*"):
        if file.is_file() and file.suffix!=".meta":
            assert Path(str(file)+".meta").is_file(),file
    assert max(len(str(p.relative_to(ASSETS))) for p in ASSETS.rglob("*") if p.is_file())<150


def test_actual_editor_only_source_scans_and_unloads_saved_prefabs():
    source=SOURCE.read_text()
    for required in (
        "#if UNITY_EDITOR","AssetDatabase.FindAssets",
        "PrefabUtility.LoadPrefabContents","PrefabUtility.UnloadPrefabContents",
        "finally","EditorUtility.ClearProgressBar",
        "PlayableDirector","GetComponentsInChildren",
        "GetRootTracks","GetChildTracks","GetMarkers",
        "markerTrack","UnityEngine.Timeline.SignalEmitter",
        "UnityEngine.Timeline.SignalReceiver",
        "GetReaction","GetPersistentEventCount","GetPersistentListenerState",
        "TryGetGUIDAndLocalFileIdentifier","GetGenericBinding",
        "SaveFilePanel","FileMode.CreateNew",
        "Tools/HPR/Timeline Signal Contract Audit",
        "REVIEW_REQUIRED","INCOMPLETE","IsUnlinkedExistingDirectory",
        "Select source prefab","JsonUtility.ToJson",
    ):
        assert required in source,required
    for dangerous in ("AssetDatabase.SaveAssets","PrefabUtility.SaveAsPrefabAsset",
                      "AssetDatabase.DeleteAsset","SetGenericBinding",
                      ".Play()","DeleteImmediate","UnityWebRequest","WebClient("):
        assert dangerous not in source,dangerous


def test_original_bounded_classification_is_fail_closed_and_not_overclaimed():
    text=CORE.read_text()
    for required in (
        "HPR_TIMELINE_SIGNAL_CONTRACT_V4",
        "trackId","bindingInspected","boundToSavedCandidateReceiver",
        "MaxPrefabs=1500","MaxDirectors=10000",
        "MaxEmitters=25000","MaxFindings=2000",
        "EMITTER_WITHOUT_SIGNAL_ASSET",
        "RECEIVER_OUTSIDE_INSPECTED_PREFAB",
        "SIGNAL_TRACK_NOT_BOUND_TO_SAVED_RECEIVER",
        "NO_MATCHING_SAVED_REACTION",
        "REACTION_HAS_NO_SAVED_CALLBACK","REACTION_HAS_ONLY_DISABLED_SAVED_CALLBACKS",
        "persistentEnabledCallbacks","MaxCallbacksPerReaction=512",
        "coverageComplete=false","REVIEW_REQUIRED",
        "NO_SOURCE_GAPS_IN_INSPECTED_SIGNALS",
        "Scene-level or runtime receivers","runtime",
    ):
        assert required.lower() in text.lower(),required
    assert text.count("coverageComplete=false")>=2
    assert "UnityEditor" not in text
    assert "UnityEngine." not in text
    assert "File.Write" not in text


def test_buyer_rights_and_coverage_truthfulness():
    doc=(BUYER/"README.md").read_text()
    own=(BUYER/"LICENSE.md").read_text()
    provenance=(BUYER/"ThirdPartyNotices.md").read_text()
    market=(ROOT/"README.md").read_text()
    for required in (
        "NOT PUBLISHED OR LICENSED FOR SALE","PRIVATE EVALUATION ONLY",
        "not Play Mode or Player acceptance","not proof",
        "Scene-only","runtime","Addressables",
        "NO_SOURCE_GAPS_IN_INSPECTED_SIGNALS",
        "INCOMPLETE","GetReaction","Build",
    ):
        assert required.lower() in (doc+own+market).lower(),required
    assert "OpenAI ChatGPT" in provenance
    assert "no public" in own.lower() or "no public" in own.lower()
    assert "SignalReceiverInspector" in market
    assert "HPR Playable Director Binding Audit" in market
    assert "no new 3d model" in market.lower()


def test_compiler_runs_installed_versions_no_private_stubs_in_buyer_folder():
    assert not list(BUYER.rglob("*.dll"))
    assert not list(BUYER.rglob("*.unitypackage"))
    assert not list(BUYER.rglob("*.glb"))
    assert not list(BUYER.rglob("*.blend"))
    assert not (BUYER/"qa").exists()
    assert (QA/"StubUnity.cs").is_file()
    assert (QA/"ScanContractTests.cs").is_file()
    assert (QA/"ContractTests.cs").is_file()
    for name in ("ContractTests.csproj","ScanContractTests.csproj",
                 "CompileAgainstInstalledEditor.csproj",
                 "InspectInstalledTimelineApi.csproj"):
        path=QA/name
        assert path.is_file() and path.stat().st_size>100
        tracked=subprocess.run(
            ["git","ls-files","--error-unmatch","--",str(path.relative_to(REPO))],
            cwd=REPO,text=True,capture_output=True)
        assert tracked.returncode==0,tracked.stderr
    assert "!/*.csproj" in (QA/".gitignore").read_text()
    compiler=(QA/"run_installed_api_compile.sh").read_text()
    assert "2022.3.22f1" in compiler
    assert "6000.6.8f1" in compiler
    assert "NOT_NATIVE_EDITOR_IMPORT" in compiler
    assert "Unity.Timeline.dll" not in (
        QA/"CompileAgainstInstalledEditor.csproj").read_text()
    static=(QA/"run_installed_timeline_abi_check.sh").read_text()
    assert "2022.3.22f1" in static and "6000.6.8f1" in static
    assert "Unity.Timeline.api" in static
    assert "NOT_UNITY_EDITOR_IMPORT_OR_RUNTIME_SIGNAL_ACCEPTANCE" in static
    assert "GetReaction" in (QA/"InspectInstalledTimelineApi.cs").read_text()


def test_existing_product_integrity_and_no_3d_catalogue_overwrite():
    previous=REPO/"unity/tools/release/playable_director_binding_audit/Assets"
    assert previous.exists() and list(previous.rglob("*.cs"))
    assert "3D Place" in (ROOT/"README.md").read_text()
    assert not list(ASSETS.rglob("*.fbx"))
    assert not list(ASSETS.rglob("*.png"))
    assert not list(ASSETS.rglob("*.glb"))


def test_firstparty_qa_handles_missing_and_runtime_only_signals():
    stub=(QA/"ScanContractTests.cs").read_text()
    for text in ("NO_MATCHING_SAVED_REACTION","REACTION_HAS_NO_SAVED_CALLBACK",
                 "EMITTER_WITHOUT_SIGNAL_ASSET","RECEIVER_OUTSIDE_INSPECTED_PREFAB",
                 "INCOMPLETE","EditorUtility.cleared","nested",
                 "AssetDatabase.prefabPaths","localFileId=22334455",
                 "SIGNAL_TRACK_NOT_BOUND_TO_SAVED_RECEIVER",
                 "same SignalAsset on distinct Timeline tracks"):
        assert text in stub,text
    pure=(QA/"ContractTests.cs").read_text()
    for name in ("Untrusted","null array","missing signal",
                 "No complete","sourceObservations"):
        assert name.lower() in (pure+CORE.read_text()).lower()


def test_native_signed_identity_and_director_separation():
    source=SOURCE.read_text()
    core=CORE.read_text()
    assert "localId==0" in source and "localId<=0" not in source
    assert "directorOrdinal=directorOrdinal" in source
    assert "directorOrdinal=item.directorOrdinal" in core
    assert "signalId=item.signalId,trackId=item.trackId,trackName=item.trackName" in core
    assert "Saved track-to-receiver bindings are inspected" in source
    assert "negative persistent native-compatible IDs accepted" in (QA/"ScanContractTests.cs").read_text()
    assert "same-name separate directors cannot conceal" in (QA/"ContractTests.cs").read_text()


def test_exact_receipt_archive_verifier_external_manifest_and_tamper(tmp_path):
    """The seller receipt stores its manifest separately from the buyer payload."""
    import zipfile
    import pytest
    import sys

    receipt=Path('/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_b26cbc1005b0b8580d42')
    source_zip=receipt/'HPR_TIMELINE_SIGNAL_012_PRIVATE_SOURCE.zip'
    manifest=receipt/'candidate/SOURCE_MANIFEST.json'
    archive=receipt/'native/HPR_Timeline_Signal_Contract_012_PRIVATE.unitypackage'
    if not (source_zip.exists() and manifest.exists() and archive.exists()):
        pytest.skip('Original private receipt not mounted')
    stage=tmp_path/'stage'
    stage.mkdir()
    with zipfile.ZipFile(source_zip) as z:
        for member in z.infolist():
            target=stage/member.filename
            if not target.resolve().is_relative_to(stage.resolve()):
                raise AssertionError('unsafe source ZIP member')
            if member.is_dir():
                target.mkdir(parents=True,exist_ok=True)
            else:
                target.parent.mkdir(parents=True,exist_ok=True)
                target.write_bytes(z.read(member))
    sys.path.insert(0,str(QA))
    from verify_timeline_archive import verify
    result=verify(stage,archive,manifest=manifest)
    assert result['result']=='PASS' and result['files']==12 and result['guid_groups']==7
    assert result['sha256']=='ab128ea83c564bb7e519a253cecd1dccae5c782d37966e34ec4b8123d9123e76'
    tamper=stage/'Assets/HPRTimelineSignalContract/README.md'
    tamper.write_bytes(tamper.read_bytes()+b'\nUNAUTHORIZED_CHANGE')
    with pytest.raises(AssertionError):
        verify(stage,archive,manifest=manifest)
