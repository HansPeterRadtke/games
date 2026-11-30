// Original first-party synthetic C# tests, not native Unity Editor acceptance.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using HPR.ProjectPreflightDelta;
using UnityEngine;
using UnityEditor;
public static class ContractTests
{
    static int assertions;
    static void Need(bool value,string reason)
    {
        if(!value)throw new InvalidOperationException("PRIVATE_PREFLIGHT_DELTA_QA_FAILED "+reason);
        assertions++;
    }
    static string FreshProject()
    {
        string root=Path.Combine("/data/tmp","hpr-delta-private-fixture-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root,"Assets"));return root;
    }
    static string FileHash(string filename) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(filename)));
    static HprSavedPreflight Build()
    {
        return new HprSavedPreflight {
            unityVersion="6000.6.8f1",status="ISSUES_FOUND",
            input=new HprSavedInput {result="RISKS_FOUND",inputHandling="Legacy only",
                inputSystemPackage="not installed",findings=new List<HprSavedInputFinding>{
                    new HprSavedInputFinding {severity="ERROR",rule="OLD_INPUT_API",
                        asset="Assets/Scripts/Move.cs",line=12,detail="an original source problem"}}},
            animator=new HprSavedAnimator {status="ISSUES_FOUND",findings=new List<HprSavedAnimatorFinding>{
                new HprSavedAnimatorFinding {severity="ERROR",rule="MISSING_PARAMETER",
                    asset="Assets/Controllers/Walk.controller",scope="Base Layer/Walk",parameter="Speed",
                    detail="the missing animator parameter"}}},
            rendering=new HprSavedRendering {status="ERRORS_FOUND",pipeline="BUILT_IN",folder="Assets",
                unverified=0,findings=new List<HprSavedRenderingFinding>{
                    new HprSavedRenderingFinding {severity="ERROR",code="BROKEN_SHADER_REFERENCE",
                        assetPath="Assets/Materials/Missing.mat",host="Renderer/Slot0",
                        explanation="Source material has no known shader"}}}
        };
    }
    static HprSavedPreflight Clone(HprSavedPreflight original)=>
        JsonUtility.FromJson<HprSavedPreflight>(JsonUtility.ToJson(original,false));
    static HprDeltaFinding NewFinding(string key)=>new HprDeltaFinding {
        direction="NEW",category="ANIMATOR",severity="ERROR",rule="MISSING_PARAMETER",
        asset="Assets/Controllers/"+key+".controller",scope="Base Layer/Walk",
        parameter="Speed",occurrences=1};
    static HprPreflightDeltaReport CheckDiff(HprSavedPreflight before,HprSavedPreflight after)=>
        HprPreflightDeltaCore.Compare(before,after);
    static FieldInfo Field(string name)=>typeof(HprPreflightDeltaWindow).GetField(name,
        BindingFlags.Instance|BindingFlags.NonPublic);
    static void Gui(HprPreflightDeltaWindow window)
    {
        var method=typeof(HprPreflightDeltaWindow).GetMethod("OnGUI",BindingFlags.Instance|BindingFlags.NonPublic);
        Need(method!=null,"private EditorWindow GUI inspection entrypoint exists");
        method.Invoke(window,null);
    }
    static void Synthetic()
    {
        var old=Build();
        var same=Clone(old);
        var unchanged=CheckDiff(old,same);
        Need(unchanged.status=="NO_NEW_FINDINGS_WITH_LIMITS" &&
             unchanged.newFindingsCount==0 && unchanged.clearedFindingsCount==0 &&
             unchanged.unchangedFindingsCount==3,
             "identical complete original reports do not invent a regression");
        same.input.findings[0].line=200;
        same.input.findings[0].detail="new explanatory text not a changed rule";
        Need(CheckDiff(old,same).newFindingsCount==0,
             "source line movement and natural-language description changes do not become false new issues");
        same=Clone(old);
        same.animator.findings.Add(new HprSavedAnimatorFinding {severity="ERROR",rule="MISSING_PARAMETER",
            asset="Assets/Controllers/New.controller",scope="Base Layer/Idle",parameter="Jump"});
        same.rendering.findings.Clear();
        var delta=CheckDiff(old,same);
        Need(delta.status=="REGRESSIONS_FOUND" &&
             delta.newFindingsCount==1 && delta.clearedFindingsCount==1 &&
             delta.unchangedFindingsCount==2,
             "new Animator problem and disappeared shader issue independently recorded");
        Need(delta.newFindings.Single().asset=="Assets/Controllers/New.controller" &&
             delta.clearedFindings.Single().asset=="Assets/Materials/Missing.mat",
             "new and cleared groups retain precise original first-party asset links");
        same=Clone(old);
        same.animator.findings.Add(Clone(old).animator.findings[0]);
        delta=CheckDiff(old,same);
        Need(delta.newFindingsCount==1 && delta.newFindings.Single().occurrences==1,
             "duplicate source entries are compared as counts, not hidden by set de-duplication");
        same=Clone(old);
        same.animator.findings[0].severity="REVIEW";
        delta=CheckDiff(old,same);
        Need(delta.newFindingsCount==1 && delta.clearedFindingsCount==1,
             "changing severity changes a finding identity and is not silently treated as same risk");
        same=Clone(old);
        same.unityVersion="2022.3.22f1";
        delta=CheckDiff(old,same);
        Need(delta.status=="REVIEW_REQUIRED" && delta.versionMismatch &&
             delta.newFindingsCount==0 && !string.IsNullOrEmpty(delta.verificationGap),
             "different Unity versions never certify a perfectly matched scan as a safe repair");
        same=Clone(old);
        same.rendering.folder="Assets/OnlySubset";
        Need(CheckDiff(old,same).status=="REVIEW_REQUIRED" &&
             CheckDiff(old,same).configurationChanged,
             "narrower Rendering scan scope cannot silently appear clean");
        same=Clone(old);
        same.input.inputHandling="Input System only";
        Need(CheckDiff(old,same).configurationChanged,
             "changed Input handling mode triggers review");
        same=Clone(old);
        same.input.inputSystemPackage="2.0";
        Need(CheckDiff(old,same).configurationChanged,
             "Input System package presence/version change requires review");
        same=Clone(old);
        same.rendering.pipeline="URP";
        Need(CheckDiff(old,same).configurationChanged,
             "Built-in versus URP snapshot difference requires review");
        same=Clone(old);
        same.status="REVIEW_REQUIRED";
        Need(CheckDiff(old,same).status=="REVIEW_REQUIRED" &&
             CheckDiff(old,same).summaryStatusChanged,
             "changed combined scan status without finding changes cannot appear clean");
        same=Clone(old);
        same.input.scriptsRead+=1;
        Need(CheckDiff(old,same).status=="REVIEW_REQUIRED" &&
             CheckDiff(old,same).sourceCoverageChanged,
             "different Input source coverage requires review before a clean delta");
        same=Clone(old);
        same.animator.controllersChecked+=1;
        Need(CheckDiff(old,same).sourceCoverageChanged,
             "different number of scanned Animator Controllers is visible");
        same=Clone(old);
        same.rendering.prefabPathsInspected+=1;
        Need(CheckDiff(old,same).sourceCoverageChanged,
             "different number of scanned Renderer prefabs cannot be hidden");
        same=Clone(old);
        same.rendering.status="REVIEW_REQUIRED";
        Need(CheckDiff(old,same).summaryStatusChanged,
             "category status changes are preserved independently of individual findings");
        same=Clone(old);
        same.animator.incomplete=true;
        Need(CheckDiff(old,same).status=="INCOMPLETE",
             "incomplete Animator scan prevents a clean finding delta");
        same=Clone(old);
        same.input.findingsTruncated=true;
        Need(CheckDiff(old,same).status=="INCOMPLETE",
             "truncated Input warnings cannot be compared as complete");
        same=Clone(old);
        same.input.scriptScanTruncated=true;
        Need(CheckDiff(old,same).status=="INCOMPLETE",
             "truncated source script scan fails closed");
        same=Clone(old);
        same.rendering.unverified=1;
        Need(CheckDiff(old,same).status=="INCOMPLETE",
             "unverified shader/material scan never claims safe project report");
        same=Clone(old);
        same.rendering.status="INCOMPLETE";
        Need(CheckDiff(old,same).status=="INCOMPLETE",
             "Rendering incomplete propagates to release delta");
        same=Clone(old);
        same.status="NOT_SCANNED";
        Need(CheckDiff(old,same).status=="INCOMPLETE",
             "unsupported combined status fails closed rather than inventing a pass");
        same=Clone(old);
        same.rendering.status="UNRECOGNIZED_MODULE_RESULT";
        Need(CheckDiff(old,same).status=="INCOMPLETE","future module result cannot be compared as complete");
        same=Clone(old);
        same.input.findings[0].severity="FUTURE_SEVERITY";
        Need(CheckDiff(old,same).status=="INCOMPLETE","future finding severity cannot produce misleading regressions");
        same=Clone(old);
        same.rendering.materialSubassetsInspected=-1;
        Need(CheckDiff(old,same).status=="INCOMPLETE","negative source coverage is malformed");
        same=Clone(old);
        same.rendering.rendererSlotsInspected+=1;
        Need(CheckDiff(old,same).sourceCoverageChanged&&CheckDiff(old,same).status=="REVIEW_REQUIRED",
            "changed renderer slots within the same prefab count are still changed coverage");
        same=Clone(old);
        same.rendering.materialSubassetsInspected+=1;
        Need(CheckDiff(old,same).sourceCoverageChanged&&CheckDiff(old,same).status=="REVIEW_REQUIRED",
            "changed material subasset count is visible");
        same=Clone(old);
        same.status="NO_ISSUES_IN_CHECKED_CONTRACTS";
        Need(CheckDiff(old,same).status=="INCOMPLETE","old report claiming clear despite retained errors is untrusted");
        same=Clone(old);
        same.animator.findings=null;
        Need(CheckDiff(old,same).status=="INCOMPLETE",
             "missing serialized findings array cannot be interpreted as no errors");
        same=Clone(old);
        same.rendering.findings[0].assetPath=new string('X',4097);
        Need(CheckDiff(old,same).status=="INCOMPLETE",
             "overlong/untrusted original finding field is safely rejected");
        Need(CheckDiff(null,old).status=="INCOMPLETE" &&
             CheckDiff(old,null).status=="INCOMPLETE",
             "missing baseline/current snapshot cannot be treated as an empty safe report");
        same=Clone(old);
        for(int i=0;i<HprPreflightDeltaCore.MaximumReportFindings+1;i++)
            same.animator.findings.Add(new HprSavedAnimatorFinding {severity="ERROR",
                rule="TOO_MANY",asset="Assets/A.controller",scope="B",parameter="P"});
        Need(CheckDiff(old,same).status=="INCOMPLETE",
             "excessive source finding cardinality cannot exhaust unbounded memory");
        Need(HprPreflightDeltaCore.Compare(old,old).status=="NO_NEW_FINDINGS_WITH_LIMITS",
             "source scanner does not mutate snapshot while comparing it to itself");
        Console.WriteLine("PRIVATE_PREFLIGHT_DELTA_CORE_BEHAVIOR_ASSERTIONS="+assertions);
    }
    static void FilesAndWindow()
    {
        string project=FreshProject();
        string old=Application.dataPath;
        Application.dataPath=Path.Combine(project,"Assets");
        string token=Guid.NewGuid().ToString("N");
        string folder=Path.Combine("/data/tmp","hpr-preflight-delta-evidence-"+token);
        Directory.CreateDirectory(folder);
        string earlier=Path.Combine(folder,"baseline.json");
        string newer=Path.Combine(folder,"current.json");
        string exported=Path.Combine(folder,"delta.json");
        string beforeSource=Path.Combine(project,"Assets","OriginalSource.txt");
        File.WriteAllText(beforeSource,"unchanged native buyer project source",new UTF8Encoding(false));
        string sourceHash=FileHash(beforeSource);
        try
        {
            var baseline=Build();
            var next=Clone(baseline);
            next.animator.findings.Add(new HprSavedAnimatorFinding {severity="ERROR",rule="MISSING_PARAMETER",
                asset="Assets/Controllers/New.controller",scope="Base Layer/Jump",parameter="Jump"});
            File.WriteAllText(earlier,JsonUtility.ToJson(baseline,true),new UTF8Encoding(false));
            File.WriteAllText(newer,JsonUtility.ToJson(next,true),new UTF8Encoding(false));
            string olderHash=FileHash(earlier),newerHash=FileHash(newer);
            var decoded=HprPreflightDeltaWindow.ReadSavedPreflight(earlier);
            Need(decoded.input.findings.Count==1 && decoded.animator.findings.Count==1 &&
                decoded.rendering.findings.Count==1,
                "real JSON read obtains all three first-party Project Preflight categories");
            Need(decoded.sourceSha256==olderHash.ToLowerInvariant(),
                "saved source SHA is recomputed from exact input bytes rather than trusting JSON metadata");
            var result=HprPreflightDeltaCore.Compare(decoded,
                HprPreflightDeltaWindow.ReadSavedPreflight(newer));
            Need(result.status=="REGRESSIONS_FOUND" && result.newFindingsCount==1,
                "two local saved preflight reports show one new Animator regression");
            Need(result.baselineSourceSha256==olderHash.ToLowerInvariant() &&
                result.currentSourceSha256==newerHash.ToLowerInvariant(),
                "new delta JSON carries exact original baseline and current source hashes");
            HprPreflightDeltaWindow.SaveNewResult(result,exported);
            Need(File.Exists(exported) && File.ReadAllText(exported).Contains("New.controller"),
                "create-only delta export retains the added precise source item");
            string outHash=FileHash(exported);
            bool rejected=false;
            try{HprPreflightDeltaWindow.SaveNewResult(result,exported);}catch(IOException){rejected=true;}
            Need(rejected && FileHash(exported)==outHash,
                "private delta result cannot overwrite an existing report");
            rejected=false;
            try{HprPreflightDeltaWindow.SaveNewResult(result,
                Path.Combine(project,"Assets","Forbidden.json"));}catch(IOException){rejected=true;}
            Need(rejected && !File.Exists(Path.Combine(project,"Assets","Forbidden.json")),
                "delta export never writes inside original Unity project");
            rejected=false;
            try{HprPreflightDeltaWindow.ReadSavedPreflight(Path.Combine(project,"Assets","NoReport.json"));}
            catch(IOException){rejected=true;}
            Need(rejected,"missing user-chosen baseline is a read error, not an empty report");
            string link=Path.Combine(folder,"linked");
            Directory.CreateSymbolicLink(link,Path.Combine(project,"Assets"));
            try
            {
                rejected=false;
                try {HprPreflightDeltaWindow.SaveNewResult(result,Path.Combine(link,"escape.json"));}
                catch(IOException){rejected=true;}
                Need(rejected && !File.Exists(Path.Combine(project,"Assets","escape.json")),
                    "symlinked report path cannot redirect output inside customer Assets");
            }
            finally {Directory.Delete(link);}
            rejected=false;
            try{HprPreflightDeltaWindow.ReadSavedPreflight(Path.Combine(folder,"../"+token,"baseline.json"));}
            catch(IOException){rejected=true;}
            Need(rejected,"raw path traversal is rejected, not normalized into trusted input");
            string huge=Path.Combine(folder,"huge.json");
            File.WriteAllBytes(huge,new byte[HprPreflightDeltaWindow.MaximumInputJsonBytes+1]);
            rejected=false;
            try{HprPreflightDeltaWindow.ReadSavedPreflight(huge);}catch(IOException){rejected=true;}
            Need(rejected,"oversized user-provided JSON rejected before reading all bytes");
            string corrupt=Path.Combine(folder,"invalid.json");
            File.WriteAllText(corrupt,"{this is invalid JSON");
            rejected=false;
            try{HprPreflightDeltaWindow.ReadSavedPreflight(corrupt);}catch(Exception){rejected=true;}
            Need(rejected,"malformed JSON cannot be silently treated as a clean empty baseline");
            Need(FileHash(beforeSource)==sourceHash && FileHash(earlier)==olderHash &&
                FileHash(newer)==newerHash,
                "report comparison and export leave originals and both saved source snapshots unchanged");
            var window=HprPreflightDeltaWindow.Open();
            var field=Field("result");
            var onGui=typeof(HprPreflightDeltaWindow).GetMethod("OnGUI",BindingFlags.NonPublic|BindingFlags.Instance);
            Need(field!=null && onGui!=null,"Editor window exposes private simulated rendering path");
            var bulk=new HprPreflightDeltaReport{status="REGRESSIONS_FOUND",newFindingsCount=60};
            for(int i=0;i<60;i++)bulk.newFindings.Add(NewFinding("Asset"+i));
            for(int i=0;i<45;i++)bulk.clearedFindings.Add(NewFinding("Cleared"+i));
            field.SetValue(window,bulk);
            GUILayout.Labels.Clear();GUILayout.Buttons.Clear();EditorGUILayout.HelpBoxes.Clear();
            onGui.Invoke(window,null);
            Need(GUILayout.Labels.Count(x=>x.StartsWith("ANIMATOR"))==40,
                "GUI shows first forty new findings instead of overwhelming scroll area");
            Need(!GUILayout.Buttons.Any(x=>x.Contains("Cleared")),
                "disappeared risks remain collapsed until requested by buyer");
            Need(EditorGUILayout.HelpBoxes.Any(x=>x.Contains("first 40 new")),
                "GUI clearly identifies capped results and full JSON access");
            var stillIssues=new HprPreflightDeltaReport {
                status="NO_NEW_FINDINGS_WITH_LIMITS",currentStatus="ISSUES_FOUND"};
            field.SetValue(window,stillIssues);
            EditorGUILayout.HelpBoxes.Clear();
            onGui.Invoke(window,null);
            Need(EditorGUILayout.HelpBoxes.Any(x=>x.Contains("still contains prior issues")),
                "no new regressions does not imply current project is free from existing risks");
            field.SetValue(window,bulk);
            Field("showCleared").SetValue(window,true);
            GUILayout.Labels.Clear();GUILayout.Buttons.Clear();EditorGUILayout.HelpBoxes.Clear();
            onGui.Invoke(window,null);
            Need(GUILayout.Buttons.Count(x=>x.StartsWith("Locate source:"))==80,
                "buyer can navigate exactly forty new and forty cleared source links");
            GUILayout.NextClickedButton="Locate source: Assets/Controllers/Asset0.controller";
            AssetDatabase.RequestedPaths.Clear();
            onGui.Invoke(window,null);
            Need(AssetDatabase.RequestedPaths.Contains("Assets/Controllers/Asset0.controller") &&
                Selection.activeObject!=null &&
                Selection.activeObject.name=="Assets/Controllers/Asset0.controller",
                "clicking a finding selects the exact referenced source in Unity Project view");
            Console.WriteLine("PRIVATE_PREFLIGHT_DELTA_FILE_AND_UI_ASSERTIONS="+assertions);
        }
        finally
        {
            Application.dataPath=old;
            Directory.Delete(folder,recursive:true);
            Directory.Delete(project,recursive:true);
        }
    }
    static void NativeReadOnly(string baseline,string current)
    {
        var before=HprPreflightDeltaWindow.ReadSavedPreflight(baseline);
        var after=HprPreflightDeltaWindow.ReadSavedPreflight(current);
        var delta=HprPreflightDeltaCore.Compare(before,after);
        Console.WriteLine("ORIGINAL_NATIVE_PREFLIGHT_SNAPSHOT_READBACK baseline="+before.unityVersion+
            " current="+after.unityVersion+" delta="+delta.status+
            " new="+delta.newFindingsCount+" cleared="+delta.clearedFindingsCount+
            " unchanged="+delta.unchangedFindingsCount);
        Need(delta.versionMismatch && delta.status=="REVIEW_REQUIRED" &&
            !delta.incomplete && delta.unchangedFindingsCount>=16,
            "different real native accepted Unity2022/Unity6 reports are review, not falsely all-clear");
        Need(delta.baselineSourceSha256==FileHash(baseline).ToLowerInvariant() &&
             delta.currentSourceSha256==FileHash(current).ToLowerInvariant(),
             "genuine native saved source files are uniquely identified by original SHA-256 bytes");
        Need(delta.newFindingsCount==0 && delta.clearedFindingsCount==0,
            "same original saved source risks do not produce fictitious cross-version regressions");
        Console.WriteLine("ORIGINAL_NATIVE_TWO_VERSION_REPORT_DELTA_SOURCE_REPLAY_PASS");
    }
    static void NativeOriginalPlusNewRegression(string original)
    {
        string untouched = FileHash(original);
        var oldReport=HprPreflightDeltaWindow.ReadSavedPreflight(original);
        // This fixture mutates only an in-memory clone, never the original
        // native-tested saved JSON. The added problem represents a new
        // parameter contract failure within the exact same Unity version.
        var current=Clone(oldReport);
        current.animator.findings.Add(new HprSavedAnimatorFinding {
            severity="ERROR",rule="MISSING_PARAMETER",
            asset="Assets/Controllers/SimulatedNewRegression.controller",
            scope="Base Layer/New Transition",parameter="MissingInput",
            detail="private synthetic new finding on top of authentic baseline"});
        current.animator.definiteFindings++;
        current.status="ISSUES_FOUND";
        current.animator.status="ISSUES_FOUND";
        var result=CheckDiff(oldReport,current);
        Need(result.status=="REGRESSIONS_FOUND" &&
             result.sourceCoverageChanged==false &&
             result.newFindingsCount==1 &&
             result.clearedFindingsCount==0,
             "in-memory added issue is correctly classified as a regression with matched original scan scope");
        Need(result.newFindings.Single().asset=="Assets/Controllers/SimulatedNewRegression.controller",
             "actual baseline plus synthetic regression preserves exact added source path");
        Need(FileHash(original)==untouched,
             "authentic native-tested source JSON bytes remain unchanged after in-memory regression");
        Console.WriteLine("ORIGINAL_NATIVE_BASELINE_IN_MEMORY_NEW_REGRESSION_CONSERVATIVE_REVIEW_PASS");
    }
    public static void Main(string[] args)
    {
        if(args.Length==3 && args[0]=="--native-reports")
        {NativeReadOnly(args[1],args[2]);return;}
        if(args.Length==2 && args[0]=="--native-change-check")
        {NativeOriginalPlusNewRegression(args[1]);return;}
        Synthetic();FilesAndWindow();
        Console.WriteLine("PRIVATE_PREFLIGHT_DELTA_CONTRACT_PASS total_assertions="+assertions);
        Console.WriteLine("SOURCE_ONLY_SYNTHETIC_EDITOR_QA_NOT_NATIVE_UNITY_ACCEPTANCE");
    }
}
