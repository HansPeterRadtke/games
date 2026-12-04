#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HPR.SkinPoseBounds;
using Object=UnityEngine.Object;
public static class HprPoseBoundsNativeQa
{
 const string Root="Assets/HPRSkinPoseBounds", ScenePath="Assets/HprPrivatePoseBounds.unity", Fbx="Assets/HprPrivateBoundsGarment.fbx";
 static string Out=>Environment.GetEnvironmentVariable("HPR_POSE_QA_OUT");
 static void Check(bool v,string why){if(!v)throw new InvalidOperationException(why);}
 static void Scope(){Check(Application.dataPath.StartsWith("/data/tmp/hpr-private-native-candidate-pose-b008b59b-",StringComparison.Ordinal)&&Directory.Exists(Out)&&Out.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/wave218-CALTASK_b008b59b296d13e49213/",StringComparison.Ordinal),"private fixture only");}
 static void Mark(string v){File.AppendAllText(Path.Combine(Out,"pose-cases.txt"),v+"\n");Debug.Log("HPR_POSE_QA "+v);}
 static void Write(string name,string v){using(var f=new FileStream(Path.Combine(Out,name),FileMode.CreateNew))using(var w=new StreamWriter(f))w.WriteLine(v);}
 static SkinnedMeshRenderer r;
 static Transform root,moving,parent;
 static Mesh mesh;
 static readonly Vector3[] Original={new Vector3(-.2f,0,-.1f),new Vector3(.3f,0,-.1f),new Vector3(-.2f,.4f,.1f),new Vector3(.3f,.4f,.1f)};
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static PoseBoundsWindow window;
 static int stage;static double phase,deadline;
 static string[] immutable;
 public static void Export()
 {
  Scope();string p=Path.Combine(Out,"HPR_Skin_Pose_Bounds_PRIVATE.unitypackage");
  Check(!File.Exists(p),"create-only export");AssetDatabase.ExportPackage(Root,p,ExportPackageOptions.Recurse);Check(new FileInfo(p).Length>1000,"native package");Debug.Log("HPR_POSE_AUTHOR_PASS");
 }
 static Transform Child(string name,Transform p)
 {var t=new GameObject(name).transform;t.SetParent(p,false);return t;}
 static Bounds Expected()
 {
  // Independent closed-form oracle: all vertices are fully weighted to
  // one moving child. No call to BakeMesh or candidate transform algorithm.
  var map=moving.localToWorldMatrix*mesh.bindposes[1];
  Vector3 lo=map.MultiplyPoint3x4(Original[0]),hi=lo;
  foreach(var v in Original){var p=map.MultiplyPoint3x4(v);lo=Vector3.Min(lo,p);hi=Vector3.Max(hi,p);}
  var b=new Bounds();b.SetMinMax(lo,hi);return b;
 }
 static void Exact(PoseObservation c,Bounds b,string why)
 {
  Check(c.complete,"native observation unavailable: "+why+" "+c.reason);
  Check(Vector3.Distance(c.sampledWorldBounds.min,b.min)<.0003f&&Vector3.Distance(c.sampledWorldBounds.max,b.max)<.0003f,
   why+" coordinates actual "+c.sampledWorldBounds+" expected "+b);
 }
 static void Make()
 {
  parent=Child("QA pose parent",null);parent.position=new Vector3(3,2,-4);parent.rotation=Quaternion.Euler(12,32,8);
  var go=Child("QA pose renderer",parent);r=go.gameObject.AddComponent<SkinnedMeshRenderer>();
  root=Child("QA rig root",go);moving=Child("QA moving child",root);moving.localPosition=Vector3.up*.2f;
  mesh=new Mesh{name="Private pose quad"};mesh.vertices=Original;mesh.triangles=new[]{0,2,1,1,2,3};
  mesh.bindposes=new[]{root.worldToLocalMatrix*go.localToWorldMatrix,moving.worldToLocalMatrix*go.localToWorldMatrix};
  mesh.boneWeights=Original.Select(_=>new BoneWeight{boneIndex0=1,weight0=1}).ToArray();mesh.RecalculateBounds();
  AssetDatabase.CreateAsset(mesh,"Assets/HprPrivatePoseQuad.asset");
  r.sharedMesh=mesh;r.bones=new[]{root,moving};r.rootBone=root;r.updateWhenOffscreen=false;
 }
 static string[] Hashes()
 {
  string[] files={ScenePath,ScenePath+".meta","Assets/HprPrivatePoseQuad.asset","Assets/HprPrivatePoseQuad.asset.meta",Fbx,Fbx+".meta","Packages/manifest.json","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset"};
  return files.Where(File.Exists).Select(p=>{using(var f=File.OpenRead(p))using(var h=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant()+"  "+p;}).ToArray();
 }
 static void SameFiles(string why){Check(immutable.SequenceEqual(Hashes()),why);}
 static PoseObservation Observe(){return PoseBoundsProbe.Read(r,.001f);}
 public static void Prepare()
 {
  try {
   Scope();Check(Application.isBatchMode,"private batch only");
   var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);Make();
   var fit=Expected();fit.Expand(.2f);r.bounds=fit;
   Exact(Observe(),Expected(),"unit rotated translated parent");Check(Observe().outside==0,"contained pose");
   moving.localPosition+=new Vector3(2,0,0);
   var outside=Observe();Exact(outside,Expected(),"moved weighted child");
   Check(outside.outside==4&&outside.largestExcess>0,"all moved vertices outside frozen native bounds");
   Mark("actual known fully weighted one-bone world oracle: contained then displaced child outside four vertices");
   // Compare on native scaled and reflected hierarchy against independent
   // full bone-to-world matrix, not a second invocation of candidate math.
   parent.localScale=new Vector3(2,.7f,1.3f);r.transform.localRotation=Quaternion.Euler(0,22,17);
   fit=Expected();fit.Expand(.2f);r.bounds=fit;
   Exact(Observe(),Expected(),"nonuniform scaled rotated hierarchy");Check(Observe().outside==0,"scaled contained");
   parent.localScale=new Vector3(-1.4f,.8f,1.7f);
   fit=Expected();fit.Expand(.2f);r.bounds=fit;
   Exact(Observe(),Expected(),"reflected nonuniform hierarchy");Check(Observe().outside==0,"reflected contained");
   Mark("independent bone world oracle matches nonuniform, rotated and reflected hierarchy");
   parent.localScale=Vector3.one;r.transform.localRotation=Quaternion.identity;moving.localPosition=Vector3.up*.2f;
   fit=Expected();fit.Expand(.2f);r.bounds=fit;
   Check(!PoseBoundsProbe.Read(r,-1).complete&&!PoseBoundsProbe.Read(r,float.NaN).complete,"invalid tolerance");
   parent.localScale=new Vector3(0,1,1);Check(!Observe().complete,"singular world transform");parent.localScale=Vector3.one;
   r.enabled=false;Check(!Observe().complete,"disabled renderer");r.enabled=true;
   r.sharedMesh=null;Check(!Observe().complete,"no mesh");r.sharedMesh=mesh;
   Mark("invalid tolerance, singular transform, disabled renderer and absent mesh rejected");
   var importer=AssetImporter.GetAtPath(Fbx) as ModelImporter;Check(importer!=null,"native original garment import");
   importer.animationType=ModelImporterAnimationType.Generic;importer.importAnimation=false;importer.optimizeGameObjects=false;importer.isReadable=false;
   importer.skinWeights=ModelImporterSkinWeights.Custom;importer.maxBonesPerVertex=8;importer.SaveAndReimport();
   var model=AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);Check(model!=null,"actual model");
   var imported=(GameObject)PrefabUtility.InstantiatePrefab(model);imported.name="QA imported garment";
   var rr=imported.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();Check(!rr.sharedMesh.isReadable,"actual non-readable imported model");
   rr.bounds=new Bounds(Vector3.zero,Vector3.one*100);
   var x=PoseBoundsProbe.Read(rr,.001f);Check(x.complete&&x.vertices==rr.sharedMesh.vertexCount&&x.outside==0,"actual imported contained snapshot");
   rr.bounds=new Bounds(new Vector3(100,100,100),Vector3.one);
   var y=PoseBoundsProbe.Read(rr,.001f);Check(y.complete&&y.outside==y.vertices&&y.vertices>0,"actual imported outside all");
   rr.ResetBounds();
   Mark("actual imported non-readable FBX pose: contained and displaced native world bounds controls");
   // The actual GUI reopens this saved fixture, then applies controlled bounds.
   r.ResetBounds();Check(EditorSceneManager.SaveScene(scene,ScenePath),"save private native fixture");AssetDatabase.SaveAssets();
   Mark("HPR_POSE_PREPARE_PASS");Write("PREPARED.txt",Application.unityVersion);
  }catch(Exception e){Fail(e);}
 }
 static void RestoreRefs()
 {
  r=GameObject.Find("QA pose renderer")?.GetComponent<SkinnedMeshRenderer>();
  Check(r!=null&&r.sharedMesh!=null&&r.bones.Length==2,"reopened saved actual fixture");
  mesh=r.sharedMesh;root=r.bones[0];moving=r.bones[1];parent=r.transform.parent;
 }
 static PoseObservation Captured()=>(PoseObservation)typeof(PoseBoundsWindow).GetField("result",Flags).GetValue(window);
 public static void Start()
 {
  try{
   Scope();Check(!Application.isBatchMode&&File.Exists(Path.Combine(Out,"PREPARED.txt")),"actual graphical editor");
   EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);RestoreRefs();
   var fit=Expected();fit.Expand(.2f);r.bounds=fit;moving.localPosition+=new Vector3(2,0,0);
   Check(!r.gameObject.scene.isDirty||r.bones[1]==moving,"private transient controlled pose");
   var expected=Expected();var native=Observe();Exact(native,expected,"graphical precheck");Check(native.outside==4,"negative pose fixture");
   window=PoseBoundsWindow.Open();window.position=new Rect(40,40,1040,850);window.Focus();
   stage=0;phase=EditorApplication.timeSinceStartup;deadline=phase+140;EditorApplication.update+=Tick;
  }catch(Exception e){Fail(e);}
 }
 static void Tick()
 {
  try{
   Check(window!=null&&EditorApplication.timeSinceStartup<deadline,"native GUI timeout");
   if(stage==0&&EditorApplication.timeSinceStartup-phase>6&&!EditorApplication.isUpdating&&!EditorApplication.isCompiling)
   {
    typeof(PoseBoundsWindow).GetField("target",Flags).SetValue(window,r);
    Check(Captured()==null,"fresh graphical window");window.Repaint();phase=EditorApplication.timeSinceStartup;stage=1;
   }
   else if(stage==1&&EditorApplication.timeSinceStartup-phase>2&&!EditorApplication.isUpdating)
   {
    immutable=Hashes();Write("click-before.sha256",string.Join("\n",immutable));Write("READY.txt",Application.unityVersion);stage=2;
   }
   else if(stage==2&&Captured()!=null)
   {
    var c=Captured();Exact(c,Expected(),"actual GUI observation");Check(c.outside==4&&c.largestExcess>0,"actual clicked warning");
    SameFiles("actual GUI capture modified saved source");
    Mark("actual graphical inspection click shows four outside current pose vertices");
    window.Repaint();Write("INSPECT_PASS.txt","Actual clicked outside count four");stage=3;
   }
   else if(stage==3&&File.Exists(Path.Combine(Out,"FINISH.go")))
   {
    SameFiles("click-boundary source changed");Write("click-after.sha256",string.Join("\n",Hashes()));
    EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);RestoreRefs();SameFiles("reopened original scene changed");
    Mark("HPR_POSE_NATIVE_GUI_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);
   }
  }catch(Exception e){Fail(e);}
 }
 static void Fail(Exception e)
 {EditorApplication.update-=Tick;Debug.LogError("HPR_POSE_NATIVE_FAIL "+e);if(Directory.Exists(Out))File.WriteAllText(Path.Combine(Out,"FAIL.txt"),e.ToString());EditorApplication.Exit(9);}
}
#endif
