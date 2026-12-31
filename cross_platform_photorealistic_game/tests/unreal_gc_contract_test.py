from pathlib import Path
s=(Path(__file__).resolve().parents[1]/'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Public/GameCoreWorldComponent.h').read_text()
for declaration in ('TArray<TObjectPtr<AActor>> PresentationActors;', 'TObjectPtr<UStaticMesh> PresentationCube = nullptr;', 'TObjectPtr<AStaticMeshActor> ArtifactActor = nullptr;'):
    assert 'UPROPERTY(Transient)\n    '+declaration in s, declaration
assert 'TUniquePtr<gamecore::World> World;' in s
print('UNREAL_GC_REFERENCE_CONTRACT_PASS')
