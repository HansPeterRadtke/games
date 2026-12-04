#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HPR.SkinBindingDelta;
using Object=UnityEngine.Object;

public static class HprImportedSkinBaseline
{
    const string Custom="Assets/HprPrivateGarmentCustom.fbx", Standard="Assets/HprPrivateGarmentStandard.fbx";
    static string Out=>Environment.GetEnvironmentVariable("HPR_SKIN_QA_OUT");
    static void Check(bool v,string why){if(!v)throw new InvalidOperationException(why);}
    static void Mark(string v){File.AppendAllText(Path.Combine(Out,"baseline-cases.txt"),v+"\n");Debug.Log("HPR_IMPORTED_SKIN "+v);}
    static void Scope(){Check(Application.dataPath=="/data/tmp/hpr-private-native-candidate-skin-6374633d-baseline/buyer/Assets"&&Directory.Exists(Out)&&Out.EndsWith("/wave217-CALTASK_6374633dd9f8f5cf9d55/baseline"),"exact private fixture");}
    static void Configure(string path,bool custom)
    {
        var i=AssetImporter.GetAtPath(path) as ModelImporter;Check(i!=null,"native FBX importer");
        i.animationType=ModelImporterAnimationType.Generic;i.importAnimation=false;i.optimizeGameObjects=false;
        i.isReadable=false;i.skinWeights=custom?ModelImporterSkinWeights.Custom:ModelImporterSkinWeights.Standard;
        if(custom){i.maxBonesPerVertex=8;i.minBoneWeight=.0001f;}
        i.SaveAndReimport();
        i=AssetImporter.GetAtPath(path) as ModelImporter;
        Check(i!=null&&!i.isReadable&&i.skinWeights==(custom?ModelImporterSkinWeights.Custom:ModelImporterSkinWeights.Standard),"native importer settings");
    }
    static SkinnedMeshRenderer Renderer(string path)
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);Check(prefab!=null,"actual model asset");
        var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var renderers=go.GetComponentsInChildren<SkinnedMeshRenderer>(true);Check(renderers.Length==1,"one actual imported renderer");
        var r=renderers[0];Check(r.sharedMesh!=null&&!r.sharedMesh.isReadable&&r.bones.Length>=5,"non-readable native skinned mesh and bone refs");
        return r;
    }
    static Capture Read(SkinnedMeshRenderer r)
    {var c=SkinBindingProbe.Read(r);Check(c.complete&&c.applicable,"complete actual weight capture: "+c.reason);return c;}
    public static void Run()
    {
        try {
            Scope();Check(Application.isBatchMode,"private batch");
            Check(!File.Exists(Path.Combine(Out,"baseline-cases.txt")),"fresh result");
            Configure(Custom,true);Configure(Standard,false);
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var a=Renderer(Custom);var b=Renderer(Standard);
            var x=Read(a);var y=Read(b);
            int maxA=0,maxB=0;
            foreach(var count in a.sharedMesh.GetBonesPerVertex())maxA=Math.Max(maxA,count);
            foreach(var count in b.sharedMesh.GetBonesPerVertex())maxB=Math.Max(maxB,count);
            Check(maxA==5&&maxB<=4&&maxB>0,"stored five weights vs standard four: "+maxA+"/"+maxB);
            Check(x.used.Count==5&&y.used.Count==5,"actual five bone slots on both models");
            Mark("actual original FBX custom stored maximum "+maxA+" standard "+maxB+"; custom vertices "+x.vertices+" weights "+x.weights+"; standard vertices "+y.vertices+" weights "+y.weights);
            Mark("Read/Write disabled, native editor observation complete; importer remained unchanged");
            Check(!SkinBindingProbe.Compare(x,y).comparable,"separate native mesh objects not comparable");
            var old=a.quality;
            try {
                a.quality=SkinQuality.Bone1;var first=Read(a);
                a.quality=SkinQuality.Bone4;var second=Read(a);
                var d=SkinBindingProbe.Compare(first,second);
                Check(d.comparable&&d.rows.All(z=>z.state=="Same live reference")&&first.weights==second.weights,"v010 same stored reference result under different actual rendering quality");
                Mark("v0.1.0 limitation reproduced: actual Bone1 to Bone4 setting change omitted from comparison; stored assignments equal");
            }finally{a.quality=old;}
            Check(EditorSceneManager.SaveScene(scene,"Assets/HprPrivateBaseline.unity"),"saved native fixture");
            AssetDatabase.SaveAssets();Mark("HPR_IMPORTED_SKIN_BASELINE_PASS");
            File.WriteAllText(Path.Combine(Out,"native-result.txt"),"HPR_IMPORTED_SKIN_BASELINE_PASS\n");
        }catch(Exception e){Debug.LogError("HPR_IMPORTED_SKIN_FAIL "+e);File.WriteAllText(Path.Combine(Out,"FAIL.txt"),e.ToString());EditorApplication.Exit(9);}
    }
}
#endif
