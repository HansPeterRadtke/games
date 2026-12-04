#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
public static class HprRigRenderQa
{
 const string ScenePath="Assets/HprPrivateRigQualified.unity";
 static string Out=>Environment.GetEnvironmentVariable("HPR_RIG_OUT");
 static readonly string[] Names={"QA ordinary original","QA optimized original","QA exposed shoulder","QA replaced Animator variant"};
 static readonly string[] Labels={"ordinary","optimized","exposed","variant"};
 static GameObject[] roots;
 static GameObject control,camObject;
 static Camera cam;
 static RenderTexture rt;
 static Texture2D pixels;
 static Material material;
 static int stage;static double phase,deadline;
 static string[] immutable;
 static int[] counts=new int[6];
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Scope(){Check(Application.dataPath.StartsWith("/data/tmp/hpr-private-native-candidate-rig-b2e15d69-",StringComparison.Ordinal)&&Directory.Exists(Out)&&Out.Contains("wave219-CALTASK_b2e15d6938b212d1a112"),"private scope");}
 static void Mark(string s){File.AppendAllText(Path.Combine(Out,"pixel-cases.txt"),s+"\n");Debug.Log("HPR_RIG_PIXELS "+s);}
 static SkinnedMeshRenderer Skin(GameObject g)=>g.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
 static Animator Anim(GameObject g)=>g.GetComponentsInChildren<Animator>(true).Single();
 static string[] Hashes()
 {
  string[] files={ScenePath,ScenePath+".meta","Assets/HprPrivateRigVariant.prefab","Assets/HprPrivateRigVariant.prefab.meta","Assets/HprOriginalPlain.fbx","Assets/HprOriginalPlain.fbx.meta","Assets/HprOriginalOptimized.fbx","Assets/HprOriginalOptimized.fbx.meta","Assets/HprOriginalExposed.fbx","Assets/HprOriginalExposed.fbx.meta","Packages/manifest.json","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset"};
  return files.Where(File.Exists).Select(p=>{using(var f=File.OpenRead(p))using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant()+"  "+p;}).ToArray();
 }
 public static void Start()
 {
  try {
   Scope();Check(!Application.isBatchMode&&GraphicsSettings.currentRenderPipeline==null,"actual graphical Built-in editor");
   EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);immutable=Hashes();
   File.WriteAllLines(Path.Combine(Out,"before.sha256"),immutable);
   roots=Names.Select(GameObject.Find).ToArray();Check(roots.All(g=>g!=null),"saved actual instances");
   Check(Anim(roots[0]).hasTransformHierarchy&&!Anim(roots[1]).hasTransformHierarchy&&!Anim(roots[2]).hasTransformHierarchy&&Anim(roots[3]).hasTransformHierarchy,"actual source and replacement hierarchy flags");
   Check(Skin(roots[2]).sharedMesh==Skin(roots[3]).sharedMesh&&Anim(roots[2]).avatar==Anim(roots[3]).avatar,"identical exposed model and variant mesh and Avatar");
   var shader=Shader.Find("Unlit/Color");Check(shader!=null&&shader.isSupported,"actual supported private control shader");
   material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};material.color=Color.white;
   foreach(var g in roots)
   {
    var r=Skin(g);Check(r.enabled&&r.sharedMesh!=null,"actual enabled source renderer");
    g.transform.position=Vector3.zero;g.transform.rotation=Quaternion.identity;
    r.gameObject.layer=31;
    r.sharedMaterials=r.sharedMaterials.Select(_=>material).ToArray();
    Check(r.sharedMaterials.Length>0,"actual material slots");
    g.SetActive(false);
   }
   control=GameObject.CreatePrimitive(PrimitiveType.Cube);control.name="Private static positive control";control.layer=31;control.transform.position=new Vector3(0,.5f,0);control.transform.localScale=Vector3.one*.5f;control.GetComponent<Renderer>().sharedMaterial=material;control.SetActive(false);
   camObject=new GameObject("Private render-only QA camera");cam=camObject.AddComponent<Camera>();cam.enabled=false;
   cam.transform.position=new Vector3(0,.5f,-3);cam.transform.rotation=Quaternion.identity;
   cam.orthographic=true;cam.orthographicSize=1.2f;cam.aspect=1;cam.nearClipPlane=.1f;cam.farClipPlane=10;
   cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.black;cam.cullingMask=unchecked((int)(1u<<31));
   cam.allowHDR=false;cam.allowMSAA=false;
   rt=new RenderTexture(512,512,24,RenderTextureFormat.ARGB32){antiAliasing=1,hideFlags=HideFlags.HideAndDontSave};
   Check(rt.Create(),"actual render target");cam.targetTexture=rt;
   pixels=new Texture2D(512,512,TextureFormat.RGB24,false){hideFlags=HideFlags.HideAndDontSave};
   stage=0;phase=EditorApplication.timeSinceStartup;deadline=phase+100;EditorApplication.update+=Tick;
  }catch(Exception e){Fail(e);}
 }
 static int Capture(string label)
 {
  cam.Render();
  var prior=RenderTexture.active;
  try {
   RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,512,512),0,0,false);pixels.Apply(false);
   var data=pixels.GetPixels32();Check(data.Length==512*512,"actual readback pixel count");
   int count=data.Count(p=>p.r>80||p.g>80||p.b>80);
   File.WriteAllBytes(Path.Combine(Out,label+".png"),pixels.EncodeToPNG());
   return count;
  }finally{RenderTexture.active=prior;}
 }
 static void Select(int s)
 {
  foreach(var g in roots)g.SetActive(false);control.SetActive(false);
  if(s==1)control.SetActive(true);
  if(s>=2)roots[s-2].SetActive(true);
  SceneView.RepaintAll();phase=EditorApplication.timeSinceStartup;
 }
 static void Tick()
 {
  try{
   Check(EditorApplication.timeSinceStartup<deadline,"native graphics timeout");
   if(EditorApplication.timeSinceStartup-phase<.6||EditorApplication.isUpdating||EditorApplication.isCompiling)return;
   string label=stage==0?"empty":stage==1?"static-control":Labels[stage-2];
   counts[stage]=Capture(label);
   string detail=stage<2?"": " | Animator hierarchy="+Anim(roots[stage-2]).hasTransformHierarchy+
     " | live slots="+Skin(roots[stage-2]).bones.Length+" | world bounds="+Skin(roots[stage-2]).bounds;
   Mark(label+" foreground="+counts[stage]+detail);
   stage++;
   if(stage<6){Select(stage);return;}
   Check(counts[0]==0&&counts[1]>500&&counts[2]>500,"actual empty/static/ordinary visibility controls");
   // Outcome is deliberately not prescribed. A valid optimized model that
   // cannot be rendered by this edit-mode harness is an unresolved control.
   string verdict=counts[4]>500?(counts[5]==0?"exposed original visible; replacement variant has zero foreground in this exact editor camera":"exposed original and replacement variant observed; no complete disappearance demonstrated"):
      "exposed control did not pass visibility threshold; variant visibility conclusion withheld";
   Mark(verdict);
   Check(immutable.SequenceEqual(Hashes()),"saved source or prior configuration changed");
   File.WriteAllLines(Path.Combine(Out,"after.sha256"),Hashes());
   EditorApplication.update-=Tick;
   cam.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(pixels);Object.DestroyImmediate(material);
   EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
   Check(immutable.SequenceEqual(Hashes()),"reopened original scene changed");
   File.WriteAllText(Path.Combine(Out,"native-result.txt"),"HPR_RIG_EDIT_MODE_PIXEL_OBSERVATION_PASS\n");
   EditorApplication.Exit(0);
  }catch(Exception e){Fail(e);}
 }
 static void Fail(Exception e)
 {EditorApplication.update-=Tick;Debug.LogException(e);if(Directory.Exists(Out))File.WriteAllText(Path.Combine(Out,"FAIL.txt"),e.ToString());EditorApplication.Exit(9);}
}
#endif
