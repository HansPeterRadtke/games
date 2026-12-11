#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using HPR.ResourceKeyReview;
using HPR.ResourceKeyReview.Examples;

public static class HprResourcePracticePlayQa
{
 const string Scope="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_e3e9612deb8dc63ea4b6/";
 const string Root="Assets/HPRResourceKeyReview",ScenePath=Root+"/Examples/Scenes/ResourceKeyPractice.unity";
 static string Out=>Environment.GetEnvironmentVariable("HPR_KEY_OUT");
 static double deadline,drawAfter;static int stage,entered,returned;static bool oldEnabled,captured;static EnterPlayModeOptions oldOptions;
 static readonly object DomainToken=new object();static object originalDomain;static string[] baseline;
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string name,string text){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,name),FileMode.CreateNew)))w.WriteLine(text);}
 static string[] Hashes()=>Directory.GetFiles(Root,"*",SearchOption.AllDirectories).Concat(new[]{Root+".meta","Packages/manifest.json"}).OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+" "+BitConverter.ToString(h.ComputeHash(f));}).ToArray();
 static void Guard(){
  Check(!Application.isBatchMode&&Application.dataPath.StartsWith(Scope,StringComparison.Ordinal)&&Directory.Exists(Out)&&Out.StartsWith(Scope,StringComparison.Ordinal),"exact private graphical project");
  Check(!File.Exists(Path.Combine(Out,"result.txt"))&&HprResourceKeys.Stable,"fresh stable editor");
 }
 static void Pipeline(){
  var p=GraphicsSettings.currentRenderPipeline;
  var expected=Environment.GetEnvironmentVariable("HPR_KEY_PIPELINE");
  Check(expected=="builtin"?p==null:expected=="urp"&&p!=null&&p.GetType().FullName=="UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset","actual configured pipeline");
 }
 static void Changed(PlayModeStateChange x){if(x==PlayModeStateChange.EnteredPlayMode)entered++;if(x==PlayModeStateChange.EnteredEditMode)returned++;}
 static void Restore(){
  EditorApplication.playModeStateChanged-=Changed;
  if(captured){EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;captured=false;}
 }
 public static void Run(){try{
  Guard();Pipeline();
  var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);Check(scene.isLoaded&&!scene.isDirty,"saved example");
  Check(HprResourceKeys.Scan().status=="CLEAR_WITH_LIMITS"&&HprResourceKeys.Scan().assets.Count==2,"two clean example keys");
  baseline=Hashes();Write("source-before.sha256",string.Join("\n",baseline));
  var type=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
  Check(type!=null,"native Game view");
  var window=EditorWindow.GetWindow(type,true,"Resource Key Practice — Game",true);
  window.position=new Rect(60,55,1320,940);window.Focus();
  oldEnabled=EditorSettings.enterPlayModeOptionsEnabled;oldOptions=EditorSettings.enterPlayModeOptions;captured=true;
  EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
  originalDomain=DomainToken;EditorApplication.playModeStateChanged+=Changed;stage=1;deadline=EditorApplication.timeSinceStartup+180;EditorApplication.update+=Tick;
  EditorApplication.EnterPlaymode();
 }catch(Exception e){Fail(e);}}
 static void Tick(){try{
  Check(EditorApplication.timeSinceStartup<deadline,"native Play witness timeout");
  Check(ReferenceEquals(originalDomain,DomainToken),"same native domain");
  if(stage==1&&entered==1&&EditorApplication.isPlaying){
   Pipeline();
   var practice=UnityEngine.Object.FindObjectOfType<HprResourceKeyPractice>();
   if(practice==null||practice.ItemsObserved==null||practice.OtherObserved==null)return;
   Check(practice.ItemsObserved==HprResourceKeyPractice.ItemsExpected&&practice.OtherObserved==HprResourceKeyPractice.OtherExpected,"actual sample Start returned exact distinct values");
   Check(HprResourceKeys.Scan().status=="INCOMPLETE","scanner refuses during actual Play Mode");
   Check(baseline.SequenceEqual(Hashes()),"actual Play preserved buyer bytes");
   Write("observed.txt",practice.ItemsObserved+"\n"+practice.OtherObserved+"\n"+Application.unityVersion+"\n"+Environment.GetEnvironmentVariable("HPR_KEY_PIPELINE"));
   drawAfter=EditorApplication.timeSinceStartup+3;stage=2;
  }
  if(stage==2&&EditorApplication.timeSinceStartup>=drawAfter){
   // A genuine Game View frame, not a reconstruction of its contents.
   ScreenCapture.CaptureScreenshot(Path.Combine(Out,"game.png"));
   Write("ready.txt","native sample running");stage=3;
  }
  if(stage==3&&File.Exists(Path.Combine(Out,"finish.go"))){
   Check(File.Exists(Path.Combine(Out,"game.png"))&&new FileInfo(Path.Combine(Out,"game.png")).Length>1024,"native Game View screenshot");
   stage=4;EditorApplication.ExitPlaymode();
  }
  if(stage==4&&returned==1&&HprResourceKeys.Stable){
   Pipeline();Restore();Check(EditorSettings.enterPlayModeOptionsEnabled==oldEnabled&&EditorSettings.enterPlayModeOptions==oldOptions,"Play settings restored");
   Check(!SceneManager.GetActiveScene().isDirty&&baseline.SequenceEqual(Hashes()),"saved scene and source exact after return");
   var scan=HprResourceKeys.Scan();Check(scan.status=="CLEAR_WITH_LIMITS"&&scan.assets.Count==2,"clean original after Play");
   Write("source-after.sha256",string.Join("\n",Hashes()));Write("result.txt","HPR_RESOURCE_PRACTICE_PLAY_PASS "+Application.unityVersion+" "+Environment.GetEnvironmentVariable("HPR_KEY_PIPELINE"));
   EditorApplication.update-=Tick;EditorApplication.Exit(0);
  }
 }catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError("HPR_RESOURCE_PRACTICE_PLAY_FAIL "+e);Restore();EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
