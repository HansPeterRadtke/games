"""Small private producer-tool contracts; synthetic inputs are not Unity exports."""
import hashlib
import io
import sys
import tarfile
import zipfile
from pathlib import Path

import pytest

QA = Path(__file__).resolve().parents[1] / "unity/tools/release/native_candidate_qa"
sys.path.insert(0, str(QA))
import portfolio_coexistence as C
import verify_candidate as V


def g(n):
    return f"{n:032x}"


def entry(n, payload=b"same"):
    return g(n), f"fileFormatVersion: 2\nguid: {g(n)}\n".encode(), payload


def test_disjoint_and_same_identity_are_distinct():
    a = {"Assets/A": entry(1, None), "Assets/A/x": entry(2)}
    b = {"Assets/B": entry(3, None), "Assets/B/x": entry(4)}
    assert C.pair(a, b) == dict(status="DISJOINT_ARCHIVE_IDENTITIES", conflicts=0,
                                 identical_shared=0, findings=[])
    shared = C.pair(a, dict(a))
    assert shared["status"] == "SHARED_IDENTITY_REVIEW"
    assert shared["identical_shared"] == 2


def test_relocated_shared_guid_conflicts_even_with_identical_payload():
    a = {"Assets/A": entry(1, None), "Assets/A/shared.cs": entry(2)}
    b = {"Assets/B": entry(3, None), "Assets/B/shared.cs": entry(2)}
    result = C.pair(a, b)
    assert result["status"] == "CONFLICT" and result["conflicts"] == 1
    assert result["findings"][0]["kind"] == "GUID_REUSED_AT_DIFFERENT_PATH"


def test_path_collision_and_metadata_or_content_overwrite():
    a = {"Assets/A": entry(1, None), "Assets/A/x": entry(2)}
    b = {"Assets/A": entry(1, None), "Assets/A/x": entry(3)}
    assert [r["kind"] for r in C.pair(a, b)["findings"]] == [
        "IDENTICAL_SHARED_ASSET", "PATH_REUSED_WITH_DIFFERENT_GUID"]
    b["Assets/A/x"] = entry(2, b"changed")
    assert C.pair(a, b)["conflicts"] == 1
    assert "SHARED_GUID_PATH_DIFFERENT_BYTES" in {
        r["kind"] for r in C.pair(a, b)["findings"]}
    b["Assets/A/x"] = (g(2), entry(2)[1] + b"changed importer", b"same")
    assert C.pair(a, b)["conflicts"] == 1


def test_case_and_hierarchy_collisions():
    a = {"Assets/A": entry(1, None), "Assets/A/x": entry(2)}
    b = {"Assets/a": entry(3, None), "Assets/a/X": entry(4, None),
         "Assets/a/X/y": entry(5)}
    kinds = {r["kind"] for r in C.pair(a, b)["findings"]}
    assert {"CASE_ONLY_PATH_COLLISION", "CASE_ONLY_FOLDER_COLLISION",
            "FILE_FOLDER_COLLISION"} <= kinds


def pin(path):
    raw = path.read_bytes()
    return dict(path=str(path), sha256=hashlib.sha256(raw).hexdigest(),
                bytes=len(raw))


def write_pair(tmp_path):
    root = "Assets/Fixture"
    assets = {root: entry(1, None), root+"/payload.txt": entry(2)}
    files = {path+".meta": meta for path, (_, meta, _) in assets.items()}
    files[root+"/payload.txt"] = assets[root+"/payload.txt"][2]
    source = tmp_path / "source.zip"
    native = tmp_path / "synthetic.unitypackage"
    with zipfile.ZipFile(source, "w") as z:
        for path, raw in files.items():
            z.writestr(path, raw)
    with tarfile.open(native, "w:gz") as t:
        for path, (guid, meta, payload) in assets.items():
            members = {"pathname": path.encode(), "asset.meta": meta}
            if payload is not None:
                members["asset"] = payload
            for name, raw in members.items():
                member = tarfile.TarInfo(guid+"/"+name)
                member.size = len(raw)
                t.addfile(member, io.BytesIO(raw))
    return dict(id="fixture", root=root, file_count=3, guid_count=2,
                native=pin(native), source=pin(source))


def test_exact_pins_and_archive_validation(tmp_path):
    spec = write_pair(tmp_path)
    files, assets = C.load_one(spec, tmp_path)
    assert len(files) == 3 and len(assets) == 2
    bad = dict(spec, native=dict(spec["native"], sha256="0"*64))
    with pytest.raises(ValueError, match="pin differs"):
        C.load_one(bad, tmp_path)
    with pytest.raises(ValueError, match="inventory bound"):
        C.load_one(dict(spec, file_count=0), tmp_path)
    with pytest.raises(ValueError, match="Duplicate"):
        C.audit([spec, spec], tmp_path)


def test_archive_omission_or_modified_payload_refused(tmp_path):
    spec = write_pair(tmp_path)
    with zipfile.ZipFile(spec["source"]["path"], "w") as z:
        z.writestr("Assets/Fixture.meta", entry(1)[1])
        z.writestr("Assets/Fixture/payload.txt.meta", entry(2)[1])
        z.writestr("Assets/Fixture/payload.txt", b"not original")
    spec["source"] = pin(Path(spec["source"]["path"]))
    with pytest.raises(ValueError, match="Native asset bytes differ"):
        C.load_one(spec, tmp_path)


def test_cohort_refuses_identical_reused_identity(tmp_path):
    a = write_pair(tmp_path)
    b = dict(a, id="second")
    result = C.cohort_gate([a, b], ["fixture", "second"], tmp_path)
    assert result["identity_gate"] == "REFUSE_SHARED_OR_CONFLICTING_IDENTITIES"
    assert result["blocked_pairs"] == [
        dict(first="fixture", second="second", status="SHARED_IDENTITY_REVIEW")]
    assert result["commercial_authorization"] is False
    assert result["runtime_compatibility_certified"] is False


def test_explicit_cohort_selection_never_guesses(tmp_path):
    a = write_pair(tmp_path)
    b = dict(a, id="second")
    assert C.select_specs([a,b], ["second", "fixture"]) == [b,a]
    for members in (["fixture"], ["fixture","fixture"], ["fixture","unknown"]):
        with pytest.raises(ValueError):
            C.select_specs([a,b], members)


def test_invalid_or_nested_vendor_root_refused(tmp_path):
    spec = write_pair(tmp_path)
    for root in ("Assets", "Assets/Fixture/Nested", "Assets/..", "Assets/"):
        with pytest.raises(ValueError, match="Assets root"):
            C.load_one(dict(spec, root=root), tmp_path)
