#if UNITY_EDITOR && UNITY_6000_1_OR_NEWER
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;
using HPR.BuildProfileReview;

// Observation only: the operator selects actual objects through native UI.
public static class ProfilePickerWitness
{
 static string Out=>Environment.GetEnvironmentVariable("HPR_BUILD_REVIEW_OUT");
 const string Fixture="Assets/HPRPrivateBuildProfileReviewQA/";
 const string Sentinel="HPR_PRIVATE_CLIPBOARD_UNCHANGED";
 static HprBuildProfileReviewWindow w;
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static string[] before;static string active,clipboard;
 static int stage;static double deadline;
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string n,string s){using(var f=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))f.WriteLine(s);}
 static bool Has(string n)=>File.Exists(Path.Combine(Out,n));
 static T Get<T>(string n)=>(T)typeof(HprBuildProfileReviewWindow).GetField(n,Flags).GetValue(w);
 static string PathOf(string n)=>AssetDatabase.GetAssetPath(Get<BuildProfile>(n));
 static string Active()=>AssetDatabase.GetAssetPath(BuildProfile.GetActiveBuildProfile());
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
 .Concat(Directory.GetFiles("Packages","*",SearchOption.AllDirectories))
 .Concat(new[]{"ProjectSettings/ProjectSettings.asset","ProjectSettings/EditorBuildSettings.asset","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset","ProjectSettings/EditorSettings.asset"}.Where(File.Exists))
 .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+"="+Convert.ToBase64String(h.ComputeHash(f));}).ToArray();
 static void Guard(){Check(Application.dataPath==Out+"/project/Assets","isolated graphical buyer");}
 static void Unchanged(){Check(before.SequenceEqual(Hashes())&&Active()==active,"read-only workflow");}
 static void Ready(string n,string s,int next){Unchanged();w.Focus();w.Repaint();Write(n,s);stage=next;}
 public static void Run()
 {
  try{
   Guard();Check(!Application.isBatchMode&&ProfileReview.Stable,"actual stable GUI");
   w=HprBuildProfileReviewWindow.Open();w.position=new Rect(60,55,1260,920);w.Focus();
   Check(Get<BuildProfile>("left")==null&&Get<BuildProfile>("right")==null,"fresh empty fields");
   before=Hashes();active=Active();clipboard=EditorGUIUtility.systemCopyBuffer;
   Write("before.sha256",string.Join("\n",before));
   deadline=EditorApplication.timeSinceStartup+480;EditorApplication.update+=Tick;
  }catch(Exception e){Finish(9,e);}
 }
 static void Tick()
 {
  try{
   Guard();Check(EditorApplication.timeSinceStartup<deadline,"native picker timeout");
   if(!ProfileReview.Stable)return;
   if(stage==0){Ready("left-ready.txt","Select Release through the actual Reference profile object picker.",1);return;}
   if(stage==1&&Has("left-sent.txt")&&PathOf("left")==Fixture+"Release.asset")
   {Check(Get<ProfileReview.Result>("last")==null,"selection alone does not scan");Ready("right-ready.txt","Select Demo through the actual Compared profile picker.",2);return;}
   if(stage==2&&Has("right-sent.txt")&&PathOf("right")==Fixture+"Demo.asset")
   {Check(Get<ProfileReview.Result>("last")==null,"pair selection alone does not scan");Ready("compare-ready.txt","Click Compare.",3);return;}
   if(stage==3&&Has("compare-sent.txt")&&Get<ProfileReview.Result>("last")!=null)
   {
    var r=Get<ProfileReview.Result>("last");Check(r.SceneChanges==2&&r.SymbolChanges==2&&r.Declared.Positions.Count==2,"exact original expected changes");
    Write("first-report.txt",r.Report);EditorGUIUtility.systemCopyBuffer=Sentinel;
    Ready("copy-ready.txt","Copy actual report.",4);return;
   }
   if(stage==4&&Has("copy-sent.txt")&&EditorGUIUtility.systemCopyBuffer!=Sentinel)
   {
    Check(EditorGUIUtility.systemCopyBuffer==Get<ProfileReview.Result>("last").Report,"full first report copied");
    Write("first-copy.txt",EditorGUIUtility.systemCopyBuffer);
    EditorGUIUtility.systemCopyBuffer=Sentinel;
    Ready("change-ready.txt","Select DisabledMoved using the Compared picker.",5);return;
   }
   if(stage==5&&Has("change-sent.txt")&&PathOf("right")==Fixture+"DisabledMoved.asset")
   {
    Check(Get<ProfileReview.Result>("last")==null,"changing selection invalidates old report");
    Check(EditorGUIUtility.systemCopyBuffer==Sentinel,"selection leaves clipboard intact");
    Ready("refuse-ready.txt","Click disabled Copy control, verify no old report.",6);return;
   }
   if(stage==6&&Has("refuse-sent.txt"))
   {
    Check(Get<ProfileReview.Result>("last")==null&&EditorGUIUtility.systemCopyBuffer==Sentinel,"stale copy refused");
    Ready("second-ready.txt","Compare the newly selected pair.",7);return;
   }
   if(stage==7&&Has("second-sent.txt")&&Get<ProfileReview.Result>("last")!=null)
   {
    var r=Get<ProfileReview.Result>("last");Check(r.SceneChanges==0&&r.SymbolChanges==0&&r.Declared.Positions.Count==2,"disabled-only declared-order result");
    Write("second-report.txt",r.Report);Ready("second-copy-ready.txt","Copy full second report.",8);return;
   }
   if(stage==8&&Has("second-copy-sent.txt")&&EditorGUIUtility.systemCopyBuffer!=Sentinel)
   {
    Check(EditorGUIUtility.systemCopyBuffer==Get<ProfileReview.Result>("last").Report,"second exact copy");
    Write("second-copy.txt",EditorGUIUtility.systemCopyBuffer);
    Ready("complete.txt","Both native picker comparisons and stale refusal verified.",9);return;
   }
   if(stage==9&&Has("finish.go"))Finish(0,null);
  }catch(Exception e){Finish(9,e);}
 }
 static void Finish(int code,Exception e)
 {
  EditorApplication.update-=Tick;
  try{
   if(clipboard!=null)EditorGUIUtility.systemCopyBuffer=clipboard;
   if(code==0){Unchanged();Write("after.sha256",string.Join("\n",Hashes()));Write("result.txt","HPR_PROFILE_PICKER_NATIVE_PASS");}
   else{Debug.LogError(e);Write("failure.txt",e.ToString());}
  }catch(Exception error){Debug.LogError(error);code=9;}
  EditorApplication.Exit(code);
 }
}
#endif
