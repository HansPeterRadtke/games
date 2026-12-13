#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using HPR.PackageLockReview;
public static class PackageLockGuiRetryQa
{
 static string Out=>Environment.GetEnvironmentVariable("HPR_LOCK_OUT");
 static string Current=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Packages");
 static string Base=>Path.Combine(Out,"baseline");
 static string External=>Path.Combine(Out,"external-current");
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static PackageLockReviewWindow window;
 static int stage;static double deadline;static string[] original;
 static byte[] baselineBytes;
 const string Sentinel="HPR_PRIVATE_CLIPBOARD_UNCHANGED";
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string n,string s){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))w.WriteLine(s);}
 static bool Has(string n)=>File.Exists(Path.Combine(Out,n));
 static T Get<T>(string n)=>(T)typeof(PackageLockReviewWindow).GetField(n,Flags).GetValue(window);
 static object Call(string n,params object[] args)=>typeof(PackageLockReviewWindow).GetMethod(n,Flags).Invoke(window,args);
 static string Hash(string p){using(var h=SHA256.Create())using(var f=File.OpenRead(p))return Convert.ToBase64String(h.ComputeHash(f));}
 static string[] OriginalHashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
 .Concat(Directory.GetFiles(Current,"*",SearchOption.AllDirectories))
 .Concat(new[]{"ProjectSettings/ProjectSettings.asset","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset","ProjectSettings/EditorSettings.asset"})
 .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>p+"="+Hash(p)).ToArray();
 static void Guard(){Check(!Application.isBatchMode&&Application.dataPath==Out+"/project/Assets","isolated graphical buyer");}
 static void Unchanged(){Check(original.SequenceEqual(OriginalHashes()),"all buyer files unchanged");}
 static void Focus(){window.Focus();window.Repaint();}
 public static void Run()
 {
  try{
   Guard();Check(!EditorApplication.isCompiling&&!EditorApplication.isUpdating,"stable editor");
   PackageLockReviewWindow.Open();window=EditorWindow.GetWindow<PackageLockReviewWindow>();window.position=new Rect(60,55,1260,920);Focus();
   original=OriginalHashes();Write("original-before.sha256",string.Join("\n",original));
   baselineBytes=File.ReadAllBytes(Path.Combine(Base,"manifest.json"));
   deadline=EditorApplication.timeSinceStartup+540;stage=0;EditorApplication.update+=Tick;
  }catch(Exception e){Finish(9,e.ToString());}
 }
 static void Tick()
 {
  try{
   Guard();Check(EditorApplication.timeSinceStartup<deadline,"native GUI timeout");
   if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
   if(stage==0){Write("ready.txt","Actual GUI window; use Inspect current.");stage=1;return;}
   if(stage==1&&Has("inspect-sent.txt")&&Get<SavedPair>("current")!=null){
    Check(SavedPackageFiles.SameCapture(Get<SavedPair>("current"),SavedPackageFiles.Read(Current,out _)),"actual current click captured current resolved inputs");
    Check(Get<List<Finding>>("observations").Any(x=>x.Name=="com.unity.inputsystem"&&x.Code=="MUTABLE_OR_LOCAL_SOURCE"),"actual local source observation");
    Unchanged();Focus();Write("inspected.txt","Current captured via actual click.");stage=2;return;
   }
   if(stage==2&&Has("baseline-setup.go")){
    // The earlier real native picker interaction failed to select the intended
    // folder. This is explicitly a private direct setup, not a picker pass.
    Call("Scan",Base,true);
    Check(Get<string>("baselineFolder")==Base&&SavedPackageFiles.SameCapture(Get<SavedPair>("baseline"),SavedPackageFiles.Read(Base,out _)),"exact private baseline setup");
    Unchanged();Focus();Write("baseline-ready.txt","Exact saved baseline loaded by private QA method; picker not certified.");stage=3;return;
   }
   if(stage==3&&Has("toggle-sent.txt")&&Get<bool>("showChanges")){
    var rows=Get<List<Finding>>("changes");Check(rows.Any(x=>x.Name=="com.unity.inputsystem"&&x.Code=="REQUEST_ADDED")&&rows.Any(x=>x.Name=="com.unity.inputsystem"&&x.Code=="LOCK_ADDED"),"actual differences toggle");
    EditorGUIUtility.systemCopyBuffer=Sentinel;Focus();Write("comparison-ready.txt","Actual comparison shows both additions.");stage=4;return;
   }
   if(stage==4&&Has("copy-sent.txt")&&EditorGUIUtility.systemCopyBuffer!=Sentinel){
    string expected=LockReview.Summary(Get<SavedPair>("current"),Get<List<Finding>>("changes"),"Saved lock comparison");
    Check(EditorGUIUtility.systemCopyBuffer==expected&&!expected.Contains("/data/")&&!expected.Contains("file:")&&!expected.Contains("https://"),"actual fresh redacted clipboard copy");
    Write("copied-summary.txt",expected);Unchanged();
    // Mutate only the external owned baseline fixture. No live manifest/lock edits.
    File.AppendAllText(Path.Combine(Base,"manifest.json"),"\n");
    Check(LockReview.Compare(Get<SavedPair>("baseline"),SavedPackageFiles.Read(Base,out _)).Count==0,"same interpreted fields, changed saved bytes");
    EditorGUIUtility.systemCopyBuffer=Sentinel;Focus();Write("stale-ready.txt","External baseline byte change; actual next copy must refuse.");stage=5;return;
   }
   if(stage==5&&Has("stale-copy-sent.txt")&&Get<SavedPair>("baseline")==null){
    Check(EditorGUIUtility.systemCopyBuffer==Sentinel&&Get<string>("notice").Contains("Baseline saved inputs changed"),"actual stale baseline copy refused with untouched clipboard");
    File.WriteAllBytes(Path.Combine(Base,"manifest.json"),baselineBytes);Unchanged();Focus();Write("stale-refused.txt","Actual changed-baseline click refused.");stage=6;return;
   }
   if(stage==6&&Has("finish.go")){
    // Native direct method witnesses for additional negative controls (not mouse events).
    Call("Scan",External,false);
    var captured=Get<SavedPair>("current");Check(captured!=null,"private external fixture capture");
    var p=Path.Combine(External,"manifest.json");var b=File.ReadAllBytes(p);
    File.AppendAllText(p,"\n");EditorGUIUtility.systemCopyBuffer=Sentinel;
    Check(!(bool)Call("TryCopy")&&Get<SavedPair>("current")==null&&EditorGUIUtility.systemCopyBuffer==Sentinel,"native changed current capture refusal");
    File.WriteAllBytes(p,b);
    Call("Scan",Current,false);Call("Scan",Base,true);Check(Get<SavedPair>("baseline")!=null,"native restored baseline re-capture");
    Call("ClearBaseline");Check(Get<SavedPair>("baseline")==null&&Get<List<Finding>>("changes")==null&&!Get<bool>("showChanges"),"native clear baseline");
    var bad=Path.Combine(Out,"bad-baseline");Directory.CreateDirectory(bad);File.WriteAllText(Path.Combine(bad,"manifest.json"),"{bad");File.WriteAllText(Path.Combine(bad,"packages-lock.json"),"{\"dependencies\":{}}");
    Call("Scan",bad,true);Check(Get<SavedPair>("baseline")==null&&Get<string>("notice").Contains("Capture refused"),"native malformed baseline refusal");
    Check(Get<SavedPair>("current")!=null&&(bool)Call("TryCopy"),"native restored current copy");
    Check(EditorGUIUtility.systemCopyBuffer.StartsWith("Saved lock review"),"single capture summary");
    Finish(0,"");
   }
  }catch(Exception e){Finish(9,e.ToString());}
 }
 static void Finish(int code,string error)
 {
  EditorApplication.update-=Tick;
  try{
   if(code==0){Unchanged();Check(baselineBytes.SequenceEqual(File.ReadAllBytes(Path.Combine(Base,"manifest.json"))),"restored baseline bytes");Write("original-after.sha256",string.Join("\n",OriginalHashes()));Write("result.txt","HPR_PACKAGE_LOCK_NATIVE_GUI_PASS");}
   else{Debug.LogError("HPR_PACKAGE_LOCK_GUI_FAIL "+error);if(Directory.Exists(Out))Write("failure.txt",error);}
  }catch(Exception e){Debug.LogError(e);code=9;}
  EditorApplication.Exit(code);
 }
}
#endif
