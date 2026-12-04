#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HPR.SkinBindingDelta;
public static class HprOptimizedRigProbe
{
 static string Out=>Environment.GetEnvironmentVariable("HPR_RIG_OUT");
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Mark(string s){File.AppendAllText(Path.Combine(Out,"rig-probe.txt"),s+"\n");Debug.Log("HPR_RIG "+s);}
 const string Plain="Assets/HprOriginalPlain.fbx", Hidden="Assets/HprOriginalOptimized.fbx", Exposed="Assets/HprOriginalExposed.fbx";
 static void Scope(){Check(Application.dataPath.StartsWith("/data/tmp/hpr-private-native-candidate-rig-b2e15d69-",StringComparison.Ordinal)&&Directory.Exists(Out)&&Out.Contains("wave219-CALTASK_b2e15d6938b212d1a112"),"private scope");}
 static ModelImporter Configure(string path,bool opt,string[] extra)
 {
  var i=AssetImporter.GetAtPath(path) as ModelImporter;Check(i!=null,"native importer");
  i.animationType=ModelImporterAnimationType.Generic;i.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
  i.importAnimation=true;i.optimizeGameObjects=opt;i.extraExposedTransformPaths=extra;i.isReadable=false;
  i.skinWeights=ModelImporterSkinWeights.Custom;i.maxBonesPerVertex=8;i.SaveAndReimport();
  return (ModelImporter)AssetImporter.GetAtPath(path);
 }
 static GameObject Spawn(string p,string name)
 {
  var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(p);Check(prefab!=null,"model");
  var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab);go.name=name;return go;
 }
 static string PathOf(Transform t,Transform root)=>AnimationUtility.CalculateTransformPath(t,root);
 static string Observe(GameObject go,string kind)
 {
  var a=go.GetComponentsInChildren<Animator>(true);var r=go.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
  var c=SkinBindingProbe.Read(r);var cmp=SkinBindingProbe.Compare(c,c);
  Mark(kind+" animator count="+a.Length+" avatar="+string.Join(",",a.Select(x=>x.avatar!=null?x.avatar.isValid.ToString():"none"))+" hasTransformHierarchy="+string.Join(",",a.Select(x=>x.hasTransformHierarchy.ToString()))+" boneSlots="+r.bones.Length+" bindposes="+r.sharedMesh.bindposeCount+" root="+(r.rootBone?r.rootBone.name:"none")+" complete="+c.complete+" weighted="+c.used.Count+" missing="+c.used.Count(x=>x.State=="Missing weighted bone")+" comparable="+cmp.comparable+" reason="+c.reason);
  Mark(kind+" hierarchy="+string.Join(";",go.GetComponentsInChildren<Transform>(true).Select(x=>PathOf(x,go.transform))));
  if(a.Length==1)Mark(kind+" animator asset path="+AssetDatabase.GetAssetPath(a[0].avatar)+" source component="+(PrefabUtility.GetCorrespondingObjectFromSource(a[0])!=null)+" addedOverride="+PrefabUtility.IsAddedComponentOverride(a[0]));
  return kind;
 }
 public static void Run()
 {
  try{
   Scope();Check(Application.isBatchMode,"batch");
   Configure(Plain,false,Array.Empty<string>());
   var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
   var p=Spawn(Plain,"QA ordinary original");
   var shoulder=p.GetComponentsInChildren<Transform>(true).Single(x=>x.name=="ShoulderL");
   var path=PathOf(shoulder,p.transform);Mark("original shoulder path="+path);
   Configure(Hidden,true,Array.Empty<string>());
   Configure(Exposed,true,new[]{path});
   var h=Spawn(Hidden,"QA optimized original");
   var e=Spawn(Exposed,"QA exposed shoulder");
   Observe(p,"ordinary");Observe(h,"optimized");Observe(e,"exposed");
   Mark("source extra paths="+string.Join(";",((ModelImporter)AssetImporter.GetAtPath(Exposed)).extraExposedTransformPaths));
   Check(EditorSceneManager.SaveScene(scene,"Assets/HprPrivateRigProbe.unity"),"save fixture");
   AssetDatabase.SaveAssets();Mark("HPR_RIG_PROBE_PASS");
   File.WriteAllText(Path.Combine(Out,"native-result.txt"),"HPR_RIG_PROBE_PASS\n");
  }catch(Exception e){File.WriteAllText(Path.Combine(Out,"FAIL.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(9);}
 }
}
#endif
