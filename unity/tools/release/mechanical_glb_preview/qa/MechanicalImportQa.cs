using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEditor.PackageManager;
public static class MechanicalImportQa {
 const string Model="Assets/Liftpod.glb", ScenePath="Assets/PrivateReview.unity";
 static string Out=>Environment.GetEnvironmentVariable("HPR_GLB_QA_OUT");
 [Serializable] public class Node { public string name,parent,path; public Vector3 position,scale;public Quaternion rotation;}
 [Serializable] public class Binding {public string path,property;public int keyCount;public float first,last;}
 [Serializable] public class Pose {public float time;public Node[] nodes;}
 [Serializable] public class Clip {public string name;public float length;public bool legacy;public Binding[] bindings;public Pose[] samples,playables;}
 [Serializable] public class Report {public string unity,importer,packageVersion,pipeline;public int renderers,meshFilters,vertices,triangles,materials,missingMaterials,unsupportedShaders;public Vector3 boundsCenter,boundsSize;public Node[] rest;public Clip[] clips;}
 [Serializable] public class Request {public ClipRequest[] clips;}
 [Serializable] public class ClipRequest {public string name;public float[] times;}
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Guard(){Check(Application.isBatchMode&&Directory.Exists(Out)&&Application.dataPath==Out+"/project/Assets","isolated native project only");}
 static Node[] Nodes(GameObject go)=>go.GetComponentsInChildren<Transform>(true).Select(t=>new Node{name=t.name,parent=t.parent==null?"":t.parent.name,path=AnimationUtility.CalculateTransformPath(t,go.transform),position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray();
 static GameObject Clone(GameObject prefab){var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab);Check(go!=null,"native prefab instance");return go;}
 static void Write(string name,object o){File.WriteAllText(Path.Combine(Out,name),JsonUtility.ToJson(o,true));}
 static Report Read(GameObject prefab,AnimationClip[] clips){
  var req=JsonUtility.FromJson<Request>(File.ReadAllText(Path.Combine(Out,"sample-times.json")));
  var pkg=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.cloud.gltfast/package.json");
  Check(pkg!=null&&pkg.version=="6.21.0","exact installed glTFast 6.21.0");
  var go=Clone(prefab);
  var rs=go.GetComponentsInChildren<Renderer>(true);var fs=go.GetComponentsInChildren<MeshFilter>(true);
  Check(rs.Length>0&&fs.Length>0,"native meshes");
  Bounds bounds=rs[0].bounds;foreach(var x in rs)bounds.Encapsulate(x.bounds);
  var mats=rs.SelectMany(x=>x.sharedMaterials).ToArray();
  var report=new Report{unity=Application.unityVersion,importer=AssetImporter.GetAtPath(Model).GetType().FullName,packageVersion=pkg.version,pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline==null?"Built-in":UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.GetType().FullName,
   renderers=rs.Length,meshFilters=fs.Length,vertices=fs.Where(f=>f.sharedMesh!=null).Sum(f=>f.sharedMesh.vertexCount),triangles=fs.Where(f=>f.sharedMesh!=null).Sum(f=>f.sharedMesh.triangles.Length/3),
   materials=mats.Where(m=>m!=null).Distinct().Count(),missingMaterials=mats.Count(m=>m==null),unsupportedShaders=mats.Where(m=>m!=null).Distinct().Count(m=>m.shader==null||!m.shader.isSupported||m.shader.name=="Hidden/InternalErrorShader"),
   boundsCenter=bounds.center,boundsSize=bounds.size,rest=Nodes(go)};
  UnityEngine.Object.DestroyImmediate(go);
  var result=new List<Clip>();
  foreach(var wanted in req.clips){
   var c=clips.Single(x=>x.name==wanted.name);
   var row=new Clip{name=c.name,length=c.length,legacy=c.legacy,bindings=AnimationUtility.GetCurveBindings(c).Select(b=>{var cv=AnimationUtility.GetEditorCurve(c,b);return new Binding{path=b.path,property=b.propertyName,keyCount=cv.length,first=cv.keys[0].time,last=cv.keys[cv.length-1].time};}).ToArray()};
   var samples=new List<Pose>();var plays=new List<Pose>();
   foreach(float t in wanted.times){
    go=Clone(prefab);c.SampleAnimation(go,t);samples.Add(new Pose{time=t,nodes=Nodes(go)});UnityEngine.Object.DestroyImmediate(go);
    if(!c.legacy){
     go=Clone(prefab);var animator=go.GetComponent<Animator>()??go.AddComponent<Animator>();animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
     var graph=PlayableGraph.Create("private exact clip witness");
     try {graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);var playable=AnimationClipPlayable.Create(graph,c);playable.SetApplyFootIK(false);var output=AnimationPlayableOutput.Create(graph,"native clip",animator);output.SetSourcePlayable(playable);graph.Play();playable.SetTime(t);graph.Evaluate(0);plays.Add(new Pose{time=t,nodes=Nodes(go)});}
     finally {graph.Destroy();UnityEngine.Object.DestroyImmediate(go);}
    }
   }
   row.samples=samples.ToArray();row.playables=plays.ToArray();result.Add(row);
  }
  report.clips=result.ToArray();return report;
 }
 public static void Run(){
  Guard();var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Model);Check(prefab!=null,"actual GLB prefab");var clips=AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().ToArray();Check(clips.Length==5,"five imported clip objects: "+string.Join(",",clips.Select(x=>x.name)));
  var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);var r=Read(prefab,clips);Write("native-current.json",r);
  var go=Clone(prefab);Check(EditorSceneManager.SaveScene(scene,ScenePath),"save actual native scene referencing imported GLB");AssetDatabase.SaveAssets();File.WriteAllText(Path.Combine(Out,"native-run.txt"),"NATIVE_IMPORT_OBSERVED\n");
 }
 public static void Reopen(){
  Guard();var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);Check(scene.isLoaded&&!scene.isDirty&&scene.GetRootGameObjects().Length==1,"native scene reopened");var go=scene.GetRootGameObjects()[0];Check(PrefabUtility.GetCorrespondingObjectFromSource(go)!=null,"native prefab source retained");
  var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Model);var clips=AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().ToArray();Write("native-reopened.json",Read(prefab,clips));File.WriteAllText(Path.Combine(Out,"native-reopen.txt"),"NATIVE_REOPEN_OBSERVED\n");
 }
}
