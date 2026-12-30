using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class SharedCoreBuild
{
    private const string ScenePath = "Assets/Scenes/Workshop.unity";

    private static void EnsureWorkshopScene()
    {
        if (!File.Exists(ScenePath))
        {
            // A fresh Git checkout has no generated Assets/Scenes directory.
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    public static void BuildWindows()
    {
        EnsureWorkshopScene();
        var projectRoot = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, ".."));
        var output = Path.Combine(projectRoot, "Builds", "Windows", "Workshop.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var options = new BuildPlayerOptions {
            scenes = new[] { ScenePath },
            locationPathName = output,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.StrictMode
        };
        var report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
            throw new System.Exception("Windows build failed: " + report.summary.result);
        System.Console.WriteLine("BUILD_PASS " + output + " bytes=" + report.summary.totalSize);
    }
}
