"""Unity fixed-step source contract; not a Unity runtime test."""
from pathlib import Path
r = Path(__file__).resolve().parents[1]
s = (r / 'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
fixed = s[s.index('    private void FixedUpdate()'):s.index('    private void Update()')]
assert 'float.IsNaN(frameTime)' in fixed
assert 'float.IsInfinity(frameTime)' in fixed
assert 'frameTime < 0f' in fixed
assert 'accumulator = Mathf.Min(accumulator + frameTime, Tick * 5f)' in fixed
assert fixed.index('frameTime < 0f') < fixed.index('accumulator =')
assert 'while (accumulator >= Tick)' in fixed
assert 'gamecore_step(world)' in fixed
assert 'accumulator -= Tick' in fixed
print('UNITY_FIXED_STEP_GUARD_PASS source-only')
