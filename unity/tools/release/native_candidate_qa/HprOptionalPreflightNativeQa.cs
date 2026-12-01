// Private native integration fixture for the exact five-module candidate.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using HPR.InputActionContracts;
using HPR.ProjectPreflight;
public static class HprOptionalPreflightNativeQa
{
    const string Root="Assets/HPRProjectPreflightSuite";
    static string Output=>Environment.GetEnvironmentVariable("HPR_OPTIONAL_PREFLIGHT_QA_OUT");
    static void Check(bool value,string reason)
    {if(!value)throw new InvalidOperationException("HPR_OPTIONAL_PREFLIGHT_QA: "+reason);}
    static void Scope()
    {
        Check(Application.isBatchMode&&Directory.Exists(Output),"isolated native buyer");
        foreach(string name in new[]{"HPRInputReadiness","HPRAnimatorContract","HPRRenderReadiness",
            "HPRProjectPreflight","HPRInputActionContracts"})
        {
            Check(AssetDatabase.IsValidFolder(Root+"/"+name),"nested vendor module "+name);
            Check(!AssetDatabase.IsValidFolder("Assets/"+name),"no standalone duplicate "+name);
        }
        Check(AssetDatabase.LoadMainAssetAtPath(Root+"/START_HERE.md")!=null,"imported guide");
    }
    static void Combined(string output)
    {
        var report=HprProjectPreflightWindow.ScanBoth();
        Check(report!=null&&report.input!=null&&report.animator!=null&&report.rendering!=null,
            "all three original modules run alongside optional module");
        Check(report.status==HprProjectPreflightWindow.Classify(report.input,report.animator,report.rendering),
            "combined classification is unchanged");
        HprProjectPreflightWindow.SaveReportFresh(report,output);
        var text=File.ReadAllText(output);
        Check(text.Contains("\"input\"")&&text.Contains("\"animator\"")&&text.Contains("\"rendering\"")&&
            !text.Contains("\"connectedCallbackEntriesInspected\""),"combined report must not imply optional scan coverage");
    }
    public static void VerifyAbsent()
    {
        Scope();
        var manifest=File.ReadAllBytes("Packages/manifest.json");
        var report=Scanner.Scan("Assets");
        Check(report.status=="INCOMPLETE"&&report.unverified==1&&report.findings.Count==1&&
            report.findings[0].code=="SCAN_INCOMPLETE"&&report.findings[0].message.Contains("Installed Input System"),
            "missing optional package must not cause compile failure or false clear");
        Scanner.Export(report,Path.Combine(Output,"optional-absent-report.json"));
        Combined(Path.Combine(Output,"combined-absent-report.json"));
        Check(manifest.SequenceEqual(File.ReadAllBytes("Packages/manifest.json")),
            "audit may not install a dependency or edit the manifest");
        Debug.Log("HPR_OPTIONAL_PREFLIGHT_ABSENT_PASS");
    }
    public static void VerifyPresent()
    {
        Scope();
        var manifest=File.ReadAllBytes("Packages/manifest.json");
        var report=Scanner.Scan("Assets/HprPrivateInputActionQA");
        Check(report.status=="ISSUES_FOUND"&&report.errors==6&&report.reviews==4&&
            report.connectedCallbackEntriesInspected==3&&
            report.findings.Count(f=>f.code=="MISSING_EVENT_CALLBACK_METHOD")==1,
            "actual persisted input-action fixture and callback name coverage");
        Scanner.Export(report,Path.Combine(Output,"optional-present-report.json"));
        Combined(Path.Combine(Output,"combined-present-report.json"));
        Check(manifest.SequenceEqual(File.ReadAllBytes("Packages/manifest.json")),
            "audit changed package configuration");
        Debug.Log("HPR_OPTIONAL_PREFLIGHT_PRESENT_PASS");
    }
}
#endif
