#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using HPR.AudioMixerContract;
using HPR.AudioMixerContract.Examples;
public static class HprMixerContractQa
{
 const string Scope="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_7579f4bd168590b5b2d2";
 const string Root="Assets/HPRAudioMixerContract", Current=Root+"/Examples/Mixers/Current.mixer",Legacy=Root+"/Examples/Mixers/Legacy.mixer",Scene=Root+"/Examples/Scenes/MixerContractPractice.unity";
 const string Work="Assets/HprPrivateMixerQa",Copy=Work+"/Copy.mixer",Moved=Work+"/Moved.mixer";
 const BindingFlags F=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
 const string Names="MasterVolume\r\nMasterVol\nmastervolume";
 static string Out=>Environment.GetEnvironmentVariable("HPR_MIXER_OUT");
 static int checks;
 static void Check(bool b,string text){checks++;if(!b)throw new InvalidOperationException("Mixer QA: "+text);}
 static void Write(string name,string text){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,name),FileMode.CreateNew)))w.WriteLine(text);}
 static void Guard(){Check(Application.isBatchMode&&Directory.Exists(Out)&&Out.StartsWith(Scope+"/native/",StringComparison.Ordinal)&&Application.dataPath==Out+"/project/Assets","owned isolated project");}
 static string Hash(string p){using(var h=SHA256.Create())using(var f=File.OpenRead(p))return BitConverter.ToString(h.ComputeHash(f));}
 static string[] Original()=>Directory.GetFiles(Root,"*",SearchOption.AllDirectories).Concat(new[]{Root+".meta"}).OrderBy(x=>x,StringComparer.Ordinal).Select(p=>p+" "+Hash(p)).ToArray();
 static string[] Saved()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories).Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/AudioManager.asset"}).OrderBy(x=>x,StringComparer.Ordinal).Select(p=>p+" "+Hash(p)).ToArray();
 static AudioMixer Load(string p){var m=AssetDatabase.LoadAssetAtPath<AudioMixer>(p);Check(m!=null&&AssetDatabase.GetAssetPath(m)==p,"actual saved mixer "+p);return m;}
 // Private native fixture authoring only: not shipped, never used in buyer inspection.
 static void Expose(AudioMixer m,string name){
  var t=m.GetType();var g=t.GetProperty("masterGroup",F).GetValue(m,null);var id=g.GetType().GetMethod("GetGUIDForVolume",F,null,Type.EmptyTypes,null).Invoke(g,null);
  var p=t.GetProperty("exposedParameters",F);var element=p.PropertyType.GetElementType();var a=Array.CreateInstance(element,1);var parameter=Activator.CreateInstance(element);
  var guid=element.GetField("guid",F);var n=element.GetField("name",F);
  if(guid!=null)guid.SetValue(parameter,id);else element.GetProperty("guid",F).SetValue(parameter,id,null);
  if(n!=null)n.SetValue(parameter,name);else element.GetProperty("name",F).SetValue(parameter,name,null);
  a.SetValue(parameter,0);p.SetValue(m,a,null);EditorUtility.SetDirty(m);AssetDatabase.SaveAssets();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
 }
 static void Make(string path,string name){
  Check(!File.Exists(path),"fresh authored mixer");var t=typeof(Editor).Assembly.GetType("UnityEditor.Audio.AudioMixerController",true);
  var method=t.GetMethod("CreateMixerControllerAtPath",F,null,new[]{typeof(string)},null);Check(method!=null,"native author API");
  var m=method.Invoke(null,new object[]{path}) as AudioMixer;Check(m!=null,"native mixer created");Expose(m,name);
 }
 static void SceneCheck(){
  var scene=EditorSceneManager.OpenScene(Scene,OpenSceneMode.Single);Check(scene.isLoaded&&!scene.isDirty,"genuine saved scene");
  var component=scene.GetRootGameObjects().Select(x=>x.GetComponent<HprMixerPractice>()).Single(x=>x!=null);
  Check(AssetDatabase.GetAssetPath(component.currentMixer)==Current&&AssetDatabase.GetAssetPath(component.legacyMixer)==Legacy,"real scene mixer references");
  Check(component.CurrentPresent&&!component.LegacyPresent&&component.LegacyOldNamePresent,"actual native practice lookup behavior");
 }
 static MixerContractReport Review(string phase){
  var a=Load(Current);var b=Load(Legacy);var before=Saved();
  var r=HprMixerContract.Inspect(new[]{a,b},Names);
  Check(r.status=="MISSING_REQUIRED_NAMES"&&r.mixerCount==2&&r.requiredCount==3&&r.presentCount==2&&r.missingCount==4&&r.findings.Count==6,"native complete matrix "+r.status+" "+r.reason);
  Check(r.requiredNames.SequenceEqual(new[]{"MasterVolume","MasterVol","mastervolume"}),"literal case and CRLF order");
  Check(r.mixers.Select(x=>x.path).SequenceEqual(new[]{Current,Legacy})&&r.mixers.Select(x=>x.guid).Distinct().Count()==2,"distinct exact mixer identities");
  foreach(var row in r.findings){var m=row.mixerPath==Current?a:b;Check(row.mixerGuid==AssetDatabase.AssetPathToGUID(row.mixerPath)&&(row.status=="PRESENT")==m.GetFloat(row.parameter,out _),"row independently matches native lookup");}
  Check(r.findings.Where(x=>x.status=="PRESENT").Select(x=>x.mixerPath+"|"+x.parameter).SequenceEqual(new[]{Current+"|MasterVolume",Legacy+"|MasterVol"}),"expected actual name matrix");
  var ok=HprMixerContract.Inspect(new[]{a},"MasterVolume");Check(ok.status=="ALL_REQUIRED_NAMES_PRESENT"&&ok.presentCount==1&&ok.missingCount==0,"positive complete status");
  var space=HprMixerContract.Inspect(new[]{a}," MasterVolume\nMasterVolume ");Check(space.status=="MISSING_REQUIRED_NAMES"&&space.missingCount==2,"literal leading trailing spaces");
  Check(HprMixerContract.TryCopy(r,new[]{a,b},Names,out string json,out string why),"complete fresh copy "+why);
  Check(JsonUtility.ToJson(JsonUtility.FromJson<MixerContractReport>(json))==JsonUtility.ToJson(r),"exact complete report roundtrip");
  Check(!HprMixerContract.TryCopy(r,new[]{b,a},Names,out string bad,out why)&&bad==null,"reordered selection cannot copy historical result");
  Check(!HprMixerContract.TryCopy(r,new[]{a,b},"MasterVolume",out bad,out why)&&bad==null,"changed required names cannot copy");
  foreach(var input in new[]{"","  ","MasterVolume\nMasterVolume","x\ty",new string('x',257),string.Join("\n",Enumerable.Range(0,65).Select(i=>"X"+i))}){
   var refused=HprMixerContract.Inspect(new[]{a},input);Check(refused.status=="INCOMPLETE"&&refused.findings.Count==0&&refused.mixers.Count==0,"invalid input refused without partial results");
  }
  Check(HprMixerContract.Inspect(new[]{a,a},Names).status=="INCOMPLETE","duplicate asset refused");
  Check(HprMixerContract.Inspect(new AudioMixer[]{null},Names).status=="INCOMPLETE","null asset refused");
  var canceled=HprMixerContract.Inspect(new[]{a,b},Names,(i,n)=>i==2);Check(canceled.status=="INCOMPLETE"&&canceled.findings.Count==0&&canceled.presentCount==0,"partial scan cancellation clears rows");
  Check(before.SequenceEqual(Saved()),"all saved project assets, package locks and audio settings unchanged by inspection");
  Write("report-"+phase+".json",json);return r;
 }
 public static void Author(){
  Guard();Make(Current,"MasterVolume");Make(Legacy,"MasterVol");
  var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var cam=new GameObject("Practice Camera").AddComponent<Camera>();cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.07f,.13f,.21f);cam.orthographic=true;cam.transform.position=new Vector3(0,0,-10);
  var lesson=new GameObject("Mixer Contract Practice").AddComponent<HprMixerPractice>();lesson.currentMixer=Load(Current);lesson.legacyMixer=Load(Legacy);
  Check(EditorSceneManager.SaveScene(scene,Scene),"native scene saved");AssetDatabase.SaveAssets();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  SceneCheck();Review("author");
  string archive=Environment.GetEnvironmentVariable("HPR_MIXER_ARCHIVE");Check(archive==Scope+"/native/HPR_Audio_Mixer_Contract_PRIVATE.unitypackage"&&!File.Exists(archive),"exact fresh archive");
  AssetDatabase.ExportPackage(Root,archive,ExportPackageOptions.Recurse);Check(File.Exists(archive)&&new FileInfo(archive).Length>1000,"native package export");Write("author.txt","HPR_MIXER_AUTHOR_PASS");
 }
 public static void Run(){
  Guard();var orig=Original();SceneCheck();Review("current");
  Check(!Directory.Exists(Work),"fresh private exercise");Check(!string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets","HprPrivateMixerQa")),"create private folder");
  Check(AssetDatabase.CopyAsset(Legacy,Copy),"copy exercise mixer");AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  var m=Load(Copy);var r=HprMixerContract.Inspect(new[]{m},"MasterVolume");Check(r.status=="MISSING_REQUIRED_NAMES","copy before repair");
  var dirty=AssetDatabase.LoadAllAssetsAtPath(Copy).First(x=>x!=m);EditorUtility.SetDirty(dirty);
  Check(HprMixerContract.Inspect(new[]{m},"MasterVolume").status=="INCOMPLETE","dirty native sub-asset refused");AssetDatabase.SaveAssets();
  Expose(m,"MasterVolume");var fresh=HprMixerContract.Inspect(new[]{m},"MasterVolume");Check(fresh.status=="ALL_REQUIRED_NAMES_PRESENT","actual renamed copy now matches");
  Check(!HprMixerContract.TryCopy(r,new[]{m},"MasterVolume",out string json,out string why)&&json==null,"changed name refuses old snapshot");
  Check(string.IsNullOrEmpty(AssetDatabase.MoveAsset(Copy,Moved)),"move private mixer");AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  m=Load(Moved);Check(!HprMixerContract.TryCopy(fresh,new[]{m},"MasterVolume",out json,out why)&&json==null,"changed path refuses old snapshot even with same GUID");
  var moved=HprMixerContract.Inspect(new[]{m},"MasterVolume");Check(moved.status=="ALL_REQUIRED_NAMES_PRESENT"&&moved.mixers[0].guid==fresh.mixers[0].guid&&moved.mixers[0].path==Moved,"fresh moved identity");
  Check(orig.SequenceEqual(Original()),"exercise preserves every shipped file");
  Write("original.sha256",string.Join("\n",orig));Write("result.txt","HPR_MIXER_NATIVE_PASS "+Application.unityVersion+" checks="+checks);
 }
 public static void Reopen(){
  Guard();Check(File.ReadAllText(Path.Combine(Out,"original.sha256")).TrimEnd()==string.Join("\n",Original()),"exact originals after reopen");SceneCheck();Review("reopened");
  var m=Load(Moved);var r=HprMixerContract.Inspect(new[]{m},"MasterVolume");Check(r.status=="ALL_REQUIRED_NAMES_PRESENT"&&r.mixers[0].path==Moved,"renamed and moved copy survives new process");
  Write("reopen.txt","HPR_MIXER_REOPEN_PASS "+Application.unityVersion+" checks="+checks);
 }
}
#endif
