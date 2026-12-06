from pathlib import Path
import re
Q=Path(__file__).resolve().parents[1]/"unity/tools/release/lod_group_assignment_review"
V=Q/"Assets/HPRLodGroupReview"

def test_lod_vendor_identities():
    ids=[]
    for p in (V,*V.rglob("*")):
        if p.suffix==".meta":continue
        m=re.search(r"^guid: ([0-9a-f]{32})$",Path(str(p)+".meta").read_text(),re.M)
        assert m and not p.is_symlink()
        ids.append(m.group(1))
    assert len(ids)==len(set(ids))==7

def test_bounded_native_observation_and_no_mutation():
    s=(V/"Editor/HprLodGroupReview.cs").read_text()
    for x in ("GetLODs()","m_LODs","FindPropertyRelative(\"renderer\")","SHARED_ACROSS_GROUPS","NOT_ASSIGNED_IN_INSPECTED_GROUPS","REUSED_ACROSS_LEVELS","OUTSIDE_SELECTED_ROOT","MaxTransforms=4096","MaxSlots=16384","FileMode.CreateNew","JsonUtility.ToJson(fresh,true)!=json"):
        assert x in s
    for x in ("SetLODs(","ForceLOD(","RecalculateBounds(","ApplyModifiedProperties(","SetDirty(","SaveAssets(","DestroyImmediate(","SceneManager.OpenScene"):
        assert x not in s
