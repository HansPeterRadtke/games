// PRIVATE UNEXECUTED native QA author fixture. Copy into Assets/Editor of
// a fresh, disposable Unity test project; HprOverrideQaBehaviour.cs goes in
// Assets/ outside Editor. NEVER include these files in buyer packages.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HPR.PrefabOverrideRisk;
using UnityEditor;
using UnityEngine;

public static class HprPrefabOverrideRiskNativeQa
{
    private const string BasePath = "Assets/HPR_OVERRIDES_QA_BASE.prefab";
    private const string VariantPath = "Assets/HPR_OVERRIDES_QA_VARIANT.prefab";
    private const string StructuralPath = "Assets/HPR_OVERRIDES_QA_STRUCTURE.prefab";

    private static void Require(bool valid, string why)
    { if (!valid) throw new InvalidOperationException("HPR_PREFAB_OVERRIDE_QA: " + why); }

    private static string Hash(string relativePath)
    {
        using (var sha = SHA256.Create())
        using (var file = File.OpenRead(relativePath))
            return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
    }

    private static GameObject StartInstance(GameObject prefab)
    {
        var instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        Require(instance != null, "Failed to instantiate QA source prefab");
        return instance;
    }

    public static void Run()
    {
        string dest = Environment.GetEnvironmentVariable("HPR_PREFAB_RISK_QA_OUT");
        Require(Application.isBatchMode && !string.IsNullOrEmpty(dest) &&
                Path.IsPathRooted(dest) &&
                dest.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/", StringComparison.Ordinal) &&
                !Directory.Exists(dest) && !File.Exists(dest),
            "Use a fresh private QA evidence folder outside a disposable Unity project");
        Require(AssetDatabase.LoadAssetAtPath<GameObject>(BasePath) == null &&
                AssetDatabase.LoadAssetAtPath<GameObject>(VariantPath) == null &&
                AssetDatabase.LoadAssetAtPath<GameObject>(StructuralPath) == null,
            "QA prefab names collide with existing source assets");
        var original = new GameObject("HPR QA Base");
        original.AddComponent<HprOverrideQaBehaviour>();
        original.AddComponent<BoxCollider>();
        var child = new GameObject("BaseChild");
        child.transform.SetParent(original.transform, false);
        try
        {
            Require(PrefabUtility.SaveAsPrefabAsset(original, BasePath) != null,
                "Failed saving original prefab with test component and base child");
        }
        finally { UnityEngine.Object.DestroyImmediate(original); }
        AssetDatabase.SaveAssets();

        var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BasePath);
        Require(basePrefab != null, "Original QA prefab cannot be loaded");
        var variant = StartInstance(basePrefab);
        try
        {
            var component = variant.GetComponent<HprOverrideQaBehaviour>();
            Require(component != null, "Original QA component missing");
            component.movementSpeed = 2.5f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            Require(PrefabUtility.SaveAsPrefabAsset(variant, VariantPath) != null,
                "Failed saving valid property-only prefab variant");
        }
        finally { UnityEngine.Object.DestroyImmediate(variant); }
        AssetDatabase.SaveAssets();
        Require(AssetDatabase.LoadAssetAtPath<GameObject>(VariantPath) != null,
            "Valid property-only QA variant not loadable");
        string baseBefore = Hash(BasePath);
        string simpleBefore = Hash(VariantPath);
        var valid = RiskScanner.Scan("Assets");
        Require(!valid.incomplete && valid.prefabsVisited >= 2 &&
                valid.instancesVisited > 0 && valid.modificationsVisited > 0 &&
                valid.status == "CLEAR_WITH_LIMITS" && valid.reviews == 0,
            "Expected a valid property-only QA variant to remain clear within limits");
        Require(Hash(BasePath) == baseBefore && Hash(VariantPath) == simpleBefore,
            "Valid scan changed original saved prefab bytes");

        // Deliberately use a DIFFERENT prefab variant to exercise four
        // structural categories plus a legitimate array element index.
        var structural = StartInstance(basePrefab);
        try
        {
            var component = structural.GetComponent<HprOverrideQaBehaviour>();
            Require(component != null && component.speedMultipliers != null &&
                    component.speedMultipliers.Length >= 2,
                    "Cannot construct indexed collection test data");
            component.speedMultipliers[1] = 42f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            structural.AddComponent<Rigidbody>(); // Added component.
            var collider = structural.GetComponent<BoxCollider>();
            Require(collider != null, "Original test Collider missing");
            UnityEngine.Object.DestroyImmediate(collider); // Removed component.
            var added = new GameObject("AddedChild");
            added.transform.SetParent(structural.transform, false); // Added child.
            var removed = structural.transform.Find("BaseChild");
            Require(removed != null, "Original test child missing");
            UnityEngine.Object.DestroyImmediate(removed.gameObject); // Removed child.
            Require(PrefabUtility.SaveAsPrefabAsset(structural, StructuralPath) != null,
                "Failed saving independent structural-override variant");
        }
        finally { UnityEngine.Object.DestroyImmediate(structural); }
        AssetDatabase.SaveAssets();
        Require(AssetDatabase.LoadAssetAtPath<GameObject>(StructuralPath) != null,
            "Structural QA variant not loadable");
        string structuralBefore = Hash(StructuralPath);
        var report = RiskScanner.Scan("Assets");
        Require(!report.incomplete && report.prefabsVisited >= 3 &&
                report.instancesVisited >= 2 && report.modificationsVisited > 0,
            "Real structural prefab scan coverage is incomplete");
        Require(report.status == "REVIEW_REQUIRED" &&
                report.addedComponents > 0 && report.removedComponents > 0 &&
                report.addedGameObjects > 0 && report.removedGameObjects > 0 &&
                report.indexedCollectionOverrides > 0,
            "Expected structural and indexed-list read-only review was not found");
        Require(report.findings.Any(x => x.kind == "STRUCTURAL_OVERRIDE_REVIEW") &&
                report.findings.Any(x => x.kind == "INDEXED_COLLECTION_OVERRIDE_REVIEW"),
            "Review finding classifications are missing");
        Require(Hash(BasePath) == baseBefore && Hash(VariantPath) == simpleBefore &&
                Hash(StructuralPath) == structuralBefore,
            "Read-only review modified an original saved prefab asset");
        Directory.CreateDirectory(dest);
        RiskWindow.ExportFreshJson(Path.Combine(dest, "valid-before-structure.json"), valid);
        RiskWindow.ExportFreshJson(Path.Combine(dest, "structural-and-indexed.json"), report);
        File.WriteAllText(Path.Combine(dest, "native-qa-receipt.txt"),
            "NATIVE_EDITOR_QA=PASS\nUnity=" + Application.unityVersion +
            "\nPrefabs=" + report.prefabsVisited +
            "\nInstances=" + report.instancesVisited +
            "\nStructuralRecords=" + report.structuralRecordsVisited +
            "\nAddedComponents=" + report.addedComponents +
            "\nRemovedComponents=" + report.removedComponents +
            "\nAddedGameObjects=" + report.addedGameObjects +
            "\nRemovedGameObjects=" + report.removedGameObjects +
            "\nIndexedCollectionOverrides=" + report.indexedCollectionOverrides +
            "\nORIGINAL_PREFAB_BYTES_UNCHANGED=PASS\n");
    }
}
#endif
