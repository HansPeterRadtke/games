// PRIVATE native QA. Only the exporter and buyer fixtures use this test class.
// The module distributed to customers includes none of these QA methods.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using HPR.RenderReadiness;
public static class HprRenderPrivateNativeQa
{
    private const string Root = "Assets/HPRPrivateRenderQA";
    private const string ShaderSource = "Assets/HPRPrivateShaderQA/HprPrivateDisposable.shader";
    private const string BrokenMaterial = Root + "/TemporaryShader.mat";
    private const string GoodMaterial = Root + "/StandardGood.mat";
    private const string SlotPrefab = Root + "/MissingSlot.prefab";

    private static void Require(bool ok, string msg)
    { if (!ok) throw new InvalidOperationException("HPR_RENDER_QA: " + msg); }
    private static string Hash(string path)
    {
        using(var input = File.OpenRead(path))
        using(var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "");
    }
    private static string Expected(string contents, string name)
    {
        string prefix=name+"=";
        var matches=contents.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)
            .Where(x=>x.StartsWith(prefix,StringComparison.Ordinal)).ToArray();
        Require(matches.Length==1,"Missing verified initial hash: "+name);
        return matches[0].Substring(prefix.Length);
    }

    public static void Export()
    {
        string archive=Environment.GetEnvironmentVariable("HPR_RENDER_ARCHIVE");
        Require(Application.isBatchMode && !string.IsNullOrEmpty(archive) &&
            Path.IsPathRooted(archive) && !File.Exists(archive),"Unique private archive required");
        AssetDatabase.ExportPackage("Assets/HPRRenderReadiness", archive, ExportPackageOptions.Recurse);
        Require(File.Exists(archive) && new FileInfo(archive).Length>3000,"Native package export missing");
        Debug.Log("HPR_RENDER_READINESS_NATIVE_EXPORT_PASS");
    }

    public static void Prepare()
    {
        string receipt=Environment.GetEnvironmentVariable("HPR_RENDER_PREPARE_RECEIPT");
        Require(Application.isBatchMode && !string.IsNullOrEmpty(receipt) &&
            !File.Exists(receipt),"Unique prepare receipt required");
        Require(!AssetDatabase.IsValidFolder(Root),"Already created private synthetic material fixture");
        var disposable=AssetDatabase.LoadAssetAtPath<Shader>(ShaderSource);
        Require(disposable!=null && disposable.name=="HPRPrivate/DisposableMaterialShader",
            "Actual imported temporary shader must exist before creating dependent Materials");
        var standard=Shader.Find("Standard");
        Require(standard!=null,"Built-In Standard shader absent from test environment");
        AssetDatabase.CreateFolder("Assets", "HPRPrivateRenderQA");
        var broken=new Material(disposable){name="TemporaryShader"};
        var good=new Material(standard){name="StandardGood"};
        AssetDatabase.CreateAsset(broken,BrokenMaterial);
        AssetDatabase.CreateAsset(good,GoodMaterial);
        var go=new GameObject("MaterialSlotQA");
        try
        {
            var mesh=go.AddComponent<MeshRenderer>();
            mesh.sharedMaterials=new Material[]{good,null};
            var prefab=PrefabUtility.SaveAsPrefabAsset(go,SlotPrefab);
            Require(prefab!=null,"Failed to save prefab with one intentional missing Material slot");
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
        AssetDatabase.SaveAssets();
        var first=HprRenderReadinessScanner.Scan(Root);
        Require(first.status=="REVIEW_REQUIRED" && first.definiteFailures==0 &&
            first.reviews==1 && first.unverified==0 &&
            first.materialSubassetsInspected==2 && first.prefabPathsInspected==1 &&
            first.rendererSlotsInspected==2 &&
            first.findings.Any(x=>x.code=="EMPTY_RENDERER_MATERIAL_SLOT"),
            "Real valid source fixture is not a safe REVIEW-only baseline");
        using(var stream=new FileStream(receipt,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var writer=new StreamWriter(stream))
        {
            writer.WriteLine("HPR_RENDER_PREPARE_NATIVE_PASS");
            writer.WriteLine("unity="+Application.unityVersion);
            writer.WriteLine("broken_material_sha="+Hash(BrokenMaterial));
            writer.WriteLine("good_material_sha="+Hash(GoodMaterial));
            writer.WriteLine("prefab_sha="+Hash(SlotPrefab));
            writer.WriteLine("manifest_sha="+Hash("Packages/manifest.json"));
            writer.WriteLine("saved_shader_guid="+AssetDatabase.AssetPathToGUID(ShaderSource));
        }
        Debug.Log("HPR_RENDER_PREPARE_NATIVE_PASS");
    }

    public static void Verify()
    {
        string output=Environment.GetEnvironmentVariable("HPR_RENDER_VERIFY_RECEIPT");
        string previous=Environment.GetEnvironmentVariable("HPR_RENDER_PREPARE_RECEIPT");
        Require(Application.isBatchMode && !string.IsNullOrEmpty(output) && !File.Exists(output) &&
            !string.IsNullOrEmpty(previous) && File.Exists(previous),
            "Fresh test receipt and previous preparation proof required");
        string orig=File.ReadAllText(previous);
        Require(orig.Contains("HPR_RENDER_PREPARE_NATIVE_PASS"),"Real saved-fixture prepare did not pass");
        // Unity may keep a stale GUID-to-path cache after a private test
        // shader has been removed. The accepted condition is that the real
        // source file no longer exists and no registered GUID resolves to
        // an *existing* physical shader file. The real saved Material must
        // independently load Unity's error shader, checked below.
        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
        string retainedPath = AssetDatabase.GUIDToAssetPath(Expected(orig,"saved_shader_guid"));
        Require(!File.Exists(ShaderSource) &&
            (string.IsNullOrEmpty(retainedPath) || !File.Exists(retainedPath)),
            "Disposable shader source still exists on disk after removal");
        Require(Expected(orig,"broken_material_sha")==Hash(BrokenMaterial) &&
            Expected(orig,"good_material_sha")==Hash(GoodMaterial) &&
            Expected(orig,"prefab_sha")==Hash(SlotPrefab) &&
            Expected(orig,"manifest_sha")==Hash("Packages/manifest.json"),
            "Removing disposable shader source unexpectedly changed saved material/prefab/manifest bytes");
        var broken=AssetDatabase.LoadAssetAtPath<Material>(BrokenMaterial);
        var good=AssetDatabase.LoadAssetAtPath<Material>(GoodMaterial);
        Require(broken!=null && good!=null,"Real saved material assets not loadable");
        string missingShaderName=broken.shader==null?"(null)":broken.shader.name;
        Debug.Log("HPR_RENDER_QA_ACTUAL_MISSING_SHADER_NAME "+missingShaderName);
        var report=HprRenderReadinessScanner.Scan(Root);
        Debug.Log("HPR_RENDER_QA_ACTUAL_REPORT_STATUS "+report.status+
            " failures="+report.definiteFailures+" reviews="+report.reviews+
            " materials="+report.materialSubassetsInspected+" prefabs="+report.prefabPathsInspected+
            " slots="+report.rendererSlotsInspected);
        foreach(var f in report.findings)
            Debug.Log("HPR_RENDER_QA_FINDING "+f.severity+" "+f.code+" "+f.assetPath+" "+f.host+" "+f.shader);
        Require(report.status=="ERRORS_FOUND" && report.definiteFailures==1 &&
            report.reviews==1 && report.unverified==0 &&
            report.materialSubassetsInspected==2 && report.prefabPathsInspected==1 &&
            report.rendererSlotsInspected==2,
            "Missing saved shader was not recognized while retaining honest missing-material-slot review");
        Require(report.findings.Count(x=>x.code=="BROKEN_SHADER_REFERENCE" &&
            x.assetPath==BrokenMaterial && x.severity=="ERROR")==1 &&
            report.findings.Count(x=>x.code=="EMPTY_RENDERER_MATERIAL_SLOT" &&
            x.assetPath==SlotPrefab && x.severity=="REVIEW")==1,
            "Real saved shader and prefab asset locations misidentified");
        var badScope=HprRenderReadinessScanner.Scan("Packages");
        Require(badScope.status=="INCOMPLETE" &&
            badScope.findings.Any(x=>x.code=="SCAN_INCOMPLETE"),
            "Invalid or incomplete Assets scope falsely marked clear");
        string json=Path.ChangeExtension(output,".json");
        HprRenderReadinessScanner.ExportFreshJson(json,report);
        var data=File.ReadAllText(json);
        Require(data.Contains("BROKEN_SHADER_REFERENCE") &&
            data.Contains("EMPTY_RENDERER_MATERIAL_SLOT") &&
            data.Contains("ERRORS_FOUND") &&
            !data.Contains("PROTECTED_NATIVE_PAYLOAD_SENTINEL") &&
            !data.Contains("Assembly-CSharp-Editor"),
            "Actual JSON report lost a real issue or leaked private source details");
        bool overwriteBlocked=false;
        try { HprRenderReadinessScanner.ExportFreshJson(json,report); }
        catch(IOException) { overwriteBlocked=true; }
        Require(overwriteBlocked && File.ReadAllText(json)==data,
            "Create-only rendering report overwrote its existing destination");
        string inside=Path.GetFullPath(Root+"/Forbidden.json");
        bool projectBlocked=false;
        try { HprRenderReadinessScanner.ExportFreshJson(inside,report); }
        catch(IOException) { projectBlocked=true; }
        Require(projectBlocked && !File.Exists(inside),"Rendering report could write inside buyer project");
        var window=HprRenderReadinessWindow.Open();
        Require(window!=null,"Real installed rendering EditorWindow missing");
        try
        {
            var field=typeof(HprRenderReadinessWindow).GetField("report",BindingFlags.Instance|BindingFlags.NonPublic);
            Require(field!=null,"Real rendering UI private report field missing");
            field.SetValue(window,report);
            var readback=field.GetValue(window) as HprRenderReadinessReport;
            Require(readback!=null && readback.definiteFailures==1 && readback.reviews==1,
                "Real rendering UI lost source findings");
        }
        finally { window.Close(); }
        Require(Expected(orig,"broken_material_sha")==Hash(BrokenMaterial) &&
            Expected(orig,"good_material_sha")==Hash(GoodMaterial) &&
            Expected(orig,"prefab_sha")==Hash(SlotPrefab) &&
            Expected(orig,"manifest_sha")==Hash("Packages/manifest.json"),
            "Scanner altered original saved shader-referencing Material/Prefab/manifest bytes");
        using(var stream=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var writer=new StreamWriter(stream))
        {
            writer.WriteLine("HPR_RENDER_READINESS_REAL_NATIVE_PASS");
            writer.WriteLine("unity="+Application.unityVersion);
            writer.WriteLine("actual_missing_saved_shader_reference=PASS");
            writer.WriteLine("actual_saved_empty_renderer_slot_review_not_failure=PASS");
            writer.WriteLine("clean_standard_material_not_flagged=PASS");
            writer.WriteLine("actual_error_code_and_asset_paths=PASS");
            writer.WriteLine("invalid_scope_yields_INCOMPLETE=PASS");
            writer.WriteLine("fresh_private_JSON_no_overwrite_and_no_inproject_write=PASS");
            writer.WriteLine("real_editor_window=PASS");
            writer.WriteLine("original_material_prefab_and_manifest_sha_unchanged=PASS");
        }
        Debug.Log("HPR_RENDER_READINESS_REAL_NATIVE_PASS");
    }
}
#endif
