"""Private source-only Unity Asset Store single-root staging versus native archive proof.

Synthetic archives in tmp_path are adversarial test inputs, never buyer files.
The two historical real Unity packages are read-only and optional on CI.
"""
import hashlib
import importlib.util
import io
import json
from pathlib import Path
import shutil
import tarfile

import pytest

ROOT=Path(__file__).resolve().parents[1]
QA=ROOT/"unity/tools/release/preflight_bundle/qa"

def load(name,filename):
    spec=importlib.util.spec_from_file_location(name,QA/filename)
    module=importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module

STAGE=load("hpr_stage_unified","stage_single_root_source.py")
LINEAGE=load("hpr_source_native_lineage","verify_unified_native_lineage.py")


def sha(raw):
    return hashlib.sha256(raw).hexdigest()


def prepared_stage(tmp_path):
    approved=tmp_path/"private"
    approved.mkdir()
    stage=approved/"new-root-only"
    data=STAGE.stage_source(stage,repo=ROOT,approved_root=approved)
    return stage,data


def make_archived_export(tmp_path,stage,mutate=None):
    """Make an intentionally synthetic unitypackage from historical source layout.

    Tests only; never represents an official Unity Editor ExportPackage receipt.
    """
    entries=json.loads((stage/"SOURCE_ONLY_SINGLE_ROOT_PROVENANCE.json").read_text())["original_source_rows"]
    by_asset={}
    for entry in entries:
        original=entry["original"].split("/Assets/",1)[1]
        key="Assets/"+original
        by_asset[key]=(stage/entry["staged"]).read_bytes()
    by_path={}
    for asset_path,meta_bytes in by_asset.items():
        if not asset_path.endswith(".meta"):
            continue
        payload_path=asset_path[:-5]
        match=STAGE.GUID_RE.findall(meta_bytes)
        assert len(match)==1
        guid=match[0].decode()
        data={
            "pathname":payload_path.encode(),
            "asset.meta":meta_bytes,
        }
        if payload_path in by_asset:
            data["asset"]=by_asset[payload_path]
        by_path[guid]=data
    assert len(by_path)==20
    if mutate:
        mutate(by_path)
    output=tmp_path/"synthetic-test-only.unitypackage"
    with tarfile.open(output,"w:gz") as stream:
        for guid,values in sorted(by_path.items()):
            for kind,data in sorted(values.items()):
                info=tarfile.TarInfo(guid+"/"+kind)
                info.size=len(data)
                stream.addfile(info,io.BytesIO(data))
    return output


def test_historical_native_lineage_synthetic_four_original_roots(tmp_path):
    stage,data=prepared_stage(tmp_path)
    original=make_archived_export(tmp_path,stage)
    result=LINEAGE.verify(stage,{"synthetic_fixture_not_native":original})
    assert result["one_root"]=="Assets/HPRProjectPreflightSuite"
    assert result["status"]=="SINGLE_ROOT_SOURCE_PROVENANCE_PASS_NATIVE_REVIEW_REQUIRED"
    assert result["source_stage_not_native_export_or_buyer_acceptance"] is True
    native=result["native_archives"]["synthetic_fixture_not_native"]
    assert native["assets_in_original_native_export"]==20
    assert native["original_guids_and_meta_bytes_identical"] is True
    assert native["source_files_changed_since_native_acceptance"]==[]
    assert len(native["unchanged_file_payloads"])==12
    assert len(native["original_four_top_level_roots"])==4
    assert any("private" in text.lower() for text in result["seller_release_gates"])
    assert not (stage/"Assets/HPRInputReadiness").exists()


def test_detects_changed_original_source_but_does_not_falsely_certify_it(tmp_path):
    stage,_=prepared_stage(tmp_path)
    def mutate(rows):
        item=next(v for v in rows.values() if v["pathname"]==
                  b"Assets/HPRProjectPreflight/Editor/HprProjectPreflightWindow.cs")
        item["asset"]+=b"\n// deliberately changed historical asset bytes\n"
    original=make_archived_export(tmp_path,stage,mutate)
    outcome=LINEAGE.verify(stage,{"synthetic":original})["native_archives"]["synthetic"]
    assert outcome["source_files_changed_since_native_acceptance"]==[
        "Assets/HPRProjectPreflight/Editor/HprProjectPreflightWindow.cs"
    ]
    assert outcome["original_guids_and_meta_bytes_identical"] is True


def test_rejects_changed_original_unity_guid_metadata_even_with_forged_manifest(tmp_path):
    stage,_=prepared_stage(tmp_path)
    original=make_archived_export(tmp_path,stage)
    meta=stage/"Assets/HPRProjectPreflightSuite/HPRInputReadiness/Editor/HprInputReadinessAudit.cs.meta"
    # A malicious stage can edit a copied .meta GUID and its own reported SHA.
    content=meta.read_bytes()
    guid=STAGE.GUID_RE.findall(content)[0]
    changed=b"a"*32 if guid!=b"a"*32 else b"b"*32
    meta.write_bytes(content.replace(guid,changed))
    manifest=stage/"SOURCE_ONLY_SINGLE_ROOT_PROVENANCE.json"
    data=json.loads(manifest.read_text())
    for row in data["original_source_rows"]:
        if row["staged"]==str(meta.relative_to(stage)):
            row["sha256_original_and_staged"]=sha(meta.read_bytes())
            row["original_meta_guid"]=changed.decode()
    manifest.write_text(json.dumps(data))
    with pytest.raises(LINEAGE.LineageError,match="Original native GUID or importer metadata changed"):
        LINEAGE.verify(stage,{"synthetic":original})


def test_tampered_source_staging_not_authorized_even_if_native_archive_is_original(tmp_path):
    stage,_=prepared_stage(tmp_path)
    original=make_archived_export(tmp_path,stage)
    payload=stage/"Assets/HPRProjectPreflightSuite/HPRInputReadiness/Editor/HprInputReadinessAudit.cs"
    payload.write_bytes(payload.read_bytes()+b"\n// unauthorized source drift")
    with pytest.raises(LINEAGE.LineageError,match="Staged original bytes differ"):
        LINEAGE.verify(stage,{"synthetic":original})


def test_rejects_symlinked_source_or_extra_nonroot_folder(tmp_path):
    stage,_=prepared_stage(tmp_path)
    original=make_archived_export(tmp_path,stage)
    one=stage/"Assets/HPRProjectPreflightSuite/HPRAnimatorContract/README.md"
    original_data=one.read_bytes()
    one.unlink();one.symlink_to(ROOT/"unity/tools/release/animator_contract_audit/Assets/HPRAnimatorContract/README.md")
    with pytest.raises(LINEAGE.LineageError,match="ordinary"):
        LINEAGE.verify(stage,{"synthetic":original})
    one.unlink();one.write_bytes(original_data)
    (stage/"Assets/UnexpectedSecondRoot").mkdir()
    with pytest.raises(LINEAGE.LineageError,match="multiple vendor top-level roots"):
        LINEAGE.verify(stage,{"synthetic":original})


def test_rejects_duplicate_metadata_inside_archive(tmp_path):
    stage,_=prepared_stage(tmp_path)
    original=make_archived_export(tmp_path,stage)
    duplicated=tmp_path/"duplicate-assets.unitypackage"
    with tarfile.open(original,"r:gz") as source,tarfile.open(duplicated,"w:gz") as output:
        entries=[(entry.name,source.extractfile(entry).read()) for entry in source]
        for name,data in entries+entries[:1]:
            info=tarfile.TarInfo(name);info.size=len(data)
            output.addfile(info,io.BytesIO(data))
    with pytest.raises(LINEAGE.LineageError,match="Duplicate Unity archive member"):
        LINEAGE.read_original_archive(duplicated)


def test_rejects_false_native_export_if_missing_required_asset(tmp_path):
    stage,_=prepared_stage(tmp_path)
    def mutate(rows):
        removed=next(k for k,v in rows.items() if
                     v["pathname"]==b"Assets/HPRAnimatorContract/README.md")
        rows.pop(removed)
    path=make_archived_export(tmp_path,stage,mutate)
    with pytest.raises(LINEAGE.LineageError,match="twenty original assets"):
        LINEAGE.read_original_archive(path)


def test_provenance_schema_and_cli_are_not_buyer_acceptance_claims():
    data=(QA/"verify_unified_native_lineage.py").read_text()
    assert "source_stage_not_native_export_or_buyer_acceptance" in data
    assert "SINGLE_ROOT_SOURCE_PROVENANCE_PASS_NATIVE_REVIEW_REQUIRED" in data
    assert "Original native GUID or importer metadata changed" in data
    assert ".unitypackage" in data
    assert "not a Unity Editor exported .unitypackage" in data


NATIVE_ROOT=Path("/data/var/marketplace-account-setup/unity-producer-current/wave150-render-readiness")
NATIVE={
    "unity2022":NATIVE_ROOT/"licensed-bundle-unity2022/HPR_Project_Preflight_Four_Module_PRIVATE.unitypackage",
    "unity6000":NATIVE_ROOT/"licensed-bundle-unity6000/HPR_Project_Preflight_Four_Module_PRIVATE.unitypackage",
}


@pytest.mark.skipif(not all(p.is_file() for p in NATIVE.values()),
                    reason="Private native-accepted historical Unity archives not mounted; cannot claim native lineage")
def test_actual_two_native_accepted_historical_archives_are_not_modified(tmp_path):
    expected={
        "unity2022":"558ff87435ad4093d7882d5737c83b5436e1147327e5ed9c86436f83e7ca43b3",
        "unity6000":"5ac28994b8c5734350c1c13f6306c4b6b1081514da57ad34e2e5309c8774be1d",
    }
    before={k:LINEAGE.sha256(p) for k,p in NATIVE.items()}
    assert before==expected
    stage,_=prepared_stage(tmp_path)
    result=LINEAGE.verify(stage,NATIVE)
    for _,v in result["native_archives"].items():
        assert v["assets_in_original_native_export"]==20
        assert v["original_guids_and_meta_bytes_identical"]
        assert len(v["unchanged_file_payloads"])==5
        assert v["source_files_changed_since_native_acceptance"]==[
            "Assets/HPRAnimatorContract/README.md",
            "Assets/HPRInputReadiness/README.md",
            "Assets/HPRProjectPreflight/Editor/HprProjectPreflightWindow.cs",
            "Assets/HPRProjectPreflight/README.md",
            "Assets/HPRProjectPreflight/ThirdPartyNotices.md",
            "Assets/HPRRenderReadiness/Editor/HprRenderReadinessAudit.cs",
            "Assets/HPRRenderReadiness/README.md"
        ]
    assert {k:LINEAGE.sha256(p) for k,p in NATIVE.items()}==expected
