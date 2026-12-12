#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.PackageManager;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEngine;
using HPR.ResourceKeyReview;
public static class HprResourcePackageQa
{
 const string Scope="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_71da5cea34e2f60c0377/";
 const string A="Packages/com.hpr.resourcekey.fixture.a", B="Packages/com.hpr.resourcekey.fixture.b", Asset="Assets/HprPrivatePackageResourceQA/Resources/HPRResourcePackageQA/AssetKey.txt";
 const string Prefix="HPRResourcePackageQA/";
 const string Unique=A+"/Resources/"+Prefix+"Unique.txt", Moved=A+"/Resources/"+Prefix+"ToMove.txt", MovedTo=A+"/Resources/"+Prefix+"AssetKey.txt";
 const string Shared=B+"/Resources/"+Prefix+"Shared.txt", Duplicate=B+"/Resources/"+Prefix+"Unique.txt";
 const string EditorOnly=A+"/Editor/Resources/"+Prefix+"EditorOnly.txt";
 static string Out=>Environment.GetEnvironmentVariable("HPR_KEY_OUT");
 static int checks;
 static void Check(bool v,string m){checks++;if(!v)throw new InvalidOperationException(m);}
 static void Guard(bool batch){Check(Application.isBatchMode==batch&&Application.dataPath.StartsWith(Scope,StringComparison.Ordinal)&&Directory.Exists(Out)&&Out.StartsWith(Scope,StringComparison.Ordinal),"exact private receipt scope");}
 static void Write(string name,string text){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,name),FileMode.CreateNew)))w.WriteLine(text);}
 static string[] Hashes(){
  var files=Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
      .Concat(Directory.GetFiles(A,"*",SearchOption.AllDirectories)).Concat(Directory.GetFiles(B,"*",SearchOption.AllDirectories))
      .Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json"});
  return files.OrderBy(p=>p,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+" "+BitConverter.ToString(h.ComputeHash(f));}).ToArray();
 }
 static void ActualPackage(string path,string name){
  var p=PackageInfo.FindForAssetPath(path);
  Check(p!=null&&p.name==name&&p.assetPath=="Packages/"+name&&p.version=="1.0.0"&&p.source==PackageSource.Embedded,"actual embedded package registration "+path);
  string guid=AssetDatabase.AssetPathToGUID(path);
  Check(!string.IsNullOrEmpty(guid)&&AssetDatabase.GUIDToAssetPath(guid)==path&&AssetDatabase.GetMainAssetTypeAtPath(path)==typeof(TextAsset),"native package asset identity "+path);
 }
 static void ActualLoad(string key,string path,string text){
  var x=Resources.Load<TextAsset>(key);
  Check(x!=null&&x.text.Trim()==text&&AssetDatabase.GetAssetPath(x)==path,"actual unique lookup "+key);
 }
 static KeyAsset[] Fixture(KeyInventory x)=>x.assets.Where(a=>a.key.StartsWith(Prefix,StringComparison.Ordinal)).ToArray();
 static bool Complete(KeyInventory x)=>x.status!="INCOMPLETE"&&HprResourceKeys.Usable(x);
 static KeyInventory Initial(){
  var before=Hashes();
  ActualPackage(Unique,"com.hpr.resourcekey.fixture.a");ActualPackage(Moved,"com.hpr.resourcekey.fixture.a");ActualPackage(Shared,"com.hpr.resourcekey.fixture.b");
  ActualLoad("hprresourcepackageqa/unique",Unique,"package-a unique");
  ActualLoad(Prefix+"ToMove",Moved,"package-a movable");ActualLoad(Prefix+"Shared",Shared,"package-b shared");
  ActualLoad(Prefix+"AssetKey",Asset,"project asset");
  var narrow=HprResourceKeys.Scan();Check(narrow.status=="CLEAR_WITH_LIMITS"&&narrow.assets.Count==3&&!narrow.includePackages&&Fixture(narrow).Length==1,"original Assets-only scope");
  var broad=HprResourceKeys.Scan(null,true);Check(Complete(broad)&&broad.includePackages,"complete broad scan "+broad.status+" "+broad.reason);
  Check(Fixture(broad).Select(a=>a.path).OrderBy(p=>p,StringComparer.Ordinal).SequenceEqual(new[]{Unique,Moved,Shared,Asset}.OrderBy(p=>p,StringComparer.Ordinal)),"exact four fixture candidates in combined scope");
  Check(!broad.findings.Any(r=>r.key!=null&&r.key.StartsWith(Prefix,StringComparison.Ordinal)),"no initial fixture collision");
  Check(!broad.assets.Any(a=>a.path==EditorOnly)&&broad.editorExcluded>narrow.editorExcluded,"actual package Editor exclusion");
  Check(HprResourceKeys.Compare(narrow,broad).status=="INCOMPLETE"&&HprResourceKeys.Compare(broad,narrow).status=="INCOMPLETE","both mismatched scope directions refused");
  string why;
  Check(HprResourceKeys.CandidateKey("Packages/com.example/Resources/Foo.txt",out why,true)=="Foo"&&why=="CANDIDATE","package root not part of key");
  Check(HprResourceKeys.CandidateKey("Packages/com.example/Resources/Foo.txt",out why)==null&&why=="OUTSIDE","default package excluded");
  Check(HprResourceKeys.CandidateKey("Packages/com.example/Editor/Resources/Foo.txt",out why,true)==null&&why=="EDITOR_EXCLUDED","package Editor path");
  Check(HprResourceKeys.CandidateKey("Packages/com.example/StreamingAssets/Resources/Foo.txt",out why,true)==null&&why=="PACKAGE_STREAMING_FOLDER","package StreamingAssets conservative");
  Check(HprResourceKeys.CandidateKey("Packages/com.example/Resources/Nested/Resources/Foo.txt",out why,true)==null&&why=="NESTED_RESOURCES","nested resource review");
  Check(before.SequenceEqual(Hashes()),"initial inspection did not change saved files");
  Write("narrow.json",JsonUtility.ToJson(narrow,true));Write("baseline.json",JsonUtility.ToJson(broad,true));
  return broad;
 }
 static void Change(){
  Check(File.Exists(Moved)&&!File.Exists(MovedTo)&&!File.Exists(Duplicate),"owned embedded fixture only");
  Check(AssetDatabase.MoveAsset(Moved,MovedTo)=="","native embedded-package key move");
  Check(AssetDatabase.CopyAsset(Shared,Duplicate),"native embedded-package new asset");
  AssetDatabase.SaveAssets();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
 }
 static KeyComparison Observe(KeyInventory old,string phase){
  var before=Hashes();var x=HprResourceKeys.Scan(null,true);
  Check(Complete(x)&&x.status=="REVIEW","broad conflict review "+x.status+" "+x.reason);
  Check(Fixture(x).Length==5,"five observed fixture candidates");
  var f=x.findings.Where(r=>r.key!=null&&r.key.StartsWith(Prefix,StringComparison.Ordinal)).ToArray();
  Check(f.Length==4&&f.All(r=>r.code=="KEY_COLLISION"),"two collision groups, four rows");
  Check(f.Where(r=>r.key==Prefix+"AssetKey").Select(r=>r.path).OrderBy(p=>p,StringComparer.Ordinal).SequenceEqual(new[]{Asset,MovedTo}.OrderBy(p=>p,StringComparer.Ordinal)),"actual project-package conflict");
  Check(f.Where(r=>r.key==Prefix+"Unique").Select(r=>r.path).OrderBy(p=>p,StringComparer.Ordinal).SequenceEqual(new[]{Unique,Duplicate}.OrderBy(p=>p,StringComparer.Ordinal)),"actual package-package conflict");
  Check(!x.assets.Any(a=>a.path==EditorOnly),"editor asset still excluded");
  var narrow=HprResourceKeys.Scan();Check(narrow.status=="CLEAR_WITH_LIMITS"&&Fixture(narrow).Length==1&&!narrow.findings.Any(r=>r.key.StartsWith(Prefix,StringComparison.Ordinal)),"old scope cannot see package collisions");
  var d=HprResourceKeys.Compare(old,x);Check(d.status=="REVIEW","actual comparison");
  var c=d.changes.Where(r=>r.key.StartsWith(Prefix,StringComparison.Ordinal)).ToArray();Check(c.Length==2,"two actual fixture changes");
  var move=c.Single(r=>r.code=="KEY_CHANGED");
  Check(move.before==Prefix+"ToMove"&&move.after==Prefix+"AssetKey"&&move.guid==old.assets.Single(a=>a.path==Moved).guid&&move.path==MovedTo,"package GUID preserved on rename");
  Check(c.Single(r=>r.code=="ADDED_CANDIDATE").path==Duplicate,"actual new package asset identity");
  Check(HprResourceKeys.Scan((a,b)=>true,true).status=="INCOMPLETE","cancelled broad scan refused");
  Check(before.SequenceEqual(Hashes()),"broad scan and compare preserve all fixture, manifest and vendor bytes");
  Write("current-"+phase+".json",JsonUtility.ToJson(x,true));Write("comparison-"+phase+".json",JsonUtility.ToJson(d,true));return d;
 }
 public static void Export(){
  Guard(true);var a=Environment.GetEnvironmentVariable("HPR_KEY_ARCHIVE");
  Check(a==Scope+"native/HPR_Resource_Key_Review_PACKAGE_SCOPE_PRIVATE.unitypackage"&&!File.Exists(a),"exact fresh archive");
  AssetDatabase.ExportPackage("Assets/HPRResourceKeyReview",a,ExportPackageOptions.Recurse);
  Check(File.Exists(a)&&new FileInfo(a).Length>1000,"actual native package");Debug.Log("HPR_RESOURCE_PACKAGE_EXPORT_PASS");
 }
 public static void Run(){
  Guard(true);var baseline=Initial();Change();Observe(baseline,"changed");
  Write("saved-hashes.txt",string.Join("\n",Hashes()));Write("result.txt","HPR_RESOURCE_PACKAGE_NATIVE_PASS "+Application.unityVersion+" checks="+checks);
 }
 public static void Reopen(){
  Guard(true);var before=Hashes();var baseline=JsonUtility.FromJson<KeyInventory>(File.ReadAllText(Path.Combine(Out,"baseline.json")));Observe(baseline,"reopened");
  Check(before.SequenceEqual(Hashes())&&File.ReadAllText(Path.Combine(Out,"saved-hashes.txt")).TrimEnd()==string.Join("\n",before),"fresh process preserves exact saved fixture");
  Write("reopen.txt","HPR_RESOURCE_PACKAGE_REOPEN_PASS "+Application.unityVersion+" checks="+checks);
 }
}
#endif
