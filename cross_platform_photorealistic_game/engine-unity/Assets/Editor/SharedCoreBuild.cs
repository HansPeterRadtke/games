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
        // File.Exists uses the process working directory, which may not be the
        // Unity project root when launched by a host-side automation script.
        var absoluteScenePath = Path.Combine(
            Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..")),
            ScenePath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(absoluteScenePath))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(absoluteScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new System.Exception("Could not save generated workshop scene: " + absoluteScenePath);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    public static void BuildLinux()
    {
        EnsureWorkshopScene();
        var projectRoot = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, ".."));
        var output = Path.Combine(projectRoot, "Builds", "Linux", "Workshop.x86_64");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var options = new BuildPlayerOptions {
            scenes = new[] { ScenePath },
            locationPathName = output,
            target = BuildTarget.StandaloneLinux64,
            options = BuildOptions.StrictMode
        };
        var report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
            throw new System.Exception("Linux build failed: " + report.summary.result);
        System.Console.WriteLine("BUILD_PASS " + output + " bytes=" + report.summary.totalSize);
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
