from pathlib import Path
p=Path(__file__).resolve().parents[1] / 'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs'
s=p.read_text()
assert 'CreateWorkshopDetail();' in s
assert 'private void CreateWorkshopDetail()' in s
assert 'private static void Decoration(' in s
assert 'if (collider != null) Destroy(collider);' in s
for detail in ('FloorSlab_', 'NorthFrame_', 'SouthFrame_', 'WorkshopShelf_', 'WorkbenchTop', 'SafetyStripe', 'WorkbenchTaskLight'):
    assert detail in s
assert 'gamecore_world_box' in s and 'gamecore_world_artifact' in s
print('UNITY_PROCEDURAL_DETAIL_CONTRACT_PASS')
