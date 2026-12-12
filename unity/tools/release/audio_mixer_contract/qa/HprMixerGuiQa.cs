#if UNITY_EDITOR && UNITY_6000_6_OR_NEWER
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using HPR.AudioMixerContract;
public static class HprMixerGuiQa
{
 const string Scope="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_7579f4bd168590b5b2d2/gui";
 const string Root="Assets/HPRAudioMixerContract", Current=Root+"/Examples/Mixers/Current.mixer",Legacy=Root+"/Examples/Mixers/Legacy.mixer";
 const string Copy="Assets/HprPrivateMixerGui/Copy.mixer",Moved="Assets/HprPrivateMixerGui/Moved.mixer",Names="MasterVolume\nMasterVol\nmastervolume";
 static HprAudioMixerContractWindow w;static int stage;static double next,deadline;static string[] before,afterEdit;static string baselineGuid;
 static readonly BindingFlags F=BindingFlags.Instance|BindingFlags.NonPublic;
 static X Get<X>(string name)=>(X)typeof(HprAudioMixerContractWindow).GetField(name,F).GetValue(w);
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string name,string text){using(var f=new StreamWriter(new FileStream(Path.Combine(Scope,name),FileMode.CreateNew)))f.WriteLine(text);}
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories).Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/AudioManager.asset"}).OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+"="+Convert.ToBase64String(h.ComputeHash(f));}).ToArray();
 static bool Sent(string n)=>File.Exists(Path.Combine(Scope,n+"-sent.txt"));
 static void Delay(int s){stage=s;next=EditorApplication.timeSinceStartup+.8;w.Repaint();}
 static void Pipeline(){var p=GraphicsSettings.currentRenderPipeline;Check(p!=null&&p.GetType().FullName=="UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset","active native URP");}
 static void Report(MixerContractReport r,string path){
  Check(r!=null&&r.status=="MISSING_REQUIRED_NAMES"&&r.requiredNames.SequenceEqual(Names.Split('\n'))&&r.mixerCount==2&&r.presentCount==2&&r.missingCount==4&&r.findings.Count==6,"actual complete name matrix");
  Check(r.mixers[1].path==path&&r.mixers[1].guid==baselineGuid,"actual copy identity");
  Check(r.findings.Where(x=>x.status=="PRESENT").Select(x=>x.mixerPath+"|"+x.parameter).SequenceEqual(new[]{Current+"|MasterVolume",path+"|MasterVol"}),"actual exact named results");
 }
 public static void Run(){try{
  Check(!Application.isBatchMode&&Application.dataPath==Scope+"/project/Assets"&&HprMixerContract.Stable,"exact private GUI project");Pipeline();
  Check(!AssetDatabase.IsValidFolder("Assets/HprPrivateMixerGui"),"fresh private GUI fixture");
  AssetDatabase.CreateFolder("Assets","HprPrivateMixerGui");Check(AssetDatabase.CopyAsset(Legacy,Copy),"copy example only");AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  var a=AssetDatabase.LoadAssetAtPath<AudioMixer>(Current);var b=AssetDatabase.LoadAssetAtPath<AudioMixer>(Copy);Check(a!=null&&b!=null,"native saved assets");
  baselineGuid=AssetDatabase.AssetPathToGUID(Copy);before=Hashes();Write("before.sha256",string.Join("\n",before));
  w=HprAudioMixerContractWindow.Open();w.position=new Rect(60,55,1320,1050);w.Focus();
  // Native fixture preselects the two actual mixer objects. Real mouse/keyboard events edit required names and operate the review.
  typeof(HprAudioMixerContractWindow).GetField("mixers",F).SetValue(w,new List<AudioMixer>{a,b});
  deadline=EditorApplication.timeSinceStartup+420;Delay(0);EditorApplication.update+=Tick;
 }catch(Exception e){Fail(e);}}
 static void Tick(){try{
  Check(EditorApplication.timeSinceStartup<deadline,"private GUI timeout");if(!HprMixerContract.Stable||EditorApplication.timeSinceStartup<next)return;
  if(stage==0){Write("ready.txt","Fresh private UI ready");stage=1;return;}
  if(stage==1&&Sent("names")&&Get<string>("requirements")==Names){Delay(2);return;}
  if(stage==2){Write("names-ready.txt","Typed exact multiline names");stage=3;return;}
  if(stage==3&&Sent("scan")&&Get<MixerContractReport>("report")!=null&&!Get<bool>("stale")){
   var r=Get<MixerContractReport>("report");Report(r,Copy);Check(before.SequenceEqual(Hashes()),"native scan read-only");Write("first-report.json",JsonUtility.ToJson(r,true));Delay(4);return;
  }
  if(stage==4){Write("scan-ready.txt","Complete observed matrix");stage=5;return;}
  if(stage==5&&Sent("filter")&&Get<bool>("missingOnly")){EditorGUIUtility.systemCopyBuffer="private-sentinel";Delay(6);return;}
  if(stage==6){Write("filtered-ready.txt","Actual missing-only display");stage=7;return;}
  if(stage==7&&Sent("copy")&&EditorGUIUtility.systemCopyBuffer!="private-sentinel"){
   var r=JsonUtility.FromJson<MixerContractReport>(EditorGUIUtility.systemCopyBuffer);Report(r,Copy);Check(before.SequenceEqual(Hashes()),"filter/copy preserved all files");
   Write("copy-result.json",EditorGUIUtility.systemCopyBuffer);
   Check(string.IsNullOrEmpty(AssetDatabase.MoveAsset(Copy,Moved)),"actual private mixer move");AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
   afterEdit=Hashes();Check(!before.SequenceEqual(afterEdit),"saved asset path changed");EditorGUIUtility.systemCopyBuffer="private-stale-sentinel";Delay(8);return;
  }
  if(stage==8&&Get<bool>("stale")){Write("stale-ready.txt","Actual native move makes report historical");stage=9;return;}
  if(stage==9&&Sent("stale-copy")){Check(EditorGUIUtility.systemCopyBuffer=="private-stale-sentinel"&&Get<bool>("stale"),"disabled stale copy");
   Write("stale-refused.txt","HPR_MIXER_STALE_REFUSED");
   typeof(HprAudioMixerContractWindow).GetField("stale",F).SetValue(w,false);Delay(10);return;}
  if(stage==10){Write("unobserved-ready.txt","Private missed notification control");stage=11;return;}
  if(stage==11&&Sent("recheck-copy")){Check(Get<bool>("stale")&&EditorGUIUtility.systemCopyBuffer=="private-stale-sentinel","action-time fresh scan refused actual moved identity");
   Write("action-refused.txt","HPR_MIXER_ACTION_RECHECK_REFUSED");Delay(12);return;}
  if(stage==12){Write("rescan-ready.txt","Fresh scan requested");stage=13;return;}
  if(stage==13&&Sent("rescan")&&!Get<bool>("stale")&&Get<MixerContractReport>("report")!=null){
   Report(Get<MixerContractReport>("report"),Moved);Check(afterEdit.SequenceEqual(Hashes()),"fresh review preserves moved sources");EditorGUIUtility.systemCopyBuffer="private-fresh-sentinel";Delay(14);return;
  }
  if(stage==14){Write("fresh-ready.txt","Fresh report names the moved asset");stage=15;return;}
  if(stage==15&&Sent("fresh-copy")&&EditorGUIUtility.systemCopyBuffer!="private-fresh-sentinel"){
   Report(JsonUtility.FromJson<MixerContractReport>(EditorGUIUtility.systemCopyBuffer),Moved);Write("fresh-copy-result.json",EditorGUIUtility.systemCopyBuffer);Check(afterEdit.SequenceEqual(Hashes()),"fresh complete clipboard report preserved sources");Delay(16);return;}
  if(stage==16){Write("finish-ready.txt","Fresh complete report copied");stage=17;return;}
  if(stage==17&&File.Exists(Path.Combine(Scope,"finish.go"))){Check(afterEdit.SequenceEqual(Hashes()),"source files preserved except deliberate private copy move");Write("result.txt","HPR_MIXER_GUI_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);}
 }catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError("HPR_MIXER_GUI_FAIL "+e);EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
