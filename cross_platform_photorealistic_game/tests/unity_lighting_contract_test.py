"""Visual lighting source guard, not engine screenshot acceptance."""
from pathlib import Path
r=Path(__file__).resolve().parents[1]
s=(r/'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
assert 'light.shadows = LightShadows.Soft;' in s
assert 'directional.shadows = LightShadows.Soft;' in s
assert 'RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;' in s
assert 'RenderSettings.ambientLight = new Color(.26f, .30f, .34f);' in s
assert 'cam.GetComponent<Camera>().allowHDR = true;' in s
assert 'cam.GetComponent<Camera>().allowMSAA = true;' in s
print('UNITY_WORKSHOP_LIGHTING_SOURCE_PASS')
