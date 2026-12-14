"""Private combined editor package structure and read-only workflow guards."""
import hashlib
import importlib.util
import json
from pathlib import Path
import re

RELEASE = Path(__file__).resolve().parents[1] / "unity/tools/release"
ROOT = RELEASE / "build_profile_review"

def test_combined_assembly_preserves_original_modules(tmp_path):
    spec = importlib.util.spec_from_file_location("profile_assembly", ROOT/"qa/assemble.py")
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    dest = tmp_path / "candidate"
    mod.stage(dest)
    rows = json.loads((dest/"SOURCE_MANIFEST.json").read_text())["files"]
    assert len(rows) == 34
    assert len({r["path"] for r in rows}) == 34
    guids = []
    for row in rows:
        raw = (dest / row["path"]).read_bytes()
        assert len(raw) == row["bytes"]
        assert hashlib.sha256(raw).hexdigest() == row["sha256"]
        if row["path"].endswith(".meta"):
            guids.append(re.search(rb"(?m)^guid: ([a-f0-9]{32})$", raw).group(1))
    assert len(guids) == len(set(guids)) == 20
    vendor = dest/"Assets/HPRBuildProfileReview"
    for module, name in (("build_scene_matrix","HPRBuildSceneMatrix"),("define_matrix","HPRDefineMatrix")):
        original = RELEASE/module/"Assets"
        for p in (original/name).rglob("*"):
            if p.is_file():
                assert (vendor/name/p.relative_to(original/name)).read_bytes() == p.read_bytes()
        assert (vendor/(name+".meta")).read_bytes() == (original/(name+".meta")).read_bytes()
    assert not list(vendor.rglob("*Qa.cs"))

def test_combined_window_guards():
    source = (ROOT/"Assets/HPRBuildProfileReview/Editor/HprBuildProfileReviewWindow.cs").read_text()
    for required in ("EditorUtility.IsDirty","ProfileReview.Same","HprSceneMatrix.Compare",
                     "HprDefineMatrix.Compare","GetScenesForBuild","Read(left).Identity",
                     "Read(right).Identity","playModeStateChanged","EditorGUIUtility.systemCopyBuffer"):
        assert required in source
    for forbidden in ("AssetDatabase.SaveAssets(", "AssetDatabase.CreateAsset(",
                      "BuildPipeline.BuildPlayer(", "BuildProfile.SetActiveBuildProfile(",
                      "File.WriteAll", "EditorUtility.SetDirty("):
        assert forbidden not in source
