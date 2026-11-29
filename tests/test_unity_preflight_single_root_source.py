"""Private one-root Project Preflight staging and Asset Store packaging correction.

No actual Unity Editor is launched. The original native-accepted packages
are never rewritten or accepted for public distribution by these tests.
"""
import hashlib
import importlib.util
import json
from pathlib import Path
import shutil
import subprocess

import pytest

REPO=Path(__file__).resolve().parents[1]
SCRIPT=REPO/"unity/tools/release/preflight_bundle/qa/stage_single_root_source.py"
SPEC=importlib.util.spec_from_file_location("hpr_unified_source_stage",SCRIPT)
STAGE=importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(STAGE)


def sha(file):
    return hashlib.sha256(file.read_bytes()).hexdigest()


def test_one_root_authentic_unmodified_source_and_guid_staging(tmp_path):
    root=tmp_path/"private"
    root.mkdir()
    out=root/"one-new-candidate"
    original_sources=[]
    for module, vendor in STAGE.VENDOR_MODULES:
        folder=REPO/"unity/tools/release"/module/"Assets"
        original_sources += list(folder.rglob("*.meta"))
        original_sources += list(folder.rglob("*.cs"))
    original_sha={str(p):sha(p) for p in original_sources}
    doc=STAGE.stage_source(out,repo=REPO,approved_root=root)
    assert doc["status"]=="SOURCE_ONLY_STAGE_NOT_NATIVE_TESTED_NOT_PUBLISHED"
    assert doc["one_package_root"]=="Assets/HPRProjectPreflightSuite"
    assert doc["original_meta_files"]==20
    assert doc["original_asset_files"]==12
    assert doc["staged_file_total"]==33
    assert len(doc["original_source_rows"])==32
    assert STAGE.NEW_ROOT_GUID==doc["added_one_root_guid"]
    assert STAGE.NEW_ROOT_GUID not in {x["original_meta_guid"] for x in doc["original_source_rows"]}
    assets=out/"Assets"
    assert [x.name for x in assets.iterdir() if x.is_dir()]==["HPRProjectPreflightSuite"]
    assert (assets/"HPRProjectPreflightSuite.meta").is_file()
    assert len(list(assets.rglob("*.meta")))==21
    assert len(list(assets.rglob("*.cs")))==4
    assert len(list(assets.rglob("*.md")))==8
    for row in doc["original_source_rows"]:
        source=REPO/row["original"]
        copied=out/row["staged"]
        assert sha(source)==sha(copied)==row["sha256_original_and_staged"]
        assert source.read_bytes()==copied.read_bytes()
    assert {str(p):sha(p) for p in original_sources}==original_sha
    manifest=json.loads((out/"SOURCE_ONLY_SINGLE_ROOT_PROVENANCE.json").read_text())
    assert manifest==doc
    assert (out/"Assets/HPRProjectPreflightSuite/HPRProjectPreflight/Editor/"
                 "HprProjectPreflightWindow.cs").is_file()
    assert not list(out.rglob("*.unitypackage"))
    assert any("not" in x.lower() for x in doc["known_unresolved_gates"])
    assert not (out/"ProjectSettings").exists()
    assert not (out/"Library").exists()
    assert not (out/".git").exists()


def test_never_overwrites_an_existing_stage_even_when_empty(tmp_path):
    root=tmp_path/"private";root.mkdir()
    target=root/"existing";target.mkdir()
    sentinel=target/"owner-file.txt";sentinel.write_text("owner's valuable data")
    with pytest.raises(STAGE.StageError, match="overwrite"):
        STAGE.stage_source(target,repo=REPO,approved_root=root)
    assert sentinel.read_text()=="owner's valuable data"
    empty=root/"existing-empty";empty.mkdir()
    with pytest.raises(STAGE.StageError, match="overwrite"):
        STAGE.stage_source(empty,repo=REPO,approved_root=root)
    assert empty.exists() and not list(empty.iterdir())


def test_rejects_relative_external_linked_or_traversing_destination(tmp_path):
    root=tmp_path/"private";root.mkdir()
    for invalid in (tmp_path/"wrong-parent"/"candidate",root/"../private"/"candidate",
                    Path("relative-output"),root):
        with pytest.raises(STAGE.StageError):
            STAGE.stage_source(invalid,repo=REPO,approved_root=root)
    alias=tmp_path/"redirect";alias.symlink_to(root,target_is_directory=True)
    with pytest.raises(STAGE.StageError):
        STAGE.stage_source(alias/"candidate",repo=REPO,approved_root=alias)
    assert not (root/"candidate").exists()


def copied_source_repo(tmp_path):
    new_repo=tmp_path/"source-clone"
    release=new_repo/"unity/tools/release"
    release.mkdir(parents=True)
    for project,vendor in STAGE.VENDOR_MODULES:
        origin=REPO/"unity/tools/release"/project/"Assets"
        cloned=release/project/"Assets"
        shutil.copytree(origin,cloned)
    return new_repo


def test_duplicate_unity_guid_fails_before_creating_stage(tmp_path):
    repo=copied_source_repo(tmp_path)
    root=tmp_path/"private";root.mkdir()
    meta=repo/"unity/tools/release/animator_contract_audit/Assets/HPRAnimatorContract.meta"
    existing=repo/"unity/tools/release/input_readiness_audit/Assets/HPRInputReadiness.meta"
    real_guid=STAGE.GUID_RE.findall(existing.read_bytes())[0]
    text=meta.read_bytes()
    guid=STAGE.GUID_RE.findall(text)[0]
    meta.write_bytes(text.replace(guid,real_guid))
    assert guid != real_guid
    with pytest.raises(STAGE.StageError,match="Duplicate original vendor GUID"):
        STAGE.stage_source(root/"bad-guid",repo=repo,approved_root=root)
    assert not (root/"bad-guid").exists()
    # Originals in the canonical real repo never changed from the clone test.
    assert STAGE.GUID_RE.findall(
        (REPO/"unity/tools/release/animator_contract_audit/Assets/HPRAnimatorContract.meta").read_bytes()
    )[0] == guid


def test_missing_or_invalid_source_metadata_refuses_partial_export(tmp_path):
    repo=copied_source_repo(tmp_path)
    root=tmp_path/"private";root.mkdir()
    meta=repo/"unity/tools/release/render_readiness_audit/Assets/HPRRenderReadiness/Editor.meta"
    before=meta.read_bytes()
    meta.write_bytes(b"fileFormatVersion: 2\nNo GUID here!\n")
    with pytest.raises(STAGE.StageError,match="one Unity GUID"):
        STAGE.stage_source(root/"missing-guid",repo=repo,approved_root=root)
    assert not (root/"missing-guid").exists()
    meta.write_bytes(before)
    source=repo/"unity/tools/release/preflight_bundle/Assets/HPRProjectPreflight/Editor/HprProjectPreflightWindow.cs"
    source.unlink()
    with pytest.raises(STAGE.StageError,match="Unexpected original module file layout"):
        STAGE.stage_source(root/"missing-source",repo=repo,approved_root=root)
    assert not (root/"missing-source").exists()


def test_source_symlink_and_oversized_file_are_rejected_before_stage(tmp_path):
    repo=copied_source_repo(tmp_path)
    root=tmp_path/"private";root.mkdir()
    original=repo/"unity/tools/release/preflight_bundle/Assets/HPRProjectPreflight"
    alias=original/"foreign-link.cs"
    alias.symlink_to(REPO/"unity/tools/release/preflight_bundle/Assets/HPRProjectPreflight/Editor/HprProjectPreflightWindow.cs")
    with pytest.raises(STAGE.StageError,match="symlinked input file"):
        STAGE.stage_source(root/"linked",repo=repo,approved_root=root)
    assert not (root/"linked").exists()
    alias.unlink()
    readme=original/"README.md"
    old=readme.read_bytes()
    readme.write_bytes(b"X"*(STAGE.MAX_PER_FILE+1))
    with pytest.raises(STAGE.StageError,match="Source size"):
        STAGE.stage_source(root/"oversize",repo=repo,approved_root=root)
    assert not (root/"oversize").exists()
    readme.write_bytes(old)


def test_added_untracked_source_is_not_silently_included(tmp_path):
    repo=copied_source_repo(tmp_path)
    root=tmp_path/"private";root.mkdir()
    extra=repo/"unity/tools/release/render_readiness_audit/Assets/HPRRenderReadiness/NOT_APPROVED.txt"
    extra.write_text("Never silently ship an extra source file in a buyer package.")
    with pytest.raises(STAGE.StageError,match="Unexpected original module file layout"):
        STAGE.stage_source(root/"unapproved",repo=repo,approved_root=root)
    assert not (root/"unapproved").exists()


def test_exact_unity_source_stage_runnable_and_not_legacy_package(tmp_path):
    root=tmp_path/"private";root.mkdir()
    output=root/"candidate"
    info=STAGE.stage_source(output,repo=REPO,approved_root=root)
    assert info["new_meta_files"]==1
    doc=(output/"Assets/HPRProjectPreflightSuite/HPRProjectPreflight/README.md").read_text()
    # Historical README byte identity intentionally retained, so it still
    # discusses the old four vendor roots. This is a SELLER DOC GATE, not a
    # claim that a native buyer package already contains the revised layout.
    assert "exactly four" in doc.lower()
    assert any("READMEs" in item for item in info["known_unresolved_gates"])


def test_regression_script_and_csproj_are_repository_tracked():
    for name in ("stage_single_root_source.py","CompileUnifiedStagedSource.csproj",
                 "run_unified_staged_api_compile.sh"):
        file=SCRIPT.parent/name
        assert file.is_file()
        process=subprocess.run(["git","ls-files","--error-unmatch","--",
                                str(file.relative_to(REPO))],cwd=REPO,
                               text=True,capture_output=True)
        assert process.returncode==0,process.stderr
    source=(SCRIPT.parent/"CompileUnifiedStagedSource.csproj").read_text()
    for category in ("HPRProjectPreflightSuite","UnityEditor.CoreModule",
                     "UnityEngine.AnimationModule","UnityEngine.TextRenderingModule"):
        assert category in source
    runner=(SCRIPT.parent/"run_unified_staged_api_compile.sh").read_text()
    assert "NOT_NATIVE_EDITOR_IMPORT" in runner
    assert "2022.3.22f1" in runner and "6000.6.8f1" in runner
