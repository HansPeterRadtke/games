#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HPR.MaterialAssignmentCompare;

// Independent native witness: three different, identically named saved
// scene roots with identical mesh/material assignments and paths.
public static class HprMaterialRootIdentityQa
{
    const string Dir="Assets/HprRootIdentityFixture";
    static string Output=>Environment.GetEnvironmentVariable("HPR_ROOT_QA_OUT")??"";
    static void Check(bool v,string m){if(!v)throw new InvalidOperationException("ROOT_IDENTITY_QA: "+m);}
    static void Scope(){Check(Application.isBatchMode&&Directory.Exists(Output)&&
        Directory.GetParent(Application.dataPath).FullName==Output+"/project","exact disposable project required");}
    static void Write(string name,string content)
    {using(var f=new FileStream(Path.Combine(Output,name),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine(content);}
    public static void Build()
    {
        Scope();Check(!AssetDatabase.IsValidFolder(Dir),"fresh fixture only");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        AssetDatabase.CreateFolder("Assets","HprRootIdentityFixture");
        var m=new Mesh{name="Fixture triangle"};m.vertices=new[]{Vector3.zero,Vector3.right,Vector3.up};m.triangles=new[]{0,1,2};
        AssetDatabase.CreateAsset(m,Dir+"/Triangle.asset");
        var shader=Shader.Find("Standard");Check(shader!=null,"fixture shader");
        var material=new Material(shader);AssetDatabase.CreateAsset(material,Dir+"/Fixture.mat");
        for(int i=0;i<3;i++)
        {
            var root=new GameObject("IdenticalRoot");
            root.AddComponent<MeshFilter>().sharedMesh=m;root.AddComponent<MeshRenderer>().sharedMaterials=new[]{material};
        }
        // Also create a persistent prefab with three identically named
        // *subobjects*: all have one path but separate local identities.
        var parent=new GameObject("PersistentContainer");
        for(int i=0;i<3;i++)
        {
            var child=new GameObject("IdenticalPart");
            child.transform.SetParent(parent.transform,false);
            child.AddComponent<MeshFilter>().sharedMesh=m;
            child.AddComponent<MeshRenderer>().sharedMaterials=new[]{material};
        }
        Check(PrefabUtility.SaveAsPrefabAsset(parent,Dir+"/Persistent.prefab")!=null,"save persistent identity fixture");
        UnityEngine.Object.DestroyImmediate(parent);
        AssetDatabase.SaveAssets();
        Check(EditorSceneManager.SaveScene(scene,Dir+"/Identity.unity"),"save fixture scene");
        Debug.Log("HPR_ROOT_FIXTURE_PASS");
    }
    static GameObject[] Load()
    {
        Scope();
        var scene=EditorSceneManager.OpenScene(Dir+"/Identity.unity");
        var roots=scene.GetRootGameObjects().OrderBy(x=>x.transform.GetSiblingIndex()).ToArray();
        Check(roots.Length==3&&roots.All(x=>x.name=="IdenticalRoot"),"three same-name saved roots");
        Check(roots.Select(x=>GlobalObjectId.GetGlobalObjectIdSlow(x).ToString()).Distinct().Count()==3,"independently distinct native IDs");
        return roots;
    }
    public static void Original()
    {
        var roots=Load();
        var a=HprMaterialCompare.Compare(roots[0],roots[1]);var b=HprMaterialCompare.Compare(roots[0],roots[2]);
        Check(!a.incomplete&&!b.incomplete&&a.unchanged==1&&b.unchanged==1,"same complete observations");
        Check(JsonUtility.ToJson(a,true)==JsonUtility.ToJson(b,true),"old report actually indistinguishable");
        HprMaterialCompare.ExportNew(a,roots[0],roots[2],Path.Combine(Output,"original-wrong-root.json"));
        Check(File.Exists(Path.Combine(Output,"original-wrong-root.json")),"old wrong-root export reproduced");
        Write("root-result.txt","ORIGINAL_WRONG_ROOT_REPRODUCED "+Application.unityVersion);
        Debug.Log("HPR_ROOT_ORIGINAL_REPRODUCED");
    }
    public static void Corrected()
    {
        var roots=Load();
        var a=HprMaterialCompare.Compare(roots[0],roots[1]);var b=HprMaterialCompare.Compare(roots[0],roots[2]);
        Check(!a.incomplete&&!b.incomplete&&a.unchanged==1&&b.unchanged==1,"same complete assignments");
        string aj=JsonUtility.ToJson(a,true),bj=JsonUtility.ToJson(b,true);
        string[] ids=roots.Select(x=>GlobalObjectId.GetGlobalObjectIdSlow(x).ToString()).ToArray();
        Check(aj!=bj&&aj.Contains(ids[0])&&aj.Contains(ids[1])&&!aj.Contains(ids[2])&&
            bj.Contains(ids[0])&&bj.Contains(ids[2])&&!bj.Contains(ids[1]),"actual saved root IDs bind reports");
        Write("original-pair.json",aj);Write("alternate-pair.json",bj);
        HprMaterialCompare.ExportNew(a,roots[0],roots[1],Path.Combine(Output,"correct-pair.json"));
        bool refused=false;
        try{HprMaterialCompare.ExportNew(a,roots[0],roots[2],Path.Combine(Output,"wrong-root-refused.json"));}
        catch(InvalidOperationException){refused=true;}
        Check(refused&&!File.Exists(Path.Combine(Output,"wrong-root-refused.json")),"wrong same-name root refused");
        var parent=AssetDatabase.LoadAssetAtPath<GameObject>(Dir+"/Persistent.prefab");
        Check(parent!=null&&parent.transform.childCount==3,"persistent prefab loaded");
        var parts=Enumerable.Range(0,3).Select(i=>parent.transform.GetChild(i).gameObject).ToArray();
        Check(parts.All(x=>x.name=="IdenticalPart"&&AssetDatabase.GetAssetPath(x)==Dir+"/Persistent.prefab"),"same named subobjects share one source path");
        string[] partIds=parts.Select(x=>GlobalObjectId.GetGlobalObjectIdSlow(x).ToString()).ToArray();
        Check(partIds.Distinct().Count()==3,"persistent part native identities distinct");
        var partReport=HprMaterialCompare.Compare(parts[0],parts[1]);
        var otherPartReport=HprMaterialCompare.Compare(parts[0],parts[2]);
        var partJson=JsonUtility.ToJson(partReport,true);
        Check(!partReport.incomplete&&partReport.unchanged==1&&partJson.Contains(partIds[0])&&partJson.Contains(partIds[1])&&
            !partJson.Contains(partIds[2])&&partJson!=JsonUtility.ToJson(otherPartReport,true),"persistent subobject attribution");
        HprMaterialCompare.ExportNew(partReport,parts[0],parts[1],Path.Combine(Output,"correct-prefab-pair.json"));
        refused=false;
        try{HprMaterialCompare.ExportNew(partReport,parts[0],parts[2],Path.Combine(Output,"wrong-prefab-part-refused.json"));}
        catch(InvalidOperationException){refused=true;}
        Check(refused&&!File.Exists(Path.Combine(Output,"wrong-prefab-part-refused.json")),"wrong persistent subobject refused");
        var oldSchema=JsonUtility.FromJson<Comparison>(aj.Replace("\"schemaVersion\": 2","\"schemaVersion\": 1"));
        refused=false;
        try{HprMaterialCompare.ExportNew(oldSchema,roots[0],roots[1],Path.Combine(Output,"old-schema-refused.json"));}
        catch(ArgumentException){refused=true;}
        Check(refused&&!File.Exists(Path.Combine(Output,"old-schema-refused.json")),"old schema refused");
        EditorSceneManager.MarkSceneDirty(roots[0].scene);
        var dirty=HprMaterialCompare.Compare(roots[0],roots[1]);
        Check(!dirty.incomplete,"dirty scene preview retained");
        refused=false;
        try{HprMaterialCompare.ExportNew(dirty,roots[0],roots[1],Path.Combine(Output,"dirty-refused.json"));}
        catch(ArgumentException){refused=true;}
        Check(refused&&!File.Exists(Path.Combine(Output,"dirty-refused.json")),"dirty preview not exportable");
        refused=false;
        try{HprMaterialCompare.ExportNew(a,roots[0],roots[1],Path.Combine(Output,"stale-dirty-refused.json"));}
        catch(InvalidOperationException){refused=true;}
        Check(refused&&!File.Exists(Path.Combine(Output,"stale-dirty-refused.json")),"previous clean report refuses now-dirty scene");
        // Do not save the deliberately dirty test scene.
        Write("root-result.txt","CORRECTED_ROOT_IDENTITY_PASS "+Application.unityVersion);
        Debug.Log("HPR_ROOT_CORRECTED_PASS");
    }
}
#endif
