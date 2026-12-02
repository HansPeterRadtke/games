using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using HPR.InputActionContracts;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
public static class BuyerWorkflowContractTests
{
    static int checks;
    static void Need(bool condition,string why){checks++;if(!condition)throw new Exception(why);}
    static FieldInfo Field(string name)=>typeof(AuditWindow).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic);
    static void Draw(AuditWindow w)
    {
        GUILayout.Labels.Clear();GUILayout.Buttons.Clear();EditorGUILayout.Labels.Clear();EditorGUILayout.HelpBoxes.Clear();EditorGUI.Disabled.Clear();EditorGUILayout.FullRowToggles.Clear();
        typeof(AuditWindow).GetMethod("OnGUI",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(w,null);
    }
    public static void Main()
    {
        const string guid="1234567890abcdef1234567890abcdef";
        const string path="Assets/Controls/Actions.inputactions";
        var main=new Object{name="Actions",guid=guid,localId=1};
        var a=new Object{name="Jump",guid=guid,localId=2};
        var b=new Object{name="Move",guid=guid,localId=3};
        AssetDatabase.Assets[path]=new[]{main,a,b};
        var missing=new Finding{severity="ERROR",code="MISSING_ACTION_ID",path=path,location="Jump",message="Missing action reference",
            sourceGuid=guid,sourceLocalId=2,sourceKind="reference"};
        Need(ReferenceEquals(Scanner.ResolveSource(missing),a),"exact imported subasset, not main InputActionAsset");
        Need(AssetDatabase.Loads.Last()=="all:"+path,"subassets enumerated");
        missing.sourceLocalId=3;
        Need(ReferenceEquals(Scanner.ResolveSource(missing),b),"same path different local ID must select distinct reference");
        missing.sourceLocalId=999;
        Need(Scanner.ResolveSource(missing)==null,"deleted reference must not select main asset");
        missing.sourceLocalId=2;
        missing.sourceGuid="aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        Need(Scanner.ResolveSource(missing)==null,"replaced path with different GUID must not select");
        missing.sourceGuid=guid;
        AssetDatabase.Assets[path]=new[]{main,a,new Object{name="Ambiguous",guid=guid,localId=2}};
        Need(Scanner.ResolveSource(missing)==null,"ambiguous local identity must not select");
        AssetDatabase.Assets[path]=new[]{main,a,b};
        missing.sourceKind="unknown";
        Need(Scanner.ResolveSource(missing)==null,"unrecognized pointer is not navigable");
        missing.sourceKind="reference";
        const string pp="Assets/Player.prefab";
        var prefab=new GameObject{name="Player",guid="bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",localId=100};
        AssetDatabase.Assets[pp]=new Object[]{prefab};
        var review=new Finding{severity="REVIEW",code="DEFAULT_MAP_UNSET",path=pp,location="Root[0]/PlayerInput",message="Runtime code may set the map",
            sourceGuid=prefab.guid,sourceLocalId=100,sourceKind="prefab"};
        Need(ReferenceEquals(Scanner.ResolveSource(review),prefab),"exact prefab root selected");
        review.sourceLocalId=101;
        Need(Scanner.ResolveSource(review)==null,"replaced prefab identity not selected");
        review.sourceLocalId=100;
        var unknown=new Finding{severity="UNKNOWN",code="SCAN_INCOMPLETE",path="Assets/Controls",message="Partial scan"};
        Need(Scanner.ResolveSource(unknown)==null,"coverage finding not an asset pointer");
        var report=new Report{folder="Assets/Controls",status="INCOMPLETE",errors=1,reviews=1,unverified=1,findings=new List<Finding>{missing,review,unknown}};
        string before=JsonUtility.ToJson(report,true);
        Need(AuditWindow.FilterFindings(report,"missing action",1).Single()==missing,"readable finding title searched");
        Need(AuditWindow.FilterFindings(report,"DEFAULT_MAP_UNSET",2).Single()==review,"raw stable code searchable");
        Need(AuditWindow.FilterFindings(report,"",3).Single()==unknown,"incomplete findings filter");
        Need(AuditWindow.FilterFindings(report,"no match",0).Count==0,"no hits are not a clear result");
        Need(AuditWindow.FilterFindings(report,"",0).Count==3,"all findings preserved");
        Need(AuditWindow.TitleFor("MISSING_ACTION_ID")!="MISSING_ACTION_ID","human-readable rule");
        Need(AuditWindow.TitleFor("UNFAMILIAR_RULE")!="","future rule readable");
        Need(JsonUtility.ToJson(report,true)==before,"triage cannot rewrite original raw report");
        var window=new AuditWindow();
        Field("report").SetValue(window,report);
        Field("folder").SetValue(window,new DefaultAsset{path="Assets/Other"});
        Draw(window);
        Need(EditorGUILayout.Labels.Any(s=>s.Contains("Assets/Controls")),"display actual scanned scope");
        Need(EditorGUILayout.HelpBoxes.Any(s=>s.Contains("Assets/Other")&&s.Contains("previous")),"changed folder visible as previous scan");
        Need(EditorGUILayout.HelpBoxes.Any(s=>s.Contains("Scan incomplete")),"human-readable incomplete outcome");
        Need(EditorGUILayout.Labels.Any(s=>s.Contains("Direct prefab field scan was not requested")),"unrequested field coverage explicitly visible");
        Need(EditorGUILayout.FullRowToggles.SequenceEqual(new[]{"Inspect direct prefab input fields"}),
            "Opt-in must use a full-row readable checkbox");
        EditorGUILayout.NextConsumerToggle=true;Draw(window);
        Need(EditorGUILayout.HelpBoxes.Any(s=>s.Contains("field setting differs from the previous scan")),"changed coverage is not presented as already scanned");
        EditorGUILayout.NextConsumerToggle=false;Draw(window);
        Need(!EditorGUILayout.HelpBoxes.Any(s=>s.Contains("field setting differs from the previous scan")),"original scope restored");

        EditorGUILayout.NextSeverity=1;
        Draw(window);
        Need(EditorGUILayout.Labels.Any(s=>s.Contains("1 matching")),"severity filter visible count");
        Need(GUILayout.Labels.Any(s=>s.Contains("Missing action")),"friendly error displayed");
        GUILayout.NextButton="Select exact reference";
        Draw(window);
        Need(ReferenceEquals(Selection.activeObject,a),"buyer action selects exact reference");
        AssetDatabase.Assets[path]=new[]{main,b};
        GUILayout.NextButton="Select exact reference";
        Draw(window);
        Need(((string)Field("message").GetValue(window)).Contains("rescan"),"stale source explicitly reported");
        Need(ReferenceEquals(Selection.activeObject,a),"failed navigation leaves selection untouched");
        AssetDatabase.Assets[path]=new[]{main,a,b};
        GUIUtility.keyboardControl=1;EditorGUIUtility.editingTextField=true;
        EditorGUILayout.CachedFocusedText="stale query";
        GUILayout.NextButton="Clear filters";
        Draw(window);Draw(window);
        Need(EditorGUILayout.LastDrawnText==""&&(int)Field("severityFilter").GetValue(window)==0,"clear resets focus, query and severity");
        Need(EditorGUILayout.Labels.Any(s=>s.Contains("3 matching")),"clear restores all findings");
        EditorApplication.isPlayingOrWillChangePlaymode=true;
        Draw(window);
        Need(EditorGUI.Disabled.Contains(true),"scan disabled while playing or transitioning");
        Need(EditorGUILayout.HelpBoxes.Any(s=>s.Contains("Edit Mode")),"saved scan limitation visible during Play Mode");
        Need(JsonUtility.ToJson(report,true)==before,"GUI interactions preserve raw scan evidence");
        Console.WriteLine("PRIVATE_INPUT_ACTION_BUYER_WORKFLOW_PASS assertions="+checks);
    }
}
