"""Real-source and negative QA for private one-root onboarding-corrected candidate.

These source tests do NOT imply native Unity Editor installation or buyer rights.
"""
from pathlib import Path
import hashlib
import importlib.util
import json
import sys
import shutil
import subprocess

import pytest

REPO=Path(__file__).resolve().parents[1]
QA=REPO/"unity/tools/release/preflight_bundle/qa"
sys.path.insert(0,str(QA))
import stage_single_root_source as ORIGINAL
import prepare_single_root_buyer_docs as DOCS
import verify_single_root_buyer_docs as VERIFY

def digest(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()

@pytest.fixture()
def stages(tmp_path):
    private=tmp_path/"private"
    private.mkdir()
    v1=private/"source"
    v2=private/"corrected"
    ORIGINAL.stage_source(v1,repo=REPO,approved_root=private)
    return private,v1,v2

def produce(stages):
    root,base,stage=stages
    result=DOCS.create_stage(base,stage,approved_root=root,repo=REPO)
    return base,stage,result

def test_exact_three_documentation_corrections_and_new_firstparty_guide(stages):
    base,stage,produced=produce(stages)
    report=VERIFY.audit(base,stage)
    assert report["status"]=="ONE_ROOT_BUYER_DOCS_SOURCE_PASS_NATIVE_ACCEPTANCE_UNVERIFIED"
    assert report["original_unity_guid_count"]==20
    assert report["original_editor_sources_byte_identical"]==4
    assert len(report["revised_readmes"])==3
    assert report["actual_staged_file_count"]==35
    assert report["largest_unity_path"]<150
    assert produced["new_guide_guid"]!=produced["new_root_guid"]
    assert not (stage/"Assets/HPRInputReadiness").exists()
    assert (stage/"Assets/HPRProjectPreflightSuite/START_HERE.md").exists()
    guide=(stage/"Assets/HPRProjectPreflightSuite/START_HERE.md").read_text()
    assert "Tools > HPR > Project Preflight Bundle" in guide
    assert "NOT been exported from" in guide
    assert "old four-root" in guide.lower()
    assert "NO_ISSUES_IN_CHECKED_CONTRACTS" in guide
    assert not list(stage.rglob("*.unitypackage"))
    assert "NOT" in produced["status"]
    assert not (stage/"Assets/HPRProjectPreflightSuite/Samples").exists()

def test_original_unity_scripts_metadata_and_existing_package_not_changed(stages):
    base,stage,_=produce(stages)
    for name in ("HPRInputReadiness","HPRAnimatorContract","HPRRenderReadiness","HPRProjectPreflight"):
        script_dir=stage/"Assets/HPRProjectPreflightSuite"/name/"Editor"
        assert len(list(script_dir.glob("*.cs")))==1
        source_script=next(script_dir.glob("*.cs"))
        old_script=base/source_script.relative_to(stage)
        assert digest(source_script)==digest(old_script)
    original_docs={
        rel for rel in (str(p.relative_to(base)) for p in (base/"Assets").rglob("*.md"))
    }
    assert original_docs
    assert VERIFY.audit(base,stage)["original_editor_sources_byte_identical"]==4

def test_refuses_overwrite_existing_dir_and_preserves_owner_sentinel(stages):
    root,base,stage=stages
    stage.mkdir()
    file=stage/"original-owner-file.txt"
    file.write_text("original retained")
    with pytest.raises(ORIGINAL.StageError,match="overwrite"):
        DOCS.create_stage(base,stage,approved_root=root,repo=REPO)
    assert file.read_text()=="original retained"
    with pytest.raises(ORIGINAL.StageError):
        DOCS.create_stage(base,base,approved_root=root,repo=REPO)
    assert (base/"SOURCE_ONLY_SINGLE_ROOT_PROVENANCE.json").exists()

def test_rejects_symlink_source_and_extra_unverified_original(stages):
    root,base,stage=stages
    file=base/"Assets/HPRProjectPreflightSuite/HPRProjectPreflight/README.md"
    original=file.read_bytes()
    file.unlink()
    file.symlink_to(REPO/"unity/tools/release/preflight_bundle/Assets/HPRProjectPreflight/README.md")
    with pytest.raises(ORIGINAL.StageError):
        DOCS.create_stage(base,stage,approved_root=root,repo=REPO)
    assert not stage.exists()
    file.unlink();file.write_bytes(original)
    extra=base/"Assets/HPRProjectPreflightSuite/UNVERIFIED_EXTRA.md"
    extra.write_text("wrongly included extra")
    with pytest.raises(ORIGINAL.StageError,match="unverified extra/missing"):
        DOCS.create_stage(base,stage,approved_root=root,repo=REPO)
    assert not stage.exists()

def test_rejects_changed_input_script_and_original_meta_before_output(stages):
    root,base,stage=stages
    file=base/"Assets/HPRProjectPreflightSuite/HPRInputReadiness/Editor/HprInputReadinessAudit.cs"
    original=file.read_bytes()
    file.write_bytes(original+b"\n// drift")
    with pytest.raises(ORIGINAL.StageError,match="diverges"):
        DOCS.create_stage(base,stage,approved_root=root,repo=REPO)
    file.write_bytes(original)
    meta=base/"Assets/HPRProjectPreflightSuite/HPRAnimatorContract/Editor.meta"
    before=meta.read_bytes()
    meta.write_bytes(before.replace(ORIGINAL.GUID_RE.findall(before)[0],b"b"*32))
    with pytest.raises(ORIGINAL.StageError):
        DOCS.create_stage(base,stage,approved_root=root,repo=REPO)
    assert not stage.exists()

def test_rejects_new_guide_metadata_guid_tamper(stages):
    base,stage,_=produce(stages)
    meta=stage/"Assets/HPRProjectPreflightSuite/START_HERE.md.meta"
    raw=meta.read_bytes()
    meta.write_bytes(raw.replace(DOCS.HERE_GUID.encode(),b"d"*32))
    with pytest.raises(VERIFY.VerifyError,match="Buyer quickstart"):
        VERIFY.audit(base,stage)

def test_rejects_source_changes_even_when_stage_manifest_hash_is_forged(stages):
    base,stage,_=produce(stages)
    file=stage/"Assets/HPRProjectPreflightSuite/HPRInputReadiness/Editor/HprInputReadinessAudit.cs"
    file.write_bytes(file.read_bytes()+b"\n// unacceptable code change")
    manifest=stage/"SOURCE_ONLY_DOCUMENTATION_PROVENANCE.json"
    data=json.loads(manifest.read_text())
    for row in data["source_rows"]:
        if row["staged"]==str(file.relative_to(stage)):
            row["staged_sha256"]=digest(file)
    manifest.write_text(json.dumps(data))
    with pytest.raises(VERIFY.VerifyError,match="outside allowed README"):
        VERIFY.audit(base,stage)

def test_rejects_unexpected_readme_changes_even_with_forged_matching_hashes(stages):
    base,stage,_=produce(stages)
    file=stage/"Assets/HPRProjectPreflightSuite/HPRAnimatorContract/README.md"
    file.write_bytes(file.read_bytes()+b"\nUnapproved misleading sales claim.\n")
    manifest=stage/"SOURCE_ONLY_DOCUMENTATION_PROVENANCE.json"
    data=json.loads(manifest.read_text())
    for row in data["source_rows"]:
        if row["staged"]==str(file.relative_to(stage)):
            row["staged_sha256"]=digest(file)
    for key in data["changed_original_readmes"]:
        if key==str(file.relative_to(stage)):
            data["changed_original_readmes"][key]["new_sha256"]=digest(file)
    manifest.write_text(json.dumps(data))
    with pytest.raises(VERIFY.VerifyError,match="exact buyer README"):
        VERIFY.audit(base,stage)

def test_rejects_new_unreviewed_assets_and_second_root(stages):
    base,stage,_=produce(stages)
    rogue=stage/"Assets/HPRProjectPreflightSuite/Bad.cs"
    rogue.write_text("unknown code")
    with pytest.raises(VERIFY.VerifyError,match="Extra or missing"):
        VERIFY.audit(base,stage)
    rogue.unlink()
    (stage/"Assets/SecondVendor").mkdir()
    with pytest.raises(VERIFY.VerifyError,match="single-root"):
        VERIFY.audit(base,stage)

def test_input_buyer_documentation_is_not_edited_without_reason(stages):
    base,stage,report=produce(stages)
    p="Assets/HPRProjectPreflightSuite/HPRInputReadiness/README.md"
    assert (base/p).read_bytes()==(stage/p).read_bytes()
    assert all("README.md" in name for name in report["changed_original_readmes"])

NATIVE_BASE=Path("/data/var/marketplace-account-setup/unity-producer-current/wave150-render-readiness")
NATIVE={
    "2022":NATIVE_BASE/"licensed-bundle-unity2022/HPR_Project_Preflight_Four_Module_PRIVATE.unitypackage",
    "6000":NATIVE_BASE/"licensed-bundle-unity6000/HPR_Project_Preflight_Four_Module_PRIVATE.unitypackage",
}
@pytest.mark.skipif(not all(p.is_file() for p in NATIVE.values()),
                    reason="Private native-exported source reference packages absent")
def test_real_accepted_unity2022_and_unity6000_lineage_is_preserved(stages):
    old_sha={k:digest(p) for k,p in NATIVE.items()}
    assert old_sha["2022"]=="558ff87435ad4093d7882d5737c83b5436e1147327e5ed9c86436f83e7ca43b3"
    assert old_sha["6000"]=="5ac28994b8c5734350c1c13f6306c4b6b1081514da57ad34e2e5309c8774be1d"
    base,stage,_=produce(stages)
    checked=VERIFY.audit(base,stage,NATIVE)
    expected=[
        "Assets/HPRAnimatorContract/README.md",
        "Assets/HPRInputReadiness/README.md",
        "Assets/HPRProjectPreflight/Editor/HprProjectPreflightWindow.cs",
        "Assets/HPRProjectPreflight/README.md",
        "Assets/HPRProjectPreflight/ThirdPartyNotices.md",
        "Assets/HPRRenderReadiness/Editor/HprRenderReadinessAudit.cs",
        "Assets/HPRRenderReadiness/README.md",
    ]
    for name,info in checked["native_archive_lineage"].items():
        assert info["historical_assets"]==20
        assert info["original_guid_meta_unchanged"]
        assert info["changed_content_since_native_acceptance"]==expected
    assert old_sha=={k:digest(p) for k,p in NATIVE.items()}

def test_qa_files_are_tracked_before_publishing():
    for name in ("prepare_single_root_buyer_docs.py","verify_single_root_buyer_docs.py"):
        file=QA/name
        assert file.is_file()
        ret=subprocess.run(["git","ls-files","--error-unmatch","--",str(file.relative_to(REPO))],
                           cwd=REPO,text=True,capture_output=True)
        assert ret.returncode==0,ret.stderr
