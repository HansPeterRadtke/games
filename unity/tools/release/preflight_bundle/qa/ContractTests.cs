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
            // Native module vocabulary changes must never yield an exported
            // "clear" verdict while the Editor shows incomplete coverage.
            clearRendering.findings.Add(new HprRenderingFinding{severity="FUTURE_SEVERITY",code="FUTURE_CHECK"});
            Check(HprProjectPreflightWindow.Classify(incompleteInput,incompleteAnimator,clearRendering)=="INCOMPLETE",
                "unknown finding severity must propagate to canonical result");
            clearRendering.findings.Clear();
            incompleteInput.findings.Add(null);
            Check(HprProjectPreflightWindow.Classify(incompleteInput,incompleteAnimator,clearRendering)=="INCOMPLETE",
                "null original finding is missing coverage");
            incompleteInput.findings.Clear();
            incompleteAnimator.findings=null;
            Check(HprProjectPreflightWindow.Classify(incompleteInput,incompleteAnimator,clearRendering)=="INCOMPLETE",
                "null finding list is missing coverage");
            incompleteAnimator.findings=new List<AnimatorContractFinding>();
            incompleteInput.findings.Add(new InputAuditFinding{severity="INFO",rule="LEGACY_DEPRECATION"});
            Check(HprProjectPreflightWindow.Classify(incompleteInput,incompleteAnimator,clearRendering)=="NO_ISSUES_IN_CHECKED_CONTRACTS",
                "informational notice alone is not a risk or review");
            incompleteInput.findings.Add(new InputAuditFinding{severity="RISK",rule="LEGACY_API_IN_NEW_ONLY"});
            Check(HprProjectPreflightWindow.Classify(incompleteInput,incompleteAnimator,clearRendering)=="ISSUES_FOUND",
                "observed risk cannot be hidden by stale module count or status");
            incompleteInput.findings.Clear();
            clearRendering.findings.Add(new HprRenderingFinding{severity="REVIEW",code="EMPTY_RENDERER_MATERIAL_SLOT"});
            Check(HprProjectPreflightWindow.Classify(incompleteInput,incompleteAnimator,clearRendering)=="REVIEW_REQUIRED",
                "observed review cannot be hidden by stale module count");
            clearRendering.findings.Clear();
            var stale=new HprProjectPreflightReport{status="NO_ISSUES_IN_CHECKED_CONTRACTS",input=incompleteInput,
                animator=incompleteAnimator,rendering=clearRendering};
            stale.rendering.findings.Add(new HprRenderingFinding{severity="UNKNOWN",code="UNVERIFIED_SOURCE"});
            string stalePath=outside+".stale.json";
            try
            {
                HprProjectPreflightWindow.SaveReportFresh(stale,stalePath);
                var exported=JsonUtility.FromJson<HprProjectPreflightReport>(File.ReadAllText(stalePath));
                Check(exported.status=="INCOMPLETE"&&exported.rendering.findings.Count==1,
                    "saved JSON status agrees with incomplete displayed status and retains evidence");
                Check(stale.status=="NO_ISSUES_IN_CHECKED_CONTRACTS","export does not rewrite input object");
            }
            finally{if(File.Exists(stalePath))File.Delete(stalePath);}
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
            var triage=Build(30);
            triage.animator.findings.Add(new AnimatorContractFinding {severity="ERROR",
                rule="ANIM_MISSING_PARAMETER_0",asset="Assets/Controllers/Move0.controller",
                scope="Base Layer/Walk",parameter="Alternate",detail="late repeated controller problem"});
            triage.input.findings.Add(new InputAuditFinding {severity="RISK",rule="LEGACY_API_IN_NEW_ONLY",
                asset="Assets/Controls/Actual.cs",line=77,detail="legacy-only source call"});
            triage.rendering.findings.Add(new HprRenderingFinding {severity="UNKNOWN",code="SCAN_INCOMPLETE",
                assetPath="Assets/Unverified",host="",explanation="coverage incomplete"});
            string rawBefore=JsonUtility.ToJson(triage,true);
            var groups=HprProjectPreflightWindow.GroupFindings(triage);
            Check(groups.Count==92 && groups.Sum(g=>g.Items.Count)==93,
                "all original entries retained; exactly one duplicate grouped");
            Check(groups[0].Severity=="UNKNOWN","unknown coverage sorts before known findings");
            Check(HprProjectPreflightWindow.FilterGroups(groups,"late repeated",0,0).Single().Items.Count==2,
                "search includes detail in repeated group and retains both original records");
            Check(HprProjectPreflightWindow.FilterGroups(groups,"Move29",2,1).Single().Asset=="Assets/Controllers/Move29.controller",
                "late findings remain discoverable; category and severity filters combine");
            Check(HprProjectPreflightWindow.FilterGroups(groups,"legacy-only",1,1).Single().Severity=="RISK",
                "Input RISK severity participates in definite risk filter");
            Check(HprProjectPreflightWindow.FilterGroups(groups,"",3,2).Single().Severity=="UNKNOWN",
                "unknown coverage remains separately visible");
            Check(HprProjectPreflightWindow.FilterGroups(groups,"",1,3).Count==30,
                "review filter includes nondefinite original warnings");
            Check(HprProjectPreflightWindow.FilterGroups(groups,"NO_MATCH_EXPECTED",0,0).Count==0,
                "empty filtered result is not a clean audit");
            Check(HprProjectPreflightWindow.GroupFindings(new HprProjectPreflightReport()).Count==0,
                "missing report modules do not crash the triage model");
            Check(JsonUtility.ToJson(triage,true)==rawBefore,"grouping and filtering never change original report");
            var window=new HprProjectPreflightWindow();
            string selectedPath="Assets/Controllers/Move29.controller";
            string selectedAbsolute=Path.Combine(root,selectedPath);
            Directory.CreateDirectory(Path.GetDirectoryName(selectedAbsolute));
            File.WriteAllText(selectedAbsolute,"saved controller");
            File.WriteAllText(selectedAbsolute+".meta","original-guid");
            var accept=typeof(HprProjectPreflightWindow).GetMethod("AcceptScan",BindingFlags.Instance|BindingFlags.NonPublic);
            accept.Invoke(window,new object[]{report,"Assets"});
            var unknown=Build(0);
            unknown.input.findings.Add(new InputAuditFinding{severity="FUTURE_SEVERITY",rule="NEW_UNKNOWN_RULE",asset="Assets/Unknown.cs"});
            Check(HprProjectPreflightWindow.FilterGroups(HprProjectPreflightWindow.GroupFindings(unknown),"",0,2).Count==1,
                "unrecognized severity is incomplete coverage, never ordinary review");
            string manual=outside+".manual.json";
            try
            {
                EditorUtility.NextSavePath=manual;GUILayout.NextClickedButton="Export combined JSON to NEW file";
                EditorGUILayout.HelpBoxes.Clear();Render(window);
                Check(File.Exists(manual)&&EditorGUILayout.HelpBoxes.Any(m=>m.Contains("Report saved")),
                    "successful export gives visible feedback while report is still present");
                EditorUtility.NextSavePath=manual;GUILayout.NextClickedButton="Export combined JSON to NEW file";
                EditorGUILayout.HelpBoxes.Clear();Render(window);
                Check(EditorGUILayout.HelpBoxes.Any(m=>m.Contains("Report not written")) &&
                    ReferenceEquals(Field("last").GetValue(window),report),
                    "failed export is visible and does not discard the original report");
            }
            finally{if(File.Exists(manual))File.Delete(manual);}
            GUILayout.Labels.Clear();GUILayout.Buttons.Clear();EditorGUILayout.Labels.Clear();EditorGUILayout.HelpBoxes.Clear();
            Render(window);
            Check(GUILayout.Buttons.Count(s=>s.StartsWith("Inspect group "))==6,
                "six compact group rows per page instead of a long diagnostic dump");
            Check(EditorGUILayout.Labels.Any(s=>s.Contains("90 matching groups")),
                "visible result count reports all groups, not merely the first page");
            GUILayout.NextClickedButton="Next groups";
            Render(window);
            Check((int)Field("groupPage").GetValue(window)==1,"next page is reachable");
            Field("searchText").SetValue(window,"Move29");
            GUILayout.Labels.Clear();GUILayout.Buttons.Clear();EditorGUILayout.Labels.Clear();
            Render(window);
            Check((int)Field("groupPage").GetValue(window)==0 &&
                GUILayout.Buttons.Count(s=>s.StartsWith("Inspect group "))==1,
                "changed filter resets page and exposes the late matching asset");
            GUILayout.NextClickedButton="Inspect group 1";
            Render(window);
            GUILayout.Labels.Clear();GUILayout.Buttons.Clear();EditorGUILayout.Labels.Clear();
            Render(window);
            Check(EditorGUILayout.Labels.Any(s=>s.Contains("Assets/Controllers/Move29.controller")) &&
                GUILayout.Buttons.Contains("Select source asset"),
                "selected group displays exact original asset and its navigation action");
            GUILayout.NextClickedButton="Select source asset";
            AssetDatabase.RequestedPaths.Clear();
            Render(window);
            Check(AssetDatabase.RequestedPaths.Contains("Assets/Controllers/Move29.controller") &&
                Selection.activeObject.name=="Assets/Controllers/Move29.controller",
                "navigation reaches exact original late asset");
            var sentinel=new DefaultAsset{name="sentinel"};
            Selection.activeObject=sentinel;
            File.WriteAllText(selectedAbsolute,"changed same GUID payload");
            GUILayout.NextClickedButton="Select source asset";Render(window);
            Check(ReferenceEquals(Selection.activeObject,sentinel)&&(bool)Field("historical").GetValue(window),
                "action-time changed bytes fail closed even without notification");
            EditorUtility.NextSavePath=manual;GUILayout.NextClickedButton="Export combined JSON to NEW file";
            Render(window);Check(!File.Exists(manual),"historical window export cannot write a new file");
            EditorUtility.NextSavePath="";
            accept.Invoke(window,new object[]{report,"Assets"});
            Selection.activeObject=sentinel;
            File.WriteAllText(selectedAbsolute+".meta","new-guid");
            // Direct helper test avoids relying on GUI selection persistence across report refresh.
            var select=typeof(HprProjectPreflightWindow).GetMethod("SelectAssetIfPresent",BindingFlags.Instance|BindingFlags.NonPublic);
            select.Invoke(window,new object[]{selectedPath});
            Check(ReferenceEquals(Selection.activeObject,sentinel)&&(bool)Field("historical").GetValue(window),
                "action-time replaced GUID fails closed");
            accept.Invoke(window,new object[]{report,"Assets"});
            Render(window);
            // RefreshGroups may have cleared detail state after re-acceptance; restore the original group.
            Field("selectedGroup").SetValue(window,HprProjectPreflightWindow.GroupFindings(report).Single(g=>g.Asset==selectedPath));

            GUILayout.NextClickedButton="Back to matching groups";
            Render(window);
            Check(Field("selectedGroup").GetValue(window)==null,"group detail can return to list");
            Field("searchText").SetValue(window,"no-match-for-this");
            EditorGUILayout.HelpBoxes.Clear();GUILayout.Buttons.Clear();
            Render(window);
            Check(EditorGUILayout.HelpBoxes.Any(s=>s.Contains("No groups match")) &&
                GUILayout.Buttons.All(s=>s!="Select source asset"),
                "no filtered hits cannot imply that the audit is clear");
            // Native v5 screenshot reproduced a focused IMGUI buffer that
            // still draws the old query after the backing string is cleared.
            GUIUtility.keyboardControl=41;EditorGUIUtility.editingTextField=true;
            EditorGUILayout.CachedFocusedText="no-match-for-this";
            int releases=GUI.FocusReleaseCount;
            GUILayout.NextClickedButton="Clear filters";
            Render(window);
            Check((string)Field("searchText").GetValue(window)=="" &&
                GUIUtility.keyboardControl==0 && !EditorGUIUtility.editingTextField &&
                GUI.FocusReleaseCount==releases+1,
                "clear resets keyboard focus and editor text buffer");
            Render(window);
            Check(EditorGUILayout.LastDrawnText=="" &&
                ((System.Collections.ICollection)Field("filteredGroups").GetValue(window)).Count==90,
                "following repaint has empty visible search and all groups");
            GUIUtility.keyboardControl=42;EditorGUIUtility.editingTextField=true;
            EditorGUILayout.CachedFocusedText="Move29";
            Render(window);
            Check((string)Field("searchText").GetValue(window)=="Move29" &&
                ((System.Collections.ICollection)Field("filteredGroups").GetValue(window)).Count==1,
                "new keyboard search after clear is accepted");
            GUIUtility.keyboardControl=0;EditorGUIUtility.editingTextField=false;
            EditorGUILayout.CachedFocusedText=null;
            Field("last").SetValue(window,new HprProjectPreflightReport{status="INCOMPLETE"});
            EditorGUILayout.HelpBoxes.Clear();
            Render(window);
            Check(EditorGUILayout.HelpBoxes.Any(s=>s.Contains("Audit incomplete")),"missing report sources are shown as incomplete");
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
