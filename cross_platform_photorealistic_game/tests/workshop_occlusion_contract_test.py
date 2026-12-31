from pathlib import Path
r=Path(__file__).resolve().parents[1]
u=(r/'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
e=(r/'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Private/GameCoreWorldComponent.cpp').read_text()
core=(r/'core/game_core.cpp').read_text()
assert 'var workshopProxy = Primitive(PrimitiveType.Cube, "Workshop", CoreBoxCenter(2)' in u
assert 'workshopProxy.GetComponent<Renderer>().enabled = false;' in u
assert 'Destroy(workshopCollider)' in u
assert 'SpawnPresentationBox(TEXT("Workshop")' not in e
for name in ('NorthFrame_', 'SouthFrame_', 'WorkshopShelf_', 'FloorSlab_'):
    assert name in core
print('WORKSHOP_OPEN_PRESENTATION_CONTRACT_PASS')
