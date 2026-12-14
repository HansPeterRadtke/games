#if UNITY_EDITOR && UNITY_6000_1_OR_NEWER
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;
using HPR.BuildProfileReview;

public static class ProfileLifecycleQa
{
 const string Root="Assets/HPRBuildProfileReviewExamples/";
 const string Sentinel="HPR_PRIVATE_CLIPBOARD_UNCHANGED";
 static string Out=>Environment.GetEnvironmentVariable("HPR_BUILD_REVIEW_OUT");
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static HprBuildProfileReviewWindow w;
 static BuildProfile reference,compared,disabled;
 static string[] baseline;
 static byte[] originalEditorSettings;
 static bool oldEnabled;
 static EnterPlayModeOptions oldOptions;
 static string oldClipboard,active;
 static int cycle,entered,returned,stage;
 static double deadline,next;
 static object domain;
 static List<string> checks=new List<string>();
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);checks.Add(m);}
 static void Write(string n,string s){using(var f=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))f.WriteLine(s);}
 static void Guard(){if(Application.dataPath!=Out+"/project/Assets")throw new InvalidOperationException("not isolated buyer");}
 static T Get<T>(string n)=>(T)typeof(HprBuildProfileReviewWindow).GetField(n,Flags).GetValue(w);
 static void Set(string n,object v)=>typeof(HprBuildProfileReviewWindow).GetField(n,Flags).SetValue(w,v);
 static object Invoke(string n)=>typeof(HprBuildProfileReviewWindow).GetMethod(n,Flags).Invoke(w,null);
 static string Active()=>AssetDatabase.GetAssetPath(BuildProfile.GetActiveBuildProfile());
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
 .Concat(Directory.GetFiles("Packages","*",SearchOption.AllDirectories))
 .Concat(new[]{"ProjectSettings/ProjectSettings.asset","ProjectSettings/EditorBuildSettings.asset","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset"}.Where(File.Exists))
 .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+"="+Convert.ToBase64String(h.ComputeHash(f));}).ToArray();
 static void Unchanged(){Check(baseline.SequenceEqual(Hashes()),"saved source and four settings unchanged");Check(Active()==active,"active profile unchanged");}
 static void Refuse(string where)
 {
  Check(Get<ProfileReview.Result>("last")==null,"prior report cleared "+where);
  EditorGUIUtility.systemCopyBuffer=Sentinel;
  Check(!(bool)Invoke("Copy")&&EditorGUIUtility.systemCopyBuffer==Sentinel,"stale copy refused "+where);
 }
 static void Audit()
 {
  Set("left",reference);Set("right",cycle%2==0?compared:disabled);
  Invoke("Scan");var r=Get<ProfileReview.Result>("last");
  Check(r!=null&&r.SceneWarnings==0&&r.Declared.Positions.Count==2,"current exact native pair reviewed");
  Check(r.SceneChanges==(cycle%2==0?2:0)&&r.SymbolChanges==(cycle%2==0?2:0),"expected selected scene and symbol differences");
  Check(ProfileReview.Same(r,ProfileReview.Compare(reference,cycle%2==0?compared:disabled)),"exact observed pair identity");
  Check((bool)Invoke("Copy")&&EditorGUIUtility.systemCopyBuffer==r.Report,"fresh copy equals current report");
  Write("edit-report-"+cycle+".txt",r.Report);
  Unchanged();
 }
 public static void Run()
 {
  try{
   Guard();Check(!Application.isBatchMode&&ProfileReview.Stable,"stable graphical native Editor");
   oldEnabled=EditorSettings.enterPlayModeOptionsEnabled;oldOptions=EditorSettings.enterPlayModeOptions;
   originalEditorSettings=File.ReadAllBytes("ProjectSettings/EditorSettings.asset");
   oldClipboard=EditorGUIUtility.systemCopyBuffer;domain=new object();
   reference=AssetDatabase.LoadAssetAtPath<BuildProfile>(Root+"ReleaseExample.asset");
   compared=AssetDatabase.LoadAssetAtPath<BuildProfile>(Root+"DemoExample.asset");
   disabled=AssetDatabase.LoadAssetAtPath<BuildProfile>(Root+"DisabledOrderExample.asset");
   Check(reference!=null&&compared!=null&&disabled!=null,"all three exact imported sample profiles");
   var s=EditorSceneManager.OpenScene(Root+"ReleaseBoot.unity",OpenSceneMode.Single);
   Check(s.IsValid()&&!s.isDirty,"saved native sample scene");
   w=HprBuildProfileReviewWindow.Open();w.position=new Rect(60,55,1260,920);w.Focus();
   baseline=Hashes();active=Active();Write("before.sha256",string.Join("\n",baseline));
   deadline=EditorApplication.timeSinceStartup+240;next=EditorApplication.timeSinceStartup+1;stage=0;
   EditorApplication.playModeStateChanged+=PlayChanged;EditorApplication.update+=Tick;
  }catch(Exception e){Finish(9,e);}
 }
 static void PlayChanged(PlayModeStateChange s)
 {
  try{
   if(s==PlayModeStateChange.EnteredPlayMode){
    Check(stage==1,"expected Play entry");entered++;
    Check(domain!=null,"same scripting domain retained");Check(!ProfileReview.Stable,"Play not stable Edit");
    Refuse("in Play");
    bool refused=false;try{ProfileReview.Compare(reference,compared);}catch(InvalidOperationException){refused=true;}
    Check(refused,"direct current scan refuses Play");
    next=EditorApplication.timeSinceStartup+1;stage=2;
   } else if(s==PlayModeStateChange.EnteredEditMode){
    Check(stage==3,"expected Edit return");returned++;
    Check(domain!=null,"same scripting domain after return");Refuse("after return");
    next=EditorApplication.timeSinceStartup+.8;stage=4;
   }
  }catch(Exception e){Finish(9,e);}
 }
 static void Tick()
 {
  try{
   Guard();Check(EditorApplication.timeSinceStartup<deadline,"lifecycle deadline");
   if(EditorApplication.timeSinceStartup<next)return;
   if(stage==0&&ProfileReview.Stable){
    if(cycle==4){Audit();Finish(0,null);return;}
    EditorSettings.enterPlayModeOptionsEnabled=true;
    EditorSettings.enterPlayModeOptions=cycle<2?EnterPlayModeOptions.DisableDomainReload:
     EnterPlayModeOptions.DisableDomainReload|EnterPlayModeOptions.DisableSceneReload;
    Audit();stage=1;EditorApplication.EnterPlaymode();return;
   }
   if(stage==2){stage=3;EditorApplication.ExitPlaymode();return;}
   if(stage==4&&ProfileReview.Stable){
    Unchanged();Write("cycle-"+(cycle+1)+".txt","PASS flags="+(int)EditorSettings.enterPlayModeOptions+
      "; entered="+entered+"; returned="+returned+"; prior report invalidated; stale copy refused; active profile and saved files unchanged.");
    cycle++;stage=0;next=EditorApplication.timeSinceStartup+.6;
   }
  }catch(Exception e){Finish(9,e);}
 }
 static bool ending;
 static void Finish(int code,Exception e)
 {
  if(ending)return;ending=true;
  EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=PlayChanged;
  try{
   if(oldClipboard!=null)EditorGUIUtility.systemCopyBuffer=oldClipboard;
   if(originalEditorSettings!=null){
    EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;
    AssetDatabase.SaveAssets();
    // Restore only the exact disposable QA settings file if native serialization differs.
    if(!originalEditorSettings.SequenceEqual(File.ReadAllBytes("ProjectSettings/EditorSettings.asset")))
      File.WriteAllBytes("ProjectSettings/EditorSettings.asset",originalEditorSettings);
    Check(originalEditorSettings.SequenceEqual(File.ReadAllBytes("ProjectSettings/EditorSettings.asset")),"original Editor settings bytes restored");
   }
   if(code==0){
    Check(entered==4&&returned==4,"four real Play entries and Edit returns");
    Unchanged();Write("after.sha256",string.Join("\n",Hashes()));
    Write("assertions.txt",string.Join("\n",checks.Distinct()));
    Write("result.txt","HPR_PROFILE_FOUR_FASTPLAY_CYCLES_PASS");
   }else{Debug.LogError(e);Write("failure.txt",e.ToString());}
  }catch(Exception ex){Debug.LogError(ex);code=9;}
  EditorApplication.Exit(code);
 }
}
#endif
