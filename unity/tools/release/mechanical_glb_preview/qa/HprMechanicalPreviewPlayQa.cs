#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using HPR.MechanicalPreview;
public static class HprMechanicalPreviewPlayQa
{
 const string Root="Assets/HPRLiftpodUnityReview", ScenePath=Root+"/LiftpodReview.unity";
 static string Out=>Environment.GetEnvironmentVariable("HPR_GLB_QA_OUT");
 static string Mode=>Environment.GetEnvironmentVariable("HPR_GLB_QA_PIPELINE");
 static int stage,entered,returned,clickIndex;
 static double deadline,next;
 static bool oldEnabled,captured;
 static EnterPlayModeOptions oldOptions;
 static string[] baseline;
 static readonly object Token=new object();
 static object original;
 static HprMechanicalClipPreview control;
 [Serializable] public class Node { public string name,parent,path;public Vector3 position,scale;public Quaternion rotation;}
 [Serializable] public class Pose {public string clip;public float time;public Node[] nodes;}
 [Serializable] public class Report {public string unity,pipeline;public int clips,renderers,materials,missingMaterials,unsupportedShaders;public string[] shaders;public List<Pose> poses=new List<Pose>();}
 static Report report;
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string name,string text){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,name),FileMode.CreateNew)))w.WriteLine(text);}
 static string[] Hashes()=>Directory.GetFiles(Root,"*",SearchOption.AllDirectories).Concat(new[]{Root+".meta","Packages/manifest.json","Packages/packages-lock.json"}).OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+" "+BitConverter.ToString(h.ComputeHash(f));}).ToArray();
 static void Pipeline(){var p=GraphicsSettings.currentRenderPipeline;Check(Mode=="builtin"?p==null:Mode=="urp"&&p!=null&&p.GetType().FullName=="UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset","actual active pipeline");}
 static void Changed(PlayModeStateChange x){if(x==PlayModeStateChange.EnteredPlayMode)entered++;if(x==PlayModeStateChange.EnteredEditMode)returned++;}
 static void Restore(){EditorApplication.playModeStateChanged-=Changed;if(captured){EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;captured=false;}}
 static Node[] Nodes(GameObject go)=>go.GetComponentsInChildren<Transform>(true).Select(t=>new Node{name=t.name,parent=t.parent==null?"":t.parent.name,path=AnimationUtility.CalculateTransformPath(t,go.transform),position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray();
 static void Take(){Check(control.ActiveModel!=null&&control.Selected>=0&&string.IsNullOrEmpty(control.Failure),"live model/selected clip");report.poses.Add(new Pose{clip=control.clips[control.Selected].name,time=control.CurrentTime,nodes=Nodes(control.ActiveModel)});}
 public static void Run(){try{
  Check(!Application.isBatchMode&&Directory.Exists(Out)&&Application.dataPath==Out+"/project/Assets","isolated graphical buyer");
  Pipeline();var s=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);Check(s.isLoaded&&!s.isDirty,"saved native scene");
  var sample=UnityEngine.Object.FindObjectOfType<HprMechanicalClipPreview>();Check(sample!=null&&sample.modelPrefab!=null&&sample.clips.Length==5&&sample.editorPreview!=null,"serialized imported model, five clips and native scene preview");
  baseline=Hashes();Write("source-before.sha256",string.Join("\n",baseline));
  var type=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");Check(type!=null,"native Game View");
  var window=EditorWindow.GetWindow(type,true,"Liftpod native review",true);window.position=new Rect(60,55,1320,940);window.Focus();
  oldEnabled=EditorSettings.enterPlayModeOptionsEnabled;oldOptions=EditorSettings.enterPlayModeOptions;captured=true;EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
  original=Token;EditorApplication.playModeStateChanged+=Changed;stage=1;deadline=EditorApplication.timeSinceStartup+420;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
 }catch(Exception e){Fail(e);}}
 static void Tick(){try{
  Check(EditorApplication.timeSinceStartup<deadline,"native Play witness timeout");Check(ReferenceEquals(original,Token),"same native domain");
  if(stage==1&&entered==1&&EditorApplication.isPlaying){
   Pipeline();control=UnityEngine.Object.FindObjectOfType<HprMechanicalClipPreview>();if(control==null||control.ActiveModel==null)return;
   Check(control.Selected==0&&!control.Playing&&!control.editorPreview.activeSelf,"actual initialized paused preview");
   var rr=control.ActiveModel.GetComponentsInChildren<Renderer>(true);var mats=rr.SelectMany(x=>x.sharedMaterials).ToArray();var unique=mats.Where(x=>x!=null).Distinct().ToArray();
   report=new Report{unity=Application.unityVersion,pipeline=Mode,clips=control.clips.Length,renderers=rr.Length,materials=unique.Length,missingMaterials=mats.Count(x=>x==null),unsupportedShaders=unique.Count(m=>m.shader==null||!m.shader.isSupported||m.shader.name=="Hidden/InternalErrorShader"),shaders=unique.Select(x=>x.shader==null?"(missing)":x.shader.name).Distinct().OrderBy(x=>x).ToArray()};
   Check(report.renderers==504&&report.materials==8&&report.missingMaterials==0&&report.unsupportedShaders==0,"actual supported pipeline materials");
   foreach(int i in new[]{0,3,1,4,2,0}){
    Check(control.SelectClip(i)&&control.Selected==i&&!control.Playing,"switch resets and pauses");
    foreach(float t in new[]{4.266666889190674f,12.766666412353516f}){
     Check(control.Seek(t),"actual seek");Take();
    }
   }
   var old=control.ActiveModel;var oldTime=control.CurrentTime;
   Check(!control.SelectClip(-1)&&control.ActiveModel==old&&control.CurrentTime==oldTime&&!control.Seek(float.NaN),"invalid selection/time preserves existing instance");
   Check(control.SelectClip(0)&&control.Seek(2.133333444595337f)&&control.SetPlaying(true),"real time advance start");
   next=EditorApplication.timeSinceStartup+1.5;stage=2;
  }
  if(stage==2&&EditorApplication.timeSinceStartup>=next){
   Check(control.Playing&&control.CurrentTime>2.2f,"actual Update advanced playhead");Check(control.SetPlaying(false)&&control.Seek(8.516666412353516f),"pause and exact native combined pose");
   Take();Check(baseline.SequenceEqual(Hashes()),"play preserves shipped files");
   Write("runtime-poses.json",JsonUtility.ToJson(report,true));next=EditorApplication.timeSinceStartup+2;stage=3;
  }
  if(stage==3&&EditorApplication.timeSinceStartup>=next){
   ScreenCapture.CaptureScreenshot(Path.Combine(Out,"combined.png"));Write("ready.txt","native combined animation pose");stage=4;
  }
  if(stage==4&&File.Exists(Path.Combine(Out,"choose-sent.txt"))){
   if(control.Selected!=2)return;
   Check(!control.Playing&&control.ActiveModel!=null,"actual mouse selected vertical lift");
   Check(control.Seek(4.266666889190674f),"actual selected clip seek");Take();next=EditorApplication.timeSinceStartup+2;stage=5;
  }
  if(stage==5&&EditorApplication.timeSinceStartup>=next){
   ScreenCapture.CaptureScreenshot(Path.Combine(Out,"developer.png"));Write("developer-ready.txt","actual mouse selected independent lift clip");stage=6;
  }
  if(stage==6&&File.Exists(Path.Combine(Out,"play-sent.txt"))){
   if(!control.Playing)return;
   next=EditorApplication.timeSinceStartup+.8;stage=7;
  }
  if(stage==7&&EditorApplication.timeSinceStartup>=next){
   Check(control.CurrentTime>4.3f,"actual mouse Play advances timeline");
   Check(control.SetPlaying(false),"pause after actual mouse Play");Write("mouse-pass.txt","MOUSE_SELECT_AND_PLAY_PASS");stage=8;
  }
  if(stage==8&&File.Exists(Path.Combine(Out,"finish.go"))){
   Check(baseline.SequenceEqual(Hashes()),"exact source bytes before return");Write("runtime-final.json",JsonUtility.ToJson(report,true));stage=9;EditorApplication.ExitPlaymode();
  }
  if(stage==9&&returned==1&&!EditorApplication.isPlayingOrWillChangePlaymode){
   Pipeline();Restore();Check(EditorSettings.enterPlayModeOptionsEnabled==oldEnabled&&EditorSettings.enterPlayModeOptions==oldOptions,"play settings restored");Check(!SceneManager.GetActiveScene().isDirty&&baseline.SequenceEqual(Hashes()),"exact source and saved scene after return");
   var s=UnityEngine.Object.FindObjectOfType<HprMechanicalClipPreview>();Check(s!=null&&s.editorPreview.activeSelf&&s.modelPrefab!=null&&s.clips.Length==5,"original preview and references restored");
   Write("source-after.sha256",string.Join("\n",Hashes()));Write("result.txt","HPR_LIFTPOD_PLAY_PASS "+Mode);EditorApplication.update-=Tick;EditorApplication.Exit(0);
  }
 }catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError("HPR_LIFTPOD_PLAY_FAIL "+e);Restore();EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
