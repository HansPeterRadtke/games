#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using HPR.ResourceKeyReview;
using HPR.ResourceKeyReview.Examples;
public static class HprResourcePracticeQa
{
 const string Scope="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_e3e9612deb8dc63ea4b6/";
 const string Root="Assets/HPRResourceKeyReview",ScenePath=Root+"/Examples/Scenes/ResourceKeyPractice.unity";
 const string A=Root+"/Examples/Armory/Resources/HPRResourceKeyPractice/Items/Sword.txt";
 const string B=Root+"/Examples/Archive/Resources/HPRResourceKeyPractice/Other/Sword.txt";
 const string Exercise="Assets/HPRResourceKeyExercise";
 static int checks;
 static string Out=>Environment.GetEnvironmentVariable("HPR_KEY_OUT");
 static void Check(bool v,string m){checks++;if(!v)throw new InvalidOperationException(m);}
 static void Guard(bool batch){Check(Application.isBatchMode==batch&&Application.dataPath.StartsWith(Scope,StringComparison.Ordinal)&&Directory.Exists(Out)&&Out.StartsWith(Scope,StringComparison.Ordinal),"exact private project");}
 static void Write(string name,string text){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,name),FileMode.CreateNew)))w.WriteLine(text);}
 static string[] Hashes()=>Directory.GetFiles(Root,"*",SearchOption.AllDirectories).Concat(new[]{Root+".meta"}).OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+" "+BitConverter.ToString(h.ComputeHash(f));}).ToArray();
 static void Folder(string path){if(!AssetDatabase.IsValidFolder(path)){string parent=Path.GetDirectoryName(path).Replace('\\','/');Folder(parent);Check(!string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent,Path.GetFileName(path))),"create folder "+path);}}
 static void Copy(string from,string to){Folder(Path.GetDirectoryName(to).Replace('\\','/'));Check(!File.Exists(to)&&AssetDatabase.CopyAsset(from,to),"copy "+to);}
 public static void Author(){
  Guard(true);Check(!File.Exists(ScenePath),"fresh scene");
  var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var cam=new GameObject("Practice Camera").AddComponent<Camera>();cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.065f,.095f,.15f);cam.orthographic=true;cam.transform.position=new Vector3(0,0,-10);
  new GameObject("Resource Key Practice — read the guide and enter Play Mode").AddComponent<HprResourceKeyPractice>();
  Check(EditorSceneManager.SaveScene(scene,ScenePath),"save genuine sample scene");AssetDatabase.SaveAssets();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  Clean();
  string archive=Environment.GetEnvironmentVariable("HPR_KEY_ARCHIVE");
  Check(archive==Scope+"native/HPR_Resource_Key_Review_PRACTICE_PRIVATE.unitypackage"&&!File.Exists(archive),"exact new archive");
  AssetDatabase.ExportPackage(Root,archive,ExportPackageOptions.Recurse);
  Check(File.Exists(archive)&&new FileInfo(archive).Length>1000,"actual export");Write("author.txt","HPR_RESOURCE_PRACTICE_AUTHOR_PASS");
 }
 static void Clean(){
  var before=Hashes();var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
  Check(scene.isLoaded&&!scene.isDirty,"actual saved clean scene");
  Check(scene.GetRootGameObjects().Length==2&&UnityEngine.Object.FindObjectOfType<HprResourceKeyPractice>()!=null&&scene.GetRootGameObjects().Count(o=>o.GetComponent<Camera>()!=null)==1,"native camera and practice component");
  var x=HprResourceKeys.Scan();Check(x.status=="CLEAR_WITH_LIMITS"&&x.assets.Count==2&&x.findings.Count==0,"two clean original resource candidates: "+x.status+" "+x.reason+" "+x.assets.Count);
  var a=Resources.Load<TextAsset>(HprResourceKeyPractice.ItemsKey);var b=Resources.Load<TextAsset>(HprResourceKeyPractice.OtherKey);
  Check(a!=null&&b!=null&&a!=b&&a.text.Trim()==HprResourceKeyPractice.ItemsExpected&&b.text.Trim()==HprResourceKeyPractice.OtherExpected,"actual unique typed lookups");
  Check(AssetDatabase.GetAssetPath(a)==A&&AssetDatabase.GetAssetPath(b)==B,"distinct exact native paths");
  Check(before.SequenceEqual(Hashes()),"clean sample unchanged");
 }
 public static void Run(){
  Guard(true);Check(!Directory.Exists(Exercise),"fresh exercise only");Clean();var original=Hashes();
  string prefix=Exercise+"/A/Resources/HPRResourceKeyExercise/";
  string first=prefix+"Items/Sword.txt",second=prefix+"Other/Sword.txt";
  Copy(A,first);Copy(B,second);AssetDatabase.SaveAssets();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  var baseline=HprResourceKeys.Scan();Check(baseline.status=="CLEAR_WITH_LIMITS"&&baseline.assets.Count==4,"clean four candidates");
  var duplicate=Exercise+"/B/Resources/HPRResourceKeyExercise/Items/Sword.txt";Copy(first,duplicate);
  string moved=prefix+"Renamed/Sword.txt";Folder(Path.GetDirectoryName(moved).Replace('\\','/'));
  Check(AssetDatabase.MoveAsset(second,moved)=="","native exercise rename");AssetDatabase.SaveAssets();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  Observe(baseline,"changed");Check(original.SequenceEqual(Hashes()),"guide exercise preserves all original buyer assets");
  Write("baseline.json",JsonUtility.ToJson(baseline,true));Write("original.sha256",string.Join("\n",original));Write("result.txt","HPR_RESOURCE_PRACTICE_NATIVE_PASS "+Application.unityVersion+" checks="+checks);
 }
 static void Observe(KeyInventory baseline,string phase){
  var x=HprResourceKeys.Scan();Check(x.status=="REVIEW"&&x.assets.Count==5&&x.findings.Count==2,"exact two exercise collision rows");
  Check(x.findings.All(f=>f.code=="KEY_COLLISION"&&f.key=="HPRResourceKeyExercise/Items/Sword"&&f.path.StartsWith(Exercise+"/",StringComparison.Ordinal)),"collision confined to copied exercise");
  var d=HprResourceKeys.Compare(baseline,x);
  Check(d.status=="REVIEW"&&d.changes.Count==2,"exact two changes "+d.changes.Count);
  Check(d.changes.Any(f=>f.code=="ADDED_CANDIDATE"&&f.key=="HPRResourceKeyExercise/Items/Sword"),"new duplicate identity");
  Check(d.changes.Any(f=>f.code=="KEY_CHANGED"&&f.before=="HPRResourceKeyExercise/Other/Sword"&&f.after=="HPRResourceKeyExercise/Renamed/Sword"),"real GUID-preserving renamed key");
  Check(x.assets.Where(a=>a.path.StartsWith(Root+"/",StringComparison.Ordinal)).Select(a=>a.guid).OrderBy(s=>s).SequenceEqual(baseline.assets.Where(a=>a.path.StartsWith(Root+"/",StringComparison.Ordinal)).Select(a=>a.guid).OrderBy(s=>s)),"two original identities preserved");
  Write("current-"+phase+".json",JsonUtility.ToJson(x,true));Write("comparison-"+phase+".json",JsonUtility.ToJson(d,true));
 }
 public static void Reopen(){
  Guard(true);var before=Hashes();var baseline=JsonUtility.FromJson<KeyInventory>(File.ReadAllText(Path.Combine(Out,"baseline.json")));Observe(baseline,"reopened");
  var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);Check(scene.isLoaded&&!scene.isDirty&&UnityEngine.Object.FindObjectOfType<HprResourceKeyPractice>()!=null,"reopened scene and original script");
  Check(before.SequenceEqual(Hashes())&&File.ReadAllText(Path.Combine(Out,"original.sha256")).TrimEnd()==string.Join("\n",before),"fresh process original buyer bytes unchanged");
  Write("reopen.txt","HPR_RESOURCE_PRACTICE_REOPEN_PASS "+Application.unityVersion+" checks="+checks);
 }
}
#endif
