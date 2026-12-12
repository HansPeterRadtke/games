#if UNITY_EDITOR && UNITY_6000_6_OR_NEWER
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using HPR.ImportPresetReview;
public static class HprPresetCopyGuiQa
{
 const string Scope="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_9fe7c0303293b0ce43d3/gui";
 const string Target="Assets/HPRImportPresetExercise", Fixture=Target+"/Existing.png";
 static HprImportPresetReviewWindow w;static int stage;static double deadline,next;static string[] before,afterEdit;
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static X Get<X>(string name)=>(X)typeof(HprImportPresetReviewWindow).GetField(name,Flags).GetValue(w);
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string name,string text){using(var f=new StreamWriter(new FileStream(Path.Combine(Scope,name),FileMode.CreateNew)))f.WriteLine(text);}
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories).Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/PresetManager.asset"}).OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+"="+Convert.ToBase64String(h.ComputeHash(f));}).ToArray();
 static bool Sent(string n)=>File.Exists(Path.Combine(Scope,n+"-sent.txt"));
 static void Delay(int s){stage=s;next=EditorApplication.timeSinceStartup+1;w.Repaint();}
 static void CopyReport(int total,int included){var r=JsonUtility.FromJson<PresetCopyReport>(EditorGUIUtility.systemCopyBuffer);Check(r!=null&&r.schema=="hpr.import-preset-review.v1"&&r.folder==Target&&r.filter=="M_FILTERMODE"&&r.totalDifferences==total&&r.includedDifferences==included&&r.differences.Count==included&&r.status=="DIFFERENCES","exact clipboard report");if(included==1)Check(r.differences[0].asset==Fixture&&r.differences[0].property=="m_TextureSettings.m_FilterMode"&&r.differences[0].actual=="0"&&r.differences[0].expected=="1","exact selected clipboard field");}
 public static void Run(){try{
  Check(!Application.isBatchMode&&Application.dataPath==Scope+"/project/Assets"&&HprPresetReview.Stable,"exact private graphical project");
  var p=GraphicsSettings.currentRenderPipeline;Check(p!=null&&p.GetType().FullName=="UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset","active native URP");
  before=Hashes();Write("before.sha256",string.Join("\n",before));
  w=HprImportPresetReviewWindow.Open();w.position=new Rect(60,55,1320,1050);w.Focus();
  typeof(HprImportPresetReviewWindow).GetField("folder",Flags).SetValue(w,AssetDatabase.LoadAssetAtPath<DefaultAsset>(Target));
  deadline=EditorApplication.timeSinceStartup+420;Delay(0);EditorApplication.update+=Tick;
 }catch(Exception e){Fail(e);}}
 static void Tick(){try{
  Check(EditorApplication.timeSinceStartup<deadline,"private GUI timeout");if(!HprPresetReview.Stable||EditorApplication.timeSinceStartup<next)return;
  if(stage==0){Write("ready.txt","Fresh private UI ready");stage=1;return;}
  if(stage==1&&Sent("scan")&&Get<PresetReviewReport>("report")!=null&&!Get<bool>("stale")){
   var r=Get<PresetReviewReport>("report");Check(r.status=="DIFFERENCES"&&r.differences.Count==3&&before.SequenceEqual(Hashes()),"native scan and exact files");Write("first-report.json",JsonUtility.ToJson(r,true));Delay(2);return;
  }
  if(stage==2){Write("scan-ready.txt","Actual scan ready");stage=3;return;}
  if(stage==3&&Sent("filter")&&Get<string>("search")=="M_FILTERMODE"){EditorGUIUtility.systemCopyBuffer="private-sentinel";Delay(4);return;}
  if(stage==4){Write("filtered-ready.txt","Actual typed filter");stage=5;return;}
  if(stage==5&&Sent("copy")&&EditorGUIUtility.systemCopyBuffer!="private-sentinel"){
   CopyReport(3,1);Check(before.SequenceEqual(Hashes()),"actual copy preserves files");Write("copy-result.json",EditorGUIUtility.systemCopyBuffer);
   var i=AssetImporter.GetAtPath(Fixture) as TextureImporter;Check(i!=null&&i.filterMode==FilterMode.Point,"owned importer fixture");i.filterMode=FilterMode.Bilinear;i.SaveAndReimport();
   afterEdit=Hashes();Check(!before.SequenceEqual(afterEdit),"actual saved fixture edit");EditorGUIUtility.systemCopyBuffer="private-stale-sentinel";Delay(6);return;
  }
  if(stage==6&&Get<bool>("stale")){Write("stale-ready.txt","Native importer edit made old results historical");stage=7;return;}
  if(stage==7&&Sent("stale-copy")){Check(EditorGUIUtility.systemCopyBuffer=="private-stale-sentinel"&&Get<bool>("stale"),"disabled stale report copy");Write("stale-refused.txt","HPR_PRESET_JSON_STALE_REFUSED");typeof(HprImportPresetReviewWindow).GetField("stale",Flags).SetValue(w,false);Delay(8);return;}
  if(stage==8){Write("unobserved-ready.txt","Deliberately suppressed notification flag");stage=9;return;}
  if(stage==9&&Sent("recheck-copy")){Check(Get<bool>("stale")&&EditorGUIUtility.systemCopyBuffer=="private-stale-sentinel","copy-time fresh scan refused actual changed native importer");Write("action-refused.txt","HPR_PRESET_JSON_ACTION_RECHECK_REFUSED");Delay(10);return;}
  if(stage==10){Write("rescan-ready.txt","Fresh scan requested");stage=11;return;}
  if(stage==11&&Sent("rescan")&&!Get<bool>("stale")&&Get<PresetReviewReport>("report")!=null){var r=Get<PresetReviewReport>("report");Check(r.status=="DIFFERENCES"&&r.differences.Count==2&&afterEdit.SequenceEqual(Hashes()),"fresh report after edit");EditorGUIUtility.systemCopyBuffer="private-fresh-sentinel";Delay(12);return;}
  if(stage==12){Write("fresh-ready.txt","Actual fresh comparison with empty filter");stage=13;return;}
  if(stage==13&&Sent("zero-copy")&&EditorGUIUtility.systemCopyBuffer!="private-fresh-sentinel"){CopyReport(2,0);Check(afterEdit.SequenceEqual(Hashes()),"fresh zero-row copy preserves files");Write("zero-result.json",EditorGUIUtility.systemCopyBuffer);Delay(14);return;}
  if(stage==14){Write("finish-ready.txt","Fresh report copied");stage=15;return;}
  if(stage==15&&File.Exists(Path.Combine(Scope,"finish.go"))){Check(afterEdit.SequenceEqual(Hashes()),"all saved files preserved except deliberate fixture edit");Write("result.txt","HPR_PRESET_JSON_GUI_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);}
 }catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError("HPR_PRESET_JSON_GUI_FAIL "+e);EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
