#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using HPR.ShaderVariantLogReview;
using UnityEditor;
using UnityEngine;
public static class HprShaderLogNativeQa
{
    static string Base
    {
        get
        {
            string p=Environment.GetEnvironmentVariable("HPR_SHADER_LOG_QA_ROOT")??"";
            const string allowed="/data/var/marketplace-account-setup/unity-producer-current/wave232-CALTASK_f9a7ac91392ef91a1707/";
            if(!Application.isBatchMode || !p.StartsWith(allowed,StringComparison.Ordinal) ||
               Path.GetFullPath(p)!=p || !Directory.Exists(p))
                throw new InvalidOperationException("Private scoped batch QA root required");
            return p;
        }
    }
    static void Check(bool v,string name){if(!v)throw new InvalidOperationException("HPR_SHADER_LOG_NATIVE_FAIL "+name);}
    public static void Run()
    {
        string b=Base;
        string side=Environment.GetEnvironmentVariable("HPR_SHADER_LOG_QA_SIDE")??"";
        Check(side=="author"||side=="buyer","side");
        string project=Directory.GetParent(Application.dataPath).FullName;
        Check(project==Path.Combine(b,side+"-project"),"exact project");
        string samples=Path.Combine(Application.dataPath,"HPRShaderVariantLogReview/Samples");
        var old=HprMissingVariantLog.Scan(Path.Combine(samples,"Earlier-example.txt"));
        var current=HprMissingVariantLog.Scan(Path.Combine(samples,"Current-example.txt"));
        var delta=HprMissingVariantLog.Compare(old,current);
        Check(!delta.incomplete && old.distinctSignatures==2 && old.recognizedOccurrences==3 &&
              current.distinctSignatures==2 && current.recognizedOccurrences==2,"native example grouping");
        Check(delta.newSignatures==1 && delta.repeatedSignatures==1 && delta.notObservedAgain==1,"native comparison");
        Check(delta.rows[0].signature.stage=="fragment" && delta.rows[0].change=="NEWLY_OBSERVED","native stage identity");
        Check(delta.rows.Single(x=>x.change=="OBSERVED_IN_BOTH").baselineOccurrences==2,"native occurrence count");
        Check(delta.rows.Single(x=>x.change=="NOT_OBSERVED_AGAIN").signature.keywords=="","native no-keyword identity");
        string realLog=Environment.GetEnvironmentVariable("HPR_SHADER_LOG_ACTUAL_NEGATIVE")??"";
        var actual=HprMissingVariantLog.Scan(realLog);
        Check(!actual.incomplete && actual.distinctSignatures==0 && actual.lines>0,"historical native negative log");
        string positiveRoot=Environment.GetEnvironmentVariable("HPR_SHADER_LOG_ACTUAL_POSITIVE_ROOT")??"";
        if(!string.IsNullOrEmpty(positiveRoot))
        {
            var control=HprMissingVariantLog.Scan(Path.Combine(positiveRoot,"control-player.log"));
            var missing=HprMissingVariantLog.Scan(Path.Combine(positiveRoot,"missing-player.log"));
            var witness=HprMissingVariantLog.Compare(control,missing);
            Check(control.sha256=="d3d3890ccb2f0367550dd3b9c19535b19dee571ae990aa74677cce4f3a2affdb","exact genuine control bytes");
            Check(missing.sha256=="30c3ef1201f32d286c66d4a6d0251082acccf7fc20a46b23f7f89e88e55188c1","exact genuine positive bytes");
            Check(!witness.incomplete && control.distinctSignatures==0 && missing.distinctSignatures==1 &&
                  missing.recognizedOccurrences==3 && witness.newSignatures==1,"genuine Player log pair");
            var finding=missing.findings.Single();
            Check(finding.shader=="HPR/QA Controlled Variant" && finding.stage=="all" &&
                  finding.keywords=="HPR_QA_STRIPPED" && finding.subshader==0 && finding.pass==0 &&
                  finding.firstLine==30 && finding.lastLine==33,"actual native signature and line identity");
            HprMissingVariantLog.ExportNew(JsonUtility.ToJson(witness,true),Path.Combine(b,side+"-actual-positive.json"),project);
            Debug.Log("HPR_SHADER_LOG_GENUINE_PLAYER_WITNESS_PASS "+side);
        }
        var canceled=HprMissingVariantLog.Scan(Path.Combine(samples,"Current-example.txt"),()=>true);
        Check(canceled.incomplete,"cancel incomplete");
        string output=Path.Combine(b,side+"-comparison.json");
        HprMissingVariantLog.ExportNew(JsonUtility.ToJson(delta,true),output,project);
        bool refused=false;
        try{HprMissingVariantLog.ExportNew("overwrite",output,project);}catch(IOException){refused=true;}
        Check(refused && File.ReadAllText(output).Contains("SNAPSHOTS_COMPARED"),"native create only");
        refused=false;
        try{HprMissingVariantLog.ExportNew("unsafe",Path.Combine(project,"report.json"),project);}catch(IOException){refused=true;}
        Check(refused && !File.Exists(Path.Combine(project,"report.json")),"native no project writes");
        using(var file=new FileStream(Path.Combine(b,side+"-actual-negative.json"),FileMode.CreateNew,FileAccess.Write))
        using(var writer=new StreamWriter(file))writer.Write(JsonUtility.ToJson(actual,true));
        using(var file=new FileStream(Path.Combine(b,side+"-receipt.txt"),FileMode.CreateNew,FileAccess.Write))
        using(var writer=new StreamWriter(file))writer.WriteLine("PASS native example comparison, actual negative log, cancellation, safe export, "+Application.unityVersion);
        Debug.Log("HPR_SHADER_LOG_NATIVE_PASS "+side+" "+Application.unityVersion);
    }
    public static void Export()
    {
        string b=Base;
        Check(Directory.GetParent(Application.dataPath).FullName==Path.Combine(b,"author-project"),"author only");
        string archive=Path.Combine(b,"hpr-missing-shader-variant-review-candidate.unitypackage");
        Check(!File.Exists(archive),"create-only export");
#pragma warning disable 0618
        AssetDatabase.ExportPackage("Assets/HPRShaderVariantLogReview",archive,ExportPackageOptions.Recurse);
#pragma warning restore 0618
        Check(File.Exists(archive) && new FileInfo(archive).Length>1000,"actual Unity export");
        Debug.Log("HPR_SHADER_LOG_REAL_EXPORT_PASS");
    }
}
#endif
