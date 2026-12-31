from pathlib import Path
root=Path(__file__).resolve().parents[1]
s=(root/'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
a=s.index('public static bool RunContract()');b=s.index('private void Start()',a)
contract=s[a:b]
native=(root/'tests/c_api_world_slice_runner.cpp').read_text()
assert 'tick < 720' in contract and 'tick<720' in native
assert 'tick > 300 && tick < 480' in contract and 'tick>300 && tick<480' in native
assert 'tick == 90 || tick == 330' in contract and 'tick==90 || tick==330' in native
assert 'gamecore_interact(handle, 42) != 1' in contract
assert 'gamecore_snapshot_copy(handle, bytes, size) != size' in contract
assert 'gamecore_snapshot_load(handle, bytes, size) != 1' in contract
assert 'native post-save movement failed' in contract
assert 'native restored world state diverged' in contract
assert 'for (ulong i=0;i<40;i++)' not in contract
print('UNITY_NATIVE_CONTRACT_PARITY_PASS')
