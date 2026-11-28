// PRIVATE native author exporter and independent buyer missing-type verifier.
// Compiles even AFTER the disposable HprPrivateRiskVanishingType source is
// removed from the disposable Unity project. Never ship in customer archive.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using HPR.ManagedReferenceRisk;
public static class HprPrivateRiskNativeQa
{
    private const string Folder = "Assets/HPRPrivateManagedReferenceQA";
    private static void Require(bool okay, string reason)
    { if (!okay) throw new InvalidOperationException(reason); }
    private static string Hash(string path) => Convert.ToBase64String(SHA256.Create().ComputeHash(File.ReadAllBytes(path)));

    public static void Export()
    {
        Require(Application.isBatchMode, "Private native exporter only");
        string archive=Environment.GetEnvironmentVariable("HPR_MANAGED_RISK_ARCHIVE");
        Require(!string.IsNullOrEmpty(archive) && !File.Exists(archive),"New archive path required");
        AssetDatabase.ExportPackage("Assets/HPRManagedReferenceRisk",archive,ExportPackageOptions.Recurse);
        Require(new FileInfo(archive).Length>4000,"Native export was unexpectedly small");
        Debug.Log("HPR_MANAGED_RISK_NATIVE_EXPORT_PASS");
    }

    private static string ReadExpected(string contents,string key)
    {
        string[] lines=contents.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
        string prefix=key+"=";
        var found=lines.Where(s=>s.StartsWith(prefix,StringComparison.Ordinal)).ToArray();
        Require(found.Length==1,"Missing or duplicate preparation hash key: "+key);
        return found[0].Substring(prefix.Length);
    }

    public static void Verify()
    {
        Require(Application.isBatchMode,"Private native buyer fixture only");
        string output=Environment.GetEnvironmentVariable("HPR_MANAGED_RISK_VERIFY_RECEIPT");
        string prepared=Environment.GetEnvironmentVariable("HPR_MANAGED_RISK_PREPARE_RECEIPT");
        Require(!string.IsNullOrEmpty(output) && !File.Exists(output) &&
            !string.IsNullOrEmpty(prepared) && File.Exists(prepared),"New receipt and existing prepare proof required");
        string pre=File.ReadAllText(prepared);
        Require(pre.Contains("HPR_MANAGED_RISK_NATIVE_PREPARE_PASS"),"Actual first stage did not pass");
        string missAsset=Folder+"/MissingNode.asset";
        string missPrefab=Folder+"/MissingNode.prefab";
        string cleanAsset=Folder+"/CleanNode.asset";
        Require(Hash(missAsset)==ReadExpected(pre,"missing_asset_sha") &&
            Hash(missPrefab)==ReadExpected(pre,"missing_prefab_sha") &&
            Hash(cleanAsset)==ReadExpected(pre,"clean_asset_sha") &&
            Hash("Packages/manifest.json")==ReadExpected(pre,"manifest_sha"),
            "Original files were modified while removing missing type source");
        var missingHost=AssetDatabase.LoadAssetAtPath<HprPrivateRiskAssetHost>(missAsset);
        var cleanHost=AssetDatabase.LoadAssetAtPath<HprPrivateRiskAssetHost>(cleanAsset);
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(missPrefab);
        var component=prefab != null?prefab.GetComponent<HprPrivateRiskBehaviourHost>():null;
        Require(missingHost!=null && cleanHost!=null && component!=null,"Native saved host objects unavailable");
        Require(UnityEditor.SerializationUtility.HasManagedReferencesWithMissingTypes(missingHost),
            "Official Unity API did not detect saved missing managed type in ScriptableObject");
        // A *cached* Prefab Asset component can return false from the general
        // host API even while PrefabUtility flags the underlying missing type.
        // Inspect the actual isolated Prefab contents, never the cached object
        // alone; our scanner must do exactly the same to avoid false CLEAR.
        Require(PrefabUtility.HasManagedReferencesWithMissingTypes(prefab),
            "Official Unity prefab API failed to recognize the missing managed type");
        GameObject isolatedPrefab = null;
        try
        {
            isolatedPrefab = PrefabUtility.LoadPrefabContents(missPrefab);
            Require(isolatedPrefab != null,"Could not safely load isolated prefab contents");
            var isolatedHost = isolatedPrefab.GetComponent<HprPrivateRiskBehaviourHost>();
            Require(isolatedHost != null &&
                UnityEditor.SerializationUtility.HasManagedReferencesWithMissingTypes(isolatedHost) &&
                UnityEditor.SerializationUtility.GetManagedReferencesWithMissingTypes(isolatedHost).Length == 1,
                "Official Unity host API lost the missing type inside isolated Prefab Mode");
        }
        finally { if (isolatedPrefab != null) PrefabUtility.UnloadPrefabContents(isolatedPrefab); }
        Require(!UnityEditor.SerializationUtility.HasManagedReferencesWithMissingTypes(cleanHost),
            "Known clean stable type incorrectly diagnosed as missing");
        var report=HprManagedReferenceScanner.Scan(Folder);
        Require(report.status=="RISK" && report.notInspected==0 &&
            report.prefabAssetsInspected==1 && report.scriptableAssetPathsInspected==2 &&
            report.hostsInspected==3 && report.missingTypeReferences==2 && report.findings.Count==2,
            "Scanner failed to cover two real saved missing refs and a clean host");
        Require(report.findings.Count(x=>x.code=="MISSING_SERIALIZED_TYPE" &&
            x.severity=="RISK" && x.className=="HprPrivateRiskVanishingType" &&
            x.assemblyName=="Assembly-CSharp" && x.managedReferenceId!="") == 2,
            "Unexpected missing class/assembly or reference IDs");
        Require(report.findings.Any(x=>x.assetPath==missAsset) &&
            report.findings.Any(x=>x.assetPath==missPrefab),
            "Scan lost saved asset path and prefab context");
        string reportFile=Path.ChangeExtension(output,".json");
        HprManagedReferenceScanner.ExportNewJson(reportFile,report);
        string serialized=File.ReadAllText(reportFile);
        Require(serialized.Contains("HprPrivateRiskVanishingType") &&
            serialized.Contains("MissingNode.prefab") &&
            !serialized.Contains("PRIVATE_FIELD_SENTINEL_NEVER_INCLUDE_IN_REPORT_7321") &&
            !serialized.Contains("secretPayload"),
            "JSON lost real missing type or leaked serialized field contents");
        bool refusedOverwrite=false;
        try { HprManagedReferenceScanner.ExportNewJson(reportFile,report); }
        catch(IOException) { refusedOverwrite=true; }
        Require(refusedOverwrite,"Create-only JSON report overwrote its previous content");
        bool refusedInProject=false;
        string inProject="Assets/HPRPrivateManagedReferenceQA/forbidden-report.json";
        // Use an absolute path so we test rejection, not just relative-path refusal.
        try { HprManagedReferenceScanner.ExportNewJson(Path.GetFullPath(inProject),report); }
        catch(IOException) { refusedInProject=true; }
        Require(refusedInProject && !File.Exists(inProject),"Scanner wrote into the Unity project");
        var invalid=HprManagedReferenceScanner.Scan("Packages");
        Require(invalid.status=="INCOMPLETE" && invalid.findings.Any(x=>x.code=="SCAN_INCOMPLETE"),
            "Invalid directory was incorrectly reported as a verified clear scan");
        var window=HprManagedReferenceRiskWindow.Open();
        Require(window!=null,"Installed native audit EditorWindow failed to open");
        try
        {
            var field=typeof(HprManagedReferenceRiskWindow).GetField("report",BindingFlags.Instance|BindingFlags.NonPublic);
            Require(field!=null,"Actual GUI report field unavailable");
            field.SetValue(window,report);
            Require(((HprManagedRiskReport)field.GetValue(window)).missingTypeReferences==2,
                "Actual GUI did not receive findings");
        }
        finally {window.Close();}
        Require(Hash(missAsset)==ReadExpected(pre,"missing_asset_sha") &&
            Hash(missPrefab)==ReadExpected(pre,"missing_prefab_sha") &&
            Hash(cleanAsset)==ReadExpected(pre,"clean_asset_sha") &&
            Hash("Packages/manifest.json")==ReadExpected(pre,"manifest_sha"),
            "Read-only scan or JSON export changed the saved source asset bytes");
        using(var stream=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var writer=new StreamWriter(stream))
        {
            writer.WriteLine("HPR_MANAGED_RISK_REAL_NATIVE_PASS");
            writer.WriteLine("unity="+Application.unityVersion);
            writer.WriteLine("saved_prefab_assets_inspected=1");
            writer.WriteLine("saved_scriptable_asset_paths_inspected=2");
            writer.WriteLine("actual_missing_type_hosts=2");
            writer.WriteLine("clean_host_false_positive=NONE");
            writer.WriteLine("expected_assembly_class_and_reference_ids=PASS");
            writer.WriteLine("real_editor_window=PASS");
            writer.WriteLine("json_no_serialized_field_content=PASS");
            writer.WriteLine("create_only_report_and_inproject_write_rejection=PASS");
            writer.WriteLine("original_asset_prefab_and_manifest_hashes_unchanged=PASS");
        }
        Debug.Log("HPR_MANAGED_RISK_REAL_NATIVE_PASS");
    }
}
#endif
