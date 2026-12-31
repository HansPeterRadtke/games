from pathlib import Path
p=(Path(__file__).resolve().parents[1]/'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Private/GameCoreWorldComponent.cpp').read_text()
assert '#include "Engine/World.h"' in p
assert 'for (const TObjectPtr<AActor>& actor : PresentationActors)' in p
assert 'for (auto* actor : PresentationActors)' not in p
assert 'if (actor && !actor->IsActorBeingDestroyed()) actor->Destroy();' in p
assert 'PresentationActors.Reset();' in p
assert 'ArtifactActor = nullptr;' in p
print('UNREAL_ACTOR_LIFECYCLE_CONTRACT_PASS')
