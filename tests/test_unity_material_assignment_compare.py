from pathlib import Path
import re
Q=Path(__file__).resolve().parents[1]/"unity/tools/release/material_assignment_compare"
V=Q/"Assets/HPRMaterialAssignmentCompare"

def test_material_vendor_identities():
    ids=[]
    for p in (V,*V.rglob("*")):
        if p.suffix==".meta":continue
        m=re.search(r"^guid: ([0-9a-f]{32})$",Path(str(p)+".meta").read_text(),re.M)
        assert m and not p.is_symlink()
        ids.append(m.group(1))
    assert len(ids)==len(set(ids))==7

def test_bounded_native_observation_and_no_mutation():
    s=(V/"Editor/HprMaterialCompare.cs").read_text()
    for x in ("TryGetGUIDAndLocalFileIdentifier","out long id","sharedMaterials","sharedMesh","GetIndexCount","GetTopology","Duplicate sibling name","MESH_REFERENCE_DIFFERS_OR_UNRESOLVED","MATERIAL_SLOT_DIFFERS_OR_UNRESOLVED","EXTRA_MATERIAL_SLOTS","MaxTransforms=4096","MaxSlots=16384","FileMode.CreateNew","JsonUtility.ToJson(fresh,true)!=json"):
        assert x in s
    for x in ("ApplyModifiedProperties(","SetDirty(","SaveAssets(","DestroyImmediate(","SceneManager.OpenScene","GetIndices(","r.materials","r.material;"):
        assert x not in s

def test_export_requires_exact_saved_root_attribution():
    s=(V/"Editor/HprMaterialCompare.cs").read_text()
    for x in ("schemaVersion=2","GlobalObjectId.GetGlobalObjectIdSlow(root)",
              "GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id)!=root",
              "AssetDatabase.AssetPathToGUID(h.path)","root.scene.isDirty",
              "!report.exportable","!fresh.exportable",
              "c.baseline.rootIdentity,c.candidate.rootIdentity"):
        assert x in s
    assert "!r.exportable" in (V/"Editor/HprMaterialCompareWindow.cs").read_text()
