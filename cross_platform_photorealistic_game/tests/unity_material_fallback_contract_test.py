from pathlib import Path
s=(Path(__file__).resolve().parents[1]/'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
assert 'Shader.Find("Universal Render Pipeline/Lit")' in s
assert 'Shader.Find("Standard")' in s
assert 'Shader.Find("Unlit/Color")' in s
assert 'shader == null || !shader.isSupported' in s
assert 'No supported shader for procedural workshop visuals' in s
assert 'renderer.material = new Material(shader);' in s
print('UNITY_MATERIAL_FALLBACK_CONTRACT_PASS')
