"""Unity source-level save protection contract, not native runtime evidence."""
from pathlib import Path
r = Path(__file__).resolve().parents[1]
s = (r / 'engine-unity/Assets/Scripts/SharedCoreNativeBridge.cs').read_text()
save = s[s.index('    private bool Save()'):s.index('    private bool Load()')]
assert 'File.WriteAllBytes(SavePath,bytes)' not in save
assert 'var pending = SavePath + ".pending";' in save
assert 'File.WriteAllBytes(pending, bytes)' in save
assert 'if (File.Exists(SavePath)) File.Replace(pending, SavePath, null)' in save
assert 'else File.Move(pending, SavePath)' in save
assert save.index('File.WriteAllBytes(pending, bytes)') < save.index('File.Replace(pending, SavePath, null)')
assert 'catch (Exception ex)' in save and 'return false;' in save
assert 'finally' in save and 'File.Delete(pending)' in save
print('UNITY_STAGED_SAVE_CONTRACT_PASS source-only')

load = s[s.index('    private bool Load()'):s.index('    private void SyncArtifactVisual()')]
assert 'catch (IOException ex)' in load
assert 'catch (UnauthorizedAccessException ex)' in load
assert 'bytes = File.ReadAllBytes(SavePath)' in load
assert 'bytes.Length <= 0 || bytes.Length > 16 * 1024 * 1024' in load
assert load.index('bytes = File.ReadAllBytes') < load.index('gamecore_snapshot_load(world,bytes,bytes.Length)')
