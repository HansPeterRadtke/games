from pathlib import Path
s=(Path(__file__).resolve().parents[1]/'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
start=s.index('private IEnumerator RunPlayerSmoke()')
end=s.index('private IEnumerator CompleteSmokeAfterScreenshot',start)
smoke=s[start:end]
assert 'SyncArtifactVisual();' in smoke
assert 'artifactVisual.gameObject.SetActive(false)' not in smoke
assert 'Restored artifact visibility diverged from native world' in smoke
assert smoke.index('Restored artifact visibility diverged from native world') < smoke.index('ScreenCapture.CaptureScreenshot(screenshot)')
print('UNITY_ARTIFACT_SMOKE_CONTRACT_PASS')
