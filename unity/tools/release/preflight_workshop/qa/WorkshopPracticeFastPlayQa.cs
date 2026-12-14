#if UNITY_EDITOR && UNITY_6000_6_OR_NEWER
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using HPR.PreflightWorkshop;
using HPR.ProjectPreflight;
public static class WorkshopPracticeFastPlayQa {
 const string Name="FastPlayIdentity",Root="Assets/HPRPreflightWorkshop_FastPlayIdentity",P=Root+"/Problem/Training.controller",Sentinel=Root+"/Reference/Training.mat";
 const string ScenePath="Assets/HprPrivateLifecycleScene.unity";
 static string Out=>Environment.GetEnvironmentVariable("HPR_COMBINED_IDENTITY_OUT");
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static readonly object DomainToken=new object(); static object original;
 static HprProjectPreflightWindow combined;static HprWorkshopWindow workshop;
 static HprProjectPreflightReport priorCombined;static WorkshopResult priorWorkshop;
 static int stage,cycle,entered,returned,checks;static double deadline,next;
 static bool captured,oldEnabled;static EnterPlayModeOptions oldOptions;
 static string[] baseline;
 static string sourceGuid,reviewIdentity;
 static readonly Dictionary<string,string> identities=new Dictionary<string,string>();
 static bool CompletedFixture=>cycle==6||cycle%2==1;
 static string WorkshopName=>CompletedFixture?"PrivatePractice":Name;
 static string WorkshopPath=>HprWorkshop.Folder(WorkshopName)+"/Problem/Training.controller";
 static Report report;
 static readonly EnterPlayModeOptions[] Modes={EnterPlayModeOptions.DisableDomainReload,EnterPlayModeOptions.DisableDomainReload|EnterPlayModeOptions.DisableSceneReload};
 [Serializable] public class Row {public int number,flags,enteredCount,returnedCount; public bool sameDomain,playRefused,returnRefused,freshCombined,freshWorkshop,unchangedSavedFiles;public string sourceGuid,reviewIdentity,workshopSuffix,workshopGuid;public bool practiceCompleted;}
 [Serializable] public class Report {public string unity,pipeline,sourceGuid,reviewIdentity,brokenIdentity,repairedIdentity;public int checks;public bool settingsRestored;public List<Row> cycles=new List<Row>();}
 static Row row;
 static bool Stable=>!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&!EditorApplication.isPlayingOrWillChangePlaymode;
 static void Check(bool v,string m){checks++;if(!v)throw new InvalidOperationException("Cycle "+(cycle+1)+": "+m);}
 static void Write(string name,string text){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,name),FileMode.CreateNew)))w.WriteLine(text);}
 static X Get<X>(EditorWindow w,string n)=>(X)w.GetType().GetField(n,Flags).GetValue(w);
 static void Set(EditorWindow w,string n,object v)=>w.GetType().GetField(n,Flags).SetValue(w,v);
 static object Invoke(EditorWindow w,string n,params object[] args)=>w.GetType().GetMethod(n,Flags).Invoke(w,args);
 static bool Current=>(bool)combined.GetType().GetProperty("CurrentAudit",Flags).GetValue(combined);
 static string Selected()=>Selection.activeObject==null?"":AssetDatabase.GetAssetPath(Selection.activeObject);
 static void SentinelSelect()=>Selection.activeObject=AssetDatabase.LoadMainAssetAtPath(Sentinel);
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
 .Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json"})
 .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+"="+Convert.ToBase64String(h.ComputeHash(f));}).ToArray();
 static void Pipeline(){var p=GraphicsSettings.currentRenderPipeline;Check(p!=null&&p.GetType().Name=="UniversalRenderPipelineAsset"&&AssetDatabase.GetAssetPath(p)=="Assets/HprWorkshopPrivateUrp/Pipeline.asset","actual active URP");}
 static void Changed(PlayModeStateChange x){if(x==PlayModeStateChange.EnteredPlayMode)entered++;if(x==PlayModeStateChange.EnteredEditMode)returned++;}
 static void Restore(){EditorApplication.playModeStateChanged-=Changed;if(captured){EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;captured=false;}}
 static void CheckReview(){
  var r=Get<WorkshopResult>(workshop,"last");
  Check(r!=null&&!r.incomplete&&r.practiceAvailable&&r.pipeline=="URP"&&!Get<bool>(workshop,"stale")&&!Get<bool>(workshop,"busy"),"current actual URP paired review");
  Check(r.practiceCompleted==CompletedFixture&&r.expectedCasesObserved!=CompletedFixture,"exact expected practice completion state");
  Check(r.animationPractice==(CompletedFixture?"PASS":"REPAIR_REQUIRED")&&r.materialPractice==(CompletedFixture?"PASS":"REPAIR_REQUIRED"),"both exact practice checks");
  Check(r.animationProblem.definiteFindings==(CompletedFixture?0:1)&&r.animationReference.definiteFindings==0&&r.renderingProblem.definiteFailures==(CompletedFixture?0:1)&&r.renderingReference.definiteFailures==0,"actual paired findings");
  Check(!string.IsNullOrEmpty(r.savedIdentity),"saved review identity");
  if(!identities.ContainsKey(WorkshopName))identities.Add(WorkshopName,r.savedIdentity);
  reviewIdentity=identities[WorkshopName];Check(r.savedIdentity==reviewIdentity,"same exact fixture saved identity");
 }
 static void CheckCombined(){
  var r=Get<HprProjectPreflightReport>(combined,"last");
  Check(Current&&r!=null&&r.animator.findings.Any(x=>x.asset==P&&x.rule=="UNSATISFIABLE_TRANSITION_CONDITIONS"),"current actual combined finding");
  Check(Get<Dictionary<string,string>>(combined,"savedNavigation").ContainsKey(P),"saved source identity captured");
  Check(r.rendering.findings.Any(x=>x.assetPath==Root+"/Problem/Training.mat"&&x.code=="BROKEN_SHADER_REFERENCE"),"actual combined material finding");
 }
 static void Allow(){
  CheckCombined();CheckReview();
  SentinelSelect();Invoke(combined,"SelectAssetIfPresent",P);Check(Selected()==P&&AssetDatabase.AssetPathToGUID(P)==sourceGuid,"fresh combined selection");
  SentinelSelect();Invoke(workshop,"Select",HprWorkshop.Problem,"Training.controller");Check(Selected()==WorkshopPath&&!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(WorkshopPath)),"fresh Workshop selection");
  Check(baseline.SequenceEqual(Hashes()),"fresh audits and selection read-only");
 }
 static void Refuse(string label){
  Check(!Current,"combined not current "+label);
  var w=Get<WorkshopResult>(workshop,"last");Check(w==null||Get<bool>(workshop,"stale"),"Workshop unavailable/historical "+label);
  SentinelSelect();Invoke(combined,"SelectAssetIfPresent",P);Check(Selected()==Sentinel,"combined selection refuses "+label);
  Invoke(combined,"ExportManually");Check(Get<string>(combined,"message").StartsWith("Report not written:",StringComparison.Ordinal),"combined export refuses before dialog "+label);
  Invoke(workshop,"Select",HprWorkshop.Problem,"Training.controller");Check(Selected()==Sentinel,"Workshop selection refuses "+label);
  Check(baseline.SequenceEqual(Hashes()),"saved files unchanged "+label);
 }
 static void StartReview(){
  Check(Stable,"stable edit before audit");Pipeline();Set(workshop,"suffix",WorkshopName);
  var r=HprProjectPreflightWindow.ScanBoth(Root+"/Problem");
  Invoke(combined,"AcceptScan",r,Root+"/Problem");CheckCombined();
  Invoke(workshop,"BeginReview");stage=1;next=EditorApplication.timeSinceStartup+.3;
 }
 public static void Run(){try{
  Check(!Application.isBatchMode&&Application.dataPath==Out+"/project/Assets"&&Stable,"exact isolated GUI buyer");
  Pipeline();Check(!Directory.Exists(Root)&&!File.Exists(ScenePath),"fresh private fixtures");
  var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  Check(EditorSceneManager.SaveScene(scene,ScenePath),"save separate private empty fixture scene");
  Check(HprWorkshop.Create(Name)==Root,"actual teaching assets");
  var completed=HprWorkshop.Review("PrivatePractice");
  Check(!completed.incomplete&&completed.practiceCompleted&&completed.pipeline=="URP","existing exact saved repaired fixture");
  sourceGuid=AssetDatabase.AssetPathToGUID(P);Check(!string.IsNullOrEmpty(sourceGuid),"source GUID");
  combined=ScriptableObject.CreateInstance<HprProjectPreflightWindow>();combined.titleContent=new GUIContent("HPR Project Preflight");combined.ShowUtility();combined.position=new Rect(30,55,930,1050);
  workshop=ScriptableObject.CreateInstance<HprWorkshopWindow>();workshop.titleContent=new GUIContent("Preflight Workshop");workshop.ShowUtility();workshop.position=new Rect(970,55,900,1050);
  Set(combined,"renderingFolder",AssetDatabase.LoadAssetAtPath<DefaultAsset>(Root+"/Problem"));Set(combined,"searchText",P);Set(combined,"categoryFilter",2);Set(workshop,"suffix",Name);
  oldEnabled=EditorSettings.enterPlayModeOptionsEnabled;oldOptions=EditorSettings.enterPlayModeOptions;captured=true;original=DomainToken;
  report=new Report{unity=Application.unityVersion,pipeline="URP",sourceGuid=sourceGuid};
  deadline=EditorApplication.timeSinceStartup+540;next=EditorApplication.timeSinceStartup+2;stage=0;
  EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;
 }catch(Exception e){Fail(e);}}
 static void Tick(){try{
  Check(EditorApplication.timeSinceStartup<deadline,"native timeout");Check(ReferenceEquals(original,DomainToken),"same static domain through every cycle");
  if(stage==0&&Stable&&EditorApplication.timeSinceStartup>=next){
   baseline=Hashes();Write("source-before.sha256",string.Join("\n",baseline));StartReview();return;
  }
  if(stage==1&&Stable&&EditorApplication.timeSinceStartup>=next&&!Get<bool>(workshop,"busy")&&Get<WorkshopResult>(workshop,"last")!=null){
   Allow();priorCombined=Get<HprProjectPreflightReport>(combined,"last");priorWorkshop=Get<WorkshopResult>(workshop,"last");
   if(cycle==0){Write("first-combined.json",JsonUtility.ToJson(priorCombined,true));Write("first-workshop.json",JsonUtility.ToJson(priorWorkshop,true));}
   if(cycle==1)Write("first-repaired-workshop.json",JsonUtility.ToJson(priorWorkshop,true));
   if(cycle==6)Write("final-repaired-workshop.json",JsonUtility.ToJson(priorWorkshop,true));
   if(cycle==6){
    Restore();Check(EditorSettings.enterPlayModeOptionsEnabled==oldEnabled&&EditorSettings.enterPlayModeOptions==oldOptions,"settings restored");
    report.settingsRestored=true;report.reviewIdentity=reviewIdentity;report.checks=checks;
    report.brokenIdentity=identities[Name];report.repairedIdentity=identities["PrivatePractice"];
    Check(report.brokenIdentity!=report.repairedIdentity,"distinct saved fixtures");
    Write("source-after.sha256",string.Join("\n",Hashes()));Write("runtime.json",JsonUtility.ToJson(report,true));Write("fresh-ready.txt","Six cycles passed; fresh native audits current");
    combined.Repaint();workshop.Repaint();stage=5;return;
   }
   EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=Modes[cycle/3];
   row=new Row{number=cycle+1,flags=(int)Modes[cycle/3],sourceGuid=sourceGuid,reviewIdentity=reviewIdentity,freshCombined=true,freshWorkshop=true,workshopSuffix=WorkshopName,workshopGuid=AssetDatabase.AssetPathToGUID(WorkshopPath),practiceCompleted=CompletedFixture};
   stage=2;EditorApplication.EnterPlaymode();return;
  }
  if(stage==2&&entered==cycle+1&&EditorApplication.isPlaying){
   Check(ReferenceEquals(original,DomainToken),"actual same domain in Play");Pipeline();
   Check(Get<HprProjectPreflightReport>(combined,"last")==priorCombined&&Get<bool>(combined,"historical"),"actual combined Play event marked retained report historical");
   Check(Get<WorkshopResult>(workshop,"last")==priorWorkshop&&Get<bool>(workshop,"stale"),"actual Workshop Play event marked retained review stale");
   Refuse("in Play");Check(HprWorkshop.Review(WorkshopName).incomplete,"direct Workshop review refuses Play");
   row.sameDomain=true;row.playRefused=true;row.enteredCount=entered;
   if(cycle==1){Write("play-ready.txt","Completed practice review historical in actual Play");combined.Repaint();workshop.Repaint();stage=3;return;}
   stage=4;EditorApplication.ExitPlaymode();return;
  }
  if(stage==3&&File.Exists(Path.Combine(Out,"play-captured.txt"))){stage=4;EditorApplication.ExitPlaymode();return;}
  if(stage==4&&returned==cycle+1&&Stable){
   Pipeline();Check(!SceneManager.GetActiveScene().isDirty,"private scene not dirty on return");
   Check(Get<HprProjectPreflightReport>(combined,"last")==priorCombined&&Get<bool>(combined,"historical"),"retained combined remains historical on return");
   Check(Get<WorkshopResult>(workshop,"last")==priorWorkshop&&Get<bool>(workshop,"stale"),"retained Workshop remains historical on return");
   Refuse("after return");row.returnRefused=true;row.returnedCount=returned;row.unchangedSavedFiles=true;
   report.cycles.Add(row);cycle++;Write("cycle-"+cycle+".json",JsonUtility.ToJson(row,true));
   if(cycle==2){Write("return-ready.txt","Completed practice review historical after Edit Mode return");combined.Repaint();workshop.Repaint();stage=6;return;}
   stage=7;next=EditorApplication.timeSinceStartup+.5;return;
  }
  if(stage==6&&File.Exists(Path.Combine(Out,"return-captured.txt"))){stage=7;next=EditorApplication.timeSinceStartup+.3;return;}
  if(stage==7&&Stable&&EditorApplication.timeSinceStartup>=next){StartReview();return;}
  if(stage==5&&File.Exists(Path.Combine(Out,"fresh-captured.txt"))){
   Check(baseline.SequenceEqual(Hashes()),"final exact saved files");Write("result.txt","HPR_COMBINED_WORKSHOP_FASTPLAY_PASS");EditorApplication.update-=Tick;combined.Close();workshop.Close();EditorApplication.Exit(0);
  }
 }catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError("HPR_COMBINED_WORKSHOP_FASTPLAY_FAIL "+e);try{Write("failure.txt",e.ToString());}catch{}Restore();EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
