#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_6000_6_OR_NEWER
using UnityEngine.Rendering.Universal;
#endif
using UnityEngine.SceneManagement;
using HPR.ProjectPreflight;
using HPR.PreflightWorkshop;
using Object=UnityEngine.Object;
public static class WorkshopReferenceBuyerQa
{
 const string Vendor="Assets/HPRProjectPreflightSuite";
 const string Demo=Vendor+"/HPRPreflightWorkshop/Examples";
 const string ScenePath=Demo+"/WorkshopReference.unity";
 static string Out=>Environment.GetEnvironmentVariable("HPR_WORKSHOP_DEMO_OUT");
 static string Pipeline=>Environment.GetEnvironmentVariable("HPR_WORKSHOP_DEMO_PIPELINE");
 static int phase,entered,returned,cycles;
 static double deadline,next;
 static bool captured,oldEnabled,finished;
 static EnterPlayModeOptions oldOptions;
 static string[] before;
 static readonly object Domain=new object();static object original;
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Guard(){Check(Directory.Exists(Out)&&Application.dataPath==Out+"/project/Assets","exact isolated buyer");}
 static void Write(string n,string s){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))w.WriteLine(s);}
 static void Active()
 {
  var p=GraphicsSettings.currentRenderPipeline;
  Check(Pipeline=="URP"?(p!=null&&p.GetType().Name=="UniversalRenderPipelineAsset"):p==null&&Pipeline=="BUILT_IN","actual expected pipeline");
 }
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
 .Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset","ProjectSettings/ProjectSettings.asset"})
 .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+"="+Convert.ToBase64String(h.ComputeHash(f));}).ToArray();
 static Animator Gate()
 {
  var root=GameObject.Find("ReferenceGate");Check(root!=null,"actual placed gate");
  var a=root.GetComponent<Animator>();Check(a!=null,"actual Animator component");
  var c=a.runtimeAnimatorController as AnimatorController;
  Check(c!=null&&c.parameters.Length==1&&c.parameters[0].name=="Ready"&&c.parameters[0].type==AnimatorControllerParameterType.Bool&&!c.parameters[0].defaultBool,"actual saved Animator parameter and default");
  return a;
 }
 static float Height()=>Gate().transform.Find("MovingPanel").localPosition.y;
 static void Scan(string label)
 {
  Active();var r=HprProjectPreflightWindow.ScanBoth(Demo);
  Check(r.animator.controllersChecked==1&&r.animator.transitionsChecked==2&&r.animator.definiteFindings==0&&r.animator.findings.Count==0&&!r.animator.incomplete,"real clean reference Animator audit");
  Check(r.rendering.status=="CLEAR_WITH_LIMITS"&&r.rendering.definiteFailures==0&&r.rendering.findings.Count==0&&r.rendering.materialSubassetsInspected==4&&r.rendering.prefabPathsInspected==1&&r.rendering.rendererSlotsInspected==8,"real clean reference material and prefab audit");
  Check(before.SequenceEqual(Hashes()),"read-only reference audit");
  Write(label+".json",JsonUtility.ToJson(r,true));
 }
 static void Render(string label)
 {
  Active();var camera=GameObject.Find("ReferenceCamera").GetComponent<Camera>();Check(camera!=null&&camera.gameObject.scene.path==ScenePath,"actual native sample camera");
  var rt=new RenderTexture(1600,900,24);var tex=new Texture2D(1600,900,TextureFormat.RGB24,false);var old=RenderTexture.active;var previous=camera.targetTexture;
  try{
#if UNITY_6000_6_OR_NEWER
   if(Pipeline=="URP"){var req=new UniversalRenderPipeline.SingleCameraRequest{destination=rt};Check(RenderPipeline.SupportsRenderRequest(camera,req),"native URP camera render request");RenderPipeline.SubmitRenderRequest(camera,req);}
   else
#endif
   {camera.targetTexture=rt;camera.Render();camera.targetTexture=previous;}
   RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1600,900),0,0);tex.Apply();
   using(var f=new FileStream(Path.Combine(Out,label+".png"),FileMode.CreateNew)){var b=tex.EncodeToPNG();f.Write(b,0,b.Length);}
  }finally{camera.targetTexture=previous;RenderTexture.active=old;Object.DestroyImmediate(tex);rt.Release();Object.DestroyImmediate(rt);}
 }
 public static void BatchCheck()
 {
  Guard();Check(Application.isBatchMode,"independent batch import");
  Active();EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);before=Hashes();
  Check(SceneManager.GetActiveScene().GetRootGameObjects().Length==5&&!SceneManager.GetActiveScene().isDirty,"nonempty actual scene");
  Check(Mathf.Abs(Height()-.75f)<.001f,"saved closed state");
  Scan("batch-reference");
  Check(before.SequenceEqual(Hashes())&&!SceneManager.GetActiveScene().isDirty,"saved sample read-only");
  Write("batch-result.txt","HPR_WORKSHOP_REFERENCE_BATCH_PASS "+Application.unityVersion+" "+Pipeline);
 }
 public static void Run()
 {
  try{
   Guard();Check(!Application.isBatchMode&&!EditorApplication.isPlayingOrWillChangePlaymode,"native graphical editor");
   Active();EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
   Check(SceneManager.GetActiveScene().GetRootGameObjects().Length==5&&!SceneManager.GetActiveScene().isDirty,"actual reference scene");
   Check(Mathf.Abs(Height()-.75f)<.001f,"saved closed state");
   var mats=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<MeshRenderer>(true)).SelectMany(x=>x.sharedMaterials).Where(x=>x!=null&&AssetDatabase.GetAssetPath(x).StartsWith(Demo+"/",StringComparison.Ordinal)).Distinct().ToArray();
   Check(mats.Length==4&&mats.All(x=>x.shader.name=="HPR/PreflightWorkshop/ReferenceColor"&&x.shader.isSupported),"four actual dual-pipeline reference materials");
   var texts=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<TextMesh>(true)).ToArray();
   Check(texts.Length==5&&texts.All(x=>x.font!=null&&x.font.material!=null),"actual five native label fonts");
   before=Hashes();Write("source-before.sha256",string.Join("\n",before));
   oldEnabled=EditorSettings.enterPlayModeOptionsEnabled;oldOptions=EditorSettings.enterPlayModeOptions;captured=true;original=Domain;
   EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
   var g=EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));g.position=new Rect(60,55,1600,1010);g.Show();g.Focus();
   deadline=EditorApplication.timeSinceStartup+240;next=EditorApplication.timeSinceStartup+3;
   EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;
  }catch(Exception e){Finish(9,e.ToString());}
 }
 static void Changed(PlayModeStateChange s){if(s==PlayModeStateChange.EnteredPlayMode)entered++;if(s==PlayModeStateChange.EnteredEditMode)returned++;}
 static bool AtHeight(float value)=>Mathf.Abs(Height()-value)<.025f;
 static void Tick()
 {
  try{
   Check(EditorApplication.timeSinceStartup<deadline,"native lifecycle timeout");Check(ReferenceEquals(original,Domain),"same static domain through actual Play");
   if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
   Active();
   if(phase==0){Render("edit-closed");Scan("edit-reference");Write("edit-ready.txt","Actual saved closed reference scene");phase=1;EditorApplication.EnterPlaymode();next=EditorApplication.timeSinceStartup+1;return;}
   if(phase==1&&EditorApplication.isPlaying&&entered==1){
    if(!AtHeight(.75f))return;Check(!Gate().GetBool("Ready"),"initial Play false");
    Render("play-closed");Write("play-closed.txt",Height().ToString("R",System.Globalization.CultureInfo.InvariantCulture));
    Gate().SetBool("Ready",true);phase=2;next=EditorApplication.timeSinceStartup+.5;return;
   }
   if(phase==2&&EditorApplication.isPlaying&&AtHeight(2.45f)&&Gate().GetCurrentAnimatorStateInfo(0).IsName("Raised")){
    Check(Gate().GetBool("Ready"),"actual true state");Render("play-raised");
    Write("play-raised.txt",Height().ToString("R",System.Globalization.CultureInfo.InvariantCulture));
    Gate().SetBool("Ready",false);phase=3;next=EditorApplication.timeSinceStartup+.5;return;
   }
   if(phase==3&&EditorApplication.isPlaying&&AtHeight(.75f)&&Gate().GetCurrentAnimatorStateInfo(0).IsName("Closed")){
    Check(!Gate().GetBool("Ready"),"actual return false");Render("play-returned");Write("play-returned.txt",Height().ToString("R",System.Globalization.CultureInfo.InvariantCulture));
    Check(before.SequenceEqual(Hashes()),"Play saved source unchanged");phase=4;EditorApplication.ExitPlaymode();next=EditorApplication.timeSinceStartup+1;return;
   }
   if(phase==4&&!EditorApplication.isPlayingOrWillChangePlaymode&&returned==1){
    Check(AtHeight(.75f)&&!SceneManager.GetActiveScene().isDirty,"actual original saved closed state restored");
    Scan("returned-reference");Render("edit-returned");cycles=1;
    Write("ready-to-finish.txt","Actual closed-raised-closed Play cycle and native return complete");phase=5;return;
   }
   if(phase==5&&File.Exists(Path.Combine(Out,"finish.go")))Finish(0,"");
  }catch(Exception e){Finish(9,e.ToString());}
 }
 static void Finish(int code,string error)
 {
  if(finished)return;finished=true;EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=Changed;
  try{
   if(captured){EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;}
   if(code==0){Check(cycles==1&&entered==1&&returned==1&&ReferenceEquals(original,Domain)&&before.SequenceEqual(Hashes()),"exact actual lifecycle and preserved saved sources");Write("source-after.sha256",string.Join("\n",Hashes()));Write("result.txt","HPR_WORKSHOP_REFERENCE_NATIVE_PLAY_PASS "+Application.unityVersion+" "+Pipeline);}
   else{Debug.LogError("HPR_WORKSHOP_REFERENCE_NATIVE_FAIL "+error);if(Directory.Exists(Out))Write("failure.txt",error);}
  }catch(Exception e){Debug.LogError(e);code=9;}
  EditorApplication.Exit(code);
 }
}
#endif
