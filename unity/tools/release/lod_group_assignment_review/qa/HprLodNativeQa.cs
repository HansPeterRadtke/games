#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HPR.LodGroupReview;
public static class HprLodNativeQa
{
    const string ScenePath="Assets/HprPrivateLodFixture.unity";
    static string Output=>Environment.GetEnvironmentVariable("HPR_LOD_QA_OUTPUT")??"";
    static string Project=>Directory.GetParent(Application.dataPath).FullName;
    static void Check(bool v,string m){if(!v)throw new InvalidOperationException("HPR_LOD_NATIVE "+m);}
    static void Scope(){Check(Application.isBatchMode&&Directory.Exists(Output)&&Project==Output+"/project","exact private fixture required");}
    static void Record(string n,string s){using(var f=new FileStream(Path.Combine(Output,n),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine(s);}
    public static void Build()
    {
        Scope();Check(!File.Exists(ScenePath),"fresh scene");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        GameObject Node(string name,Transform parent=null)
        {var o=new GameObject(name);if(parent!=null)o.transform.SetParent(parent,false);return o;}
        Renderer Render(string name,Transform parent)
        {var o=Node(name,parent);o.AddComponent<MeshFilter>();return o.AddComponent<MeshRenderer>();}
        var root=Node("Assembly");
        var outer=Node("Outer",root.transform);var g=outer.AddComponent<LODGroup>();
        var a=Render("Repeated",outer.transform);var unassigned=Render("Repeated",outer.transform);
        var nested=Node("Nested",outer.transform);var n=nested.AddComponent<LODGroup>();
        var shared=Render("Shared",nested.transform);var own=Render("Nested only",nested.transform);
        own.enabled=false;
        var valid=Node("Reference",root.transform);var v=valid.AddComponent<LODGroup>();
        var near=Render("Near",valid.transform);var far=Render("Far",valid.transform);
        var external=Render("External",null);
        g.SetLODs(new[]{new LOD(.6f,new[]{a,shared,external,null,a}),new LOD(.25f,new[]{a}),new LOD(.1f,Array.Empty<Renderer>())});g.size=4;
        n.SetLODs(new[]{new LOD(.6f,new[]{shared,own}),new LOD(.2f,new[]{own})});n.size=2;
        v.SetLODs(new[]{new LOD(.6f,new[]{near}),new LOD(.15f,new[]{far})});v.size=2;
        Check(EditorSceneManager.SaveScene(scene,ScenePath),"save scene");
        Debug.Log("HPR_LOD_NATIVE_BUILD_PASS");
    }
    public static void Run()
    {
        Scope();var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        var root=scene.GetRootGameObjects().Single(x=>x.name=="Assembly");
        var outer=root.transform.GetChild(0).GetComponent<LODGroup>();
        var native=outer.GetLODs();
        Record("actual-slot-counts.txt",string.Join(",",native.Select(x=>x.renderers.Length)));
        var r=HprLodGroupReview.Scan(root);
        Record("native-report.json",JsonUtility.ToJson(r,true));
        Check(!r.incomplete,"native review "+r.reason);
        Check(r.groups==3&&r.renderers==6&&r.levels==7,"hierarchy counts");
        Check(r.slots==11&&r.assignedInside==5,"actual slot/assigned counts");
        Check(r.sharedAcrossGroups==1&&r.reusedAcrossLevels==2&&r.duplicateSlots==1&&r.missingSlots==1,"actual exact membership");
        Check(r.outsideRootSlots==1&&r.outsideGroupSlots==1&&r.unassignedNearest==1,"actual scope and orphan");
        Check(r.findings.Count(x=>x.code=="SHARED_ACROSS_GROUPS")==2,"both group identities");
        var orphan=r.findings.Single(x=>x.code=="NOT_ASSIGNED_IN_INSPECTED_GROUPS");
        Check(orphan.rendererId=="0/0/1:r0"&&orphan.rendererLabel.Contains("Repeated"),"exact repeated-name unassigned renderer");
        Check(r.findings.Count(x=>x.code=="EMPTY_LEVEL")==1,"intentional empty observation");
        Check(!r.findings.Any(x=>x.groupLabel.Contains("Reference")),"valid reference not flagged");
        Check(HprLodGroupReview.Scan(root,()=>true).incomplete,"cancellation");
        HprLodGroupReview.ExportNew(r,root,Path.Combine(Output,"fresh.json"));
        bool refused=false;try{HprLodGroupReview.ExportNew(r,root,Path.Combine(Output,"fresh.json"));}catch(IOException){refused=true;}Check(refused,"overwrite refused");
        refused=false;try{HprLodGroupReview.ExportNew(r,root,Path.Combine(Project,"refused.json"));}catch(IOException){refused=true;}Check(refused&&!File.Exists(Path.Combine(Project,"refused.json")),"in-project refused");
        // Current in-memory edit without saving must invalidate the old snapshot.
        outer.enabled=false;
        refused=false;try{HprLodGroupReview.ExportNew(r,root,Path.Combine(Output,"stale.json"));}catch(InvalidOperationException){refused=true;}
        Check(refused&&!File.Exists(Path.Combine(Output,"stale.json")),"stale export refused");
        outer.enabled=true;
        var fresh=HprLodGroupReview.Scan(root);Check(!fresh.incomplete,"review restored");
        Check(JsonUtility.ToJson(fresh,true)==JsonUtility.ToJson(r,true),"restored observation equal");
        Record("result.txt","HPR_LOD_NATIVE_PASS "+Application.unityVersion);
        Debug.Log("HPR_LOD_NATIVE_PASS");
    }
}
#endif
