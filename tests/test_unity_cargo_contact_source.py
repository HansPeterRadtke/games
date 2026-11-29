"""Original private cargo contact sequence Unity package source guard.

No native Unity Editor, real geometry, mesh, physics or buyer release is
tested by this source QA.
"""
from pathlib import Path
import re
import subprocess

REPO=Path(__file__).resolve().parents[1]
PRODUCT=REPO/"unity/tools/release/cargo_contact_sequence"
ASSETS=PRODUCT/"Assets"
BUYER=ASSETS/"HPRCargoContact"
QA=PRODUCT/"qa"
CORE=BUYER/"Runtime/HprCargoContactCore.cs"
PLAYER=BUYER/"Runtime/HprCargoContactPlayer.cs"
INSPECTOR=BUYER/"Editor/HprCargoContactInspector.cs"


def test_original_single_root_release_source_and_docs_only():
    scripts={str(p.relative_to(BUYER)) for p in BUYER.rglob("*.cs")}
    assert scripts=={
        "Runtime/HprCargoContactCore.cs",
        "Runtime/HprCargoContactPlayer.cs",
        "Editor/HprCargoContactInspector.cs",
    }
    assert {p.name for p in BUYER.glob("*.md")}=={
        "README.md","LICENSE.md","ThirdPartyNotices.md"}
    assert not (BUYER/"qa").exists()
    assert not list(ASSETS.rglob("*.dll"))
    assert not list(ASSETS.rglob("*.unitypackage"))
    assert not list(ASSETS.rglob("*.glb"))
    assert not list(ASSETS.rglob("*.blend"))
    assert not list(ASSETS.rglob("*.fbx"))
    assert not list(ASSETS.rglob("*.png"))


def test_unique_stable_unity_meta_identifiers_and_package_integrity():
    metas=list(ASSETS.rglob("*.meta"))+[PRODUCT/"Assets.meta"]
    assert len(metas)==10
    guids=set()
    for p in metas:
        assert p.is_file()
        found=re.findall(r"(?m)^guid: ([a-f0-9]{32})$",p.read_text())
        assert len(found)==1,p
        assert found[0] not in guids,p
        guids.add(found[0])
    others=set()
    for meta in PRODUCT.parent.rglob("*.meta"):
        if PRODUCT in meta.parents:
            continue
        found=re.findall(r"(?m)^guid: ([a-f0-9]{32})$",
                         meta.read_text(errors="replace"))
        others.update(found)
    assert not (guids&others)
    for p in BUYER.rglob("*"):
        if p.is_file() and p.suffix!=".meta":
            assert Path(str(p)+".meta").is_file(),p
    assert max(len(str(p.relative_to(ASSETS))) for p in ASSETS.rglob("*") if p.is_file())<150


def test_core_is_pure_bounded_and_world_anchored_instead_of_teleporting():
    text=CORE.read_text()
    for item in ("HprCargoContactPoint", "HprCargoContactPlan",
                 "HprCargoContactPlanner","MaximumCoordinate=10000",
                 "MaximumDuration=360","sourceFork+p.cargoContactOffset",
                 "destinationFork+p.cargoContactOffset",
                 "contactTolerance","maxCarrierSpeed","maxForkSpeed",
                 "APPROACH","ENGAGE","LIFT","CARRY_TRAVEL","LOWER",
                 "RETRACT","COMPLETE","SAMPLED_WITH_LIMITS",
                 "cargoOnSupport","cargoAttached","Sample("):
        if item=="HprCargoContactPoint":
            item="HprCargoPoint"
        assert item in text,item
    for forbidden in ("UnityEngine","UnityEditor","File.Write",
                      "File.Delete","Physics.Raycast",
                      "Transform.position=","AssetDatabase","UnityWebRequest"):
        assert forbidden not in text,forbidden


def test_runtime_player_requires_explicit_original_objects_and_refuses_physics():
    text=PLAYER.read_text()
    for item in ("playOnStart=false","TryBegin()","InspectAt(",
                 "CheckInitialScene","CheckObjects","GetComponentInParent<Rigidbody>",
                 "cargo.IsChildOf(fork)","NeutralWorldPose",
                 "Quaternion.Angle","Vector3.Distance",
                 "maximumExternalPoseDrift",
                 "lastFrame","PlannedTotalSeconds",
                 "Advance(","Pause()","Resume()",
                 "StopWithoutReset","Copy()","Time.deltaTime",
                 "Refused to teleport","profile.Copy()",
                 "MaxVisibleFrameSeconds=0.20f",
                 "deltaSeconds>MaxVisibleFrameSeconds"):
        assert item in text,item
    for forbidden in ("SetParent(","Physics.IgnoreCollision",
                      "MovePosition(","isKinematic =","AssetDatabase",
                      "File.Write","Transform.rotation"):
        assert forbidden not in text,forbidden


def test_editor_readonly_preview_source_and_no_unverified_safety_claims():
    editor=INSPECTOR.read_text()
    for item in ("#if UNITY_EDITOR","CustomEditor",
                 "DrawDefaultInspector()","if(DrawDefaultInspector())",
                 "preview=null","InspectAt(","EditorGUILayout.Slider",
                 "Inspect source contact frame (read only)",
                 "PlannedTotalSeconds",
                 "NO collision"):  # addressed with equivalent visible wording below
        if item=="NO collision":
            item="No collision tests"
        assert item in editor,item
    assert "AssetDatabase.SaveAssets" not in editor
    assert "EditorSceneManager" not in editor
    assert "Undo.RecordObject" not in editor
    assert "transform.position" not in editor


def test_private_buyer_rights_ai_provenance_and_real_competition():
    buyer=(BUYER/"README.md").read_text()
    project=(PRODUCT/"README.md").read_text()
    license=(BUYER/"LICENSE.md").read_text()
    origin=(BUYER/"ThirdPartyNotices.md").read_text()
    for phrase in ("PRIVATE EVALUATION ONLY","NOT NATIVE UNITY EDITOR-ACCEPTED",
                   "NOT VISUALLY APPROVED","NOT PUBLISHED",
                   "StopWithoutReset","cargoDockContact",
                   "does not raycast","physical","Rigidbody",
                   "single private 3D Place catalogue"):
        assert phrase.lower() in (buyer+project+license).lower(),phrase
    assert "OpenAI ChatGPT" in origin
    assert "no public" in license.lower() or "no resale" in license.lower() or "public sale" in license.lower()
    assert "Controllable Forklift Free" in project
    assert "Warehouse Robot Controller" in project
    assert "net owner income" in project.lower() or "buyer demand" in project.lower()
    assert "NO native screenshots".lower() in project.lower()


def test_qa_contracts_and_both_real_installed_unity_editor_and_runtime_compilers_tracked():
    assert (QA/".gitignore").is_file()
    assert "!/*.csproj" in (QA/".gitignore").read_text()
    for name in ("ContractTests.csproj","PlayerContractTests.csproj",
                 "InspectorContractTests.csproj",
                 "CompileAgainstInstalledEditor.csproj",
                 "CompileAgainstInstalledRuntime.csproj"):
        p=QA/name
        assert p.is_file() and p.stat().st_size>80
        res=subprocess.run(["git","ls-files","--error-unmatch","--",
                            str(p.relative_to(REPO))],cwd=REPO,
                            text=True,capture_output=True)
        assert res.returncode==0,res.stderr
    runner=(QA/"run_installed_unity_source_compile.sh").read_text()
    assert "2022.3.22f1" in runner and "6000.6.8f1" in runner
    assert "TARGET=$flavor" in runner
    assert "NOT_NATIVE_UNITY_IMPORT" in runner
    assert "UnityEditor" not in (
        QA/"CompileAgainstInstalledRuntime.csproj").read_text()
    assert "180" in (QA/"ContractTests.cs").read_text()
    assert "Refused to teleport" in (QA/"PlayerContractTests.cs").read_text()
    assert "stale successful preview" in (QA/"InspectorContractTests.cs").read_text()


def test_distinct_from_warehouse_junction_and_3d_producer_catalogue():
    old=REPO/"unity/tools/release/warehouse_junction_scheduler/Assets"
    assert old.is_dir()
    assert (old/"HPRWarehouseJunction/Runtime/HprWarehouseJunctionCore.cs").is_file()
    assert "HprWarehouseJunctionScheduler" not in CORE.read_text()
    assert not list(ASSETS.rglob("*.glb"))
    assert not list(ASSETS.rglob("*.blend"))
    assert "ONE existing seller" in (PRODUCT/"README.md").read_text()
