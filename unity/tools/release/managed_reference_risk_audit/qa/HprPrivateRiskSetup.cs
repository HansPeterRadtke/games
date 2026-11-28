// PRIVATE fixture construction, removed only from a new isolated QA buyer
// after assets are saved and source copies are retained in canonical repo.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using HPR.ManagedReferenceRisk;
public static class HprPrivateRiskSetup
{
    private const string Folder = "Assets/HPRPrivateManagedReferenceQA";
    private static string Hash(string path) => Convert.ToBase64String(SHA256.Create().ComputeHash(File.ReadAllBytes(path)));
    private static void Require(bool condition, string msg)
    { if (!condition) throw new InvalidOperationException(msg); }

    public static void Prepare()
    {
        Require(Application.isBatchMode,"Isolated native fixture only");
        string receipt = Environment.GetEnvironmentVariable("HPR_MANAGED_RISK_PREPARE_RECEIPT");
        Require(!string.IsNullOrEmpty(receipt) && !File.Exists(receipt),"New private receipt path required");
        Require(!AssetDatabase.IsValidFolder(Folder),"Test fixture already exists. Never replay on existing assets.");
        AssetDatabase.CreateFolder("Assets", "HPRPrivateManagedReferenceQA");
        var missing = ScriptableObject.CreateInstance<HprPrivateRiskAssetHost>();
        missing.name = "MissingNodeAsset";
        missing.payload = new HprPrivateRiskVanishingType();
        AssetDatabase.CreateAsset(missing, Folder + "/MissingNode.asset");
        var clean = ScriptableObject.CreateInstance<HprPrivateRiskAssetHost>();
        clean.name = "CleanNodeAsset";
        clean.payload = new HprPrivateRiskStableData();
        AssetDatabase.CreateAsset(clean, Folder + "/CleanNode.asset");
        var go = new GameObject("ManagedReferenceHost");
        try
        {
            var component = go.AddComponent<HprPrivateRiskBehaviourHost>();
            component.payload = new HprPrivateRiskVanishingType();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, Folder + "/MissingNode.prefab");
            Require(prefab != null,"Native prefab save failed");
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
        AssetDatabase.SaveAssets();
        var scan = HprManagedReferenceScanner.Scan(Folder);
        Require(scan.status == "CLEAR_WITH_LIMITS" && scan.missingTypeReferences == 0 &&
            scan.prefabAssetsInspected == 1 && scan.scriptableAssetPathsInspected == 2,
            "Already-missing type or scanner did not inspect actual saved setup assets");
        string missingFile = Folder + "/MissingNode.asset";
        string prefabFile = Folder + "/MissingNode.prefab";
        string cleanFile = Folder + "/CleanNode.asset";
        string manifest = "Packages/manifest.json";
        Require(File.ReadAllText(missingFile).Contains("HprPrivateRiskVanishingType") &&
            File.ReadAllText(prefabFile).Contains("HprPrivateRiskVanishingType"),
            "Unity did not save the disposable managed reference type into the asset/prefab");
        // Exact source bytes are later read back without modifying originals.
        using(var stream = new FileStream(receipt,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var writer=new StreamWriter(stream))
        {
            writer.WriteLine("HPR_MANAGED_RISK_NATIVE_PREPARE_PASS");
            writer.WriteLine("unity=" + Application.unityVersion);
            writer.WriteLine("missing_asset_sha=" + Hash(missingFile));
            writer.WriteLine("missing_prefab_sha=" + Hash(prefabFile));
            writer.WriteLine("clean_asset_sha=" + Hash(cleanFile));
            writer.WriteLine("manifest_sha=" + Hash(manifest));
            writer.WriteLine("missing_type=HprPrivateRiskVanishingType");
        }
        Debug.Log("HPR_MANAGED_RISK_NATIVE_PREPARE_PASS");
    }
}
#endif
