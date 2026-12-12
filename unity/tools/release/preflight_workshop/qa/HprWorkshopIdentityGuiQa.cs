#if UNITY_EDITOR && UNITY_6000_6_OR_NEWER
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using HPR.PreflightWorkshop;

public static class HprWorkshopIdentityGuiQa
{
 const string Scope="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_b11cc4a6f58f2625cf78/gui";
 const string Name="GuiIdentity",Root="Assets/HPRPreflightWorkshop_GuiIdentity",P=Root+"/Problem/Training.controller",Held="Assets/HprPrivateGuiOriginal.controller",Sentinel="Assets/HprPrivateGuiSentinel.mat";
 static HprWorkshopWindow w;static WorkshopResult first;static string oldGuid,newGuid;static string[] before,afterReplacement;static int stage,entered,returned;
 static double deadline,next;static bool oldEnabled,captured;static EnterPlayModeOptions oldOptions;
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static readonly object DomainToken=new object();static object originalDomain;
 static X Get<X>(string name)=>(X)typeof(HprWorkshopWindow).GetField(name,Flags).GetValue(w);
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string name,string text){using(var f=new StreamWriter(new FileStream(Path.Combine(Scope,name),FileMode.CreateNew)))f.WriteLine(text);}
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories).Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json"}).OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+"="+Convert.ToBase64String(h.ComputeHash(f));}).ToArray();
 static bool Stable=>!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&!EditorApplication.isPlayingOrWillChangePlaymode;
 static bool Clicked(string s)=>File.Exists(Path.Combine(Scope,s+"-sent.txt"));
 static void Delay(int s){stage=s;next=EditorApplication.timeSinceStartup+1;w.Repaint();}
 static void Good(WorkshopResult r){Check(r!=null&&!r.incomplete&&r.expectedCasesObserved&&!string.IsNullOrEmpty(r.savedIdentity),"actual completed lesson");}
 static void Pipeline(){var p=GraphicsSettings.currentRenderPipeline;Check(p!=null&&p.GetType().FullName=="UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset"&&AssetDatabase.GetAssetPath(p)=="Assets/HprWorkshopPrivateUrp/Pipeline.asset","actual active URP");}
 static void Restore(){EditorApplication.playModeStateChanged-=Changed;if(captured){EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;captured=false;}}
 static void Changed(PlayModeStateChange s){if(s==PlayModeStateChange.EnteredPlayMode)entered++;if(s==PlayModeStateChange.EnteredEditMode)returned++;}
 public static void Run(){try{
  Check(!Application.isBatchMode&&Application.dataPath==Scope+"/project/Assets"&&Stable&&!Directory.Exists(Root)&&!File.Exists(Sentinel),"exact new private graphical project");
  Pipeline();var m=new Material(Shader.Find("Universal Render Pipeline/Unlit")){name="Private GUI sentinel"};AssetDatabase.CreateAsset(m,Sentinel);AssetDatabase.SaveAssetIfDirty(m);
  Check(HprWorkshop.Create(Name)==Root,"real native lesson");
  before=Hashes();Write("before.sha256",string.Join("\n",before));
  HprWorkshopWindow.Open();w=EditorWindow.GetWindow<HprWorkshopWindow>();w.position=new Rect(60,55,1560,1000);w.Focus();typeof(HprWorkshopWindow).GetField("suffix",Flags).SetValue(w,Name);
  deadline=EditorApplication.timeSinceStartup+250;Delay(0);EditorApplication.update+=Tick;
 }catch(Exception e){Fail(e);}}
 static void Tick(){try{
  Check(EditorApplication.timeSinceStartup<deadline,"private GUI timeout");
  if(stage==10){
   if(entered==1&&EditorApplication.isPlaying){
    Check(ReferenceEquals(originalDomain,DomainToken)&&Get<bool>("stale"),"actual same-domain historical state in Play");
    Check(HprWorkshop.Review(Name).incomplete,"Play review refused");bool refused=false;try{HprWorkshop.SelectReviewedExample(Get<WorkshopResult>("last"),Name,HprWorkshop.Problem,"Training.controller");}catch(InvalidOperationException){refused=true;}
    Check(refused&&afterReplacement.SequenceEqual(Hashes()),"reviewed navigation refused and saved bytes preserved in Play");
    EditorApplication.ExitPlaymode();stage=11;
   }return;
  }
  if(stage==11){if(Stable&&returned==1){
   Check(Get<bool>("stale")&&ReferenceEquals(originalDomain,DomainToken),"actual historical review on return");
   Restore();Check(EditorSettings.enterPlayModeOptionsEnabled==oldEnabled&&EditorSettings.enterPlayModeOptions==oldOptions&&afterReplacement.SequenceEqual(Hashes()),"settings restored and saved bytes preserved");
   Write("play-result.txt","HPR_WORKSHOP_IDENTITY_FAST_PLAY_PASS");Delay(12);
  }return;}
  if(!Stable||EditorApplication.timeSinceStartup<next)return;
  if(stage==0){Write("ready.txt","Fresh unreviewed Workshop");stage=1;return;}
  if(stage==1&&Clicked("review")&&Get<WorkshopResult>("last")!=null&&!Get<bool>("stale")){
   first=Get<WorkshopResult>("last");Good(first);Check(before.SequenceEqual(Hashes()),"actual review read-only");Write("first-review.json",JsonUtility.ToJson(first,true));Delay(2);return;
  }
  if(stage==2){Write("review-ready.txt","Current saved review");stage=3;return;}
  if(stage==3&&Clicked("select")&&Selection.activeObject!=null&&AssetDatabase.GetAssetPath(Selection.activeObject)==P){
   oldGuid=AssetDatabase.AssetPathToGUID(P);Check(before.SequenceEqual(Hashes()),"actual selected original");Write("original-selected.txt",oldGuid);Delay(4);return;
  }
  if(stage==4){
   Check(!File.Exists(Held)&&AssetDatabase.MoveAsset(P,Held)==""&&AssetDatabase.CopyAsset(Held,P),"actual owned replacement");AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
   newGuid=AssetDatabase.AssetPathToGUID(P);Check(newGuid!=oldGuid&&AssetDatabase.GUIDToAssetPath(oldGuid)==Held,"distinct actual replacement");
   Selection.activeObject=AssetDatabase.LoadMainAssetAtPath(Sentinel);afterReplacement=Hashes();Write("replacement.sha256",string.Join("\n",afterReplacement));Delay(5);return;
  }
  if(stage==5&&Get<bool>("stale")){Write("stale-ready.txt","Real project change invalidated review");stage=6;return;}
  if(stage==6&&Clicked("stale-select")){Check(AssetDatabase.GetAssetPath(Selection.activeObject)==Sentinel&&Get<bool>("stale")&&afterReplacement.SequenceEqual(Hashes()),"disabled stale button did not select replacement");Write("stale-refused.txt","HPR_WORKSHOP_STALE_MOUSE_REFUSED");Delay(7);return;}
  if(stage==7){Write("fresh-ready.txt","Ready for new review");stage=8;return;}
  if(stage==8&&Clicked("fresh-review")&&!Get<bool>("stale")&&Get<WorkshopResult>("last")!=null){
   var r=Get<WorkshopResult>("last");Good(r);Check(r.savedIdentity!=first.savedIdentity,"fresh review observes replacement");Write("fresh-review.json",JsonUtility.ToJson(r,true));Delay(9);return;
  }
  if(stage==9){Write("fresh-select-ready.txt","New review current");stage=13;return;}
  if(stage==13&&Clicked("fresh-select")&&Selection.activeObject!=null&&AssetDatabase.GetAssetPath(Selection.activeObject)==P){
   Check(AssetDatabase.AssetPathToGUID(P)==newGuid&&afterReplacement.SequenceEqual(Hashes()),"fresh actual selection points at reviewed replacement");
   Write("replacement-selected.txt",newGuid);oldEnabled=EditorSettings.enterPlayModeOptionsEnabled;oldOptions=EditorSettings.enterPlayModeOptions;captured=true;EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
   originalDomain=DomainToken;EditorApplication.playModeStateChanged+=Changed;stage=10;EditorApplication.EnterPlaymode();return;
  }
  if(stage==12){Write("return-ready.txt","Actual Edit Mode return requires fresh review");stage=14;return;}
  if(stage==14&&File.Exists(Path.Combine(Scope,"finish.go"))){Check(afterReplacement.SequenceEqual(Hashes()),"all owned saved bytes preserved");Write("result.txt","HPR_WORKSHOP_IDENTITY_GUI_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);}
 }catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError("HPR_WORKSHOP_IDENTITY_GUI_FAIL "+e);Restore();EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
