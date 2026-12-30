from pathlib import Path
root=Path(__file__).resolve().parents[1]
h=(root/'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Public/GameCoreWorldComponent.h').read_text()
c=(root/'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Private/GameCoreWorldComponent.cpp').read_text()
assert 'PresentationActors' in h
assert 'BuildPresentationScene();' in c
assert 'LoadObject<UStaticMesh>(nullptr, TEXT("/Engine/BasicShapes/Cube.Cube"))' in c
assert 'SetCollisionEnabled(ECollisionEnabled::NoCollision)' in c
assert 'neutral_to_unreal({NeutralCenter.X, NeutralCenter.Y, NeutralCenter.Z})' in c
assert 'neutral_to_unreal({SizeMeters.X, SizeMeters.Y, SizeMeters.Z})' in c
assert '#if WITH_EDITOR' in c
assert 'std::runtime_error' not in c
for n in ('FloorSlab_', 'NorthFrame_', 'SouthFrame_', 'WorkshopShelf_', 'WorkbenchTop', 'SafetyStripe'):
    assert n in c
assert 'gamecore::WorldSliceLayout' in c
assert 'ClearPresentationScene();' in c
print('UNREAL_PRESENTATION_CONTRACT_PASS')
