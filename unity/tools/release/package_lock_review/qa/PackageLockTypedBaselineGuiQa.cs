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

public static class PackageLockTypedBaselineGuiQa
{
 static string Out=>Environment.GetEnvironmentVariable("HPR_LOCK_OUT");
 static string Current=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Packages");
 static string Base=>Path.Combine(Out,"Baseline Snapshot");
 static string BaselineManifest=>Path.Combine(Base,"manifest.json");
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static PackageLockReviewWindow window;
 static int stage;static double deadline,next;
 static string[] original;
 static byte[] baselineBytes;
 static string oldClipboard;
 static SavedPair accepted;
 const string Sentinel="HPR_PRIVATE_CLIPBOARD_UNCHANGED";
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string n,string s){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))w.WriteLine(s);}
 static bool Has(string n)=>File.Exists(Path.Combine(Out,n));
 static T Get<T>(string n)=>(T)typeof(PackageLockReviewWindow).GetField(n,Flags).GetValue(window);
 static string Hash(string p){using(var h=SHA256.Create())using(var f=File.OpenRead(p))return Convert.ToBase64String(h.ComputeHash(f));}
 static string[] OriginalHashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
 .Concat(Directory.GetFiles(Current,"*",SearchOption.AllDirectories))
 .Concat(new[]{"ProjectSettings/ProjectSettings.asset","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset","ProjectSettings/EditorSettings.asset"})
 .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>p+"="+Hash(p)).ToArray();
 static void Guard(){Check(!Application.isBatchMode&&Application.dataPath==Out+"/project/Assets","isolated graphical buyer");}
 static void Unchanged(){Check(original.SequenceEqual(OriginalHashes()),"all buyer files unchanged");}
 static void Ready(string n,string s,int nextStage){Unchanged();window.Focus();window.Repaint();Write(n,s);stage=nextStage;next=EditorApplication.timeSinceStartup+.3;}
 static void VerifyBaseline()
 {
  Check(Get<string>("baselineFolder")==Base&&SavedPackageFiles.SameCapture(Get<SavedPair>("baseline"),SavedPackageFiles.Read(Base,out _)),"exact typed baseline captured");
  Check(string.IsNullOrEmpty(Get<string>("baselineDraft")),"draft cleared after attempt");
 }
 public static void Run()
 {
  try{
   Guard();Check(!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&Directory.Exists(Base),"stable editor, private saved baseline");
   PackageLockReviewWindow.Open();window=EditorWindow.GetWindow<PackageLockReviewWindow>();window.position=new Rect(60,55,1260,920);window.Focus();
   original=OriginalHashes();baselineBytes=File.ReadAllBytes(BaselineManifest);oldClipboard=EditorGUIUtility.systemCopyBuffer;
   Write("original-before.sha256",string.Join("\n",original));
   deadline=EditorApplication.timeSinceStartup+540;next=EditorApplication.timeSinceStartup+2;stage=0;EditorApplication.update+=Tick;
  }catch(Exception e){Finish(9,e.ToString());}
 }
 static void Tick()
 {
  try{
   Guard();Check(EditorApplication.timeSinceStartup<deadline,"native GUI timeout");
   if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
   if(stage==0){Ready("inspect-ready.txt","Inspect current saved project.",1);return;}
   if(stage==1&&Has("inspect-sent.txt")&&Get<SavedPair>("current")!=null){
    Check(SavedPackageFiles.SameCapture(Get<SavedPair>("current"),SavedPackageFiles.Read(Current,out _)),"actual current capture");
    Ready("type-ready.txt","Type exact private absolute baseline path.",2);return;
   }
   if(stage==2&&Has("type-sent.txt")&&Get<string>("baselineDraft")==Base){
    Check(Get<SavedPair>("baseline")==null,"draft is not an implicit capture");
    Ready("capture-ready.txt","Capture explicitly typed baseline.",3);return;
   }
   if(stage==3&&Has("capture-sent.txt")&&Get<SavedPair>("baseline")!=null){
    VerifyBaseline();accepted=Get<SavedPair>("baseline");
    Ready("toggle-ready.txt","Show baseline differences.",4);return;
   }
   if(stage==4&&Has("toggle-sent.txt")&&Get<bool>("showChanges")){
    var rows=Get<List<Finding>>("changes");
    Check(rows.Any(x=>x.Name=="com.unity.inputsystem"&&x.Code=="REQUEST_ADDED")&&rows.Any(x=>x.Name=="com.unity.inputsystem"&&x.Code=="LOCK_ADDED"),"actual saved additions");
    EditorGUIUtility.systemCopyBuffer=Sentinel;
    Ready("copy-ready.txt","Copy actual redacted comparison.",5);return;
   }
   if(stage==5&&Has("copy-sent.txt")&&EditorGUIUtility.systemCopyBuffer!=Sentinel){
    string expected=LockReview.Summary(Get<SavedPair>("current"),Get<List<Finding>>("changes"),"Saved lock comparison");
    Check(EditorGUIUtility.systemCopyBuffer==expected&&!expected.Contains("/data/")&&!expected.Contains("file:")&&!expected.Contains("https://")&&!expected.Contains(Base),"native copy redacted");
    Write("copied-summary.txt",expected);
    Ready("relative-ready.txt","Type invalid relative draft while baseline remains captured.",6);return;
   }
   if(stage==6&&Has("relative-sent.txt")&&Get<string>("baselineDraft")=="relative/Packages"){
    Check(ReferenceEquals(accepted,Get<SavedPair>("baseline"))&&Get<bool>("showChanges"),"editing draft did not change current comparison");
    Ready("refuse-ready.txt","Explicitly capture invalid relative draft.",7);return;
   }
   if(stage==7&&Has("refuse-sent.txt")&&Get<SavedPair>("baseline")==null&&Get<string>("notice").Contains("Baseline path refused")){
    Check(string.IsNullOrEmpty(Get<string>("baselineDraft"))&&Get<SavedPair>("current")!=null&&!Get<bool>("showChanges"),"invalid capture clears only baseline");
    Ready("retype-ready.txt","Re-enter the exact absolute baseline.",8);return;
   }
   if(stage==8&&Has("retype-sent.txt")&&Get<string>("baselineDraft")==Base){
    Check(Get<SavedPair>("baseline")==null,"no implicit re-capture");
    Ready("recapture-ready.txt","Capture the restored valid draft.",9);return;
   }
   if(stage==9&&Has("recapture-sent.txt")&&Get<SavedPair>("baseline")!=null){
    VerifyBaseline();
    Ready("retoggle-ready.txt","Return to comparison.",10);return;
   }
   if(stage==10&&Has("retoggle-sent.txt")&&Get<bool>("showChanges")){
    // Only the private external fixture is altered; actual buyer project
    // manifests, source, settings and vendor files are never modified.
    File.AppendAllText(BaselineManifest,"\n");
    Check(LockReview.Compare(Get<SavedPair>("baseline"),SavedPackageFiles.Read(Base,out _)).Count==0,"same interpreted fields, changed saved bytes");
    EditorGUIUtility.systemCopyBuffer=Sentinel;
    Ready("stale-copy-ready.txt","Copy after external baseline bytes changed.",11);return;
   }
   if(stage==11&&Has("stale-copy-sent.txt")&&Get<SavedPair>("baseline")==null){
    Check(EditorGUIUtility.systemCopyBuffer==Sentinel&&Get<string>("notice").Contains("Baseline saved inputs changed"),"stale copy refused without overwriting clipboard");
    File.WriteAllBytes(BaselineManifest,baselineBytes);
    Ready("complete-ready.txt","Typed capture, draft, redaction and stale refusal verified.",12);return;
   }
   if(stage==12&&Has("finish.go"))Finish(0,"");
  }catch(Exception e){Finish(9,e.ToString());}
 }
 static void Finish(int code,string error)
 {
  EditorApplication.update-=Tick;
  try{
   if(baselineBytes!=null&&!baselineBytes.SequenceEqual(File.ReadAllBytes(BaselineManifest)))File.WriteAllBytes(BaselineManifest,baselineBytes);
   if(oldClipboard!=null)EditorGUIUtility.systemCopyBuffer=oldClipboard;
   if(code==0){Unchanged();Write("original-after.sha256",string.Join("\n",OriginalHashes()));Write("result.txt","HPR_PACKAGE_LOCK_TYPED_BASELINE_NATIVE_GUI_PASS "+Application.unityVersion);}
   else{Debug.LogError(error);if(Directory.Exists(Out))Write("failure.txt",error);}
  }catch(Exception e){Debug.LogError(e);code=9;}
  EditorApplication.Exit(code);
 }
}
#endif
