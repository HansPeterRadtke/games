from pathlib import Path
r=Path(__file__).resolve().parents[1]
u=(r/'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
e=(r/'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Private/GameCoreWorldComponent.cpp').read_text()
core=(r/'core/game_core.cpp').read_text()
start=e.index('void UGameCoreWorldComponent::SubmitMove(')
end=e.index('void UGameCoreWorldComponent::SubmitJump()',start)
move=e[start:end]
assert 'Direction.Normalize()' not in move
assert 'Direction.GetClampedToMaxSize(1.0f)' in move
assert 'FMath::IsFinite(Direction.X)' in move and 'FMath::IsFinite(Direction.Y)' in move
assert 'move.sqrMagnitude > 1' in u and 'move.Normalize()' in u
assert 'const double scale=magnitude>1.0 ? 1.0/magnitude : 1.0;' in core
print('UNREAL_ANALOG_MOVEMENT_PARITY_PASS')
