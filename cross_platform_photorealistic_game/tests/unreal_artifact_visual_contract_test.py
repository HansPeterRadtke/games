from pathlib import Path
root=Path(__file__).resolve().parents[1]
p=(root/'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Private/GameCoreWorldComponent.cpp').read_text()
h=(root/'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Public/GameCoreWorldComponent.h').read_text()
assert 'ArtifactActor' in h and 'SyncArtifactVisual()' in h
assert 'Sphere.Sphere' in p and 'L::ArtifactX,L::ArtifactY,L::ArtifactZ' in p
assert 'SetCollisionEnabled(ECollisionEnabled::NoCollision)' in p
assert 'ArtifactActor->SetActorHiddenInGame(activated);' in p
assert 'if (!World->load_snapshot(std::string(Utf8.Get(),Utf8.Length()))) return false;' in p
assert p.count('SyncArtifactVisual();') >= 4
print('UNREAL_ARTIFACT_VISUAL_CONTRACT_PASS')
