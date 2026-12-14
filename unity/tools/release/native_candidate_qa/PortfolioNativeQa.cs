#if UNITY_EDITOR && UNITY_6000_1_OR_NEWER
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;
using HPR.BuildProfileReview;

public static class PortfolioNativeQa
{
    static string Out=>Environment.GetEnvironmentVariable("HPR_PORTFOLIO_OUT");
    static string Group=>Environment.GetEnvironmentVariable("HPR_PORTFOLIO_GROUP");
    static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
    static void Write(string n,string s){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))w.WriteLine(s);}
    static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
      .Concat(Directory.GetFiles("Packages","*",SearchOption.AllDirectories))
      .Concat(new[]{"ProjectSettings/ProjectSettings.asset","ProjectSettings/EditorBuildSettings.asset","ProjectSettings/EditorSettings.asset","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset"}.Where(File.Exists))
      .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+"="+Convert.ToBase64String(h.ComputeHash(f));}).ToArray();
    public static void Verify()
    {
        Check(Application.isBatchMode&&Application.dataPath==Out+"/project/Assets","exact disposable project");
        Check(Group=="workshop"||Group=="animation","known alternative");
        var before=Hashes();var active=BuildProfile.GetActiveBuildProfile();
        string[] names={"HPR.BuildProfileReview.HprBuildProfileReviewWindow",
                        "HPR.PackageLockReview.PackageLockReviewWindow",
                        "HPR.TimelineSignalContract.HprTimelineSignalContractWindow",
                        Group=="workshop"?"HPR.PreflightWorkshop.HprWorkshopWindow":"HPR.AnimationReleaseGate.HprAnimationReleaseGateWindow"};
        foreach(var name in names)
        {
            var types=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(name,false)).Where(x=>x!=null).ToArray();
            Check(types.Length==1&&typeof(EditorWindow).IsAssignableFrom(types[0]),"one native compiled window: "+name);
        }
        string root="Assets/HPRBuildProfileReviewExamples/";
        var a=AssetDatabase.LoadAssetAtPath<BuildProfile>(root+"ReleaseExample.asset");
        var b=AssetDatabase.LoadAssetAtPath<BuildProfile>(root+"DemoExample.asset");
        var c=AssetDatabase.LoadAssetAtPath<BuildProfile>(root+"DisabledOrderExample.asset");
        var demo=ProfileReview.Compare(a,b);var order=ProfileReview.Compare(a,c);
        Check(demo.SceneChanges==2&&demo.SymbolChanges==2&&demo.Declared.Positions.Count==2,"demo comparison");
        Check(order.SceneChanges==0&&order.SymbolChanges==0&&order.Declared.Positions.Count==2,"disabled-only comparison");
        Check(before.SequenceEqual(Hashes())&&active==BuildProfile.GetActiveBuildProfile(),"unchanged saved project and active profile");
        Write("compiled-types.txt",string.Join("\n",names));
        Write("demo-report.txt",demo.Report);Write("order-report.txt",order.Report);
        Write("before.sha256",string.Join("\n",before));Write("after.sha256",string.Join("\n",Hashes()));
        Write("result.txt","HPR_NATIVE_PORTFOLIO_"+Group.ToUpperInvariant()+"_PASS");
    }
}
#endif
