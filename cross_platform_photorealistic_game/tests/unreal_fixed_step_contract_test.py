"""Source-level guard only; Unreal native runtime acceptance is separate."""
from pathlib import Path
r = Path(__file__).resolve().parents[1]
s = (r / 'adapters/unreal/GameCoreBridge/Source/GameCoreBridge/Private/GameCoreWorldComponent.cpp').read_text()
start = s.index('void UGameCoreWorldComponent::TickComponent(')
end = s.index('void UGameCoreWorldComponent::SubmitMove(', start)
tick = s[start:end]
assert 'if (!World) return;' in tick
assert 'if (!FMath::IsFinite(DeltaTime) || DeltaTime < 0.f) return;' in tick
assert tick.index('IsFinite(DeltaTime)') < tick.index('Accumulator =')
assert 'FMath::Min(Accumulator + static_cast<double>(DeltaTime), FixedStep * 5.0)' in tick
assert 'while (Accumulator >= FixedStep)' in tick
assert 'World->step();' in tick
print('UNREAL_FIXED_STEP_INPUT_GUARD_PASS source-only')
