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
