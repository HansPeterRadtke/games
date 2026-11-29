"""New first-party Unity warehouse junction package source/metadata/rights audit.

This is source-only: no native Unity import, actual robot or physics tests.
"""
from pathlib import Path
import hashlib
import re
import subprocess

ROOT=Path(__file__).resolve().parents[1]
PRODUCT=ROOT/"unity/tools/release/warehouse_junction_scheduler"
ASSETS=PRODUCT/"Assets"
VENDOR=ASSETS/"HPRWarehouseJunction"
QA=PRODUCT/"qa"
CORE=VENDOR/"Runtime/HprWarehouseJunctionCore.cs"
AUTHOR=VENDOR/"Runtime/HprWarehouseJunctionAuthoring.cs"
SAMPLE=VENDOR/"Runtime/HprWarehouseJunctionExamples.cs"
INSPECTOR=VENDOR/"Editor/HprWarehouseJunctionInspector.cs"

def test_original_package_buyer_root_has_only_authorized_runtime_and_editor_sources():
    sources={str(p.relative_to(VENDOR)) for p in VENDOR.rglob("*.cs")}
    assert sources=={
        "Runtime/HprWarehouseJunctionCore.cs",
        "Runtime/HprWarehouseJunctionAuthoring.cs",
        "Runtime/HprWarehouseJunctionExamples.cs",
        "Editor/HprWarehouseJunctionInspector.cs",
    }
    docs={p.name for p in VENDOR.glob("*.md")}
    assert docs=={"README.md","LICENSE.md","ThirdPartyNotices.md"}
    assert not (VENDOR/"qa").exists()
    assert not list(VENDOR.rglob("*.dll"))
    assert not list(VENDOR.rglob("*.unitypackage"))
    assert not list(VENDOR.rglob("*.blend"))
    assert not list(VENDOR.rglob("*.glb"))
    assert not (VENDOR/"Editor/HprWarehouseJunctionNativeQa.cs").exists()


def test_unique_firstparty_meta_guids_and_exact_asset_count():
    metas=list(ASSETS.rglob("*.meta"))+[PRODUCT/"Assets.meta"]
    assert len(metas)==11
    all_guids=[]
    for m in metas:
        assert m.is_file(),m
        match=re.search(r"(?m)^guid: ([0-9a-f]{32})$",m.read_text())
        assert match,m
        all_guids.append(match.group(1))
    assert len(set(all_guids))==len(all_guids)
    others=set()
    for p in PRODUCT.parent.rglob("*.meta"):
        if PRODUCT in p.parents:
            continue
        m=re.search(r"(?m)^guid: ([0-9a-f]{32})$",p.read_text(errors="replace"))
        if m:others.add(m.group(1))
    assert not(set(all_guids)&others)
    for source in VENDOR.rglob("*"):
        if source.is_file() and source.suffix!=".meta":
            assert Path(str(source)+".meta").is_file(),source
    assert max(len(str(p.relative_to(ASSETS))) for p in ASSETS.rglob("*") if p.is_file())<150


def test_runtime_core_does_not_silently_lose_atomicity_or_scope():
    text=CORE.read_text()
    for item in (
        "MaxHorizonTicks = 128","MaxSearchBranches = 25000",
        "MaxRequests = 24","MaxRouteNodes = 32",
        "SCHEDULED_WITH_LIMITS","REVIEW_REQUIRED","INCOMPLETE",
        "HprJunctionLane","HprVehicleRoute","conflictZone",
        "UndirectedLane(","WaitSlots(","MoveSlots(",
        "provisional","CheckSchedule(","bookings=planned",
        "no safety result established","NOT a proof",
        "physical","robot safety certification",
    ):
        assert item in text,item
    for unsafe in ("UnityEditor","AssetDatabase","UnityWebRequest",
                   "WebClient(","HttpClient(","File.Write","File.Delete(",
                   "DestroyImmediate","Transform.position","Rigidbody.AddForce"):
        assert unsafe not in text,unsafe


def test_authoring_and_inspector_are_readonly_and_not_buyer_claiming_motion():
    author=AUTHOR.read_text()
    inspector=INSPECTOR.read_text()
    for item in ("DisallowMultipleComponent","SerializeField",
                 "EvaluateReadOnly","HprWarehouseJunctionScheduler.Schedule(",
                 "LastReport","evaluateAtStart"):
        assert item in author,item
    assert "UnityEditor" not in author
    assert "void InvalidateReport()" in author
    assert "lastReport=null;" in author
    assert "if(DrawDefaultInspector())" in inspector
    assert "component.InvalidateReport();" in inspector
    for item in ("#if UNITY_EDITOR","CustomEditor",
                 "Evaluate explicit routes (read only)",
                 "DrawDefaultInspector","EditorGUILayout.HelpBox",
                 "EditorGUILayout.BeginScrollView",
                 "MaxPreviewVehicles","MaxPreviewSteps"):
        assert item in inspector,item
    for unsafe in ("AssetDatabase.SaveAssets","PrefabUtility.SaveAsPrefabAsset",
                   "File.Write","File.Delete","UnityWebRequest","SceneManager.LoadScene",
                   "transform.position","AddForce","SetPositionAndRotation"):
        assert unsafe not in inspector+author,unsafe


def test_inmemory_sample_has_original_expected_two_crossing_reservations():
    sample=SAMPLE.read_text()
    for item in ("EvaluateCrossingExample","AMR_EAST","AMR_SOUTH",
                 "durationTicks=2","durationTicks=1","conflictZone=\"JUNCTION\""):
        assert item in sample,item
    assert "UnityEditor" not in sample
    assert "MonoBehaviour" not in sample
    assert "File.Write" not in sample


def test_original_private_docs_do_not_claim_real_robot_or_unverified_sale():
    readme=(VENDOR/"README.md").read_text()
    license=(VENDOR/"LICENSE.md").read_text()
    source=(PRODUCT/"README.md").read_text()
    notice=(VENDOR/"ThirdPartyNotices.md").read_text()
    for scope in ("NOT PUBLISHED","NOT NATIVE UNITY-ACCEPTED",
                  "NOT BUYER-READY","PRIVATE EVALUATION","physical",
                  "conflictZone","NOT a physical"):
        assert scope.lower() in (readme+license+source+notice).lower(),scope
    assert "OpenAI ChatGPT" in notice
    assert "rights" in license.lower()
    assert "Realistic Traffic Controller" in source
    assert "ISmart 2 Car Traffic System" in source
    assert "AstarIT Traffic CA" in source
    assert "Modular Conveyor Belt System" in source
    assert "HprWarehouseJunctionExamples.EvaluateCrossingExample" in readme
    assert "External code modifying graph definitions must call InvalidateReport" in readme


def test_private_qa_runner_and_real_installed_editor_compilation_are_tracked():
    assert (QA/".gitignore").read_text().find("!/*.csproj")>=0
    for name in ("ContractTests.csproj","GuiContractTests.csproj",
                 "CompileAgainstInstalledEditor.csproj",
                 "CompileAgainstRuntimeSource.csproj"):
        p=QA/name
        assert p.is_file() and p.stat().st_size>50
        tracked=subprocess.run(
            ["git","ls-files","--error-unmatch","--",str(p.relative_to(ROOT))],
            cwd=ROOT,text=True,capture_output=True)
        assert tracked.returncode==0,tracked.stderr
    for version in ("2022.3.22f1","6000.6.8f1"):
        assert version in (QA/"run_installed_unity_source_compile.sh").read_text()
    assert "HprWarehouseJunctionNativeQa.cs" in (
        QA/"CompileAgainstInstalledEditor.csproj").read_text()
    assert "UNEXECUTED" in (QA/"HprWarehouseJunctionNativeQa.cs").read_text()
    assert "150 deterministic random" in (QA/"README.md").read_text()
    assert "InvalidateReport" in (VENDOR/"Runtime/HprWarehouseJunctionAuthoring.cs").read_text()
    gui=(QA/"GuiContractTests.cs").read_text()
    assert "editing a serialized route must invalidate prior success immediately" in gui
    assert "Some legs" in gui
    assert "Some vehicles" in gui
    assert "GuiContractTests.csproj" in (QA/"run_gui_contract.sh").read_text()
    assert (QA/"GuiContractTests.csproj").is_file()


def test_no_new_3d_asset_and_3d_place_is_separate_producer():
    assert not list(ASSETS.rglob("*.glb"))
    assert not list(ASSETS.rglob("*.fbx"))
    assert "general 3D producer" in (PRODUCT/"README.md").read_text()
    assert (ASSETS/"HPRWarehouseJunction").is_dir()
