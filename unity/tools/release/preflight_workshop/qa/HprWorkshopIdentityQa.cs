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
using Object=UnityEngine.Object;

public static class HprWorkshopIdentityQa
{
 const string Scope="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_b11cc4a6f58f2625cf78/";
 const string Vendor="Assets/HPRProjectPreflightSuite", Existing="Assets/HprPrivateIdentitySentinel.mat";
 const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static string Out=>Environment.GetEnvironmentVariable("HPR_WORKSHOP_OUT");
 static int checks;
 static void Check(bool v,string m){checks++;if(!v)throw new InvalidOperationException("Workshop identity QA: "+m);}
 static void Guard(){Check(Application.isBatchMode&&Directory.Exists(Out)&&Out.StartsWith(Scope,StringComparison.Ordinal)&&Application.dataPath==Out+"/project/Assets","exact private project");}
 static void Write(string name,string text){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,name),FileMode.CreateNew)))w.WriteLine(text);}
 static string Hash(string p){using(var f=File.OpenRead(p))using(var h=SHA256.Create())return Convert.ToBase64String(h.ComputeHash(f));}
 static string[] Hashes(string root)=>Directory.GetFiles(root,"*",SearchOption.AllDirectories).OrderBy(p=>p,StringComparer.Ordinal).Select(p=>p+"="+Hash(p)).ToArray();
 static string[] Originals()=>Hashes(Vendor).Concat(new[]{Vendor+".meta="+Hash(Vendor+".meta"),"Packages/manifest.json="+Hash("Packages/manifest.json"),"Packages/packages-lock.json="+Hash("Packages/packages-lock.json"),"ProjectSettings/ProjectSettings.asset="+Hash("ProjectSettings/ProjectSettings.asset"),"ProjectSettings/GraphicsSettings.asset="+Hash("ProjectSettings/GraphicsSettings.asset"),Existing+"="+Hash(Existing),Existing+".meta="+Hash(Existing+".meta")}).ToArray();
 static void Sentinel(){
  if(!File.Exists(Existing)){var shader=Shader.Find("Standard");Check(shader!=null,"existing shader");var m=new Material(shader){name="Private sentinel"};AssetDatabase.CreateAsset(m,Existing);AssetDatabase.SaveAssetIfDirty(m);}
 }
 static void Good(WorkshopResult r){Check(!r.incomplete&&r.expectedCasesObserved&&r.animationProblem.definiteFindings==1&&r.animationReference.definiteFindings==0&&r.renderingProblem.definiteFailures==1&&r.renderingReference.definiteFailures==0,"actual paired lesson "+r.reason);}
 static string Root(string n)=>HprWorkshop.Folder(n);
 static string PathFor(string n)=>Root(n)+"/Problem/Training.controller";
 static void Move(string old,string next){Check(File.Exists(old)&&!File.Exists(next),"exact owned move");Check(AssetDatabase.MoveAsset(old,next)=="","native move");}
 static string Replace(string n){
  string path=PathFor(n),held="Assets/HprPrivateIdentityHeld_"+n+".controller",original=AssetDatabase.AssetPathToGUID(path);
  Move(path,held);Check(AssetDatabase.CopyAsset(held,path),"native replacement at old path");AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  string next=AssetDatabase.AssetPathToGUID(path);Check(next!=original&&AssetDatabase.GUIDToAssetPath(original)==held&&AssetDatabase.GUIDToAssetPath(next)==path,"actual replacement identity");
  return original;
 }
 static HprWorkshopWindow Window(string n,WorkshopResult r,bool stale){
  var w=ScriptableObject.CreateInstance<HprWorkshopWindow>();
  var t=typeof(HprWorkshopWindow);t.GetField("suffix",Flags).SetValue(w,n);t.GetField("last",Flags).SetValue(w,r);t.GetField("stale",Flags).SetValue(w,stale);return w;
 }
 static void Select(HprWorkshopWindow w){typeof(HprWorkshopWindow).GetMethod("Select",Flags).Invoke(w,new object[]{HprWorkshop.Problem,"Training.controller"});}
 static void ReviewIdentity(WorkshopResult r){Check(!string.IsNullOrEmpty((string)typeof(WorkshopResult).GetField("savedIdentity").GetValue(r)),"actual saved identity");}
 static bool Refuses(WorkshopResult r,string n){
  try{typeof(HprWorkshop).GetMethod("SelectReviewedExample").Invoke(null,new object[]{r,n,HprWorkshop.Problem,"Training.controller"});return false;}
  catch(TargetInvocationException e){return e.InnerException is InvalidOperationException || e.InnerException is IOException;}
 }
 public static void Old(){
  Guard();Sentinel();var originals=Originals();const string n="OldIdentity";Check(HprWorkshop.Create(n)==Root(n),"actual old lesson creation");
  var report=HprWorkshop.Review(n);Good(report);string prior=Replace(n);var replacement=AssetDatabase.AssetPathToGUID(PathFor(n));
  var w=Window(n,report,true);try{
   Selection.activeObject=AssetDatabase.LoadMainAssetAtPath(Existing);Select(w);
   Check(Selection.activeObject!=null&&AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(Selection.activeObject))==replacement,"old stale window action selected replacement");
  }finally{Object.DestroyImmediate(w);}
  Check(originals.SequenceEqual(Originals()),"old witness preserves unrelated saved assets");
  Write("old-actual.json",JsonUtility.ToJson(report,true));Write("old-replacement.txt","HPR_WORKSHOP_OLD_STALE_SELECTION_REPRODUCED\n"+prior+"\n"+replacement);
 }
 public static void Export(){
  Guard();string p=Environment.GetEnvironmentVariable("HPR_WORKSHOP_ARCHIVE");
  Check(p==Scope+"native/HPR_Project_Preflight_Workshop_IDENTITY_PRIVATE.unitypackage"&&!File.Exists(p),"exact new archive");
  AssetDatabase.ExportPackage(Vendor,p,ExportPackageOptions.Recurse);
  Check(File.Exists(p)&&new FileInfo(p).Length>2000,"native archive");Debug.Log("HPR_WORKSHOP_IDENTITY_EXPORT_PASS");
 }
 public static void Fixed(){
  Guard();Sentinel();var original=Originals();const string n="IdentityWitness";
  var sentinel=AssetDatabase.LoadAssetAtPath<Material>(Existing);var color=sentinel.color;sentinel.color=Color.red;EditorUtility.SetDirty(sentinel);
  Check(HprWorkshop.Create(n)==Root(n),"native new lesson");Check(EditorUtility.IsDirty(sentinel)&&original.SequenceEqual(Originals()),"unrelated dirty sentinel preserved");
  sentinel.color=color;AssetDatabase.SaveAssetIfDirty(sentinel);Check(original.SequenceEqual(Originals()),"sentinel restored to original bytes");
  var report=HprWorkshop.Review(n);Good(report);ReviewIdentity(report);
  string path=PathFor(n);var first=AssetDatabase.AssetPathToGUID(path);
  var w=Window(n,report,false);try{Select(w);Check(AssetDatabase.GetAssetPath(Selection.activeObject)==path&&AssetDatabase.AssetPathToGUID(path)==first,"current actual window navigation");}finally{Object.DestroyImmediate(w);}
  // A saved edit retains GUID but invalidates the previous review.
  var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
  var transition=controller.layers[0].stateMachine.states.Single(s=>s.state.name=="Waiting").state.transitions.Single();
  var before=Hashes(Root(n));
  transition.duration+=.125f;EditorUtility.SetDirty(transition);
  var dirty=HprWorkshop.Review(n);Check(dirty.incomplete&&!dirty.expectedCasesObserved,"dirty controller subasset refused");
  Check(Refuses(report,n)&&before.SequenceEqual(Hashes(Root(n))),"dirty review selection refused without saving");
  // Save only the owned changed subasset; same GUID and findings.
  AssetDatabase.SaveAssetIfDirty(transition);AssetDatabase.SaveAssetIfDirty(controller);AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  Check(AssetDatabase.AssetPathToGUID(path)==first&&!before.SequenceEqual(Hashes(Root(n))),"real saved edit preserves GUID and changes bytes");
  Check(Refuses(report,n),"old snapshot refuses same-GUID changed bytes");
  var revised=HprWorkshop.Review(n);Good(revised);ReviewIdentity(revised);
  Check((string)typeof(WorkshopResult).GetField("savedIdentity").GetValue(revised)!=(string)typeof(WorkshopResult).GetField("savedIdentity").GetValue(report),"new saved review identity");
  var held=Replace(n);Check(held==first,"exact original moved");
  var current=AssetDatabase.AssetPathToGUID(path);Check(current!=first,"replacement has different identity");
  foreach(var stale in new[]{true,false}){
   var window=Window(n,revised,stale);try{
    Selection.activeObject=sentinel;Select(window);Check(Selection.activeObject==sentinel,"stale/replaced actual window action refuses selection");
   }finally{Object.DestroyImmediate(window);}
  }
  Check(Refuses(revised,n),"direct reviewed navigation refuses reused path");
  var fresh=HprWorkshop.Review(n);Good(fresh);ReviewIdentity(fresh);
  var valid=Window(n,fresh,false);try{Select(valid);Check(AssetDatabase.GetAssetPath(Selection.activeObject)==path&&AssetDatabase.AssetPathToGUID(path)==current,"fresh review selects intended new identity");}finally{Object.DestroyImmediate(valid);}
  Check(Refuses(fresh,"OtherName"),"different review scope refused");
  Check(Refuses(HprWorkshop.Review("MissingIdentity"),n),"incomplete review refused");
  Check(original.SequenceEqual(Originals()),"all original saved bytes preserved");
  Write("original.sha256",string.Join("\n",original));Write("generated.sha256",string.Join("\n",Hashes(Root(n))));
  Write("fresh-report.json",JsonUtility.ToJson(fresh,true));Write("identities.txt",first+"\n"+current);Write("result.txt","HPR_WORKSHOP_IDENTITY_NATIVE_PASS "+Application.unityVersion+" checks="+checks);
 }
 public static void Reopen(){
  Guard();const string n="IdentityWitness";var before=Originals();
  Check(File.ReadAllText(Path.Combine(Out,"original.sha256")).TrimEnd()==string.Join("\n",before),"original bytes after actual reopen");
  Check(File.ReadAllText(Path.Combine(Out,"generated.sha256")).TrimEnd()==string.Join("\n",Hashes(Root(n))),"generated bytes after actual reopen");
  var r=HprWorkshop.Review(n);Good(r);ReviewIdentity(r);var previous=JsonUtility.FromJson<WorkshopResult>(File.ReadAllText(Path.Combine(Out,"fresh-report.json")));
  Check((string)typeof(WorkshopResult).GetField("savedIdentity").GetValue(r)==(string)typeof(WorkshopResult).GetField("savedIdentity").GetValue(previous),"same actual saved identity after fresh process");
  var w=Window(n,r,false);try{Select(w);Check(AssetDatabase.GetAssetPath(Selection.activeObject)==PathFor(n),"fresh process reviewed selection");}finally{Object.DestroyImmediate(w);}
  Check(before.SequenceEqual(Originals()),"reopened review non-mutating");
  Write("reopen.txt","HPR_WORKSHOP_IDENTITY_REOPEN_PASS "+Application.unityVersion+" checks="+checks);
 }
}
#endif
