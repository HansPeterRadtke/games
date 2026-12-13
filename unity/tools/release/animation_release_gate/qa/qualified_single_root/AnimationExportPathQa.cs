#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using HPR.AnimationReleaseGate;
public static class AnimationExportPathQa {
 const string Vendor="Assets/HPRAnimationReleaseGate",Root=Vendor+"/Examples";
 static string Out=>Environment.GetEnvironmentVariable("HPR_ANIMATION_EXPORT_OUT");
 static string Archive=>Environment.GetEnvironmentVariable("HPR_ANIMATION_EXPORT_ARCHIVE");
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string n,string s){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))w.WriteLine(s);}
 static void Guard(){Check(Application.isBatchMode&&Directory.Exists(Out)&&Application.dataPath==Out+"/project/Assets","isolated native export fixture");}
 static string[] Hashes()=>Directory.GetFiles(Vendor,"*",SearchOption.AllDirectories).Concat(new[]{Vendor+".meta","Packages/manifest.json","Packages/packages-lock.json"}).OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+"="+Convert.ToBase64String(h.ComputeHash(f));}).ToArray();
 static HprAnimationReleaseReport Scan(){var r=HprAnimationReleaseGateWindow.ScanBoth(Root);Check(r.status=="CLEAR_WITH_LIMITS"&&r.animator.controllersChecked==1&&r.animator.definiteFindings==0&&r.events.prefabsInspected==3&&r.events.failures==0&&r.events.reviews==0,"actual clear original sample");return r;}
 static void Refuses(string p,HprAnimationReleaseReport r,string reason){bool refused=false;try{HprAnimationReleaseGateWindow.ExportFreshJson(p,r);}catch(IOException){refused=true;}Check(refused,reason);}
 public static void Old(){
  Guard();var before=Hashes();var r=Scan();string link=Path.Combine(Out,"linked-assets","outside-by-text.json");string actual=Path.Combine(Application.dataPath,"outside-by-text.json");Check(!File.Exists(actual)&&!File.Exists(link),"fresh deliberate witness");
  HprAnimationReleaseGateWindow.ExportFreshJson(link,r);
  Check(File.Exists(actual)&&File.ReadAllText(actual)==JsonUtility.ToJson(r,true),"actual old export wrote into isolated Assets through external linked directory");
  Check(before.SequenceEqual(Hashes()),"vendor files unchanged");Write("witness.json",File.ReadAllText(actual));Write("old-result.txt","HPR_ANIMATION_LINKED_EXPORT_DEFECT_REPRODUCED");
 }
 public static void Export(){
  Guard();Check(!string.IsNullOrEmpty(Archive)&&!File.Exists(Archive),"new exact native archive");AssetDatabase.ExportPackage(Vendor,Archive,ExportPackageOptions.Recurse);Check(File.Exists(Archive),"native archive created");Write("author.txt","HPR_ANIMATION_EXPORT_FIXED_NATIVE_ARCHIVE");
 }
 public static void Fixed(){
  Guard();var before=Hashes();var r=Scan();string actual=Path.Combine(Application.dataPath,"outside-by-text.json");
  var pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
  string expected=Environment.GetEnvironmentVariable("HPR_ANIMATION_EXPECT_PIPELINE");
  Check(expected=="URP"?(pipeline!=null&&pipeline.GetType().Name=="UniversalRenderPipelineAsset"):pipeline==null,"actual selected pipeline");
  Write("pipeline.txt",expected);

  string link=Path.Combine(Out,"linked-assets","outside-by-text.json");Refuses(link,r,"linked project directory refused");Check(!File.Exists(actual),"no unintended Assets write");
  string second=Path.Combine(Out,"linked-external","outside-by-text.json");Refuses(second,r,"linked external directory refused");Check(!File.Exists(Path.Combine(Out,"ordinary","outside-by-text.json")),"no write through external alias");
  Refuses(Path.Combine(Out,"linked-external","sub","nested-forbidden.json"),r,"linked ancestor refused");Check(!File.Exists(Path.Combine(Out,"ordinary","sub","nested-forbidden.json")),"no write through linked ancestor");
  Refuses(Path.Combine(Application.dataPath,"direct-forbidden.json"),r,"direct project export refused");Check(!File.Exists(Path.Combine(Application.dataPath,"direct-forbidden.json")),"no direct write");
  Refuses(Path.Combine(Out,"missing","absent.json"),r,"missing output parent refused");
  var valid=Path.Combine(Out,"ordinary","fresh-report.json");Check(!File.Exists(valid),"fresh valid output");
  HprAnimationReleaseGateWindow.ExportFreshJson(valid,r);Check(File.ReadAllText(valid)==JsonUtility.ToJson(r,true),"complete ordinary external report");
  string first=File.ReadAllText(valid);Refuses(valid,r,"existing output refused");Check(File.ReadAllText(valid)==first,"existing report preserved");
  var dangling=Path.Combine(Out,"ordinary","dangling.json");Refuses(dangling,r,"dangling target link refused");Check(!File.Exists(Path.Combine(Out,"ordinary","uncreated-target.json")),"dangling target not created");
  Check(before.SequenceEqual(Hashes()),"all saved vendor files unchanged");Write("fixed-result.txt","HPR_ANIMATION_LINKED_EXPORT_FIXED_PASS "+Application.unityVersion);
 }
}
#endif
