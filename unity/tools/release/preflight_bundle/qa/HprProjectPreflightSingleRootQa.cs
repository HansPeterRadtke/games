#if UNITY_EDITOR
// PRIVATE QA, never included in a distributable archive.
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using HPR.ProjectPreflight;
using HPR.InputReadiness;
using HPR.AnimatorContract;
using HPR.RenderReadiness;
public static class HprProjectPreflightSingleRootQa
{
    const string Root="Assets/HPRProjectPreflightSuite";
    static void Check(bool b,string message)
    {if(!b)throw new InvalidOperationException("HPR_SINGLE_ROOT_QA: "+message);}
    static void Roots()
    {
        foreach(string name in new[]{"HPRInputReadiness","HPRAnimatorContract","HPRRenderReadiness","HPRProjectPreflight"})
        {
            Check(AssetDatabase.IsValidFolder(Root+"/"+name),"one-root module "+name);
            Check(!AssetDatabase.IsValidFolder("Assets/"+name),"unexpected old standalone folder "+name);
        }
        Check(AssetDatabase.LoadMainAssetAtPath(Root+"/START_HERE.md")!=null,"private installation guide imported");
        Check(File.Exists(Root+"/HPRProjectPreflight/Editor/HprUnity7MigrationScanner.cs"),"Unity 7 migration scanner imported");
    }
    public static void Export()
    {
        Check(Application.isBatchMode,"private batch author");
        Roots();
        string target=Environment.GetEnvironmentVariable("HPR_PREFLIGHT_BUNDLE_OUT");
        Check(Path.IsPathRooted(target)&&!File.Exists(target),"new private archive");
        AssetDatabase.ExportPackage(Root,target,ExportPackageOptions.Recurse);
        Check(File.Exists(target)&&new FileInfo(target).Length>2000,"native archive exists");
        Debug.Log("HPR_SINGLE_ROOT_NATIVE_EXPORT_PASS");
    }
    public static void Buyer()
    {
        Roots();
        var a=new InputAuditReport {result="UNRECOGNIZED_STATUS"};
        var b=new AnimatorContractReport {status="NO_ISSUES_IN_CHECKED_CONTRACTS"};
        var c=new HprRenderReadinessReport {status="CLEAR_WITH_LIMITS"};
        Check(HprProjectPreflightWindow.Classify(a,b,c)=="INCOMPLETE","unknown input must not pass");
        a.result="NO_OBVIOUS_RISK_DETECTED";b.status=null;
        Check(HprProjectPreflightWindow.Classify(a,b,c)=="INCOMPLETE","unknown animator must not pass");
        b.status="NO_ISSUES_IN_CHECKED_CONTRACTS";a.result="RISKS_FOUND";c.status="UNRECOGNIZED_RENDER_STATUS";
        Check(HprProjectPreflightWindow.Classify(a,b,c)=="INCOMPLETE","unknown rendering with input risk must not pass");
        c.status="CLEAR_WITH_LIMITS";a.result="NO_OBVIOUS_RISK_DETECTED";
        var u=new HprUnity7MigrationReport { status="NO_ISSUES_IN_CHECKED_CONTRACTS", findings=new HprUnity7Finding[0] };
        Check(HprProjectPreflightWindow.Classify(a,b,c,null,u)=="NO_ISSUES_IN_CHECKED_CONTRACTS","Unity 7 clean report passes");
        u.status="REVIEW_REQUIRED"; u.findings=new[]{new HprUnity7Finding { severity="REVIEW", code="CORECLR_BINARYFORMATTER" }};
        Check(HprProjectPreflightWindow.Classify(a,b,c,null,u)=="REVIEW_REQUIRED","Unity 7 review finding propagates");
        Check(HprProjectPreflightWindow.Classify(a,b,c)=="NO_ISSUES_IN_CHECKED_CONTRACTS","known good reports pass");
        HprProjectPreflightNativeQa.Run();
        Debug.Log("HPR_SINGLE_ROOT_NATIVE_BUYER_PASS");
    }
}
#endif
