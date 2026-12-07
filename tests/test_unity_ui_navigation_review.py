"""Static private candidate contracts; native fixture acceptance is separate."""
from pathlib import Path
import re
ROOT=Path(__file__).resolve().parents[1]
Q=ROOT/"unity/tools/release/ui_navigation_review"
V=Q/"Assets/HPRUiNavigationReview"

def test_vendor_metadata_is_complete():
    guids=[]
    for p in [V,*V.rglob("*")]:
        if p.suffix==".meta":continue
        m=re.search(r"^guid: ([0-9a-f]{32})$",Path(str(p)+".meta").read_text(),re.M)
        assert m and not p.is_symlink()
        guids.append(m.group(1))
    assert len(guids)==len(set(guids))==7

def test_observation_only_uses_actual_saved_fields():
    s=(V/"Editor/HprNavReview.cs").read_text()
    for token in ("m_Navigation.m_Mode","m_Navigation.m_SelectOn","m_Interactable","objectReferenceInstanceIDValue","objectReferenceEntityIdValue","objects.TryGetValue(c","UnityEngine.CanvasGroup","FileMode.CreateNew"):
        assert token in s
    for forbidden in ("ApplyModifiedProperties(","SetDirty(","SaveAssets(","SetSelectedGameObject(","FindSelectableOn","Assembly.Load(","PackageManager.Client.Add"):
        assert forbidden not in s

def test_graph_states_and_bounded_review():
    s=(V/"Editor/HprNavGraph.cs").read_text()
    for token in ("OUTSIDE_SELECTED_ROOT","LOCAL_NON_INTERACTABLE_TARGET","UNRESOLVED_REFERENCE","NO_EXPLICIT_PATH_OTHER_ROUTES_UNKNOWN","CANVAS_GROUP_CONTEXT_UNKNOWN","TARGET_MODE_NONE","MaxNodes=2048","MaxTransforms=4096"):
        assert token in s
    assert "no runtime reachability verdict" in s
    u=(V/"Editor/HprNavWindow.cs").read_text()
    assert "Show unassigned fields" in u and ".Skip(page*100).Take(100)" in u

def test_export_requires_complete_matching_current_observation():
    s=(V/"Editor/HprNavReview.cs").read_text()
    assert "report.incomplete" in s and "report.entryRequested!=(currentEntry!=null)" in s
    assert "Scan(currentRoot,currentEntry)" in s and "JsonUtility.ToJson(fresh,true)!=json" in s
    assert s.index("JsonUtility.ToJson(fresh,true)!=json") < s.index("FileMode.CreateNew")
    assert "Encoding.UTF8.GetByteCount(json)" in s
    w=(V/"Editor/HprNavWindow.cs").read_text()
    assert "HprNavReview.ExportNew(r,menuRoot,entry,p)" in w
    assert "BeginDisabledGroup(stale||busy||r.incomplete)" in w
