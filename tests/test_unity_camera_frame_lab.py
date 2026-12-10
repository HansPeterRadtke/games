"""Actual vendor tree identity and adversarial synthetic archive tests.

These tests do not replace the independent real Unity author/buyer and GUI
acceptance retained in the producer receipt.
"""
import io
import sys
import tarfile
from pathlib import Path

import pytest

RELEASE = Path(__file__).resolve().parents[1] / "unity/tools/release"
sys.path.insert(0, str(RELEASE / "native_candidate_qa"))
import verify_candidate as V

ASSETS = RELEASE / "camera_frame_lab/Assets"
ROOT = "Assets/HPRCameraFrameLab"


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
    assert scripts == {ROOT + "/Editor/HprCameraFrame" + n + ".cs"
                       for n in ("Math", "Scene", "Window")}
    assert all(b"GetInstanceID(" not in files[p] for p in scripts)
    assert b"Private evaluation only" in files[ROOT + "/LICENSE.md"]
    assert b"OpenAI ChatGPT" in files[ROOT + "/ThirdPartyNotices.md"]
    assert b"0.1.2" in files[ROOT + "/README.md"]


def test_exact_archive_and_buyer(files, tmp_path):
    assets = V.native_assets(files, ROOT, 13)
    V.check_native(tar_bytes(assets), assets)
    buyer = tmp_path / "buyer"
    for path, raw in files.items():
        p = buyer / path
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_bytes(raw)
    V.check_buyer(buyer, ROOT, files, assets, work=tmp_path)
    name = next(p for p in files if p.endswith(".cs"))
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

def test_saved_sample_has_exact_local_asset_references(files):
    assets = V.native_assets(files, ROOT, 13)
    root = ROOT + "/Examples/"
    scene = files[root + "FramingPractice.unity"]
    for name in ("PracticeTeal", "PracticeAmber"):
        path = root + name + ".mat"
        guid = assets[path][0]
        assert ("guid: " + guid).encode() in scene
        shader = assets[root + "PracticeUnlit.shader"][0]
        assert ("guid: " + shader).encode() in files[path]
    for name in (b"Frame practice camera", b"Practice subject A", b"Practice subject B"):
        assert name in scene
    assert b"UnityCG.cginc" in files[root + "PracticeUnlit.shader"]
    assert not any("/Private" in x or "/qa/" in x for x in files)


def test_optional_urp_bridge_does_not_add_compile_dependency(files):
    source = files[ROOT + "/Editor/HprCameraFrameScene.cs"]
    assert b"using UnityEngine.Rendering.Universal;" not in source
    assert b"BindingFlags.Instance|BindingFlags.Public" in source
    assert b"BindingFlags.NonPublic" not in source
    assert b"Unity.RenderPipelines.Universal.Runtime" in source
    # Native negative controls exercise the actual getter and stale guards.
    for property_name in (b'"renderType"', b'"cameraStack"', b'"useScreenCoordOverride"', b'"antialiasing"'):
        assert property_name in source
    assert not any(b"UnityEditorInternal" in files[p] for p in files if p.endswith(".cs"))
