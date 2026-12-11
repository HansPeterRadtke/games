#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
public static class HprGateBuiltinRenderQa
{
 const string Project="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_27b0384357e1ad3aa031/dual-native/buyer-2022.3.22f1/project/Assets";
 const string Output="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_27b0384357e1ad3aa031/dual-builtin-render";
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 public static void Run(){try{
  Check(!Application.isBatchMode&&Application.dataPath==Project&&Directory.Exists(Output),"exact private graphical project");
  var scene=EditorSceneManager.OpenScene("Assets/HPRAnimationReleaseGate/Examples/AnimationGatePractice.unity",OpenSceneMode.Single);Check(scene.isLoaded&&!scene.isDirty&&GraphicsSettings.currentRenderPipeline==null,"actual Built-in scene");
  var mats=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<MeshRenderer>(true)).SelectMany(x=>x.sharedMaterials).Where(x=>x!=null).Distinct().OrderBy(x=>x.name).ToArray();
  Check(mats.Length==4&&mats.All(x=>x.shader.name=="HPR/AnimationGate/PracticeColor"&&x.shader.isSupported),"four actual original dual-pipeline materials");
  var cam=GameObject.Find("PracticeCamera").GetComponent<Camera>();Check(cam!=null,"saved camera");var rt=new RenderTexture(1280,720,24);var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);var old=RenderTexture.active;
  try{cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(Output,"scene-render.png"),tex.EncodeToPNG());}
  finally{cam.targetTexture=null;RenderTexture.active=old;Object.DestroyImmediate(tex);rt.Release();Object.DestroyImmediate(rt);}
  Check(!scene.isDirty,"read-only render");File.WriteAllLines(Path.Combine(Output,"actual-materials.txt"),mats.Select(m=>m.name+" | "+m.shader.name+" | supported="+m.shader.isSupported));File.WriteAllText(Path.Combine(Output,"result.txt"),"HPR_GATE_BUILTIN_RENDER_PASS\n");EditorApplication.Exit(0);
 }catch(Exception e){Debug.LogError("HPR_GATE_BUILTIN_RENDER_FAIL "+e);EditorApplication.Exit(9);}}
}
#endif
