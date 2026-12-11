#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using HPR.AnimationReleaseGate;
using HPR.AnimationEventAudit;
using HPR.AnimatorContract;
public static class HprCombinedDispatchQa
{
 const string ScopeRoot="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_de5f22043868fec5a9ff/";
 static string Out=>Environment.GetEnvironmentVariable("HPR_GATE_OUT");
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Scope(){Check(Application.dataPath.StartsWith(ScopeRoot,StringComparison.Ordinal)&&Directory.Exists(Out)&&Out.StartsWith(ScopeRoot,StringComparison.Ordinal),"exact private scope");}
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories).Where(p=>!p.StartsWith("Assets/Editor/")&&!p.StartsWith("Assets/HPRAnimatorContract/")&&!p.StartsWith("Assets/HPRAnimationEventAudit/")&&!p.StartsWith("Assets/HPRAnimationReleaseGate/")).Concat(new[]{"Packages/manifest.json"}).OrderBy(p=>p,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+" "+BitConverter.ToString(h.ComputeHash(f));}).ToArray();
 static void Write(string n,string s){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))w.WriteLine(s);}
 static void Verify(HprAnimationReleaseReport r,bool old,bool scoped)
 {
  Check(r!=null&&r.status=="ERRORS_FOUND"&&r.animator!=null&&r.events!=null,"combined actual scan");
  Check(r.animator.controllersChecked==14&&r.animator.definiteFindings==15&&r.animator.findings.Count(x=>x.rule=="UNSATISFIABLE_TRANSITION_CONDITIONS")==6,"exact full animator scan "+r.animator.controllersChecked+" "+r.animator.definiteFindings);
  Check(r.events.prefabsInspected==(scoped?6:14)&&r.events.animationEventsInspected==(scoped?10:20)&&r.events.failures==(scoped?2:5)&&r.events.reviews==(old?(scoped?0:5):(scoped?3:8)),"combined saved event counts "+r.events.prefabsInspected+" "+r.events.animationEventsInspected+" "+r.events.failures+" "+r.events.reviews);
  Check(r.events.findings.Count(x=>x.code=="ANIMATOR_DISABLED_SAVED")== (old?0:2)&&r.events.findings.Count(x=>x.code=="ANIMATOR_INACTIVE_SAVED")== (old?0:1),"saved reviews not suppressed or duplicated");
  Check(r.events.findings.Count(x=>x.prefabPath.EndsWith("/DisabledMissing.prefab")&&x.code=="NO_RECEIVER_METHOD")==2,"both latent missing receivers retained");
  if(!old){var nested=r.events.findings.Single(x=>x.code=="ANIMATOR_INACTIVE_SAVED");Check(nested.animatorPath=="Inactive container/Animated child","saved nested path");var formatter=typeof(HprAnimationReleaseGateWindow).GetMethod("FormatEventFinding",BindingFlags.Static|BindingFlags.NonPublic);Check(formatter!=null,"buyer display formatter");foreach(var finding in r.events.findings){var line=(string)formatter.Invoke(null,new object[]{finding});Check(line.Contains(finding.code)&&line.Contains(finding.prefabPath)&&line.Contains(finding.animatorPath)&&line.Contains(finding.explanation),"exact buyer display evidence");if(string.IsNullOrEmpty(finding.functionName))Check(line.Contains("saved configuration"),"saved observation is not a callback");else Check(line.Contains(finding.functionName),"actual callback name retained");}}
 }
 static void Native(bool old)
 {
  Scope();Check(Application.isBatchMode,"private batch only");var before=Hashes();var r=HprAnimationReleaseGateWindow.ScanBoth();Verify(r,old,false);var scoped=HprAnimationReleaseGateWindow.ScanBoth("Assets/HprPrivateDispatchQA");Verify(scoped,old,true);
  var invalid=HprAnimationReleaseGateWindow.ScanBoth("Packages");Check(invalid.status=="INCOMPLETE"&&invalid.events.status=="INCOMPLETE","incomplete priority");
  var clearAnimator=new AnimatorContractReport{status="NO_ISSUES_IN_CHECKED_CONTRACTS",controllersChecked=1};var review=new HprEventAuditReport{status="REVIEW",reviews=1,animationEventsInspected=1};Check(HprAnimationReleaseGateWindow.Classify(clearAnimator,review)=="REVIEW_REQUIRED","review-only combined classification");
  string file=Path.Combine(Out,old?"old-combined.json":"new-combined.json");HprAnimationReleaseGateWindow.ExportFreshJson(file,r);var text=File.ReadAllText(file);Check(text.Contains("NO_RECEIVER_METHOD")&&text.Contains("UNSATISFIABLE_TRANSITION_CONDITIONS")&&(text.Contains("ANIMATOR_INACTIVE_SAVED")==!old),"actual JSON findings");bool refused=false;try{HprAnimationReleaseGateWindow.ExportFreshJson(file,r);}catch(IOException){refused=true;}Check(refused&&File.ReadAllText(file)==text,"create-only report");
  refused=false;var forbidden=Path.GetFullPath("Assets/forbidden-combined.json");try{HprAnimationReleaseGateWindow.ExportFreshJson(forbidden,r);}catch(IOException){refused=true;}Check(refused&&!File.Exists(forbidden),"inside project refusal");Check(before.SequenceEqual(Hashes()),"all saved nonvendor source preserved");
  Write(old?"old-scoped.json":"new-scoped.json",JsonUtility.ToJson(scoped,true));Write(old?"old-fixture-hashes.txt":"new-fixture-hashes.txt",string.Join("\n",before));Write(old?"old-result.txt":"new-result.txt",old?"HPR_COMBINED_OLD_DISPATCH_OMISSION_REPRODUCED":"HPR_COMBINED_DISPATCH_R1_PASS");
 }
 public static void Baseline()=>Native(true);public static void Corrected()=>Native(false);
 static HprAnimationReleaseGateWindow w;static int stage;static double next,deadline;static string[] beforeGui;
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static void Delay(int n){stage=n;next=EditorApplication.timeSinceStartup+.85;w.Repaint();}
 static void Fail(Exception e){Debug.LogError("HPR_COMBINED_GUI_FAIL "+e);EditorApplication.update-=Tick;EditorApplication.Exit(9);}
 public static void OpenGui(){try{Scope();Check(!Application.isBatchMode,"real GUI required");beforeGui=Hashes();w=HprAnimationReleaseGateWindow.Open();w.position=new Rect(60,55,1320,1060);w.Focus();typeof(HprAnimationReleaseGateWindow).GetField("selectedPrefabFolder",Flags).SetValue(w,AssetDatabase.LoadAssetAtPath<DefaultAsset>("Assets/HprPrivateDispatchQA"));deadline=EditorApplication.timeSinceStartup+240;Delay(0);EditorApplication.update+=Tick;}catch(Exception e){Fail(e);}}
 static void Tick(){try{Check(EditorApplication.timeSinceStartup<deadline,"GUI timeout");if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;if(stage==0){Write("ready.txt","Actual saved dispatch folder selected");stage=1;return;}if(stage==1){var r=(HprAnimationReleaseReport)typeof(HprAnimationReleaseGateWindow).GetField("report",Flags).GetValue(w);if(r==null)return;Verify(r,false,true);Check(beforeGui.SequenceEqual(Hashes()),"actual scan read-only");Write("report.json",JsonUtility.ToJson(r,true));Delay(2);return;}if(stage==2){Write("scan-ready.txt","Actual combined mouse scan passed");stage=3;return;}if(stage==3&&File.Exists(Path.Combine(Out,"finish.go"))){Check(beforeGui.SequenceEqual(Hashes()),"all saved source unchanged");Write("result.txt","HPR_COMBINED_DISPATCH_GUI_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);}}catch(Exception e){Fail(e);}}
}
#endif
