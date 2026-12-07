#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using HPR.UiNavigationReview;

public static class HprNavNativeQa
{
    const string ScenePath="Assets/HprPrivateNavFixture.unity";
    static string Output=>Environment.GetEnvironmentVariable("HPR_NAV_QA_OUTPUT")??"";
    static string Project=>Directory.GetParent(Application.dataPath).FullName;
    static void Check(bool v,string m){if(!v)throw new InvalidOperationException("HPR_NAV_NATIVE "+m);}
    static void Scope(){Check(Application.isBatchMode&&Directory.Exists(Output)&&Project==Output+"/project","exact private fixture required");}
    static void Record(string n,string s){using(var f=new FileStream(Path.Combine(Output,n),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine(s);}
    public static void Build()
    {
        Scope();Check(!File.Exists(Path.Combine(Project,ScenePath)),"fresh fixture only");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var root=new GameObject("Menu",typeof(RectTransform),typeof(Canvas));
        root.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
        Button Make(string name,Transform parent,Navigation.Mode mode=Navigation.Mode.Explicit)
        {
            var g=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button));
            g.transform.SetParent(parent,false);var btn=g.GetComponent<Button>();
            var nav=btn.navigation;nav.mode=mode;btn.navigation=nav;return btn;
        }
        var a=Make("Choice",root.transform);var b=Make("Choice",root.transform);
        var inactive=Make("Inactive",root.transform);inactive.gameObject.SetActive(false);
        var disabled=Make("Disabled",root.transform);disabled.enabled=false;
        var local=Make("Non-interactable",root.transform);local.interactable=false;
        var auto=Make("Automatic",root.transform,Navigation.Mode.Automatic);
        var group=Make("CanvasGroup",root.transform);group.gameObject.AddComponent<CanvasGroup>().interactable=false;
        var none=Make("None",root.transform,Navigation.Mode.None);
        var isolated=Make("Isolated",root.transform);var x=Make("Third",root.transform);
        var outside=Make("External",null);
        void Links(Button c,Selectable up,Selectable down,Selectable left,Selectable right)
        {var n=c.navigation;n.selectOnUp=up;n.selectOnDown=down;n.selectOnLeft=left;n.selectOnRight=right;c.navigation=n;}
        Links(a,b,a,outside,null);Links(b,a,inactive,disabled,x);Links(x,local,auto,group,none);
        Check(EditorSceneManager.SaveScene(scene,ScenePath),"save actual scene");
        Debug.Log("HPR_NAV_FIXTURE_BUILD_PASS");
    }
    public static void Run()
    {
        Scope();var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var root=scene.GetRootGameObjects().Single(x=>x.name=="Menu");
        var a=root.transform.GetChild(0).GetComponent<Button>();var b=root.transform.GetChild(1).GetComponent<Button>();
        Check(a!=b&&a.name==b.name&&a.navigation.selectOnUp==b,"actual same-name targets");
        var r=HprNavReview.Scan(root,a);
        HprNavReview.ExportNew(r,root,a,Path.Combine(Output,"native-report.json"));
        Check(!r.incomplete&&r.entryValid,"complete actual readout "+r.reason);
        Check(r.transforms==11&&r.nodes==10&&r.explicitNodes==8&&r.explicitEdges==32,"actual hierarchy and fields");
        Check(r.emptyEdges==21&&r.eligibleEdges==5&&r.selfEdges==1&&r.outsideEdges==1&&r.suspectReferences==0,"actual explicit target classifications");
        Check(r.inactiveEdges==1&&r.disabledEdges==1&&r.localNonInteractableEdges==1,"actual unavailable targets");
        Check(r.uncertainEdges==1&&r.noneTargetEdges==1&&r.hasCanvasGroups,"actual group/none scope");
        Check(r.reachableNodes==5&&r.withoutExplicitPath==1&&r.reachableFrontier,"actual graph reachability");
        Check(r.reachableAutomaticFrontiers==1&&r.reachableOutsideFrontiers==1&&r.reachableUncertainFrontiers==1,"actual frontier counts");
        var edge=r.findings.Single(x=>x.sourceId=="0/0:0"&&x.direction=="Up");
        Check(edge.targetId=="0/1:0"&&edge.status=="EXPLICIT_LINK","same-name exact identity, not name lookup");
        Check(r.reachability.Single(x=>x.label.Contains("Isolated")).status=="NO_EXPLICIT_PATH_OTHER_ROUTES_UNKNOWN","no false reachability claim");
        Check(HprNavReview.Scan(root,root.transform.GetChild(2).GetComponent<Button>()).incomplete,"invalid inactive entry");
        Check(HprNavReview.Scan(root,scene.GetRootGameObjects().Single(x=>x.name=="External").GetComponent<Button>()).incomplete,"outside entry");
        Check(HprNavReview.Scan(root,a,()=>true).incomplete,"cancellation");
        Check(!HprNavReview.Scan(root).incomplete,"optional entry");
        bool refused=false;
        try{HprNavReview.ExportNew(r,root,a,Path.Combine(Output,"native-report.json"));}catch(IOException){refused=true;}
        Check(refused,"existing report untouched");
        refused=false;
        try{HprNavReview.ExportNew(r,root,a,Path.Combine(Project,"refused.json"));}catch(IOException){refused=true;}
        Check(refused&&!File.Exists(Path.Combine(Project,"refused.json")),"in-project report refused");
        Check(!scene.isDirty,"read-only scene");
        // The original exported snapshot remained usable after a direct
        // property edit. Verify new export-time refusal without relying
        // on window notifications, then verify the changed and restored reports.
        b.interactable=false;
        Check(!b.interactable,"actual native direct setter changed value");
        var changed=HprNavReview.Scan(root,a);
        Check(!changed.incomplete&&changed.findings.Single(x=>x.sourceId=="0/0:0"&&x.direction=="Up").status=="LOCAL_NON_INTERACTABLE_TARGET","fresh observation changed");
        refused=false;
        try{HprNavReview.ExportNew(r,root,a,Path.Combine(Output,"stale-refused.json"));}catch(InvalidOperationException){refused=true;}
        Check(refused&&!File.Exists(Path.Combine(Output,"stale-refused.json")),"old snapshot export refused");
        HprNavReview.ExportNew(changed,root,a,Path.Combine(Output,"changed-report.json"));
        refused=false;
        try{HprNavReview.ExportNew(changed,root,null,Path.Combine(Output,"wrong-entry.json"));}catch(ArgumentException){refused=true;}
        Check(refused&&!File.Exists(Path.Combine(Output,"wrong-entry.json")),"entry scope mismatch refused");
        b.interactable=true;
        HprNavReview.ExportNew(r,root,a,Path.Combine(Output,"restored-report.json"));
        Check(File.ReadAllText(Path.Combine(Output,"native-report.json"))==File.ReadAllText(Path.Combine(Output,"restored-report.json")),"matching restored observation");
        Debug.Log("HPR_NAV_FRESH_EXPORT_PASS");

        Record("result.txt","HPR_UI_NAV_NATIVE_PASS "+Application.unityVersion);
        Debug.Log("HPR_UI_NAV_NATIVE_PASS "+Application.unityVersion);
    }
}
#endif
