from pathlib import Path
root=Path(__file__).resolve().parents[1]
s=(root/'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
assert 'Input.GetAxisRaw(' not in s
for key in ('W','A','S','D','UpArrow','DownArrow','LeftArrow','RightArrow'):
    assert f'Input.GetKey(KeyCode.{key})' in s
assert 'if (move.sqrMagnitude > 1) move.Normalize();' in s
assert 'Input.GetKeyDown(KeyCode.Space)' in s
print('UNITY_INPUT_BINDING_CONTRACT_PASS')
