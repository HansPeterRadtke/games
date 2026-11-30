// Private real URP host QA only. Never ship in the private or retail buyer package.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using HPR.ProjectPreflight;
using HPR.RenderReadiness;

public static class HprProjectPreflightUrpNativeQa
{
    private const string Root="Assets/HprPrivatePreflightUrpQA";
    private const string ShaderPath="Assets/HPRPrivateShaderQA/HprPrivateDisposable.shader";
    private static string Out=>Environment.GetEnvironmentVariable("HPR_PREFLIGHT_URP_OUT");
    private static string Good=>Root+"/UrpLit.mat";
    private static string Mismatch=>Root+"/StandardReview.mat";
    private static string Broken=>Root+"/TemporaryShader.mat";
    private static string Prefab=>Root+"/EmptySlot.prefab";
    private static string Pipeline=>Root+"/PrivateUrp.asset";
    private static string RendererPath=>Root+"/PrivateRenderer.asset";
    private static string[] Paths=>new[]{Good,Mismatch,Broken,Prefab,Pipeline,RendererPath,"Packages/manifest.json","Packages/packages-lock.json"};
    private static void Require(bool yes,string text)
    {if(!yes)throw new InvalidOperationException("HPR_PREFLIGHT_URP_QA "+text);}
    private static string Sha(string path)
    {
        using(var f=File.OpenRead(path))
        using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant();
    }
    private static void Record(string name,string[] lines)
    {
        Require(Directory.Exists(Out),"private output exists");
        using(var f=new FileStream(Path.Combine(Out,name),FileMode.CreateNew,FileAccess.Write,FileShare.Read))
        using(var w=new StreamWriter(f))foreach(var line in lines)w.WriteLine(line);
    }
    private static void Active()
    {
        Require(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset,
            "actual active pipeline must be UniversalRenderPipelineAsset");
    }
    public static void Prepare()
    {
        Require(Application.isBatchMode&&!AssetDatabase.IsValidFolder(Root),"new private fixture only");
        Require(File.Exists(ShaderPath),"actual disposable shader source imported");
        AssetDatabase.CreateFolder("Assets","HprPrivatePreflightUrpQA");
        var renderer=ScriptableObject.CreateInstance<UniversalRendererData>();
        AssetDatabase.CreateAsset(renderer,RendererPath);
        var pipeline=UniversalRenderPipelineAsset.Create(renderer);
        AssetDatabase.CreateAsset(pipeline,Pipeline);
        AssetDatabase.SaveAssets();
        GraphicsSettings.defaultRenderPipeline=pipeline;
        QualitySettings.renderPipeline=null;
        Active();
        var lit=Shader.Find("Universal Render Pipeline/Lit");
        var standard=Shader.Find("Standard");
        var disposable=AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        Require(lit!=null&&lit.name=="Universal Render Pipeline/Lit"&&standard!=null&&disposable!=null,
            "all real native shaders loaded");
        var good=new Material(lit){name="URP Lit valid"};
        AssetDatabase.CreateAsset(good,Good);
        AssetDatabase.CreateAsset(new Material(standard){name="Built-in Standard review"},Mismatch);
        AssetDatabase.CreateAsset(new Material(disposable){name="Disposable shader target"},Broken);
        var go=new GameObject("Native URP empty-slot fixture");
        try
        {
            go.AddComponent<MeshRenderer>().sharedMaterials=new Material[]{good,null};
            Require(PrefabUtility.SaveAsPrefabAsset(go,Prefab)!=null,"native prefab saved");
        }
        finally{UnityEngine.Object.DestroyImmediate(go);}
        AssetDatabase.SaveAssets();
        var report=HprRenderReadinessScanner.Scan(Root);
        Require(report.pipeline=="URP"&&report.definiteFailures==0&&report.reviews==2&&report.unverified==0,
            "active URP valid baseline must be two reviews only");
        Require(report.findings.Count(x=>x.assetPath==Mismatch&&x.code=="POTENTIAL_PIPELINE_SHADER_MISMATCH"&&x.severity=="REVIEW")==1,
            "standard material review present");
        Require(report.findings.Count(x=>x.assetPath==Prefab&&x.code=="EMPTY_RENDERER_MATERIAL_SLOT"&&x.severity=="REVIEW")==1,
            "empty prefab slot review present");
        Require(!report.findings.Any(x=>x.assetPath==Good),"valid URP Lit material not flagged");
        Record("urp-prepare-receipt.txt",new[]{"HPR_PREFLIGHT_URP_PREPARE_PASS","unity="+Application.unityVersion,
            "pipeline="+GraphicsSettings.currentRenderPipeline.GetType().FullName,
            "shader_guid="+AssetDatabase.AssetPathToGUID(ShaderPath)}.Concat(Paths.Select(p=>p+"="+Sha(p))).ToArray());
        Debug.Log("HPR_PREFLIGHT_URP_PREPARE_PASS");
    }
    public static void Verify()
    {
        Require(Application.isBatchMode,"private batch fixture");
        string prior=File.ReadAllText(Path.Combine(Out,"urp-prepare-receipt.txt"));
        Require(prior.Contains("HPR_PREFLIGHT_URP_PREPARE_PASS")&&!File.Exists(ShaderPath),
            "prepared fixture and missing original test shader");
        AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
        Active();
        foreach(var path in Paths)Require(prior.Contains(path+"="+Sha(path)),"saved fixture changed before scan: "+path);
        var report=HprProjectPreflightWindow.ScanBoth(Root);
        Require(report.input!=null&&report.animator!=null&&report.rendering!=null,"all modules ran");
        var render=report.rendering;
        Require(render.pipeline=="URP"&&render.status=="ERRORS_FOUND"&&render.definiteFailures==1&&render.reviews==2&&render.unverified==0,
            "real active URP missing shader plus two reviews expected");
        Require(render.findings.Any(x=>x.assetPath==Broken&&x.code=="BROKEN_SHADER_REFERENCE"&&x.severity=="ERROR"),"broken shader identified");
        Require(render.findings.Any(x=>x.assetPath==Mismatch&&x.code=="POTENTIAL_PIPELINE_SHADER_MISMATCH"&&x.severity=="REVIEW"),"mismatch remains review");
        Require(!render.findings.Any(x=>x.assetPath==Good),"valid URP material clear");
        Require(report.status=="ISSUES_FOUND","native combined definite risk propagated");
        string target=Path.Combine(Out,"actual-urp-combined.json");
        HprProjectPreflightWindow.SaveReportFresh(report,target);
        var saved=JsonUtility.FromJson<HprProjectPreflightReport>(File.ReadAllText(target));
        Require(saved.status==report.status&&saved.rendering.findings.Count==render.findings.Count,"same exact overall verdict in export");
        // Exercise the actual Unity serializer with a stale declared result.
        // The observed saved assets remain unchanged; this is a private
        // negative control of future or malformed module report data.
        report.status="NO_ISSUES_IN_CHECKED_CONTRACTS";
        render.findings.Add(new HprRenderingFinding{severity="FUTURE_SEVERITY",code="PRIVATE_QA_UNKNOWN",assetPath=Root});
        string uncertain=Path.Combine(Out,"actual-urp-negative-control.json");
        HprProjectPreflightWindow.SaveReportFresh(report,uncertain);
        var negative=JsonUtility.FromJson<HprProjectPreflightReport>(File.ReadAllText(uncertain));
        Require(negative.status=="INCOMPLETE"&&negative.rendering.findings.Any(x=>x.code=="PRIVATE_QA_UNKNOWN"),
            "actual Unity serialization must retain unknown evidence and fail closed");
        Require(report.status=="NO_ISSUES_IN_CHECKED_CONTRACTS","export must not mutate original report");
        foreach(var path in Paths)Require(prior.Contains(path+"="+Sha(path)),"read-only scan changed "+path);
        Record("urp-verify-receipt.txt",new[]{"HPR_PREFLIGHT_NATIVE_ACTIVE_URP_PASS","unity="+Application.unityVersion,
            "pipeline="+GraphicsSettings.currentRenderPipeline.GetType().FullName,
            "actual_urp_lit_not_flagged=PASS","standard_shader_family_review_not_failure=PASS",
            "native_missing_shader_detected=PASS","saved_empty_slot_review=PASS",
            "all_three_modules_and_same_export_status=PASS","actual_json_unknown_severity_negative_control=PASS","saved_material_prefab_pipeline_and_manifest_bytes_unchanged=PASS",
            "not_a_player_rendering_or_gpu_certification=true"});
        Debug.Log("HPR_PREFLIGHT_NATIVE_ACTIVE_URP_PASS");
    }
}
#endif
