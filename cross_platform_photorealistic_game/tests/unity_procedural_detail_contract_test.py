from pathlib import Path
root=Path(__file__).resolve().parents[1]
s=(root/'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
c_api=(root/'adapters/unity/native/game_core_c.cpp').read_text()
core=(root/'core/game_core.cpp').read_text()
assert 'CreateWorkshopDetail();' in s
assert 'private void CreateWorkshopDetail()' in s
assert 'private static void Decoration(' in s
assert 'if (collider != null) Destroy(collider);' in s
assert 'gamecore_presentation_box_count()' in s
assert 'gamecore_presentation_box(i, name, name.Capacity, values, values.Length)' in s
assert 'PresentationColor(name.ToString())' in s
for detail in ('FloorSlab_', 'NorthFrame_', 'SouthFrame_', 'WorkshopShelf_', 'WorkbenchTop', 'SafetyStripe', 'WorkbenchTaskLight'):
    assert detail in s or detail in core, detail
assert 'gamecore_world_box' in s and 'gamecore_world_artifact' in s
assert 'std::memcpy(name,box.name.c_str(),required)' in c_api
print('UNITY_PROCEDURAL_DETAIL_CONTRACT_PASS')
