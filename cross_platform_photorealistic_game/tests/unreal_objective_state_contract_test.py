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
assert 'GameCore->ArtifactDistanceMeters()' in p
assert 'float ArtifactDistanceMeters() const;' in h
assert 'World->player().transform.position' in c
assert 'WorldSliceLayout::ArtifactX' in c
assert 'Math.Sqrt(dx * dx + dy * dy + dz * dz)' in u
assert 'gamecore_world_artifact(artifact, artifact.Length) == 1' in u
assert 'gamecore_interactable_activated(world, 42)' in u
for phrase in ('Objective complete: artifact collected', 'Objective: find the glowing artifact and press E'):
    assert phrase in p and phrase in u, phrase
print('CROSS_ENGINE_OBJECTIVE_STATE_CONTRACT_PASS source-only')

assert 'FString ArtifactCompassHint() const;' in h
assert 'GameCore->ArtifactCompassHint()' in p
assert 'DX * DX + DZ * DZ < 0.25' in c
assert 'dx * dx + dz * dz >= .25' in u
for hint in ('east','west','north','south','nearby'):
    assert '"'+hint+'"' in u
    assert 'TEXT("'+hint+'")' in c

assert 'bool CanCollectArtifact() const;' in h
assert 'GameCore->CanCollectArtifact()' in p
assert 'Item.radius * Item.radius' in c
assert 'gamecore_artifact_interaction_radius(world)' in u
assert 'Artifact within reach - press E to collect' in p and 'Artifact within reach - press E to collect' in u
