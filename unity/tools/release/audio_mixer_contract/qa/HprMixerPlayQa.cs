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
using HPR.AudioMixerContract;
using HPR.AudioMixerContract.Examples;
public static class HprMixerPlayQa
{
 const string Scope="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_7579f4bd168590b5b2d2/";
 const string Root="Assets/HPRAudioMixerContract", Scene=Root+"/Examples/Scenes/MixerContractPractice.unity";
 static string Out=>Environment.GetEnvironmentVariable("HPR_MIXER_OUT");
 static string Mode=>Environment.GetEnvironmentVariable("HPR_MIXER_PIPELINE");
 static double deadline,drawAfter;static int stage,entered,returned;static bool oldEnabled,captured;static EnterPlayModeOptions oldOptions;
 static readonly object DomainToken=new object();static object originalDomain;static string[] baseline;
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string name,string text){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,name),FileMode.CreateNew)))w.WriteLine(text);}
 static string[] Hashes()=>Directory.GetFiles(Root,"*",SearchOption.AllDirectories).Concat(new[]{Root+".meta","Packages/manifest.json","ProjectSettings/AudioManager.asset"}).OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+" "+BitConverter.ToString(h.ComputeHash(f));}).ToArray();
 static void Pipeline(){var p=GraphicsSettings.currentRenderPipeline;Check(Mode=="builtin"?p==null:Mode=="urp"&&p!=null&&p.GetType().FullName=="UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset","active native pipeline");}
 static void Changed(PlayModeStateChange x){if(x==PlayModeStateChange.EnteredPlayMode)entered++;if(x==PlayModeStateChange.EnteredEditMode)returned++;}
 static void Restore(){EditorApplication.playModeStateChanged-=Changed;if(captured){EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;captured=false;}}
 public static void Run(){try{
  Check(!Application.isBatchMode&&Out==Scope+"play-"+Mode&&Application.dataPath==Out+"/project/Assets"&&HprMixerContract.Stable,"exact private graphical project");
  Pipeline();var scene=EditorSceneManager.OpenScene(Scene,OpenSceneMode.Single);Check(scene.isLoaded&&!scene.isDirty,"saved example");
  baseline=Hashes();Write("source-before.sha256",string.Join("\n",baseline));
  var type=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");Check(type!=null,"native Game View");
  var window=EditorWindow.GetWindow(type,true,"Mixer Contract Practice — Game",true);window.position=new Rect(60,55,1320,940);window.Focus();
  oldEnabled=EditorSettings.enterPlayModeOptionsEnabled;oldOptions=EditorSettings.enterPlayModeOptions;captured=true;
  EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
  originalDomain=DomainToken;EditorApplication.playModeStateChanged+=Changed;stage=1;deadline=EditorApplication.timeSinceStartup+180;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
 }catch(Exception e){Fail(e);}}
 static void Tick(){try{
  Check(EditorApplication.timeSinceStartup<deadline,"native Play witness timeout");Check(ReferenceEquals(originalDomain,DomainToken),"same native domain");
  if(stage==1&&entered==1&&EditorApplication.isPlaying){
   Pipeline();var sample=UnityEngine.Object.FindObjectOfType<HprMixerPractice>();if(sample==null)return;
   Check(sample.CurrentPresent&&!sample.LegacyPresent&&sample.LegacyOldNamePresent,"actual native runtime lookup values");
   Check(HprMixerContract.Inspect(new[]{sample.currentMixer,sample.legacyMixer},"MasterVolume").status=="INCOMPLETE","Editor review refuses actual Play Mode");
   Check(baseline.SequenceEqual(Hashes()),"actual Play preserves all shipped files");
   Write("observed.txt","MasterVolume current=true legacy=false\nMasterVol legacy=true\n"+Application.unityVersion+" "+Mode);drawAfter=EditorApplication.timeSinceStartup+3;stage=2;
  }
  if(stage==2&&EditorApplication.timeSinceStartup>=drawAfter){ScreenCapture.CaptureScreenshot(Path.Combine(Out,"game.png"));Write("ready.txt","native sample running");stage=3;}
  if(stage==3&&File.Exists(Path.Combine(Out,"finish.go"))){Check(File.Exists(Path.Combine(Out,"game.png"))&&new FileInfo(Path.Combine(Out,"game.png")).Length>1024,"native screenshot");stage=4;EditorApplication.ExitPlaymode();}
  if(stage==4&&returned==1&&HprMixerContract.Stable){
   Pipeline();Restore();Check(EditorSettings.enterPlayModeOptionsEnabled==oldEnabled&&EditorSettings.enterPlayModeOptions==oldOptions,"Play settings restored");
   Check(!SceneManager.GetActiveScene().isDirty&&baseline.SequenceEqual(Hashes()),"source exact after return");
   var sample=UnityEngine.Object.FindObjectOfType<HprMixerPractice>();Check(sample!=null&&sample.CurrentPresent&&!sample.LegacyPresent&&sample.LegacyOldNamePresent,"saved scene references exact after return");
   Write("source-after.sha256",string.Join("\n",Hashes()));Write("result.txt","HPR_MIXER_PLAY_PASS "+Application.unityVersion+" "+Mode);
   EditorApplication.update-=Tick;EditorApplication.Exit(0);
  }
 }catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError("HPR_MIXER_PLAY_FAIL "+e);Restore();EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
