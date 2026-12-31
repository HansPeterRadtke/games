from pathlib import Path
s=(Path(__file__).resolve().parents[1]/'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
a=s.index('private IEnumerator RunPlayerSmoke()');b=s.index('private IEnumerator CompleteSmokeAfterScreenshot',a)
smoke=s[a:b]
assert 'var savedState = ReadPlayerState(world);' in smoke
assert 'var restoredState = ReadPlayerState(world);' in smoke
for field in ('x','y','z','yaw','velocity_x','velocity_y','velocity_z'):
    assert f'restoredState.{field} - savedState.{field}' in smoke,field
assert 'restoredState.grounded != savedState.grounded' in smoke
assert 'Player position and motion not restored from file' in smoke
assert 'size <= 0 || size > 16 * 1024 * 1024' in s
assert 'file.Length <= 0 || file.Length > 16 * 1024 * 1024' in s
assert s.index('file.Length <= 0') < s.index('File.ReadAllBytes(SavePath)')
print('UNITY_FULL_STATE_RESTORE_CONTRACT_PASS')
