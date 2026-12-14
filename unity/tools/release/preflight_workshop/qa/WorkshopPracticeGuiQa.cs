#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using HPR.PreflightWorkshop;
public static class WorkshopPracticeGuiQa {
 const string Name="GraphicalPractice",Root="Assets/HPRPreflightWorkshop_GraphicalPractice";
 const string Problem=Root+"/Problem/Training.controller",MaterialPath=Root+"/Problem/Training.mat";
 static string Out=>Environment.GetEnvironmentVariable("HPR_PRACTICE_OUT");
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static HprWorkshopWindow w;static int stage;static double deadline,next;static string[] baseline,repaired;
 static bool Stable=>!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&!EditorApplication.isPlayingOrWillChangePlaymode;
 static T Get<T>(string field)=>(T)typeof(HprWorkshopWindow).GetField(field,Flags).GetValue(w);
 static void Check(bool yes,string m){if(!yes)throw new InvalidOperationException(m);}
 static bool Has(string f)=>File.Exists(Path.Combine(Out,f));
 static void Write(string f,string s){using(var x=new StreamWriter(new FileStream(Path.Combine(Out,f),FileMode.CreateNew)))x.WriteLine(s);}
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
 .Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/ProjectSettings.asset","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset"})
 .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+"="+Convert.ToBase64String(h.ComputeHash(f));}).ToArray();
 static void Advance(int s){stage=s;next=EditorApplication.timeSinceStartup+.6;w.Focus();w.Repaint();}
 public static void Run(){try{
  Check(!Application.isBatchMode&&Application.dataPath==Out+"/project/Assets"&&Stable&&!Directory.Exists(Root),"exact fresh GUI practice");
  Check(HprWorkshop.Create(Name)==Root,"actual teaching assets");
  HprWorkshopWindow.Open();w=EditorWindow.GetWindow<HprWorkshopWindow>();w.position=new Rect(60,55,1360,1000);
  typeof(HprWorkshopWindow).GetField("suffix",Flags).SetValue(w,Name);
  baseline=Hashes();Write("baseline.sha256",string.Join("\n",baseline));
  deadline=EditorApplication.timeSinceStartup+420;Advance(0);EditorApplication.update+=Tick;
 }catch(Exception e){Fail(e);}}
 static void Tick(){try{
  Check(EditorApplication.timeSinceStartup<deadline,"native GUI timeout");
  if(!Stable||EditorApplication.timeSinceStartup<next)return;
  if(stage==0){Write("ready.txt","Native Workshop ready");stage=1;return;}
  if(stage==1&&Has("review-sent.txt")&&Get<WorkshopResult>("last")!=null&&!Get<bool>("busy")&&!Get<bool>("stale")){
   var r=Get<WorkshopResult>("last");Check(!r.incomplete&&r.practiceAvailable&&r.expectedCasesObserved&&!r.practiceCompleted&&r.animationPractice=="REPAIR_REQUIRED"&&r.materialPractice=="REPAIR_REQUIRED","initial practice result");
   Check(baseline.SequenceEqual(Hashes()),"initial review changed nothing");Write("initial-review.json",JsonUtility.ToJson(r,true));
   Selection.activeObject=null;Advance(2);return;
  }
  if(stage==2){Write("review-ready.txt","Two original problems visible");stage=3;return;}
  if(stage==3&&Has("select-sent.txt")&&Selection.activeObject!=null){
   Check(AssetDatabase.GetAssetPath(Selection.activeObject)==Problem,"actual selected Problem controller");Check(baseline.SequenceEqual(Hashes()),"selection saved nothing");
   Write("selected.txt",Problem);Advance(4);return;
  }
  if(stage==4){
   // Test-only API simulates the exact manual repair steps in these newly
   // generated disposable assets. No edits to vendor or external assets.
   var c=AssetDatabase.LoadAssetAtPath<AnimatorController>(Problem);
   var t=c.layers[0].stateMachine.states.Single(s=>s.state.name=="Waiting").state.transitions.Single();
   t.conditions=t.conditions.Where(x=>x.mode==AnimatorConditionMode.If).ToArray();
   EditorUtility.SetDirty(t);EditorUtility.SetDirty(c);AssetDatabase.SaveAssetIfDirty(c);
   var m=AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
   m.shader=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Reference/Training.mat").shader;EditorUtility.SetDirty(m);AssetDatabase.SaveAssetIfDirty(m);
   repaired=Hashes();
   Check(baseline.Length==repaired.Length,"same saved paths");
   var changed=baseline.Zip(repaired,(a,b)=>a==b?"":b.Split('=')[0]).Where(x=>x!="").OrderBy(x=>x).ToArray();
   Check(changed.SequenceEqual(new[]{Problem,MaterialPath}.OrderBy(x=>x)),"only exact two own Problem payloads changed");
   Write("repaired.sha256",string.Join("\n",repaired));Advance(5);return;
  }
  if(stage==5){Write("repair-ready.txt","Both private Problem assets saved by test harness; actual fresh review required");stage=6;return;}
  if(stage==6&&Has("recheck-sent.txt")&&Get<WorkshopResult>("last")!=null&&!Get<bool>("busy")&&!Get<bool>("stale")){
   var r=Get<WorkshopResult>("last");Check(!r.incomplete&&r.practiceAvailable&&r.practiceCompleted&&!r.expectedCasesObserved&&r.animationPractice=="PASS"&&r.materialPractice=="PASS","actual repaired review");
   Check(repaired.SequenceEqual(Hashes()),"repaired review saved nothing");Write("repaired-review.json",JsonUtility.ToJson(r,true));Advance(7);return;
  }
  if(stage==7){Write("recheck-ready.txt","Actual Practice complete");stage=8;return;}
  if(stage==8&&Has("finish.go")){
   Check(repaired.SequenceEqual(Hashes()),"final saved files unchanged by review");Write("result.txt","HPR_WORKSHOP_PRACTICE_GUI_PASS");EditorApplication.update-=Tick;w.Close();EditorApplication.Exit(0);
  }
 }catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError(e);try{Write("failure.txt",e.ToString());}catch{}EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
