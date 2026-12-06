#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using HPR.PreflightWorkshop;
using HPR.ProjectPreflight;
public static class HprWorkshopNativeQa
{
    const string Name="PrivateWitness", Root="Assets/HPRPreflightWorkshop_PrivateWitness";
    const string Existing="Assets/HprExistingPrivateSentinel.mat";
    static string Out=>Environment.GetEnvironmentVariable("HPR_WORKSHOP_OUT")??"";
    static string Project=>Directory.GetParent(Application.dataPath).FullName;
    static void Check(bool v,string m){if(!v)throw new InvalidOperationException("HPR_WORKSHOP_NATIVE "+m);}
    static void Scope(){Check(Application.isBatchMode&&Directory.Exists(Out)&&Project==Out+"/project","exact new private project");}
    static void Write(string file,string body)
    {using(var f=new FileStream(Path.Combine(Out,file),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine(body);}
    static string Hash(string p){using(var f=File.OpenRead(p))using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(f)).Replace("-","");}
    static string[] OriginalPaths=>new[]{Existing,Existing+".meta","Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/GraphicsSettings.asset","ProjectSettings/ProjectSettings.asset"};
    static string Snapshot()=>string.Join("\n",OriginalPaths.Select(p=>p+"="+Hash(p)));
    static void RequireReport(WorkshopResult r)
    {
        Check(!r.incomplete&&r.expectedCasesObserved,"actual comparison: "+r.reason);
        Check(r.animationProblem.definiteFindings==1&&r.animationReference.definiteFindings==0,"actual paired Animator reports");
        Check(r.renderingProblem.definiteFailures==1&&r.renderingReference.definiteFailures==0,"actual paired material reports");
        Check(r.animationProblem.findings.Single().rule=="UNSATISFIABLE_TRANSITION_CONDITIONS","exact animation rule");
        Check(r.renderingProblem.findings.Single().code=="BROKEN_SHADER_REFERENCE","exact material rule");
    }
    public static void Export()
    {
        Scope();string p=Environment.GetEnvironmentVariable("HPR_WORKSHOP_ARCHIVE");
        Check(Path.IsPathRooted(p)&&!File.Exists(p),"create-only archive");
#pragma warning disable 0618
        AssetDatabase.ExportPackage("Assets/HPRProjectPreflightSuite",p,ExportPackageOptions.Recurse);
#pragma warning restore 0618
        Check(File.Exists(p)&&new FileInfo(p).Length>2000,"native archive");
        Debug.Log("HPR_WORKSHOP_EXPORT_PASS");
    }
    public static void Create()
    {
        Scope();Check(!Directory.Exists(Root)&&!File.Exists(Existing),"fresh buyer, no automatic examples");
        var shader=Shader.Find("Standard");Check(shader!=null,"existing teaching shader");
        var sentinel=new Material(shader){name="ExistingPrivateSentinel"};
        AssetDatabase.CreateAsset(sentinel,Existing);
        AssetDatabase.SaveAssetIfDirty(sentinel);
        string before=Snapshot();
        var original=sentinel.color;sentinel.color=Color.red;EditorUtility.SetDirty(sentinel);
        Check(EditorUtility.IsDirty(sentinel),"unrelated unsaved sentinel");
        bool refused=false;
        try{HprWorkshop.Create("../escape");}catch(ArgumentException){refused=true;}
        Check(refused,"unsafe name rejected");
        Check(HprWorkshop.Create(Name)==Root,"actual example generation");
        Check(Snapshot()==before&&EditorUtility.IsDirty(sentinel),"unrelated saved files and unsaved asset preserved");
        sentinel.color=original;
        AssetDatabase.SaveAssetIfDirty(sentinel);
        Check(Snapshot()==before,"sentinel restored to original bytes");
        Write("original-before.txt",before);
        // Verify exact existing folder and invalid input never create alternate assets.
        var r=HprWorkshop.Review(Name);RequireReport(r);
        var all=Directory.GetFiles(Root,"*",SearchOption.AllDirectories).OrderBy(p=>p,StringComparer.Ordinal).ToArray();
        string generated=string.Join("\n",all.Select(p=>p+"="+Hash(p)));
        refused=false;try{HprWorkshop.Create(Name);}catch(IOException){refused=true;}
        Check(refused&&generated==string.Join("\n",all.Select(p=>p+"="+Hash(p))),"existing example never overwritten");
        Check(HprWorkshop.Review("NoSuchLesson").incomplete,"missing example incomplete");
        Check(Snapshot()==before,"all original hashes unchanged");
        Write("created-report.json",JsonUtility.ToJson(r,true));
        Write("generated-before.txt",generated);
        Debug.Log("HPR_WORKSHOP_CREATE_PASS");
    }
    public static void Reopen()
    {
        Scope();string orig=File.ReadAllText(Path.Combine(Out,"original-before.txt")).TrimEnd('\r','\n');
        Check(Snapshot()==orig,"original saved asset/settings after separate process reopen");
        var all=Directory.GetFiles(Root,"*",SearchOption.AllDirectories).OrderBy(p=>p,StringComparer.Ordinal).ToArray();
        var before=File.ReadAllText(Path.Combine(Out,"generated-before.txt")).TrimEnd('\r','\n');
        Check(all.Length==10&&before==string.Join("\n",all.Select(p=>p+"="+Hash(p))),"exact generated asset and folder metadata reopened");
        var r=HprWorkshop.Review(Name);RequireReport(r);
        HprWorkshop.SelectExample(Name,HprWorkshop.Problem,"Training.controller");
        Check(Selection.activeObject!=null&&AssetDatabase.GetAssetPath(Selection.activeObject)==Root+"/Problem/Training.controller","actual source selection");
        var c=HprProjectPreflightWindow.ScanBoth(Root+"/Problem");
        Check(c.status=="ISSUES_FOUND"&&c.animator.findings.Any(f=>f.asset==Root+"/Problem/Training.controller")&&c.rendering.definiteFailures==1,"actual combined preflight");
        HprProjectPreflightWindow.SaveReportFresh(c,Path.Combine(Out,"combined-report.json"));
        Check(Snapshot()==orig&&before==string.Join("\n",all.Select(p=>p+"="+Hash(p))),"review and export did not modify saved files");
        Write("reopened-report.json",JsonUtility.ToJson(r,true));
        Write("result.txt","HPR_WORKSHOP_NATIVE_PASS "+Application.unityVersion+" "+r.pipeline);
        Debug.Log("HPR_WORKSHOP_NATIVE_PASS");
    }
}
#endif
