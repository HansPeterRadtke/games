#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using HPR.SampleCopyReview;
using HPR;

public static class HprSampleCopyNativeQa
{
    static string Output => Environment.GetEnvironmentVariable("HPR_SAMPLE_COPY_QA") ?? "";
    static string Project => Directory.GetParent(Application.dataPath).FullName;
    static string Side => Environment.GetEnvironmentVariable("HPR_SAMPLE_COPY_SIDE") ?? "";
    static void Check(bool v, string reason) { if (!v) throw new InvalidOperationException("HPR_SAMPLE_COPY_QA: " + reason); }
    static void Scope()
    {
        Check(Application.isBatchMode && Directory.Exists(Output) &&
            (Side=="baseline" || Side=="fixed") &&
            Project == Path.Combine(Directory.GetParent(Output).FullName,"upm-"+Side,"project"),
            "explicit fresh owned QA scope required");
    }
    static void Record(string name, string text)
    {
        using(var f=new FileStream(Path.Combine(Output,name),FileMode.CreateNew,FileAccess.Write))
        using(var w=new StreamWriter(f)) w.WriteLine(text);
    }
    public static void Review()
    {
        Scope();
        string sample=File.ReadAllText(Path.Combine(Directory.GetParent(Output).FullName,"upm-"+Side,"sample-path.txt")).Trim();
        var result=HprSampleCopyReview.Scan(sample,"com.hpr.abilities");
        HprSampleCopyReview.ExportNew(result,Path.Combine(Output,Side+"-actual-review.json"),Project);
        Check(!result.incomplete && result.importedAssets>=5 && result.importedAssets==result.inspectedAssets,"complete native inventory");
        Check(result.excludedPackageEdges>0,"normal package script references excluded");
        Check(result.matchingEdges==(Side=="baseline"?4:0),"expected exact four or zero matched direct edges");
        if(Side=="baseline")
        {
            foreach(string name in new[]{"RepairPulse","ShockPulse"})
            {
                var scene=result.findings.Single(x=>x.source==sample+"/AbilitiesDemo.unity" &&
                    x.packageTarget=="Packages/com.hpr.abilities/Demo/"+name+".asset");
                Check(scene.localCandidates.SequenceEqual(new[]{sample+"/"+name+".asset"}) && scene.assetType=="AbilityData","native scene counterpart "+name);
                var effect=result.findings.Single(x=>x.source==sample+"/"+name+".asset" &&
                    x.packageTarget=="Packages/com.hpr.abilities/Demo/"+name+"Effect.asset");
                Check(effect.localCandidates.SequenceEqual(new[]{sample+"/"+name+"Effect.asset"}) && effect.assetType=="AbilityEffectData","native effect counterpart "+name);
            }
            Check(result.ambiguousEdges==0,"baseline unique counterparts");
        }
        var canceled=HprSampleCopyReview.Scan(sample,"com.hpr.abilities",(_,__)=>true);
        Check(canceled.incomplete,"cancel must be incomplete");
        Check(HprSampleCopyReview.Scan("Assets","com.hpr.abilities").incomplete,"root scope rejected");
        Check(HprSampleCopyReview.Scan(sample,"com.hpr.unknown").incomplete,"unknown package rejected");
        bool refused=false;
        try { HprSampleCopyReview.ExportNew(result,Path.Combine(Output,Side+"-actual-review.json"),Project); }
        catch(IOException){refused=true;}
        Check(refused,"existing report preserved");
        refused=false;
        try { HprSampleCopyReview.ExportNew(result,Path.Combine(Project,"refused.json"),Project); }
        catch(IOException){refused=true;}
        Check(refused && !File.Exists(Path.Combine(Project,"refused.json")),"in-project report refused");
        Record(Side+"-checks.txt","HPR_NATIVE_SAMPLE_COPY_REVIEW_PASS "+Side);
        Debug.Log("HPR_NATIVE_SAMPLE_COPY_REVIEW_PASS "+Side);
    }

    public static void Ambiguity()
    {
        Scope();Check(Side=="baseline","baseline private control only");
        string sample=File.ReadAllText(Path.Combine(Directory.GetParent(Output).FullName,"upm-baseline","sample-path.txt")).Trim();
        const string control="Assets/HprSampleCopyPrivateControl";
        Check(!AssetDatabase.IsValidFolder(control),"fresh independent control only");
        Check(AssetDatabase.CreateFolder("Assets","HprSampleCopyPrivateControl")!="","create private control");
        foreach(string name in new[]{"A","B","WrongType"})
            Check(AssetDatabase.CreateFolder(control,name)!="","create private subfolder");
        Check(AssetDatabase.CopyAsset(sample+"/AbilitiesDemo.unity",control+"/ReviewScene.unity"),"copy baseline scene");
        Check(AssetDatabase.CopyAsset(sample+"/RepairPulse.asset",control+"/A/RepairPulse.asset"),"copy first candidate");
        Check(AssetDatabase.CopyAsset(sample+"/RepairPulse.asset",control+"/B/RepairPulse.asset"),"copy second candidate");
        var wrong=ScriptableObject.CreateInstance<AbilityEffectData>();
        AssetDatabase.CreateAsset(wrong,control+"/WrongType/RepairPulse.asset");
        AssetDatabase.SaveAssets();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var r=HprSampleCopyReview.Scan(control,"com.hpr.abilities");
        HprSampleCopyReview.ExportNew(r,Path.Combine(Output,"ambiguity-review.json"),Project);
        Check(!r.incomplete && r.matchingEdges==1 && r.ambiguousEdges==1,"one ambiguous native edge");
        var row=r.findings.Single();
        Check(row.source==control+"/ReviewScene.unity" && row.packageTarget=="Packages/com.hpr.abilities/Demo/RepairPulse.asset","exact ambiguous edge");
        Check(row.localCandidates.SequenceEqual(new[]{control+"/A/RepairPulse.asset",control+"/B/RepairPulse.asset"}),"wrong type and out-of-scope originals excluded");
        Record("ambiguity-checks.txt","HPR_NATIVE_SAMPLE_AMBIGUITY_PASS");
        Debug.Log("HPR_NATIVE_SAMPLE_AMBIGUITY_PASS");
    }
}
#endif
