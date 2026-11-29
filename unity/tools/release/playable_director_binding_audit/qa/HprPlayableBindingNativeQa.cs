// PRIVATE future native acceptance fixture. NOT executed, NOT buyer code.
// Copy to Assets/Editor in a fresh, disposable Unity author project;
// HprBindingQaAsset.cs goes to Assets/ outside Editor.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HPR.PlayableBindingAudit;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;

public static class HprPlayableBindingNativeQa
{
    const string GoodPath = "Assets/HPR_PLAYABLE_QA_BOUND.prefab";
    const string BrokenPath = "Assets/HPR_PLAYABLE_QA_UNBOUND.prefab";
    const string AssetPath = "Assets/HPR_PLAYABLE_QA_SOURCE.asset";
    static void Require(bool ok, string message)
    { if (!ok) throw new InvalidOperationException("HPR_PLAYABLE_BINDING_NATIVE_QA: " + message); }

    static string Hash(string path)
    {
        using (var sha = SHA256.Create())
        using (var stream = File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
    }

    static void CreatePrefab(HprBindingQaAsset playable, string path, bool withBinding)
    {
        var root = new GameObject(withBinding ? "Bound director" : "Unbound director");
        try
        {
            var renderer = root.AddComponent<MeshRenderer>();
            var director = root.AddComponent<PlayableDirector>();
            director.playableAsset = playable;
            if (withBinding)
                director.SetGenericBinding(playable, renderer);
            Require(PrefabUtility.SaveAsPrefabAsset(root, path) != null,
                "Could not save original author fixture prefab " + path);
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    public static void Run()
    {
        string evidence = Environment.GetEnvironmentVariable("HPR_PLAYABLE_QA_OUT");
        Require(Application.isBatchMode && !string.IsNullOrWhiteSpace(evidence) &&
                Path.IsPathRooted(evidence) &&
                evidence.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/",
                    StringComparison.Ordinal) &&
                !Directory.Exists(evidence) && !File.Exists(evidence),
            "Expected fresh private evidence location outside the buyer project");
        foreach (var path in new[] { GoodPath, BrokenPath, AssetPath })
            Require(AssetDatabase.LoadMainAssetAtPath(path) == null,
                "Test fixture cannot overwrite another existing asset: " + path);
        var asset = ScriptableObject.CreateInstance<HprBindingQaAsset>();
        AssetDatabase.CreateAsset(asset, AssetPath);
        AssetDatabase.SaveAssets();
        Require(AssetDatabase.LoadAssetAtPath<HprBindingQaAsset>(AssetPath) != null,
            "The original test PlayableAsset was not serialized");
        CreatePrefab(asset, GoodPath, true);
        AssetDatabase.SaveAssets();
        string goodHash = Hash(GoodPath);
        string assetHash = Hash(AssetPath);
        var control = BindingScanner.Scan("Assets");
        Require(!control.incomplete && control.prefabsVisited >= 1 &&
                control.directorsVisited >= 1 && control.outputsRequiringTarget >= 1 &&
                control.outputsWithBinding >= 1 && control.status == "CLEAR_WITH_LIMITS",
            "A valid saved prefab generic track binding must remain clear within scope");
        Require(Hash(GoodPath) == goodHash && Hash(AssetPath) == assetHash,
            "Read-only scanner rewrote a valid prefab or playable asset");
        CreatePrefab(asset, BrokenPath, false);
        AssetDatabase.SaveAssets();
        string badHash = Hash(BrokenPath);
        var missing = BindingScanner.Scan("Assets");
        Require(!missing.incomplete && missing.directorsVisited >= 2 &&
                missing.outputsWithBinding >= 1 && missing.outputsWithoutBinding >= 1 &&
                missing.status == "REVIEW_REQUIRED" &&
                missing.findings.Any(x => x.category == "MISSING_TRACK_BINDING_REVIEW" &&
                    x.prefab == BrokenPath),
            "Original unbound prefab must be separately flagged for review");
        Require(Hash(GoodPath) == goodHash && Hash(BrokenPath) == badHash &&
                Hash(AssetPath) == assetHash,
            "Read-only scan modified the originals");
        Directory.CreateDirectory(evidence);
        BindingWindow.ExportFreshJson(Path.Combine(evidence, "good-control.json"), control);
        BindingWindow.ExportFreshJson(Path.Combine(evidence, "missing-track.json"), missing);
        File.WriteAllText(Path.Combine(evidence, "receipt.txt"),
            "NATIVE_PLAYABLE_QA=PASS\nUNITY_VERSION=" + Application.unityVersion +
            "\nDIRECTORS=" + missing.directorsVisited +
            "\nOUTPUTS=" + missing.outputsRequiringTarget +
            "\nMISSING_BINDINGS=" + missing.outputsWithoutBinding +
            "\nPREFAB_AND_PLAYABLE_ASSET_BYTES_UNCHANGED=PASS\n");
    }
}
#endif
