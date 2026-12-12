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
using HPR.ImportPresetReview;
using HPR.ImportPresetReview.Examples;

public static class HprPresetPracticePlayQa
{
 const string Scope="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_54599caaa108d018e6e8/";
 const string Root="Assets/HPRImportPresetReview",ScenePath=Root+"/Examples/Scenes/ImportPresetPractice.unity";
 static string Out=>Environment.GetEnvironmentVariable("HPR_PRESET_OUT");
 static double deadline,drawAfter;static int stage,entered,returned;static bool oldEnabled,captured;static EnterPlayModeOptions oldOptions;
 static readonly object DomainToken=new object();static object originalDomain;static string[] baseline;
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string name,string text){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,name),FileMode.CreateNew)))w.WriteLine(text);}
 static string[] Hashes()=>Directory.GetFiles(Root,"*",SearchOption.AllDirectories).Concat(new[]{Root+".meta","Packages/manifest.json","ProjectSettings/PresetManager.asset"}).OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+" "+BitConverter.ToString(h.ComputeHash(f));}).ToArray();
 static void Guard(){
  Check(!Application.isBatchMode&&Application.dataPath.StartsWith(Scope,StringComparison.Ordinal)&&Directory.Exists(Out)&&Out.StartsWith(Scope,StringComparison.Ordinal),"exact private graphical project");
  Check(!File.Exists(Path.Combine(Out,"result.txt"))&&HprPresetReview.Stable,"fresh stable editor");
 }
 static void Pipeline(){
  var p=GraphicsSettings.currentRenderPipeline;
  var expected=Environment.GetEnvironmentVariable("HPR_PRESET_PIPELINE");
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
  Check(HprPresetReview.Scan(Root+"/Examples/Textures").status=="NO_MATCHED_DEFAULTS","no automatically registered default");
  baseline=Hashes();Write("source-before.sha256",string.Join("\n",baseline));
  var type=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
  Check(type!=null,"native Game view");
  var window=EditorWindow.GetWindow(type,true,"Import Preset Practice — Game",true);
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
   var practice=UnityEngine.Object.FindObjectOfType<HprPresetPractice>();
   if(practice==null||!practice.Ready)return;
   Check(practice.existingTexture.filterMode==FilterMode.Point&&!practice.existingTexture.isReadable&&practice.existingTexture.mipmapCount==5&&
     practice.referenceTexture.filterMode==FilterMode.Bilinear&&practice.referenceTexture.isReadable&&practice.referenceTexture.mipmapCount==1&&
     practice.existingTexture.width==16&&practice.existingTexture.height==16&&practice.referenceTexture.width==16&&practice.referenceTexture.height==16,"actual imported texture settings in Play");
   Check(HprPresetReview.Scan(Root+"/Examples/Textures").status=="INCOMPLETE","scanner refuses during actual Play Mode");
   Check(baseline.SequenceEqual(Hashes()),"actual Play preserved buyer bytes");
   Write("observed.txt",practice.existingTexture.filterMode+" "+practice.existingTexture.isReadable+" "+practice.existingTexture.mipmapCount+"\n"+practice.referenceTexture.filterMode+" "+practice.referenceTexture.isReadable+" "+practice.referenceTexture.mipmapCount+"\n"+Application.unityVersion+"\n"+Environment.GetEnvironmentVariable("HPR_PRESET_PIPELINE"));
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
  if(stage==4&&returned==1&&HprPresetReview.Stable){
   Pipeline();Restore();Check(EditorSettings.enterPlayModeOptionsEnabled==oldEnabled&&EditorSettings.enterPlayModeOptions==oldOptions,"Play settings restored");
   Check(!SceneManager.GetActiveScene().isDirty&&baseline.SequenceEqual(Hashes()),"saved scene and source exact after return");
   var scan=HprPresetReview.Scan(Root+"/Examples/Textures");Check(scan.status=="NO_MATCHED_DEFAULTS"&&scan.inspectedTextures==2,"no automatic defaults after Play");
   Write("source-after.sha256",string.Join("\n",Hashes()));Write("result.txt","HPR_PRESET_PRACTICE_PLAY_PASS "+Application.unityVersion+" "+Environment.GetEnvironmentVariable("HPR_PRESET_PIPELINE"));
   EditorApplication.update-=Tick;EditorApplication.Exit(0);
  }
 }catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError("HPR_PRESET_PRACTICE_PLAY_FAIL "+e);Restore();EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
