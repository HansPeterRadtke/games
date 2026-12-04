#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using HPR.SkinPoseBounds;
public static class HprImportedPoseUrpQa
{
 const string ScenePath="Assets/HprPrivatePoseBounds.unity",Fbx="Assets/HprPrivateBoundsGarment.fbx";
 static string Out=>Environment.GetEnvironmentVariable("HPR_POSE_QA_OUT");
 static SkinnedMeshRenderer r;
 static PoseBoundsWindow window;
 static int stage;static double phase,deadline;
 static string[] immutable;
 static int expectedCount;
 static Bounds expected;
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static void Check(bool v,string why){if(!v)throw new InvalidOperationException(why);}
 static void Active()=>Check(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset,"actual URP");
 static void Scope(){Check(Application.dataPath=="/data/tmp/hpr-private-native-candidate-pose-b008b59b-6000-v2/buyer/Assets"&&Directory.Exists(Out)&&Out.EndsWith("/wave218-CALTASK_b008b59b296d13e49213/pose-native-urp"),"private scope");}
 static void Mark(string v){File.AppendAllText(Path.Combine(Out,"pose-cases.txt"),v+"\n");Debug.Log("HPR_POSE_URP "+v);}
 static void Write(string name,string v){using(var f=new FileStream(Path.Combine(Out,name),FileMode.CreateNew))using(var w=new StreamWriter(f))w.WriteLine(v);}
 static string[] Hashes()
 {
  string[] paths={ScenePath,ScenePath+".meta","Assets/HprPrivatePoseQuad.asset","Assets/HprPrivatePoseQuad.asset.meta",Fbx,Fbx+".meta","Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset","Assets/HprPrivateUrpPoseQA/Pipeline.asset","Assets/HprPrivateUrpPoseQA/Renderer.asset"};
  return paths.Select(p=>{using(var f=File.OpenRead(p))using(var h=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant()+"  "+p;}).ToArray();
 }
 static void SameFiles(string why){Check(immutable.SequenceEqual(Hashes()),why);}
 static Vector3[] Oracle()
 {
  // Independent linear-blend skinning oracle using native imported source
  // vertex positions, all weights and bone matrices; does not call BakeMesh.
  // Auto/Unlimited and no active blend shapes are required for this fixture.
  var m=r.sharedMesh;Check(m!=null&&!m.isReadable&&r.quality==SkinQuality.Auto&&QualitySettings.skinWeights==SkinWeights.Unlimited&&m.blendShapeCount==0,"oracle scope");
  using(var a=MeshUtility.AcquireReadOnlyMeshData(m))
  using(var source=new NativeArray<Vector3>(m.vertexCount,Allocator.Temp))
  {
   a[0].GetVertices(source);var counts=m.GetBonesPerVertex();var weights=m.GetAllBoneWeights();var poses=m.bindposes;var bones=r.bones;
   Check(counts.Length==source.Length&&bones.Length==poses.Length,"actual source streams");
   var result=new Vector3[source.Length];int cursor=0;
   for(int i=0;i<source.Length;i++){
    Vector3 p=Vector3.zero;float total=0;
    for(int k=0;k<counts[i];k++){
     var w=weights[cursor++];Check(w.boneIndex>=0&&w.boneIndex<bones.Length&&bones[w.boneIndex]!=null,"valid actual weighted transform");
     p+=(bones[w.boneIndex].localToWorldMatrix*poses[w.boneIndex]).MultiplyPoint3x4(source[i])*w.weight;total+=w.weight;
    }
    Check(Mathf.Abs(total-1)<.001f,"normalized actual import weights");result[i]=p;
   }
   Check(cursor==weights.Length,"full weight stream consumed");return result;
  }
 }
 static Bounds Of(Vector3[] vertices)
 {var b=new Bounds(vertices[0],Vector3.zero);foreach(var p in vertices)b.Encapsulate(p);return b;}
 static int Outside(Vector3[] vertices,Bounds bounds)
 {bounds.Expand(.002f);return vertices.Count(v=>!bounds.Contains(v));}
 static void Exact(PoseObservation c,Vector3[] world,Bounds bound)
 {
  var exp=Of(world);Check(c.complete,"native unavailable "+c.reason);
  Check(c.vertices==world.Length&&c.outside==Outside(world,bound),"native outside count agrees with independent oracle "+c.outside+"/"+Outside(world,bound));
  Check(Vector3.Distance(c.sampledWorldBounds.min,exp.min)<.0005f&&Vector3.Distance(c.sampledWorldBounds.max,exp.max)<.0005f,"native full imported oracle bounds "+c.sampledWorldBounds+" / "+exp);
 }
 static void Find(){var g=GameObject.Find("QA imported garment");Check(g!=null,"saved original model");r=g.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();Check(PrefabUtility.IsPartOfPrefabInstance(r)&&!r.sharedMesh.isReadable,"actual native imported prefab");}
 static PoseObservation Captured()=>(PoseObservation)typeof(PoseBoundsWindow).GetField("result",Flags).GetValue(window);
 public static void Start()
 {
  try{
   Scope();Active();Check(!Application.isBatchMode,"actual graphical editor");
   EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);Find();
   Check(r.quality==SkinQuality.Auto&&QualitySettings.skinWeights==SkinWeights.Unlimited,"actual imported default all weights");
   var initial=Oracle();var b=Of(initial);b.Expand(.05f);r.bounds=b;var first=PoseBoundsProbe.Read(r,.001f);Exact(first,initial,b);Check(first.outside==0,"original pose fits");
   // Move an actual weighted child, not the renderer or whole character.
   var child=r.bones.First(x=>x!=null&&x!=r.rootBone&&x.name=="ShoulderL");
   child.localPosition+=new Vector3(2,0,0);
   var world=Oracle();var second=PoseBoundsProbe.Read(r,.001f);Exact(second,world,b);
   expectedCount=Outside(world,b);expected=Of(world);Check(expectedCount>0&&expectedCount<world.Length,"partial real imported pose outliers");
   Mark("actual original non-readable imported pose: baseline fits, moved weighted child has "+expectedCount+" of "+world.Length+" vertices outside unchanged native world bounds; independent linear blend oracle");
   window=PoseBoundsWindow.Open();window.position=new Rect(40,40,1040,850);window.Focus();
   stage=0;phase=EditorApplication.timeSinceStartup;deadline=phase+150;EditorApplication.update+=Tick;
  }catch(Exception e){Fail(e);}
 }
 static void Tick()
 {
  try{
   Active();Check(window!=null&&EditorApplication.timeSinceStartup<deadline,"native timeout");
   if(stage==0&&EditorApplication.timeSinceStartup-phase>8&&!EditorApplication.isUpdating&&!EditorApplication.isCompiling){
    typeof(PoseBoundsWindow).GetField("target",Flags).SetValue(window,r);Check(Captured()==null,"fresh graphical window");window.Repaint();phase=EditorApplication.timeSinceStartup;stage=1;
   }else if(stage==1&&EditorApplication.timeSinceStartup-phase>2&&!EditorApplication.isUpdating){
    immutable=Hashes();Write("click-before.sha256",string.Join("\n",immutable));Write("READY.txt",Application.unityVersion);stage=2;
   }else if(stage==2&&Captured()!=null){
    var c=Captured();Exact(c,Oracle(),r.bounds);Check(c.outside==expectedCount&&Vector3.Distance(c.sampledWorldBounds.min,expected.min)<.0005f,"actual click unchanged pose");
    SameFiles("capture changed actual saved source");
    Mark("actual imported-pose graphical warning with "+c.outside+" of "+c.vertices+" outside vertices");
    window.Repaint();Write("INSPECT_PASS.txt","Actual imported pose warning");stage=3;
   }else if(stage==3&&File.Exists(Path.Combine(Out,"FINISH.go"))){
    SameFiles("saved scope changed");Write("click-after.sha256",string.Join("\n",Hashes()));
    EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);Find();SameFiles("original saved scene changed");
    Mark("actual pipeline "+GraphicsSettings.currentRenderPipeline.GetType().FullName);Mark("HPR_POSE_URP_IMPORTED_GUI_PASS");
    EditorApplication.update-=Tick;EditorApplication.Exit(0);
   }
  }catch(Exception e){Fail(e);}
 }
 static void Fail(Exception e){EditorApplication.update-=Tick;Debug.LogError("HPR_POSE_URP_FAIL "+e);if(Directory.Exists(Out))File.WriteAllText(Path.Combine(Out,"FAIL.txt"),e.ToString());EditorApplication.Exit(9);}
}
#endif
