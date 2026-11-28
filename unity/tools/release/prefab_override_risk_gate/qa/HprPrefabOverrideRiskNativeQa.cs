// Private native QA only: copy into the Editor folder of a fresh test project.
// DO NOT ship with Assets/HPRPrefabOverrideRisk or run in a customer's project.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HPR.PrefabOverrideRisk;
using UnityEditor;
using UnityEngine;

public class HprOverrideQaBehaviour : MonoBehaviour
{
    public float movementSpeed = 1f;
}

public static class HprPrefabOverrideRiskNativeQa
{
    private const string BasePath = "Assets/HPR_OVERRIDES_QA_BASE.prefab";
    private const string VariantPath = "Assets/HPR_OVERRIDES_QA_VARIANT.prefab";

    private static void Require(bool valid, string why)
    { if (!valid) throw new Exception("HPR_PREFAB_OVERRIDE_QA: " + why); }

    private static string Hash(string relativePath)
    {
        using (var sha = SHA256.Create())
        using (var file = File.OpenRead(relativePath))
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
    }

    public static void Run()
    {
        string dest = Environment.GetEnvironmentVariable("HPR_PREFAB_RISK_QA_OUT");
        Require(Application.isBatchMode && !string.IsNullOrEmpty(dest) &&
                Path.IsPathRooted(dest) &&
                dest.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/", StringComparison.Ordinal) &&
                !Directory.Exists(dest) && !File.Exists(dest),
            "Use a fresh private QA receipt folder outside the buyer project.");
        Require(AssetDatabase.LoadAssetAtPath<GameObject>(BasePath) == null &&
                AssetDatabase.LoadAssetAtPath<GameObject>(VariantPath) == null,
            "QA prefab filenames must not collide with existing project files.");
        var original = new GameObject("HPR QA Base");
        original.AddComponent<HprOverrideQaBehaviour>();
        try { Require(PrefabUtility.SaveAsPrefabAsset(original, BasePath) != null,
                     "base prefab was not saved"); }
        finally { UnityEngine.Object.DestroyImmediate(original); }
        AssetDatabase.SaveAssets();
        var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BasePath);
        Require(basePrefab != null, "base prefab cannot be reloaded");
        var instance = PrefabUtility.InstantiatePrefab(basePrefab) as GameObject;
        Require(instance != null, "failed to instantiate base prefab");
        try
        {
            var cmp = instance.GetComponent<HprOverrideQaBehaviour>();
            Require(cmp != null, "test behaviour missing");
            cmp.movementSpeed = 2.5f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(cmp);
            Require(PrefabUtility.SaveAsPrefabAsset(instance, VariantPath) != null,
                "failed to save QA variant with true override");
        }
        finally { UnityEngine.Object.DestroyImmediate(instance); }
        AssetDatabase.SaveAssets();
        var savedVariant = AssetDatabase.LoadAssetAtPath<GameObject>(VariantPath);
        Require(savedVariant != null, "saved variant missing");
        string baseBefore = Hash(BasePath);
        string variantBefore = Hash(VariantPath);
        var report = RiskScanner.Scan("Assets");
        Require(!report.incomplete && report.prefabsVisited >= 2 &&
                report.instancesVisited >= 1 && report.modificationsVisited >= 1,
                "valid native prefab+variant scan did not inspect expected overrides");
        Require(report.status == "CLEAR_WITH_LIMITS", "valid prefab variant wrongly flagged");
        Require(Hash(BasePath) == baseBefore && Hash(VariantPath) == variantBefore,
                "read-only scan modified saved QA prefab bytes");
        Directory.CreateDirectory(dest);
        RiskWindow.ExportFreshJson(Path.Combine(dest, "valid.json"), report);
        File.WriteAllText(Path.Combine(dest, "receipt.txt"),
            "NATIVE_EDITOR_QA=PASS\nUnity=" + Application.unityVersion +
            "\nPrefabs=" + report.prefabsVisited +
            "\nOverrides=" + report.modificationsVisited +
            "\nORIGINAL_PREFAB_BYTES_UNCHANGED=PASS\n");
    }
}
#endif
