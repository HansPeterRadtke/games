// Private executable C# UI/JSON safety checks using synthetic Unity API doubles.
// NOT native Unity Editor GUI interaction, buyer import or package acceptance.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using HPR.InputReadiness;
using HPR.AnimatorContract;
using HPR.RenderReadiness;
using HPR.ProjectPreflight;
using UnityEngine;
using UnityEditor;
public static class ContractTests
{
    static int checks;
    static void Check(bool ok,string message)
    {if(!ok)throw new InvalidOperationException("PRIVATE_COMBINED_PREFLIGHT_QA_FAILED "+message);checks++;}
    static string NewProject()
    {
        var dir=Path.Combine("/data/tmp","hpr-project-preflight-fixture-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir,"Assets"));return dir;
    }
    static string Sha(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
    static HprProjectPreflightReport Build(int count=30)
    {
        var result=new HprProjectPreflightReport {
            status="ISSUES_FOUND",unityVersion="private-source-qa",
            input=new InputAuditReport {inputHandling="Legacy only",inputSystemPackage="uninstalled",
                result="RISKS_FOUND",definiteRisks=1,uncertainRisks=1},
            animator=new AnimatorContractReport {status="ISSUES_FOUND",controllersChecked=2,
                statesChecked=4,definiteFindings=1},
            rendering=new HprRenderReadinessReport {status="ERRORS_FOUND",pipeline="BUILT_IN",
                definiteFailures=1,reviews=2,materialSubassetsInspected=3}
        };
        for(int i=0;i<count;i++)
        {
            result.input.findings.Add(new InputAuditFinding {severity="WARNING",rule="SOURCE_INPUT_"+i,
                asset="Assets/Controls/Input"+i+".cs",line=i+1,detail="Audit private input usage"});
            result.animator.findings.Add(new AnimatorContractFinding {severity="ERROR",
                rule="ANIM_MISSING_PARAMETER_"+i,asset="Assets/Controllers/Move"+i+".controller",
                scope="Base Layer/Run",parameter="Speed"+i});
            result.rendering.findings.Add(new HprRenderingFinding {severity="ERROR",
                code="BROKEN_SHADER_REFERENCE_"+i,assetPath="Assets/Materials/Visual"+i+".mat",
                host="Renderer/Slot"+i});
        }
        return result;
    }
    static FieldInfo Field(string name)=>typeof(HprProjectPreflightWindow).GetField(name,
        BindingFlags.Instance|BindingFlags.NonPublic);
    static void Render(HprProjectPreflightWindow window)
    {
        var method=typeof(HprProjectPreflightWindow).GetMethod("OnGUI",BindingFlags.Instance|BindingFlags.NonPublic);
        Check(method != null,"private simulated UI entrypoint is available");
        method.Invoke(window,null);
    }
    static bool Selectable(string path)
    {
        var method=typeof(HprProjectPreflightWindow).GetMethod("IsSelectableAssetPath",
            BindingFlags.Static|BindingFlags.NonPublic);
        Check(method != null,"source asset selection guard is discoverable");
        return (bool)method.Invoke(null,new object[]{path});
    }
    public static void Main()
    {
        var root=NewProject();
        var oldDataPath=Application.dataPath;
        string outside=Path.Combine("/data/tmp","hpr-preflight-qa-export-"+Guid.NewGuid().ToString("N")+".json");
        Application.dataPath=Path.Combine(root,"Assets");
        try
        {
            var report=Build();
            Check(HprProjectPreflightWindow.Classify(report.input,report.animator,report.rendering)=="ISSUES_FOUND",
                "existing definite errors still dominate combined status");
            var current=HprProjectPreflightWindow.ScanBoth();
            Check(current.status=="NO_ISSUES_IN_CHECKED_CONTRACTS",
                "original combined scanner entrypoint remains usable with actual three report sources");
            var incompleteInput=HprInputReadinessAudit.Analyze(root);
            var incompleteAnimator=HprAnimatorContractAudit.ScanProject();
            var clearRendering=HprRenderReadinessScanner.Scan("Assets");
            incompleteInput.result="UNKNOWN_MODULE_STATUS";
            Check(HprProjectPreflightWindow.Classify(incompleteInput,incompleteAnimator,clearRendering)=="INCOMPLETE",
                "unknown input status must never silently pass");
            incompleteInput.result="NO_OBVIOUS_RISK_DETECTED";
            incompleteAnimator.status=null;
            Check(HprProjectPreflightWindow.Classify(incompleteInput,incompleteAnimator,clearRendering)=="INCOMPLETE",
                "missing animator status must never silently pass");
            incompleteAnimator.status="NO_ISSUES_IN_CHECKED_CONTRACTS";
            incompleteAnimator.definiteFindings=-1;
            Check(HprProjectPreflightWindow.Classify(incompleteInput,incompleteAnimator,clearRendering)=="INCOMPLETE",
                "malformed negative count must not silently pass");
            incompleteAnimator.definiteFindings=0;
            clearRendering.status="UNKNOWN_RENDER_STATUS";
            incompleteInput.result="RISKS_FOUND";
            Check(HprProjectPreflightWindow.Classify(incompleteInput,incompleteAnimator,clearRendering)=="INCOMPLETE",
                "unknown rendering coverage must not be hidden by a known input risk");
            clearRendering.status="CLEAR_WITH_LIMITS";
            incompleteInput.result="NO_OBVIOUS_RISK_DETECTED";
            Check(HprProjectPreflightWindow.Classify(incompleteInput,incompleteAnimator,clearRendering)=="NO_ISSUES_IN_CHECKED_CONTRACTS",
                "valid known clear statuses preserve original clear contract");
            string originalSource=Path.Combine(root,"Assets","OriginalProjectData.txt");
            File.WriteAllText(originalSource,"unchanged customer data",new UTF8Encoding(false));
            string originalHash=Sha(originalSource);
            HprProjectPreflightWindow.SaveReportFresh(report,outside);
            Check(File.Exists(outside),"complete source report exported outside project");
            string json=File.ReadAllText(outside);
            Check(json.Contains("SOURCE_INPUT_29") && json.Contains("ANIM_MISSING_PARAMETER_29") &&
                json.Contains("BROKEN_SHADER_REFERENCE_29"),
                "JSON keeps ALL original 90 findings, not just bounded UI entries");
            string originalOutput=Sha(outside);
            bool rejected=false;
            try {HprProjectPreflightWindow.SaveReportFresh(report,outside);}
            catch(IOException){rejected=true;}
            Check(rejected && Sha(outside)==originalOutput,"create-only JSON never overwrites an existing report");
            rejected=false;
            try {HprProjectPreflightWindow.SaveReportFresh(report,Path.Combine(root,"Assets","oops.json"));}
            catch(IOException){rejected=true;}
            Check(rejected && !File.Exists(Path.Combine(root,"Assets","oops.json")),
                "customer project cannot receive generated JSON source report");
            string linked=Path.Combine("/data/tmp","hpr-preflight-linked-"+Guid.NewGuid().ToString("N"));
            Directory.CreateSymbolicLink(linked,Path.Combine(root,"Assets"));
            try
            {
                rejected=false;
                try {HprProjectPreflightWindow.SaveReportFresh(report,Path.Combine(linked,"escape.json"));}
                catch(IOException){rejected=true;}
                Check(rejected && !File.Exists(Path.Combine(root,"Assets","escape.json")),
                    "linked path cannot redirect a report back inside the customer Assets folder");
            }
            finally {Directory.Delete(linked);}
            rejected=false;
            try {HprProjectPreflightWindow.SaveReportFresh(report,Path.Combine(root,"missing","report.json"));}
            catch(IOException){rejected=true;}
            Check(rejected,"new path is only allowed inside an existing, ordinary folder");
            rejected=false;
            try {HprProjectPreflightWindow.SaveReportFresh(report,Path.Combine("/data/tmp","report.txt"));}
            catch(ArgumentException){rejected=true;}
            Check(rejected,"export only writes an explicit JSON filename");
            rejected=false;
            try {HprProjectPreflightWindow.SaveReportFresh(null,outside+".json");}
            catch(ArgumentException){rejected=true;}
            Check(rejected,"invalid null result is never exported");
            rejected=false;
            try
            {
                var huge=Build(1);
                huge.input.findings[0].detail=new string('X',4*1024*1024+64);
                HprProjectPreflightWindow.SaveReportFresh(huge,Path.Combine("/data/tmp","hpr-overlarge-report-"+Guid.NewGuid().ToString("N")+".json"));
            }
            catch(IOException){rejected=true;}
            Check(rejected,"report output exceeds four-megabyte safety limit before creating file");
            Check(Sha(originalSource)==originalHash,"export did not change original customer source");
            foreach(string path in new[]{"Assets/../Secret.txt","Assets/./Nested.txt","Assets//Empty.txt",
                "../Assets/Other.txt","Packages/External.asset","Assets\\Alternate.asset","Assets/hidden\0payload"})
                Check(!Selectable(path),"invalid AssetDatabase navigation cannot be followed: "+path.Replace('\0','?'));
            Check(Selectable("Assets/Controllers/Move.controller"),"normal AssetDatabase navigation permitted");
            var window=new HprProjectPreflightWindow();
            Field("last").SetValue(window,report);
            Check(Field("showInput")!=null && Field("showAnimator")!=null && Field("showRendering")!=null,
                "separate category foldouts can be opened without rescanning");
            GUILayout.Labels.Clear();GUILayout.Buttons.Clear();EditorGUILayout.Labels.Clear();EditorGUILayout.HelpBoxes.Clear();
            Render(window);
            Check(GUILayout.Labels.Count(s=>s.StartsWith("ERROR  |  ANIM_MISSING_PARAMETER_"))==12,
                "default Animator panel shows twelve structured rule summaries, not an unbounded dump");
            Check(GUILayout.Buttons.Count(s=>s.StartsWith("Select animator source:"))==12,
                "native asset navigation is exposed for displayed Animator findings");
            Check(!GUILayout.Buttons.Any(s=>s.StartsWith("Select rendering source:")),
                "collapsed rendering category does not overwhelm overview");
            Check(EditorGUILayout.HelpBoxes.Any(s=>s.Contains("12 of 30")),
                "overflow message explains bounded UI and full JSON export");
            Field("showInput").SetValue(window,true);
            Field("showRendering").SetValue(window,true);
            GUILayout.Labels.Clear();GUILayout.Buttons.Clear();EditorGUILayout.HelpBoxes.Clear();
            Render(window);
            Check(GUILayout.Buttons.Count(s=>s.StartsWith("Select input source:"))==12 &&
                GUILayout.Buttons.Count(s=>s.StartsWith("Select rendering source:"))==12,
                "all three independent findings sections have bounded, clickable source paths");
            Check(EditorGUILayout.HelpBoxes.Count(s=>s.Contains("12 of 30"))==3,
                "each issue category independently shows accurate truncation warning");
            GUILayout.NextClickedButton="Select animator source: Assets/Controllers/Move0.controller";
            AssetDatabase.RequestedPaths.Clear();
            Render(window);
            Check(AssetDatabase.RequestedPaths.Contains("Assets/Controllers/Move0.controller") &&
                  Selection.activeObject != null &&
                  Selection.activeObject.name == "Assets/Controllers/Move0.controller",
                  "clicking original source pings exactly the requested Unity project asset");
            Console.WriteLine("PRIVATE_PROJECT_PREFLIGHT_UI_AND_EXPORT_CONTRACT_PASS assertions="+checks);
            Console.WriteLine("NOT_NATIVE_UNITY_EDITOR_GUI_OR_BUYER_IMPORT_ACCEPTANCE");
        }
        finally
        {
            if(File.Exists(outside))File.Delete(outside);
            Application.dataPath=oldDataPath;
            Directory.Delete(root,recursive:true);
        }
    }
}
