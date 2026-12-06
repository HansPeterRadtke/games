"""Private vendor metadata, bounded mask scope and read-only interface."""
from pathlib import Path
import re
ROOT=Path(__file__).resolve().parents[1]
Q=ROOT/"unity/tools/release/avatar_mask_path_review"
V=Q/"Assets/HPRAvatarMaskPathReview"

def test_vendor_tree_has_distinct_stable_ids():
    guids=[]
    for p in [V,*V.rglob("*")]:
        if p.suffix==".meta":continue
        m=re.search(r"^guid: ([0-9a-f]{32})$",Path(str(p)+".meta").read_text(),re.M)
        assert m and not p.is_symlink()
        guids.append(m.group(1))
    assert len(guids)==len(set(guids))==7

def test_mask_scope_and_native_api():
    s=(V/"Editor/HprAvatarMaskReview.cs").read_text()
    for token in ("mask.GetTransformPath(i)","mask.GetTransformActive(i)","AnimationUtility.GetCurveBindings(clip)","b.type==typeof(Transform)","FileMode.CreateNew","EditorUtility.IsDirty(mask)","MaskPathCore.MaxCurveBindings"):
        assert token in s
    for forbidden in ("AssetDatabase.SaveAssets(","AssetDatabase.CreateAsset(","AssetDatabase.ImportAsset(","SetTransformPath(","SetTransformActive(","SetEditorCurve("):
        assert forbidden not in s

def test_status_is_not_runtime_verdict():
    s=(V/"Editor/HprMaskPathCore.cs").read_text()
    for code in ("MISSING_ACTIVE","MISSING_INACTIVE","AMBIGUOUS_HIERARCHY","DUPLICATE_MASK_PATH","CLIP_PATH_UNLISTED","CLIP_PATH_AMBIGUOUS","CLIP_MASK_DUPLICATE"):
        assert code in s
    assert "not a prediction of runtime layer blending" in s
    u=(V/"Editor/HprAvatarMaskWindow.cs").read_text()
    assert "Unlisted is not a blocked-curve prediction" in u
    assert "EditorApplication.hierarchyChanged+=MarkStale" in u
