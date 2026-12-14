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
public static class WorkshopManualPracticeQa {
 const string Name="ManualPractice",Root="Assets/HPRPreflightWorkshop_ManualPractice";
 const string Problem=Root+"/Problem/Training.controller",MaterialPath=Root+"/Problem/Training.mat";
 static string Out=>Environment.GetEnvironmentVariable("HPR_MANUAL_OUT");
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static HprWorkshopWindow w;static EditorWindow animator,inspector;
 static AnimatorStateTransition expected;
 static int stage;static double next,deadline;
 static string[] baseline,afterAnimator,afterMaterial;
 static bool Stable=>!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&!EditorApplication.isPlayingOrWillChangePlaymode;
 static bool Has(string f)=>File.Exists(Path.Combine(Out,f));
 static T Get<T>(string field)=>(T)typeof(HprWorkshopWindow).GetField(field,Flags).GetValue(w);
 static void Check(bool yes,string m){if(!yes)throw new InvalidOperationException(m);}
 static void Write(string f,string s){using(var x=new StreamWriter(new FileStream(Path.Combine(Out,f),FileMode.CreateNew)))x.WriteLine(s);}
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
 .Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/ProjectSettings.asset","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset"})
 .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+"="+Convert.ToBase64String(h.ComputeHash(f));}).ToArray();
 static string[] Changed(string[] a,string[] b){
  Check(a.Length==b.Length,"same saved file count");
  Check(a.Select(x=>x.Split('=')[0]).SequenceEqual(b.Select(x=>x.Split('=')[0])),"same saved paths");
  return a.Zip(b,(x,y)=>x==y?"":y.Split('=')[0]).Where(x=>x!="").OrderBy(x=>x).ToArray();
 }
 static void Step(int s){stage=s;next=EditorApplication.timeSinceStartup+.8;}
 static void ShowWorkshop(){w.Show();w.position=new Rect(60,55,1360,1000);w.Focus();w.Repaint();}
 static void Arrange(){
  animator=Resources.FindObjectsOfTypeAll<EditorWindow>().FirstOrDefault(x=>x.GetType().Name=="AnimatorControllerTool");
  Check(animator!=null,"native Animator window");animator.Show();animator.position=new Rect(50,55,1170,1000);
  inspector.ShowUtility();inspector.position=new Rect(1230,55,650,1000);inspector.Repaint();animator.Focus();animator.Repaint();
 }
 public static void Run(){try{
  Check(!Application.isBatchMode&&Application.dataPath==Out+"/project/Assets"&&Stable&&!Directory.Exists(Root),"exact fresh disposable project");
  Check(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline==null,"actual built-in pipeline");
  Check(HprWorkshop.Create(Name)==Root,"actual teaching assets");
  HprWorkshopWindow.Open();w=EditorWindow.GetWindow<HprWorkshopWindow>();ShowWorkshop();
  typeof(HprWorkshopWindow).GetField("suffix",Flags).SetValue(w,Name);
  var type=typeof(EditorWindow).Assembly.GetType("UnityEditor.InspectorWindow");Check(type!=null,"native Inspector");
  inspector=(EditorWindow)ScriptableObject.CreateInstance(type);inspector.titleContent=new GUIContent("Inspector");
  baseline=Hashes();Write("baseline.sha256",string.Join("\n",baseline));deadline=EditorApplication.timeSinceStartup+540;Step(0);EditorApplication.update+=Tick;
 }catch(Exception e){Fail(e);}}
 static void Tick(){try{
  Check(EditorApplication.timeSinceStartup<deadline,"native manual workflow timeout");
  if(!Stable||EditorApplication.timeSinceStartup<next)return;
  if(stage==0){Write("ready.txt","Workshop ready");Step(1);return;}
  if(stage==1&&Has("review-sent.txt")&&Get<WorkshopResult>("last")!=null&&!Get<bool>("busy")&&!Get<bool>("stale")){
   var r=Get<WorkshopResult>("last");Check(!r.incomplete&&r.practiceAvailable&&r.expectedCasesObserved&&r.animationPractice=="REPAIR_REQUIRED"&&r.materialPractice=="REPAIR_REQUIRED","initial GUI review");
   Check(baseline.SequenceEqual(Hashes()),"review saved nothing");Write("initial-review.json",JsonUtility.ToJson(r,true));
   Step(2);return;
  }
  if(stage==2){Write("select-ready.txt","Select Problem controller through actual Workshop button");Step(3);return;}
  if(stage==3&&Has("select-sent.txt")&&AssetDatabase.GetAssetPath(Selection.activeObject)==Problem){
   var c=Selection.activeObject as AnimatorController;Check(c!=null,"selected controller");expected=c.layers[0].stateMachine.states.Single(x=>x.state.name=="Waiting").state.transitions.Single();
   Check(expected.conditions.Length==2&&expected.conditions[1].mode==AnimatorConditionMode.IfNot,"exact condition to remove");Check(baseline.SequenceEqual(Hashes()),"selection read only");
   Check(AssetDatabase.OpenAsset(c),"native Animator opened");Step(4);return;
  }
  if(stage==4){Arrange();Step(5);return;}
  if(stage==5){Write("graph-ready.txt","Click actual Waiting-to-Ready graph edge");Step(6);return;}
  if(stage==6&&Has("graph-sent.txt")&&Selection.activeObject==expected){Check(baseline.SequenceEqual(Hashes()),"transition selection read only");Step(7);return;}
  if(stage==7){Write("condition-ready.txt","Remove the contradictory false condition using native Inspector");Step(8);return;}
  if(stage==8&&Has("condition-sent.txt")&&expected.conditions.Length==1){
   Check(expected.conditions[0].parameter=="Ready"&&expected.conditions[0].mode==AnimatorConditionMode.If,"actual GUI condition edit");
   Write("condition-edited.txt","Remaining Ready=true");Step(9);return;
  }
  if(stage==9){Write("save-animation-ready.txt","Save project using native menu");Step(10);return;}
  if(stage==10&&Has("save-animation-sent.txt")){
   var r=HprWorkshop.Review(Name);if(r.incomplete||r.animationPractice!="PASS")return;
   afterAnimator=Hashes();Check(Changed(baseline,afterAnimator).SequenceEqual(new[]{Problem}),"only saved Problem controller changed");
   Write("animation-review.json",JsonUtility.ToJson(r,true));Write("animation-saved.sha256",string.Join("\n",afterAnimator));
   ShowWorkshop();Step(11);return;
  }
  if(stage==11){Write("middle-ready.txt","Refresh Workshop review");Step(12);return;}
  if(stage==12&&Has("middle-sent.txt")&&Get<WorkshopResult>("last")!=null&&!Get<bool>("busy")&&!Get<bool>("stale")){
   var r=Get<WorkshopResult>("last");if(r.animationPractice!="PASS"||r.materialPractice!="REPAIR_REQUIRED")return;
   Check(afterAnimator.SequenceEqual(Hashes()),"middle review read only");Write("middle-review.json",JsonUtility.ToJson(r,true));Step(13);return;
  }
  if(stage==13){Write("material-select-ready.txt","Select generated Problem material using Workshop");Step(14);return;}
  if(stage==14&&Has("material-select-sent.txt")&&AssetDatabase.GetAssetPath(Selection.activeObject)==MaterialPath){
   Check(Selection.activeObject is Material m&&m.shader.name=="Hidden/InternalErrorShader","actual error shader selected");
   inspector.ShowUtility();inspector.position=new Rect(650,55,1100,1050);inspector.Focus();inspector.Repaint();Step(15);return;
  }
  if(stage==15){Write("shader-ready.txt","Use native shader dropdown to select Standard");Step(16);return;}
  if(stage==16&&Has("shader-sent.txt")){
   var m=AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
   if(m==null||m.shader==null||m.shader.name!="Standard")return;
   Write("shader-edited.txt","Actual GUI shader set to Standard");Step(17);return;
  }
  if(stage==17){Write("save-material-ready.txt","Save material using native menu");Step(18);return;}
  if(stage==18&&Has("save-material-sent.txt")){
   var r=HprWorkshop.Review(Name);if(r.incomplete||!r.practiceCompleted)return;
   afterMaterial=Hashes();Check(Changed(afterAnimator,afterMaterial).SequenceEqual(new[]{MaterialPath}),"only Problem material changed");
   Check(Changed(baseline,afterMaterial).SequenceEqual(new[]{Problem,MaterialPath}.OrderBy(x=>x)),"exact two saved edits");
   Write("material-review.json",JsonUtility.ToJson(r,true));Write("material-saved.sha256",string.Join("\n",afterMaterial));
   ShowWorkshop();Step(19);return;
  }
  if(stage==19){Write("final-review-ready.txt","Review both saved repairs");Step(20);return;}
  if(stage==20&&Has("final-review-sent.txt")&&Get<WorkshopResult>("last")!=null&&!Get<bool>("busy")&&!Get<bool>("stale")){
   var r=Get<WorkshopResult>("last");if(!r.practiceCompleted)return;
   Check(afterMaterial.SequenceEqual(Hashes()),"final review saved nothing");
   Write("final-review.json",JsonUtility.ToJson(r,true));Step(21);return;
  }
  if(stage==21){Write("complete-ready.txt","Both native GUI repairs verified");Step(22);return;}
  if(stage==22&&Has("finish.go")){
   Check(afterMaterial.SequenceEqual(Hashes()),"saved files unchanged");Write("result.txt","HPR_WORKSHOP_MANUAL_NATIVE_GUI_PASS");EditorApplication.update-=Tick;inspector.Close();w.Close();EditorApplication.Exit(0);}
 }catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError(e);try{Write("failure.txt",e.ToString());}catch{}EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
