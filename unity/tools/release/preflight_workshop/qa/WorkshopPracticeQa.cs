#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using HPR.PreflightWorkshop;
public static class WorkshopPracticeQa {
 const string Name="PrivatePractice",Root="Assets/HPRPreflightWorkshop_PrivatePractice";
 static string Out=>Environment.GetEnvironmentVariable("HPR_PRACTICE_OUT");
 static string ControllerPath(string v)=>Root+"/"+v+"/Training.controller";
 static string MaterialPath(string v)=>Root+"/"+v+"/Training.mat";
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Guard(){Check(Application.isBatchMode&&Application.dataPath==Out+"/project/Assets","isolated fixture only");}
 static void Write(string file,string text){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,file),FileMode.CreateNew)))w.WriteLine(text);}
 static string Hash(string p){using(var h=SHA256.Create())using(var f=File.OpenRead(p))return Convert.ToBase64String(h.ComputeHash(f));}
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
  .Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/ProjectSettings.asset","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset"})
  .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>p+"="+Hash(p)).ToArray();
 static AnimatorController Controller(string v)=>AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath(v));
 static AnimatorState Waiting(AnimatorController c)=>c.layers[0].stateMachine.states.Single(s=>s.state.name=="Waiting").state;
 static AnimatorState Ready(AnimatorController c)=>c.layers[0].stateMachine.states.Single(s=>s.state.name=="Ready").state;
 static AnimatorStateTransition Transition(AnimatorController c)=>Waiting(c).transitions.Single();
 static Material Material(string v)=>AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(v));
 static void Save(AnimatorController c,AnimatorStateTransition t){EditorUtility.SetDirty(t);EditorUtility.SetDirty(c);AssetDatabase.SaveAssetIfDirty(c);}
 static void Save(Material m){
  // URP may dirty the imported material again during its own migration.
  // This is private fixture preparation, not a change to the buyer's read-only audit.
  var path=AssetDatabase.GetAssetPath(m);EditorUtility.SetDirty(m);AssetDatabase.SaveAssetIfDirty(m);
  var saved=AssetDatabase.LoadAssetAtPath<Material>(path);
  if(EditorUtility.IsDirty(saved)||AssetDatabase.LoadAllAssetsAtPath(path).Any(x=>x!=null&&EditorUtility.IsDirty(x)))
   AssetDatabase.SaveAssetIfDirty(saved);
 }
 static WorkshopResult Read(string label) {
  var before=Hashes();var r=HprWorkshop.Review(Name);
  Check(before.SequenceEqual(Hashes()),"review saved nothing: "+label);
  Write(label+".json",JsonUtility.ToJson(r,true));
  return r;
 }
 static void State(WorkshopResult r,string a,string m,bool complete){
  Check(!r.incomplete&&r.practiceAvailable&&r.animationPractice==a&&r.materialPractice==m&&r.practiceCompleted==complete,
    "actual practice mismatch: "+r.reason+" | "+r.practiceReason+" | "+r.animationPractice+" "+r.materialPractice);
 }
 public static void Export(){
  Guard();var p=Environment.GetEnvironmentVariable("HPR_PRACTICE_ARCHIVE");
  Check(Path.IsPathRooted(p)&&!File.Exists(p),"new archive only");
  AssetDatabase.ExportPackage("Assets/HPRProjectPreflightSuite",p,ExportPackageOptions.Recurse);
  Check(File.Exists(p)&&new FileInfo(p).Length>2000,"native archive");
  Write("export-result.txt","HPR_WORKSHOP_PRACTICE_NATIVE_EXPORT_PASS");
 }
 public static void Fresh(){
  Guard();Check(!Directory.Exists(Root),"fresh generated fixture");
  Check(HprWorkshop.Create(Name)==Root,"actual generator");
  var initial=Read("initial");State(initial,"REPAIR_REQUIRED","REPAIR_REQUIRED",false);
  Check(initial.expectedCasesObserved,"old comparison preserved");
  var c=Controller("Problem");var t=Transition(c);var m=Material("Problem");var reference=Material("Reference");
  var savedRef=Directory.GetFiles(Root+"/Reference","*").OrderBy(x=>x).Select(Hash).ToArray();
  var initialConditions=t.conditions;
  t.conditions=initialConditions.Where(x=>x.mode==AnimatorConditionMode.If).ToArray();Save(c,t);
  bool rejected=false;try{HprWorkshop.SelectReviewedExample(initial,Name,HprWorkshop.Problem,"Training.controller");}catch(InvalidOperationException){rejected=true;}
  Check(rejected,"stale baseline selection refused");
  State(Read("animation-only"),"PASS","REPAIR_REQUIRED",false);
  m.shader=reference.shader;Save(m);
  var both=Read("both-repaired");State(both,"PASS","PASS",true);Check(!both.expectedCasesObserved,"separate original comparison identity");
  HprWorkshop.SelectReviewedExample(both,Name,HprWorkshop.Problem,"Training.mat");
  Check(AssetDatabase.GetAssetPath(Selection.activeObject)==MaterialPath("Problem"),"current reviewed source selected");
  Controls(c,t,m,reference,savedRef);
 }
 static void Controls(AnimatorController c,AnimatorStateTransition t,Material m,Material reference,string[] savedRef){
  var goodCondition=t.conditions;
  t.conditions=new[]{new AnimatorCondition{mode=AnimatorConditionMode.IfNot,parameter="Ready",threshold=0}};Save(c,t);
  var wrong=Read("wrong-condition");State(wrong,"NOT_MATCHED","PASS",false);Check(wrong.animationProblem.definiteFindings==0,"no-findings false-pass counterexample");
  t.conditions=goodCondition;Save(c,t);
  // Missing transition is not a valid repair even if the scanner has no definite finding.
  var waiting=Waiting(c);var target=Ready(c);waiting.RemoveTransition(t);EditorUtility.SetDirty(waiting);EditorUtility.SetDirty(c);AssetDatabase.SaveAssetIfDirty(c);
  var missing=Read("deleted-transition");State(missing,"NOT_MATCHED","PASS",false);Check(missing.animationProblem.transitionsChecked==0,"missing required transition");
  t=waiting.AddTransition(target);t.hasExitTime=false;t.AddCondition(AnimatorConditionMode.If,0,"Ready");EditorUtility.SetDirty(waiting);Save(c,t);
  var alternative=Shader.Find("HPR/PreflightWorkshop/ReferenceColor");
  Check(alternative!=null&&alternative!=reference.shader,"different existing shader");
  m.shader=alternative;Save(m);
  State(Read("different-shader"),"PASS","NOT_MATCHED",false);
  m.shader=reference.shader;Save(m);
  var rc=Controller("Reference");var rt=Transition(rc);var refConditions=rt.conditions;
  rt.conditions=new[]{new AnimatorCondition{mode=AnimatorConditionMode.IfNot,parameter="Ready",threshold=0}};Save(rc,rt);
  var badReference=Read("altered-reference");Check(!badReference.incomplete&&!badReference.practiceAvailable&&!badReference.practiceCompleted,"changed positive reference refuses completion");
  rt.conditions=refConditions;Save(rc,rt);
  var extra=Root+"/Problem/ExtraPracticeWitness.txt";Check(!File.Exists(extra),"owned test file");
  File.WriteAllText(extra,"private test only");AssetDatabase.ImportAsset(extra,ImportAssetOptions.ForceSynchronousImport);
  var additional=Read("extra-asset");Check(!additional.incomplete&&!additional.practiceAvailable&&!additional.practiceCompleted,"additional asset invalidates practice scope");
  Check(AssetDatabase.DeleteAsset(extra),"remove only isolated QA witness");
  EditorUtility.SetDirty(t);
  var dirty=Read("dirty-subasset");Check(dirty.incomplete&&!dirty.practiceCompleted,"dirty subasset refused");
  Save(c,t);
  var final=Read("final");State(final,"PASS","PASS",true);
  Check(savedRef.SequenceEqual(Directory.GetFiles(Root+"/Reference","*").OrderBy(x=>x).Select(Hash)),"reference restored exactly");
  Write("saved-final.sha256",string.Join("\n",Hashes()));
  Write("fresh-result.txt","HPR_WORKSHOP_PRACTICE_FRESH_PASS "+Application.unityVersion+" "+final.pipeline);
 }
 public static void ResumeUrp(){
  Guard();
  var r=Read("reopened-after-first-shader-save");State(r,"PASS","PASS",true);
  Check(r.pipeline=="URP","actual active URP");
  var c=Controller("Problem");var t=Transition(c);var m=Material("Problem");var reference=Material("Reference");
  var savedRef=Directory.GetFiles(Root+"/Reference","*").OrderBy(x=>x).Select(Hash).ToArray();
  Controls(c,t,m,reference,savedRef);
 }
 public static void Reopen(){
  Guard();var before=Hashes();
  Check(File.ReadAllLines(Path.Combine(Out,"saved-final.sha256")).SequenceEqual(before),"exact saved practice reopened");
  var r=Read("reopened");State(r,"PASS","PASS",true);
  Check(before.SequenceEqual(Hashes()),"reopened review saved nothing");
  Write("reopen-result.txt","HPR_WORKSHOP_PRACTICE_REOPEN_PASS "+Application.unityVersion);
 }
 public static void Upgrade(){
  Guard();var r=Read("upgrade-repaired");State(r,"PASS","PASS",true);
  Write("upgrade-result.txt","HPR_WORKSHOP_PRACTICE_EXISTING_REPAIRS_PASS "+Application.unityVersion);
 }
}
#endif
