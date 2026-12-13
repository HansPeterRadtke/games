#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Playables;
using HPR.MechanicalPreview;
public static class FastPlayQa {
 const string Root="Assets/HPRLiftpodUnityReview", ScenePath=Root+"/LiftpodReview.unity";
 static string Out=>Environment.GetEnvironmentVariable("HPR_FASTPLAY_OUT");
 static readonly object DomainToken=new object(); static object original;
 static int stage,cycle,entered,returned,modeIndex;
 static double deadline,after;
 static bool oldEnabled,captured; static EnterPlayModeOptions oldOptions;
 static string[] baseline;
 static HprMechanicalClipPreview control;
 static GameObject priorModel;
 static readonly EnterPlayModeOptions[] Modes={EnterPlayModeOptions.DisableDomainReload,EnterPlayModeOptions.DisableDomainReload|EnterPlayModeOptions.DisableSceneReload};
 [Serializable] public class Node { public string name,parent,path; public Vector3 position,scale;public Quaternion rotation;}
 [Serializable] public class Pose {public string clip;public float time;public Node[] nodes;}
 [Serializable] public class Cycle {public int number,flags,enteredCount,returnedCount; public bool staticDomainPreserved; public List<Pose> poses=new List<Pose>();}
 [Serializable] public class Report {public string unity,pipeline;public int clips,renderers,materials,missingMaterials,unsupportedShaders;public string[] shaders;public List<Cycle> cycles=new List<Cycle>();}
 static Report report;
 static Cycle row;
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string name,string text){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,name),FileMode.CreateNew)))w.WriteLine(text);}
 static string[] Hashes()=>Directory.GetFiles(Root,"*",SearchOption.AllDirectories).Concat(new[]{Root+".meta","Packages/manifest.json","Packages/packages-lock.json"}).OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+" "+BitConverter.ToString(h.ComputeHash(f));}).ToArray();
 static void Changed(PlayModeStateChange x){if(x==PlayModeStateChange.EnteredPlayMode)entered++;if(x==PlayModeStateChange.EnteredEditMode)returned++;}
 static void Restore(){EditorApplication.playModeStateChanged-=Changed;if(captured){EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;captured=false;}}
 static void Take(){var go=control.ActiveModel;Check(go!=null,"live model");row.poses.Add(new Pose{clip=control.clips[control.Selected].name,time=control.CurrentTime,nodes=go.GetComponentsInChildren<Transform>(true).Select(t=>new Node{name=t.name,parent=t.parent==null?"":t.parent.name,path=AnimationUtility.CalculateTransformPath(t,go.transform),position=t.localPosition,rotation=t.localRotation,scale=t.localScale}).ToArray()});}
 static void StartCycle(){
  Check(!EditorApplication.isPlayingOrWillChangePlaymode,"edit state before cycle");
  Check(baseline.SequenceEqual(Hashes()),"saved files unchanged before cycle");
  modeIndex=cycle/3;EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=Modes[modeIndex];
  Check((EditorSettings.enterPlayModeOptions&EnterPlayModeOptions.DisableDomainReload)!=0,"actual disabled domain flag");
  row=new Cycle{number=cycle+1,flags=(int)Modes[modeIndex],staticDomainPreserved=ReferenceEquals(original,DomainToken)};
  stage=1;EditorApplication.EnterPlaymode();
 }
 public static void Run(){try{
  Check(!Application.isBatchMode&&Directory.Exists(Out)&&Application.dataPath==Out+"/project/Assets","isolated graphical buyer");
  var p=GraphicsSettings.currentRenderPipeline;Check(p!=null&&p.GetType().FullName=="UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset","active URP");
  var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);Check(scene.isLoaded&&!scene.isDirty,"saved original scene");
  baseline=Hashes();Write("source-before.sha256",string.Join("\n",baseline));
  oldEnabled=EditorSettings.enterPlayModeOptionsEnabled;oldOptions=EditorSettings.enterPlayModeOptions;captured=true;
  original=DomainToken;report=new Report{unity=Application.unityVersion,pipeline="urp"};
  deadline=EditorApplication.timeSinceStartup+480;EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;StartCycle();
 }catch(Exception e){Fail(e);}}
 static void Tick(){try{
  Check(EditorApplication.timeSinceStartup<deadline,"fast play deadline");Check(ReferenceEquals(original,DomainToken),"same static domain through every cycle");
  if(stage==1&&entered==cycle+1&&EditorApplication.isPlaying){
   control=UnityEngine.Object.FindObjectOfType<HprMechanicalClipPreview>();if(control==null||control.ActiveModel==null)return;
   Check(control.Selected==0&&!control.Playing&&!control.editorPreview.activeSelf,"fresh paused initialized preview on every entry");
   Check(priorModel==null,"previous play session instance destroyed");
   Check(control.transform.childCount==2,"exact original preview plus one active live model");
   var rr=control.ActiveModel.GetComponentsInChildren<Renderer>(true);var mats=rr.SelectMany(x=>x.sharedMaterials).ToArray();var unique=mats.Where(x=>x!=null).Distinct().ToArray();
   report.clips=control.clips.Length;report.renderers=rr.Length;report.materials=unique.Length;report.missingMaterials=mats.Count(x=>x==null);report.unsupportedShaders=unique.Count(m=>m.shader==null||!m.shader.isSupported||m.shader.name=="Hidden/InternalErrorShader");report.shaders=unique.Select(x=>x.shader.name).Distinct().OrderBy(x=>x).ToArray();
   Check(report.clips==5&&report.renderers==504&&report.materials==8&&report.missingMaterials==0&&report.unsupportedShaders==0,"exact supported materials and clips");
   foreach(int i in new[]{0,3,1,4,2,0}){Check(control.SelectClip(i)&&control.Selected==i&&!control.Playing,"switch resets and pauses");Check(control.Seek(4.266666889190674f),"seek exact key");Take();}
   Check(control.SelectClip(2)&&control.Seek(4.266666889190674f)&&control.SetPlaying(true),"play before exit");
   after=EditorApplication.timeSinceStartup+.5;stage=2;
  }
  if(stage==2&&EditorApplication.timeSinceStartup>=after){
   Check(control.Playing&&control.CurrentTime>4.3f,"actual update advances time");
   // Deliberately leave play while actively running, not after tidy manual pause.
   priorModel=control.ActiveModel;
   Check(baseline.SequenceEqual(Hashes()),"source unchanged during play");
   row.enteredCount=entered;stage=3;EditorApplication.ExitPlaymode();
  }
  if(stage==3&&returned==cycle+1&&!EditorApplication.isPlayingOrWillChangePlaymode){
   Check(priorModel==null,"previous runtime instance gone after return");
   Check(!SceneManager.GetActiveScene().isDirty&&baseline.SequenceEqual(Hashes()),"saved original unchanged after return");
   var c=UnityEngine.Object.FindObjectOfType<HprMechanicalClipPreview>();
   Check(c!=null&&c.editorPreview!=null&&c.editorPreview.activeSelf&&c.transform.childCount==1,"only editor preview restored after return");
   Check(c.ActiveModel==null&&!c.Playing&&c.Selected==-1,"no stale runtime graph state");
   row.returnedCount=returned;report.cycles.Add(row);cycle++;
   Write("cycle-"+cycle+".json",JsonUtility.ToJson(row,true));
   if(cycle==6){
    Restore();Check(EditorSettings.enterPlayModeOptionsEnabled==oldEnabled&&EditorSettings.enterPlayModeOptions==oldOptions,"settings restored");
    Write("runtime.json",JsonUtility.ToJson(report,true));Write("source-after.sha256",string.Join("\n",Hashes()));Write("result.txt","HPR_LIFTPOD_FAST_PLAY_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);return;
   }
   stage=4;after=EditorApplication.timeSinceStartup+.3;
  }
  if(stage==4&&EditorApplication.timeSinceStartup>=after)StartCycle();
 }catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError("HPR_FAST_PLAY_FAIL "+e);try{Write("failure.txt",e.ToString());}catch{}Restore();EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
