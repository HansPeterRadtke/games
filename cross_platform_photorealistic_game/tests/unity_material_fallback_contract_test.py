from pathlib import Path
s=(Path(__file__).resolve().parents[1]/'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
for candidate in ('Universal Render Pipeline/Lit','Standard','Unlit/Color'):
    assert '"'+candidate+'"' in s
assert 'foreach (var candidate in new[]' in s
assert 'if (found != null && found.isSupported) { shader = found; break; }' in s
assert 'if (shader == null)' in s
assert 'No supported shader for procedural workshop visuals' in s
assert 'var material = new Material(shader);' in s
assert 'Shader.Find("Universal Render Pipeline/Lit") ??' not in s
print('UNITY_MATERIAL_SUPPORTED_FALLBACK_PASS')

# Optional metallic/roughness controls must not assume a particular pipeline.
for property_name in ('_Metallic', '_Smoothness', '_Glossiness'):
    assert 'material.HasProperty("' + property_name + '")' in s
assert 'renderer.material = material;' in s
