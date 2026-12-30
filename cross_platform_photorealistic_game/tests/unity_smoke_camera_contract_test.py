from pathlib import Path
p = Path(__file__).resolve().parents[1] / 'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs'
s = p.read_text()
assert 'private void SnapCameraToPlayer()' in s
assert s.index('SnapCameraToPlayer();') < s.index('ScreenCapture.CaptureScreenshot(screenshot);')
assert 'cameraTransform.position = playerVisual.position + new Vector3(-5, 3, -6);' in s
assert 'Smoke camera did not follow restored player' in s
print('UNITY_SMOKE_CAMERA_CONTRACT_PASS')
