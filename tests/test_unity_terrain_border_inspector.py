"""Private archive boundary regression; native geometry and UI tested separately."""
import io
import sys
import tarfile
from pathlib import Path

import pytest

RELEASE = Path(__file__).resolve().parents[1] / "unity/tools/release"
sys.path.insert(0, str(RELEASE / "native_candidate_qa"))
import verify_candidate as V

ASSETS = RELEASE / "terrain_border_inspector/Assets"
ROOT = "Assets/HPRTerrainBorderInspector"

@pytest.fixture
def files():
    return {"Assets/" + p.relative_to(ASSETS).as_posix(): p.read_bytes()
            for p in ASSETS.rglob("*") if p.is_file()}

def tar_bytes(assets, defect=None):
    stream = io.BytesIO()
    with tarfile.open(fileobj=stream, mode="w:gz") as t:
        for path, (guid, meta, payload) in assets.items():
            items = [("pathname", path.encode()), ("asset.meta", meta)]
            if payload is not None:
                items.append(("asset", payload))
            for key, raw in items:
                name = guid + "/" + key
                if defect == "tamper" and key == "asset":
                    raw += b"tampered"
                info = tarfile.TarInfo(name)
                info.size = len(raw)
                t.addfile(info, io.BytesIO(raw))
                if defect == "duplicate" and key == "asset":
                    t.addfile(info, io.BytesIO(raw))
        if defect == "outside":
            info = tarfile.TarInfo("../outside")
            info.size = 1
            t.addfile(info, io.BytesIO(b"x"))
    return stream.getvalue()

def test_actual_vendor_scope_and_private_license(files):
    assert len(files) == 23
    assert len(V.native_assets(files, ROOT, 13)) == 13
    scripts = {p for p in files if p.endswith(".cs")}
    assert scripts == {ROOT + "/Editor/TerrainBorder" + name + ".cs"
                       for name in ("Math", "Scene", "Window")}
    assert b"Private evaluation only" in files[ROOT + "/LICENSE.md"]
    assert b"OpenAI ChatGPT" in files[ROOT + "/ThirdPartyNotices.md"]
    assert b"0.1.1" in files[ROOT + "/README.md"]
    assert not any("/Private" in x or "/qa/" in x for x in files)

def test_actual_saved_scene_references_every_sample_terrain(files):
    assets = V.native_assets(files, ROOT, 13)
    root = ROOT + "/Examples/"
    scene = files[root + "BorderPractice.unity"]
    for name in ("A", "B", "C"):
        data_path = root + "Tile" + name + ".asset"
        assert ("guid: " + assets[data_path][0]).encode() in scene
        assert ("Practice " + name).encode() in scene
        assert len(files[data_path]) > 4096

def test_read_only_editor_surface(files):
    sources = b"\n".join(raw for name, raw in files.items() if name.endswith(".cs"))
    # Actual native preservation tests independently check all vendor bytes.
    for forbidden in (b".SetHeights(", b".SetHoles(", b".SetNeighbors(",
                      b"AssetDatabase.SaveAssets(", b"SaveScene(", b"SetDirty(",
                      b"SyncHeightmap(", b"SyncTexture(", b"Undo.RecordObject(",
                      b"AssetDatabase.CreateAsset(", b"EditorPrefs.Set",
                      b"System.IO", b"System.Net", b"UnityWebRequest",
                      b"UnityEditorInternal"):
        assert forbidden not in sources
    assert b".GetHeights(" in sources and b".GetHoles(" in sources
    assert b"SortedSet<double>" in sources
    assert b"SceneManager.GetActiveScene()" in sources
    assert b"EditorUtility.IsDirty(d)" in sources
    assert b"EditorApplication.isPlayingOrWillChangePlaymode" in sources

def test_exact_archive_and_buyer(files, tmp_path):
    assets = V.native_assets(files, ROOT, 13)
    V.check_native(tar_bytes(assets), assets)
    buyer = tmp_path / "buyer"
    for path, raw in files.items():
        p = buyer / path
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_bytes(raw)
    V.check_buyer(buyer, ROOT, files, assets, work=tmp_path)
    name = next(p for p in files if p.endswith(".asset"))
    (buyer / name).write_bytes(files[name] + b"bad")
    with pytest.raises(ValueError):
        V.check_buyer(buyer, ROOT, files, assets, work=tmp_path)

@pytest.mark.parametrize("defect", ["tamper", "duplicate", "outside"])
def test_archive_refuses_altered_and_unsafe_members(files, defect):
    assets = V.native_assets(files, ROOT, 13)
    with pytest.raises(ValueError):
        V.check_native(tar_bytes(assets, defect), assets)

def test_duplicate_guid_rejected(files):
    names = [name for name in files if name.endswith(".meta")]
    files[names[1]] = files[names[0]]
    with pytest.raises(ValueError, match="GUID"):
        V.native_assets(files, ROOT, 13)


def test_no_full_span_and_no_stale_selection_source_contract(files):
    # Native fixtures separately reproduce the old behavior and exercise actual Unity selection.
    math = files[ROOT + "/Editor/TerrainBorderMath.cs"]
    window = files[ROOT + "/Editor/TerrainBorderWindow.cs"]
    assert b"g.fullSpan=g.hasCommonSpan&&" in math
    selection = window.split(b"void FromSelection()", 1)[1].split(b"void Inspect()", 1)[0]
    assert selection.index(b"Clear();a=null;b=null;") < selection.index(b"if(objects.Length!=2")
    assert b"Array.IndexOf(objects,active)<0" in selection
