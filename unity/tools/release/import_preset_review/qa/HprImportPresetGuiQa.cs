#if UNITY_EDITOR && UNITY_6000_6_OR_NEWER
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Presets;
using UnityEngine;
using UnityEngine.Rendering;
using HPR.ImportPresetReview;

public static class HprImportPresetGuiQa
{
 const string Scope="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_511377c007c83801dcab/r1/gui";
 const string Root="Assets/HprPrivateImportPresetQA",Target=Root+"/Target",BasePath=Root+"/Templates/Base.preset",Source=Root+"/Templates/BaseSource.png";
 static HprImportPresetReviewWindow w;static int stage,entered,returned;
 static double deadline,next;static string[] before,afterEdit;static bool captured,oldEnabled;
 static EnterPlayModeOptions oldOptions;
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static readonly object DomainToken=new object();static object originalDomain;
 static X Get<X>(string name)=>(X)typeof(HprImportPresetReviewWindow).GetField(name,Flags).GetValue(w);
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string name,string text){using(var f=new StreamWriter(new FileStream(Path.Combine(Scope,name),FileMode.CreateNew)))f.WriteLine(text);}
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories).Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/PresetManager.asset"}).OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+"="+Convert.ToBase64String(h.ComputeHash(f));}).ToArray();
 static bool Sent(string n)=>File.Exists(Path.Combine(Scope,n+"-sent.txt"));
 static void Delay(int s){stage=s;next=EditorApplication.timeSinceStartup+1;w.Repaint();}
 static void Pipeline(){var p=GraphicsSettings.currentRenderPipeline;Check(p!=null&&p.GetType().FullName=="UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset"&&AssetDatabase.GetAssetPath(p)=="Assets/HprPrivateResourcePackagePipeline/Pipeline.asset","actual active URP");}
 static void Report(PresetReviewReport r,bool revised){
  Check(r!=null&&r.status=="DIFFERENCES"&&r.inspectedTextures==4&&r.matchedTextures==4&&r.differences.Count==6,"six actual differences");
  var special=r.differences.Where(x=>x.asset==Target+"/SpecialOld.png").ToArray();
  Check(special.Single(x=>x.property=="m_TextureSettings.m_FilterMode").expected=="1","winning special preset");
  Check(special.Any(x=>x.property=="m_IsReadable")==!revised,"observed current readable difference");
  Check(r.differences.Any(x=>x.asset==Target+"/SpecialNew.png"&&x.property=="m_IsReadable"&&x.actual=="1"&&x.expected=="0")==revised,"native preset edit changed expected result");
 }
 static void Restore(){EditorApplication.playModeStateChanged-=Changed;if(captured){EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;captured=false;}}
 static void Changed(PlayModeStateChange s){if(s==PlayModeStateChange.EnteredPlayMode)entered++;if(s==PlayModeStateChange.EnteredEditMode)returned++;}
 public static void Run(){try{
  Check(!Application.isBatchMode&&Application.dataPath==Scope+"/project/Assets"&&HprPresetReview.Stable,"exact private graphical project");
  Pipeline();before=Hashes();Write("before.sha256",string.Join("\n",before));
  w=HprImportPresetReviewWindow.Open();w.position=new Rect(60,55,1320,1050);w.Focus();
  typeof(HprImportPresetReviewWindow).GetField("folder",Flags).SetValue(w,AssetDatabase.LoadAssetAtPath<DefaultAsset>(Target));
  deadline=EditorApplication.timeSinceStartup+420;Delay(0);EditorApplication.update+=Tick;
 }catch(Exception e){Fail(e);}}
 static void Tick(){try{
  Check(EditorApplication.timeSinceStartup<deadline,"private GUI timeout");
  if(stage==10){
   if(entered==1&&EditorApplication.isPlaying){
    Check(ReferenceEquals(originalDomain,DomainToken)&&Get<bool>("stale"),"actual same-domain historical result");
    Check(HprPresetReview.Scan(Target).status=="INCOMPLETE"&&afterEdit.SequenceEqual(Hashes()),"Play scan refused, saved assets unchanged");
    EditorApplication.ExitPlaymode();stage=11;
   }return;
  }
  if(stage==11){if(HprPresetReview.Stable&&returned==1){
   Pipeline();Restore();Check(Get<bool>("stale")&&ReferenceEquals(originalDomain,DomainToken)&&EditorSettings.enterPlayModeOptionsEnabled==oldEnabled&&EditorSettings.enterPlayModeOptions==oldOptions&&afterEdit.SequenceEqual(Hashes()),"native return and settings restored");
   Write("play-result.txt","HPR_IMPORT_PRESET_FAST_PLAY_PASS");Delay(12);
  }return;}
  if(!HprPresetReview.Stable||EditorApplication.timeSinceStartup<next)return;
  if(stage==0){Write("ready.txt","Fresh private UI ready");stage=1;return;}
  if(stage==1&&Sent("scan")&&Get<PresetReviewReport>("report")!=null&&!Get<bool>("stale")){
   Report(Get<PresetReviewReport>("report"),false);Check(before.SequenceEqual(Hashes()),"actual scan preserves sources");Write("first-report.json",JsonUtility.ToJson(Get<PresetReviewReport>("report"),true));Delay(2);return;
  }
  if(stage==2){Write("scan-ready.txt","Actual scan ready");stage=3;return;}
  if(stage==3&&Sent("filter")&&Get<string>("search")=="SpecialOld"){
   EditorGUIUtility.systemCopyBuffer="private-sentinel";Delay(4);return;
  }
  if(stage==4){Write("filtered-ready.txt","Actual typed filter");stage=5;return;}
  if(stage==5&&Sent("copy")&&EditorGUIUtility.systemCopyBuffer==Target+"/SpecialOld.png"){
   Check(before.SequenceEqual(Hashes()),"filter/copy preserves files");Write("copy-result.txt",EditorGUIUtility.systemCopyBuffer);
   var source=AssetImporter.GetAtPath(Source) as TextureImporter;Check(source!=null&&source.isReadable,"owned template source");source.isReadable=false;source.SaveAndReimport();
   var preset=AssetDatabase.LoadAssetAtPath<Preset>(BasePath);Check(preset!=null&&preset.UpdateProperties(source),"actual owned preset revision");AssetDatabase.SaveAssetIfDirty(preset);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
   afterEdit=Hashes();Check(!before.SequenceEqual(afterEdit),"actual saved fixture edit");Write("after-edit.sha256",string.Join("\n",afterEdit));EditorGUIUtility.systemCopyBuffer="private-stale-sentinel";Delay(6);return;
  }
  if(stage==6&&Get<bool>("stale")){Write("stale-ready.txt","Native preset edit made old results historical");stage=7;return;}
  if(stage==7&&Sent("stale-copy")){Check(EditorGUIUtility.systemCopyBuffer=="private-stale-sentinel"&&Get<bool>("stale"),"disabled historical copy");Write("stale-refused.txt","HPR_IMPORT_PRESET_STALE_COPY_REFUSED");
   // Deliberate private missed-notification control, not normal user behavior.
   typeof(HprImportPresetReviewWindow).GetField("stale",Flags).SetValue(w,false);Delay(16);return;}
  if(stage==16){Write("unobserved-ready.txt","Private control: deliberately suppressed notification flag");stage=17;return;}
  if(stage==17&&Sent("recheck-copy")){
   Check(Get<bool>("stale")&&EditorGUIUtility.systemCopyBuffer=="private-stale-sentinel","action-time fresh scan refuses changed observed report even without stale flag");
   Write("action-refused.txt","HPR_IMPORT_PRESET_ACTION_RECHECK_REFUSED");Delay(8);return;
  }
  if(stage==8){Write("rescan-ready.txt","Fresh scan requested");stage=9;return;}
  if(stage==9&&Sent("rescan")&&!Get<bool>("stale")&&Get<PresetReviewReport>("report")!=null){
   Report(Get<PresetReviewReport>("report"),true);Check(afterEdit.SequenceEqual(Hashes()),"fresh scan preserves current saved files");
   Write("fresh-report.json",JsonUtility.ToJson(Get<PresetReviewReport>("report"),true));Delay(13);return;
  }
  if(stage==13){Write("fresh-ready.txt","Actual fresh comparison");stage=14;return;}
  if(stage==14&&File.Exists(Path.Combine(Scope,"play.go"))){
   oldEnabled=EditorSettings.enterPlayModeOptionsEnabled;oldOptions=EditorSettings.enterPlayModeOptions;captured=true;EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
   originalDomain=DomainToken;EditorApplication.playModeStateChanged+=Changed;stage=10;EditorApplication.EnterPlaymode();return;
  }
  if(stage==12){Write("return-ready.txt","Returned to Edit Mode");stage=15;return;}
  if(stage==15&&File.Exists(Path.Combine(Scope,"finish.go"))){Check(afterEdit.SequenceEqual(Hashes()),"saved files preserved");Write("result.txt","HPR_IMPORT_PRESET_GUI_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);}
 }catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError("HPR_IMPORT_PRESET_GUI_FAIL "+e);Restore();EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
