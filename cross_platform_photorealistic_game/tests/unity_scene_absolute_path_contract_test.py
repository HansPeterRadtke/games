from pathlib import Path
s=(Path(__file__).resolve().parents[1]/'engine-unity/Assets/Editor/SharedCoreBuild.cs').read_text()
assert 'var absoluteScenePath = Path.Combine(' in s
assert 'UnityEngine.Application.dataPath' in s
assert 'File.Exists(absoluteScenePath)' in s
assert 'Directory.CreateDirectory(Path.GetDirectoryName(absoluteScenePath))' in s
assert 'if (!EditorSceneManager.SaveScene(scene, ScenePath))' in s
assert 'File.Exists(ScenePath)' not in s
print('UNITY_SCENE_ABSOLUTE_PATH_CONTRACT_PASS')
