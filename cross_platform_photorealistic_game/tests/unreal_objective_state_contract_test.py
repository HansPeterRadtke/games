"""Objective HUD parity source guard, not a native engine execution."""
from pathlib import Path
r=Path(__file__).resolve().parents[1]
h=(r/'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Public/GameCoreWorldComponent.h').read_text()
c=(r/'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Private/GameCoreWorldComponent.cpp').read_text()
p=(r/'engine-unreal/Source/WorkshopGame/Private/WorkshopPawn.cpp').read_text()
u=(r/'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
assert 'bool IsArtifactCollected() const;' in h
assert 'Item.id == gamecore::WorldSliceLayout::ArtifactId' in c
assert 'return Item.activated;' in c
assert 'GameCore->IsArtifactCollected()' in p
assert 'gamecore_interactable_activated(world, 42)' in u
for phrase in ('Objective complete: artifact collected','Objective: find the glowing artifact and press E'):
    assert phrase in p and phrase in u
print('CROSS_ENGINE_OBJECTIVE_STATE_CONTRACT_PASS source-only')
