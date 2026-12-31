from pathlib import Path
r=Path(__file__).resolve().parents[1]
p=(r/'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Private/GameCoreWorldComponent.cpp').read_text()
save=p[p.index('bool UGameCoreWorldComponent::SaveWorld()'):p.index('bool UGameCoreWorldComponent::LoadWorld()')]
load=p[p.index('bool UGameCoreWorldComponent::LoadWorld()'):p.index('void UGameCoreWorldComponent::SpawnPresentationBox(')]
assert 'SaveArrayToFile' in save and 'Snapshot.data()' in save
assert 'LoadFileToArray' in load and 'Bytes.GetData()' in load
assert 'Bytes.Num() > 16 * 1024 * 1024' in load
assert 'World->load_snapshot(Snapshot)' in load
assert 'SaveStringToFile' not in save and 'LoadFileToString' not in load
assert 'SyncOwnerTransform();' in load and 'SyncArtifactVisual();' in load
print('UNREAL_BINARY_SNAPSHOT_CONTRACT_PASS')
