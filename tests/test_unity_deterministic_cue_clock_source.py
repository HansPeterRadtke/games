"""Private first-party original HPR Cue Clock Unity source and package guard.

This tests authored source layout, code boundaries, metadata, licensing, and
the actual presence of first-party QA projects. Synthetic C#/GUI tests and
real Unity managed DLL compilations are performed by sibling scripts.
This is not a native Unity Editor/Player acceptance.
"""
from pathlib import Path
import re
import subprocess

ROOT=Path(__file__).resolve().parents[1]
PRODUCT=ROOT/"unity/tools/release/deterministic_cue_clock"
ASSETS=PRODUCT/"Assets"
BUYER=ASSETS/"HPRCueClock"
QA=PRODUCT/"qa"
CORE=BUYER/"Runtime/HprCueClockCore.cs"
RUNNER=BUYER/"Runtime/HprCueClockRunner.cs"
INSPECTOR=BUYER/"Editor/HprCueClockInspector.cs"


def test_exact_private_buyer_root_no_double_or_3d_sources():
    assert {str(p.relative_to(BUYER)) for p in BUYER.rglob("*.cs")}=={
        "Runtime/HprCueClockCore.cs",
        "Runtime/HprCueClockRunner.cs",
        "Editor/HprCueClockInspector.cs",
    }
    assert {p.name for p in BUYER.glob("*.md")}=={
        "README.md","LICENSE.md","ThirdPartyNotices.md",
    }
    assert not (BUYER/"qa").exists()
    for pattern in ("*.dll","*.unitypackage","*.glb","*.blend","*.fbx",
                    "*.png","*.wav","*.mp3","*.obj"):
        assert not list(ASSETS.rglob(pattern)),pattern


def test_stable_meta_file_identity_unique_against_all_other_release_sources():
    metas=list(ASSETS.rglob("*.meta"))+[PRODUCT/"Assets.meta"]
    assert len(metas)==10,len(metas)
    guids=set()
    for path in metas:
        match=re.findall(r"(?m)^guid: ([0-9a-f]{32})$",path.read_text())
        assert len(match)==1,path
        assert match[0] not in guids,path
        guids.add(match[0])
    for path in BUYER.rglob("*"):
        if path.is_file() and path.suffix!=".meta":
            assert Path(str(path)+".meta").exists()
    other=set()
    for path in PRODUCT.parent.rglob("*.meta"):
        if PRODUCT in path.parents:continue
        other.update(re.findall(r"(?m)^guid: ([0-9a-f]{32})$",
                                path.read_text(errors="replace")))
    assert guids.isdisjoint(other)


def test_actual_core_has_single_use_deterministic_catchup_and_uncertainty():
    source=CORE.read_text()
    for phrase in ("class HprCueClock","MaxCues=256",
                   "MaxDurationSeconds=600f","MaxIdLength=64",
                   "TryBegin(","TryBuild(","HashSet<string>",
                   "string.CompareOrdinal","plan.Sort","cursor++",
                   "due.Add(fired);","attempted++;",
                   "callback(new HprCueFire","catch(Exception",
                   "uncertain=true","UNCERTAIN","!running || dispatching",
                   "elapsed+(double)deltaSeconds","Math.Min",
                   "PAUSED","COMPLETE","STOPPED","stopRequested","at most once"):
        assert phrase.lower() in source.lower(),phrase
    for forbidden in ("UnityEngine","UnityEditor","Animator.","AnimationClip",
                      "AssetDatabase","File.Write","UnityWebRequest",
                      "SetParent(","Socket","HttpClient"):
        assert forbidden not in source,forbidden
    # A failed callback attempt must be counted BEFORE invocation, never
    # counted after success only (an exception may follow a real effect).
    assert source.index("cursor++")<source.index("callback(new HprCueFire")
    assert source.index("attempted++;")<source.index("callback(new HprCueFire")
    assert source.index("uncertain=true")>source.index("callback(new HprCueFire")


def test_runner_serialized_no_automatic_replay_or_animator_mutation():
    source=RUNNER.read_text()
    for phrase in ("using UnityEngine.Events;","UnityEvent onDue",
                   "playOnStart=false","TryBegin()",
                   "ValidateSourceWithoutEffects","TrySnapshot",
                   "frozenCallbackRefs","clock.Advance",
                   "receiver.Invoke()","uncertainCallbackEffect",
                   "Debug.LogError","StopWithoutReplay","uncertainLogged","OnDisable","isActiveAndEnabled",
                   "Time.deltaTime",
                   "clock!=null","Already ran or running"):
        assert phrase in source,phrase
    for forbidden in ("UnityEditor","UnityEngine.Animator",
                      "AnimatorStateInfo","AnimationEvent",
                      "PlayerPrefs.Set","File.Write","AssetDatabase",
                      "new GameObject","SetParent("):
        assert forbidden not in source,forbidden
    assert source.index("clock=next;")<source.index("frozenCallbackRefs=callbacks;")


def test_inspector_is_source_readonly_and_explicit_about_limitations():
    source=INSPECTOR.read_text()
    for phrase in ("#if UNITY_EDITOR","CustomEditor",
                   "DrawDefaultInspector","ValidateSourceWithoutEffects",
                   "NOT synchronized to Animator",
                   "callback is ATTEMPTED",  # case-insensitive equivalent below
                   "uncertainCallbackEffect","MessageType.Warning",
                   "MessageType.Error","MessageType.Info"):
        assert phrase.lower() in source.lower(),phrase
    for forbidden in ("UnityEvent.Invoke","Advance(","TryBegin(",
                      "EditorSceneManager","SetDirty(","SaveAssets(",
                      "Undo.RecordObject","transform.position"):
        assert forbidden not in source,forbidden


def test_rights_competitor_provenance_and_no_false_buyer_release():
    private=(BUYER/"README.md").read_text()
    license=(BUYER/"LICENSE.md").read_text()
    ai=(BUYER/"ThirdPartyNotices.md").read_text()
    project=(PRODUCT/"README.md").read_text()
    for phrase in ("NOT A NATIVE UNITY EDITOR-ACCEPTED",
                   "NOT PUBLISHED","one catch-up update",
                   "UNCERTAIN","NOT synchronized",
                   "Play On Start","multiple callbacks",
                   "No persistent history",
                   "prior denied native"):
        assert phrase.lower() in (private+project).lower(),phrase
    assert "No commercial redistribution".lower() in license.lower()
    assert "OpenAI ChatGPT" in ai
    for competitor in ("Animation Events ($6.99",
                       "Animation Event Weaver ($25",
                       "Motion Events Pro"):
        assert competitor in project
    assert "net revenue" in project.lower() or "buyer demand" in project.lower()
    assert "no new 3D mesh" in project


def test_all_original_authored_qa_project_files_in_git():
    assert (QA/".gitignore").is_file()
    assert "!/*.csproj" in (QA/".gitignore").read_text()
    for name in ("ContractTests.csproj",
                 "RunnerContractTests.csproj","InspectorContractTests.csproj",
                 "CompileAgainstInstalledEditor.csproj",
                 "CompileAgainstInstalledRuntime.csproj"):
        p=QA/name
        assert p.is_file() and p.stat().st_size>80
        result=subprocess.run(["git","ls-files","--error-unmatch","--",
                               str(p.relative_to(ROOT))],cwd=ROOT,
                              capture_output=True,text=True)
        assert result.returncode==0,result.stderr
    for name in ("run_core_contract.sh","run_runner_contract.sh",
                 "run_inspector_contract.sh",
                 "run_installed_unity_source_compile.sh"):
        assert (QA/name).is_file()
    contents=(QA/"run_installed_unity_source_compile.sh").read_text()
    assert "2022.3.22f1" in contents and "6000.6.8f1" in contents
    assert "NOT_NATIVE_IMPORT" in contents


def test_original_market_product_does_not_take_over_other_producer_assets():
    prior=ROOT/"unity/tools/release/cargo_contact_sequence"
    assert prior.is_dir()
    old=ROOT/"unity/tools/release/timeline_signal_contract_audit"
    assert old.is_dir()
    assert "HprCargoContactPlanner" not in CORE.read_text()
    assert "HprTimelineSignalContractScan" not in CORE.read_text()
    assert not list(ASSETS.rglob("*.glb"))
    assert "ONE existing shared sales worker" in (PRODUCT/"README.md").read_text()
