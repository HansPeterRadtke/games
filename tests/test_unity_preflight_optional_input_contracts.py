"""Private source integration: real repository files, synthetic acceptance context."""
import json
import shutil
import sys
from pathlib import Path

import pytest

REPO = Path(__file__).resolve().parents[1]
QA = REPO / "unity/tools/release/preflight_bundle/qa"
sys.path.insert(0, str(QA))
import stage_single_root_source as S
import prepare_single_root_buyer_docs as D
import prepare_single_root_native_stage as N
import stage_optional_input_contracts as O


@pytest.fixture
def candidate(tmp_path):
    private = tmp_path / "private"
    private.mkdir()
    base, docs, stage, optional = (private / n for n in ("base", "docs", "stage", "optional"))
    S.stage_source(base, repo=REPO, approved_root=private)
    D.create_stage(base, docs, approved_root=private, repo=REPO)
    N.prepare(base, docs, stage, approved=private)
    shutil.copytree(O.OPTIONAL_SOURCE, optional)
    digest = O.sha((stage / "NATIVE_AUTHOR_STAGE_MANIFEST.json").read_bytes())
    return private, stage, optional, digest


def produce(c):
    root, base, optional, digest = c
    out = root / "merged"
    return out, O.stage(base, digest, optional, out, approved=root)


def test_exact_one_root_and_five_module_source(candidate):
    root, base, optional, _ = candidate
    out, result = produce(candidate)
    old = O.read_tree(base / "Assets")
    new = O.read_tree(out / "Assets")
    assert result["assets"] == 28 and len(new) == 45
    assert {k for k, v in old.items() if new[k] != v} == {"HPRProjectPreflightSuite/START_HERE.md"}
    assert len(list((out / "Assets").rglob("*.cs"))) == 5
    assert all(new["HPRProjectPreflightSuite/" + k] == v for k, v in O.read_tree(optional).items())
    assert len(O.identities({"Assets/" + k: v for k, v in new.items()})) == 28
    guide = (out / O.ROOT / "START_HERE.md").read_text()
    assert "does not install Input System" in guide
    assert "INCOMPLETE" in guide
    assert "do not incorporate this optional scan" in guide
    assert "has not passed native Editor acceptance" in guide
    assert "No commercial licence" in guide
    assert result["combined_summary_includes_optional"] is False
    assert json.loads((out / "OPTIONAL_SOURCE_MANIFEST.json").read_text()) == result
    assert not list(out.rglob("*.unitypackage"))
    assert O.read_tree(base / "Assets") == old


def test_rejects_changed_pinned_base_manifest(candidate):
    root, base, optional, digest = candidate
    p = base / "NATIVE_AUTHOR_STAGE_MANIFEST.json"
    p.write_bytes(p.read_bytes() + b"\n")
    with pytest.raises(ValueError, match="pinned receipt"):
        produce(candidate)
    assert not (root / "merged").exists()


def test_rejects_base_payload_mutation(candidate):
    root, base, optional, digest = candidate
    p = base / O.ROOT / "START_HERE.md"
    p.write_bytes(p.read_bytes() + b"\n")
    with pytest.raises(ValueError, match="exact file"):
        produce(candidate)
    assert not (root / "merged").exists()


def test_rejects_optional_extra_payload(candidate):
    root, base, optional, _ = candidate
    (optional / O.MODULE / "unreviewed.cs").write_text("extra")
    with pytest.raises(ValueError, match="Unexpected optional"):
        produce(candidate)
    assert not (root / "merged").exists()


def test_rejects_duplicate_guid(candidate):
    root, base, optional, _ = candidate
    p = optional / (O.MODULE + ".meta")
    p.write_bytes((base / (O.ROOT + ".meta")).read_bytes())
    with pytest.raises(ValueError, match="duplicate Unity GUID"):
        produce(candidate)
    assert not (root / "merged").exists()


def test_rejects_linked_optional_payload(candidate):
    root, base, optional, _ = candidate
    p = optional / O.MODULE / "README.md"
    p.unlink()
    p.symlink_to(O.OPTIONAL_SOURCE / O.MODULE / "README.md")
    with pytest.raises(ValueError, match="Nonordinary"):
        produce(candidate)
    assert not (root / "merged").exists()


def test_refuses_overwrite_existing_owner_output(candidate):
    root, base, optional, _ = candidate
    out = root / "merged"
    out.mkdir()
    sentinel = out / "owner.txt"
    sentinel.write_text("unchanged")
    with pytest.raises(ValueError, match="fresh destination"):
        produce(candidate)
    assert sentinel.read_text() == "unchanged"


def test_rejects_unpaired_payload_and_missing_directory_meta(candidate):
    _, base, optional, _ = candidate
    data = {"Assets/" + k: v for k, v in O.read_tree(base / "Assets").items()}
    p = O.ROOT + "/HPRAnimatorContract/Editor.meta"
    data.pop(p)
    with pytest.raises(ValueError, match="folder metadata"):
        O.identities(data)
