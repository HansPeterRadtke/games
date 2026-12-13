#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using HPR.PreflightWorkshop;
using HPR.ProjectPreflight;
public static class CombinedStaleQa {
 const string Name="CombinedIdentity",Root="Assets/HPRPreflightWorkshop_CombinedIdentity",P=Root+"/Problem/Training.controller",Held="Assets/HprPrivateCombinedOriginal.controller",Sentinel="Assets/HprPrivateCombinedSentinel.mat";
 static string Out=>Environment.GetEnvironmentVariable("HPR_COMBINED_IDENTITY_OUT");
 static readonly BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string name,string text){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,name),FileMode.CreateNew)))w.WriteLine(text);}
 static void Guard(){Check(Application.isBatchMode&&Application.dataPath==Out+"/project/Assets","isolated native project");}
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
 .Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset","ProjectSettings/EditorSettings.asset"})
 .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+"="+Convert.ToBase64String(h.ComputeHash(f));}).ToArray();
 static void Create(){Check(!Directory.Exists(Root)&&!File.Exists(Sentinel),"new owned fixture");var m=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(m,Sentinel);AssetDatabase.SaveAssetIfDirty(m);Check(HprWorkshop.Create(Name)==Root,"real paired example");}
 static HprProjectPreflightReport Scan(){var r=HprProjectPreflightWindow.ScanBoth(Root+"/Problem");Check(r.animator.findings.Any(x=>x.asset==P&&x.rule=="UNSATISFIABLE_TRANSITION_CONDITIONS"),"actual combined report contains original finding");return r;}
 static void SentinelSelect(){Selection.activeObject=AssetDatabase.LoadMainAssetAtPath(Sentinel);}
 static string Selected()=>Selection.activeObject==null?"":AssetDatabase.GetAssetPath(Selection.activeObject);
 static void Replace(){Check(!File.Exists(Held)&&AssetDatabase.MoveAsset(P,Held)==""&&AssetDatabase.CopyAsset(Held,P),"actual fixture replacement");AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);}
 public static void Old(){
  Guard();Create();var r=Scan();Write("old-report.json",JsonUtility.ToJson(r,true));
  string old=AssetDatabase.AssetPathToGUID(P);Replace();string newer=AssetDatabase.AssetPathToGUID(P);Check(old!=newer&&AssetDatabase.GUIDToAssetPath(old)==Held,"different replacement identity");
  SentinelSelect();var before=Hashes();var f=typeof(HprProjectPreflightWindow).GetMethod("SelectAssetIfPresent",Flags);Check(f!=null&&f.IsStatic,"exact old UI navigation helper");
  f.Invoke(null,new object[]{P});
  Check(Selected()==P&&AssetDatabase.AssetPathToGUID(Selected())==newer&&before.SequenceEqual(Hashes()),"old finding selected replacement instead of original");
  Write("old-replacement.txt","HPR_COMBINED_OLD_STALE_SELECTION_REPRODUCED\n"+old+"\n"+newer);
 }
 public static void Export(){
  Guard();var a=Environment.GetEnvironmentVariable("HPR_COMBINED_ARCHIVE");Check(!File.Exists(a)&&Directory.Exists("Assets/HPRProjectPreflightSuite"),"new native archive");
  AssetDatabase.ExportPackage("Assets/HPRProjectPreflightSuite",a,ExportPackageOptions.Recurse);
  Check(File.Exists(a)&&new FileInfo(a).Length>1000,"native package export");Write("author.txt","HPR_COMBINED_EXPORT_PASS");
 }
 static HprProjectPreflightWindow Window(){var w=ScriptableObject.CreateInstance<HprProjectPreflightWindow>();Set(w,"renderingFolder",AssetDatabase.LoadAssetAtPath<DefaultAsset>(Root+"/Problem"));return w;}
 static void Set(HprProjectPreflightWindow w,string field,object value){var f=typeof(HprProjectPreflightWindow).GetField(field,Flags);Check(f!=null,"native field "+field);f.SetValue(w,value);}
 static X Get<X>(HprProjectPreflightWindow w,string field)=>(X)typeof(HprProjectPreflightWindow).GetField(field,Flags).GetValue(w);
 static object Invoke(HprProjectPreflightWindow w,string name,params object[] args){var f=typeof(HprProjectPreflightWindow).GetMethod(name,Flags);Check(f!=null&&!f.IsStatic,"new instance helper "+name);return f.Invoke(w,args);}
 static bool Current(HprProjectPreflightWindow w)=>(bool)typeof(HprProjectPreflightWindow).GetProperty("CurrentAudit",Flags).GetValue(w);
 static void Observe(HprProjectPreflightWindow w){Set(w,"renderingFolder",AssetDatabase.LoadAssetAtPath<DefaultAsset>(Root+"/Problem"));var r=Scan();Invoke(w,"AcceptScan",r,Root+"/Problem");Check(Current(w),"current observed audit");Check(Get<System.Collections.Generic.Dictionary<string,string>>(w,"savedNavigation").ContainsKey(P),"captured original controller identity");}
 static void Refuse(HprProjectPreflightWindow w,string context){SentinelSelect();var before=Hashes();Invoke(w,"SelectAssetIfPresent",P);Check(Selected()==Sentinel&&before.SequenceEqual(Hashes()),context+" refusal preserves selection and bytes");Check(Get<string>(w,"message").StartsWith("Selection refused:",StringComparison.Ordinal),context+" visible refusal");}
 static void Allow(HprProjectPreflightWindow w,string context){SentinelSelect();var before=Hashes();Invoke(w,"SelectAssetIfPresent",P);Check(Selected()==P&&before.SequenceEqual(Hashes()),context+" current saved selection read-only");}
 static AnimatorController Controller()=>AssetDatabase.LoadAssetAtPath<AnimatorController>(P);
 static AnimatorStateTransition Transition(AnimatorController c)=>c.layers[0].stateMachine.states.Single(x=>x.state.name=="Waiting").state.transitions.Single();
 public static void Fixed(){
  Guard();
  if(!Directory.Exists(Root))Create();
  var w=Window();
  try{
   Observe(w);Allow(w,"initial");string guid=AssetDatabase.AssetPathToGUID(P);
   Invoke(w,"MarkHistorical");Check(!Current(w),"historical event invalidates");Refuse(w,"known historical");
   Invoke(w,"ExportManually");Check(Get<string>(w,"message").StartsWith("Report not written:",StringComparison.Ordinal),"historical export refused before dialog");
   Observe(w);
   Set(w,"renderingFolder",AssetDatabase.LoadAssetAtPath<DefaultAsset>(Root+"/Reference"));Check(!Current(w),"scope change invalidates");Refuse(w,"changed rendering folder");
   Observe(w);var c=Controller();var tr=Transition(c);float old=tr.duration;tr.duration=old+.123f;EditorUtility.SetDirty(tr);Check(EditorUtility.IsDirty(tr),"actual dirty subasset");
   Set(w,"historical",false);Refuse(w,"dirty controller subasset");Check(!Current(w),"dirty source marks historical");
   tr.duration=old;EditorUtility.SetDirty(tr);EditorUtility.SetDirty(c);AssetDatabase.SaveAssetIfDirty(c);
   Observe(w);var payload=File.ReadAllBytes(P);c=Controller();tr=Transition(c);tr.duration=old+.456f;EditorUtility.SetDirty(tr);EditorUtility.SetDirty(c);AssetDatabase.SaveAssetIfDirty(c);
   Check(AssetDatabase.AssetPathToGUID(P)==guid&&!payload.SequenceEqual(File.ReadAllBytes(P)),"actual same-GUID changed saved bytes");
   Set(w,"historical",false);Refuse(w,"same GUID changed bytes");Check(!Current(w),"changed saved source marks historical");
   Observe(w);Allow(w,"fresh same GUID edit");
   string held="Assets/HprPrivateCombinedReplacementHeld.controller";
   Check(!File.Exists(held)&&AssetDatabase.MoveAsset(P,held)==""&&AssetDatabase.CopyAsset(held,P),"actual same-path replacement");
   AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
   Check(AssetDatabase.AssetPathToGUID(P)!=guid&&AssetDatabase.GUIDToAssetPath(guid)==held,"actual distinct replacement");
   Set(w,"historical",false);Refuse(w,"missed notification replaced identity");Check(!Current(w),"action-time mismatch marks historical");
   Observe(w);Allow(w,"fresh replacement");
   // A report path that was never captured must never be treated as selectable.
   SentinelSelect();Invoke(w,"SelectAssetIfPresent","Assets/NotInAudit.asset");Check(Selected()==Sentinel,"uncaptured source refused");
   var report=Get<HprProjectPreflightReport>(w,"last");var before=Hashes();var path=Path.Combine(Out,"fresh-export.json");
   HprProjectPreflightWindow.SaveReportFresh(report,path);Check(File.Exists(path)&&before.SequenceEqual(Hashes()),"explicit create-only fresh export");
   var copy=JsonUtility.FromJson<HprProjectPreflightReport>(File.ReadAllText(path));Check(copy.animator.findings.Any(x=>x.asset==P),"all original findings retained in export");
   Write("fixed-result.txt","HPR_COMBINED_STALE_FIXED_PASS");
  }finally{UnityEngine.Object.DestroyImmediate(w);}
 }
 public static void Reopen(){
  Guard();var w=Window();try{Observe(w);Allow(w,"reopened fresh");Write("reopen.txt","HPR_COMBINED_STALE_REOPEN_PASS");}finally{UnityEngine.Object.DestroyImmediate(w);}
 }
}
#endif
