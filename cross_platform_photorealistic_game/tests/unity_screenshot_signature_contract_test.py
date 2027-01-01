"""Source-level screenshot gate, not evidence that Unity ran."""
from pathlib import Path
r=Path(__file__).resolve().parents[1]
s=(r/'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
proof=s[s.index('private IEnumerator CompleteSmokeAfterScreenshot('):s.index('private static GameObject Primitive(')]
for marker in ('pngMagic', 'header[12]', 'header[15]', 'width <= 0 || height <= 0',
               'WORLD_SLICE_PLAYER_FAIL screenshot invalid PNG header',
               'WORLD_SLICE_PLAYER_PASS visuals=1'):
    assert marker in proof, marker
assert proof.index('width <= 0 || height <= 0') < proof.index('WORLD_SLICE_PLAYER_PASS')
print('UNITY_SCREENSHOT_SIGNATURE_GATE_PASS source-only')
