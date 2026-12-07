#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HPR.MaterialAssignmentCompare;
public static class HprMaterialCompareNativeQa
{
    const string Dir="Assets/HprPrivateMaterialFixture";
    static string Output=>Environment.GetEnvironmentVariable("HPR_MATERIAL_COMPARE_QA_OUT")??"";
    static string Project=>Directory.GetParent(Application.dataPath).FullName;
    static void Check(bool v,string reason){if(!v)throw new InvalidOperationException("HPR_MATERIAL_NATIVE "+reason);}
    static void Scope(){Check(Application.isBatchMode&&Directory.Exists(Output)&&Project==Output+"/project","exact private fixture required");}
    static void Write(string file,string body)
    {using(var f=new FileStream(Path.Combine(Output,file),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine(body);}
    public static void Build()
    {
        Scope();Check(!AssetDatabase.IsValidFolder(Dir),"fresh fixture only");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        AssetDatabase.CreateFolder("Assets","HprPrivateMaterialFixture");
        var shader=Shader.Find("Standard");Check(shader!=null,"native built-in fixture shader");
        Material Mat(string path)
        {
            AssetDatabase.CreateFolder(Dir,path);var m=new Material(shader){name="Same named material"};AssetDatabase.CreateAsset(m,Dir+"/"+path+"/Same named material.mat");return m;
        }
        Mesh Geometry(string path,bool altered)
        {
            var m=new Mesh{name="Same named mesh"};
            m.vertices=new[]{Vector3.zero,Vector3.right,Vector3.up,Vector3.one};
            m.subMeshCount=2;
            m.SetTriangles(new[]{0,1,2},0);
            m.SetTriangles(altered?new[]{0,2,3,0,1,3}:new[]{0,2,3},1);
            AssetDatabase.CreateFolder(Dir,path);AssetDatabase.CreateAsset(m,Dir+"/"+path+"/Same named mesh.asset");return m;
        }
        var a=Mat("A");var b=Mat("B");var orig=Geometry("Original",false);var replacement=Geometry("Replacement",true);
        GameObject Part(GameObject root,string name,Mesh mesh,Material[] mats,bool skin=false)
        {
            var o=new GameObject(name);o.transform.SetParent(root.transform,false);
            if(skin){var r=o.AddComponent<SkinnedMeshRenderer>();r.sharedMesh=mesh;r.sharedMaterials=mats;}
            else{o.AddComponent<MeshFilter>().sharedMesh=mesh;o.AddComponent<MeshRenderer>().sharedMaterials=mats;}
            return o;
        }
        var before=new GameObject("Before");
        Part(before,"Keep",orig,new[]{a,b});
        Part(before,"Finish",orig,new[]{a,a});
        Part(before,"Replace",orig,new[]{a,b});
        Part(before,"Short",orig,new[]{a,b});
        Part(before,"Layer",orig,new[]{a,b});
        Part(before,"Skin",orig,new[]{a,b},true);
        Part(before,"OldPart",orig,new[]{a,b});
        var after=new GameObject("After");
        // Deliberately reorder unique names: positional matching would be wrong.
        Part(after,"NewPart",orig,new[]{a,b});
        Part(after,"Skin",orig,new[]{b,b},true);
        Part(after,"Layer",orig,new[]{a,b,b});
        Part(after,"Short",orig,new Material[]{null});
        Part(after,"Replace",replacement,new[]{a,b});
        Part(after,"Finish",orig,new[]{a,b});
        Part(after,"Keep",orig,new[]{a,b});
        var dup=new GameObject("Ambiguous");Part(dup,"Same",orig,new[]{a,b});Part(dup,"Same",orig,new[]{a,b});
        foreach(var root in new[]{before,after,dup})
        {Check(PrefabUtility.SaveAsPrefabAsset(root,Dir+"/"+root.name+".prefab")!=null,"save native prefab");UnityEngine.Object.DestroyImmediate(root);}
        AssetDatabase.SaveAssets();Debug.Log("HPR_MATERIAL_FIXTURE_BUILD_PASS");
    }
    public static void Run()
    {
        Scope();
        var before=AssetDatabase.LoadAssetAtPath<GameObject>(Dir+"/Before.prefab");
        var after=AssetDatabase.LoadAssetAtPath<GameObject>(Dir+"/After.prefab");
        var dup=AssetDatabase.LoadAssetAtPath<GameObject>(Dir+"/Ambiguous.prefab");
        Check(before!=null&&after!=null&&dup!=null,"native prefab loads");
        var r=HprMaterialCompare.Compare(before,after);
        Write("native-report.json",JsonUtility.ToJson(r,true));
        Check(!r.incomplete,r.reason);
        Check(r.matched==6&&r.unchanged==1&&r.changed==5&&r.added==1&&r.removed==1,"actual structural pairs");
        Check(r.materialChanges==5&&r.meshChanges==1,"exact material/mesh changes");
        Check(r.changes.Count(x=>x.code=="SUBMESH_METADATA_CHANGED")==1,"native submesh count metadata");
        Check(r.changes.Any(x=>x.code=="MATERIAL_SLOT_DIFFERS_OR_UNRESOLVED"&&x.renderer.Contains("/Finish ")&&x.before.StartsWith("Same named material")&&x.after.StartsWith("Same named material")&&x.before!=x.after),"same name different persistent material identity");
        Check(r.changes.Any(x=>x.code=="MESH_REFERENCE_DIFFERS_OR_UNRESOLVED"&&x.renderer.Contains("/Replace ")&&x.before.StartsWith("Same named mesh")&&x.after.StartsWith("Same named mesh")&&x.before!=x.after),"same name different mesh identity");
        Check(r.changes.Any(x=>x.code=="MATERIAL_SLOT_DIFFERS_OR_UNRESOLVED"&&x.renderer.Contains("/Skin ")),"skinned reference check");
        Check(r.candidateObservations.Count==3&&r.candidateObservations.Count(x=>x.code=="EXTRA_MATERIAL_SLOTS")==1&&r.candidateObservations.Count(x=>x.code=="FEWER_MATERIAL_SLOTS")==1&&r.candidateObservations.Count(x=>x.code=="MATERIAL_REFERENCE_NOT_RESOLVED")==1,"candidate slot findings");
        Check(HprMaterialCompare.Compare(before,dup).incomplete,"ambiguous duplicate name");
        Check(HprMaterialCompare.Compare(before,before).incomplete,"same root refused");
        Check(HprMaterialCompare.Compare(before,after,()=>true).incomplete,"cancellation");
        var temp=new GameObject("Transient");var transientMesh=new Mesh();
        try{
            temp.AddComponent<MeshFilter>().sharedMesh=transientMesh;temp.AddComponent<MeshRenderer>();
            Check(HprMaterialCompare.Compare(before,temp).incomplete,"nonpersistent mesh refused");
        }finally{UnityEngine.Object.DestroyImmediate(temp);UnityEngine.Object.DestroyImmediate(transientMesh);}
        HprMaterialCompare.ExportNew(r,before,after,Path.Combine(Output,"fresh.json"));
        bool refused=false;try{HprMaterialCompare.ExportNew(r,before,after,Path.Combine(Output,"fresh.json"));}catch(IOException){refused=true;}Check(refused,"overwrite refused");
        refused=false;try{HprMaterialCompare.ExportNew(r,before,after,Path.Combine(Project,"refused.json"));}catch(IOException){refused=true;}Check(refused&&!File.Exists(Path.Combine(Project,"refused.json")),"in-project refused");
        var target=after.transform.Find("Finish").GetComponent<MeshRenderer>();
        var mats=target.sharedMaterials;var saved=mats[1];mats[1]=mats[0];target.sharedMaterials=mats;
        try{
            refused=false;try{HprMaterialCompare.ExportNew(r,before,after,Path.Combine(Output,"stale-refused.json"));}catch(InvalidOperationException){refused=true;}
            Check(refused&&!File.Exists(Path.Combine(Output,"stale-refused.json")),"stale export refused");
        }finally{mats[1]=saved;target.sharedMaterials=mats;}
        Check(JsonUtility.ToJson(HprMaterialCompare.Compare(before,after),true)==JsonUtility.ToJson(r,true),"restored observation equal");
        Write("result.txt","HPR_MATERIAL_NATIVE_PASS "+Application.unityVersion);
        Debug.Log("HPR_MATERIAL_NATIVE_PASS "+Application.unityVersion);
    }
}
#endif
