#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using HPR.TimelineSignalContract;
public static class TimelineNativeQa {
 const string Vendor="Assets/HPRTimelineSignalContract",Fixtures="Assets/PrivateTimelineQa";
 static string Out=>Environment.GetEnvironmentVariable("HPR_TIMELINE_OUT");
 static string Archive=>Environment.GetEnvironmentVariable("HPR_TIMELINE_ARCHIVE");
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Guard(){Check(Application.isBatchMode&&Application.dataPath==Out+"/project/Assets","isolated fixture");}
 static void Write(string n,string s){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))w.WriteLine(s);}
 static string Hash(string p){using(var h=SHA256.Create())using(var f=File.OpenRead(p))return Convert.ToBase64String(h.ComputeHash(f));}
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
 .Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/ProjectSettings.asset"})
 .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>p+"="+Hash(p)).ToArray();
 static long Id(UnityEngine.Object o,out string guid){long id;Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out guid,out id)&&id!=0&&!string.IsNullOrEmpty(guid),"native persistent ID "+o.name);return id;}
 static void Reaction(SignalReceiver receiver,SignalAsset signal,bool callback){
  var e=new UnityEvent();if(callback)UnityEventTools.AddBoolPersistentListener(e,receiver.gameObject.SetActive,true);
  receiver.AddReaction(signal,e);
 }
 static void Make(string name,SignalAsset a,SignalAsset b,int mode) {
  string path=Fixtures+"/"+name+".playable";
  var timeline=ScriptableObject.CreateInstance<TimelineAsset>();timeline.name=name;AssetDatabase.CreateAsset(timeline,path);
  var track=timeline.CreateTrack<SignalTrack>(null,"Signal output");
  track.CreateMarker<SignalEmitter>(.1).asset=mode==1?null:a;
  if(mode==0)track.CreateMarker<SignalEmitter>(.2).asset=b;
  EditorUtility.SetDirty(track);EditorUtility.SetDirty(timeline);
  foreach(var m in track.GetMarkers())EditorUtility.SetDirty((UnityEngine.Object)m);
  AssetDatabase.SaveAssets();
  var root=new GameObject(name);try {
   var director=root.AddComponent<PlayableDirector>();director.playableAsset=timeline;director.playOnAwake=false;
   if(mode!=2){
    var child=new GameObject("Receiver");child.transform.SetParent(root.transform,false);
    var receiver=child.AddComponent<SignalReceiver>();
    if(mode==0||mode==3||mode==5||mode==6)Reaction(receiver,a,mode!=5);
    if(mode!=3)director.SetGenericBinding(track,receiver);
    if(mode==4){var second=new GameObject("Unbound receiver");second.transform.SetParent(root.transform,false);Reaction(second.AddComponent<SignalReceiver>(),a,true);}
   }
   Check(PrefabUtility.SaveAsPrefabAsset(root,Fixtures+"/"+name+".prefab")!=null,"native saved prefab "+name);
  }finally{UnityEngine.Object.DestroyImmediate(root);}
 }
 static void MakeDuplicateDirectors(SignalAsset signal){
  var timeline=AssetDatabase.LoadAssetAtPath<TimelineAsset>(Fixtures+"/Valid.playable");
  var track=timeline.GetRootTracks().OfType<SignalTrack>().Single();
  var root=new GameObject("DuplicateDirector");try{
   for(int i=0;i<2;i++){
    var child=new GameObject("Director");child.transform.SetParent(root.transform,false);
    var d=child.AddComponent<PlayableDirector>();d.playableAsset=timeline;d.playOnAwake=false;
    var receiver=child.AddComponent<SignalReceiver>();
    if(i==0)Reaction(receiver,signal,true);
    d.SetGenericBinding(track,receiver);
   }
   Check(PrefabUtility.SaveAsPrefabAsset(root,Fixtures+"/DuplicateDirector.prefab")!=null,"native same-path directors");
  }finally{UnityEngine.Object.DestroyImmediate(root);}
 }
 public static void Build(){
  Guard();Check(!AssetDatabase.IsValidFolder(Fixtures),"fresh fixtures");
  AssetDatabase.CreateFolder("Assets","PrivateTimelineQa");
  var holder=ScriptableObject.CreateInstance<SignalAsset>();holder.name="Signals";AssetDatabase.CreateAsset(holder,Fixtures+"/Signals.asset");
  var a=ScriptableObject.CreateInstance<SignalAsset>();a.name="SameName";AssetDatabase.AddObjectToAsset(a,holder);
  var b=ScriptableObject.CreateInstance<SignalAsset>();b.name="SameName";AssetDatabase.AddObjectToAsset(b,holder);AssetDatabase.SaveAssets();
  Make("SameGuidPair",a,b,0);
  Make("MissingAsset",a,b,1);Make("MissingReceiver",a,b,2);Make("UnboundTrack",a,b,3);Make("WrongReceiver",a,b,4);Make("EmptyCallback",a,b,5);Make("Valid",a,b,6);
  MakeDuplicateDirectors(a);
  AssetDatabase.SaveAssets();AssetDatabase.Refresh();
  Write("fixture-result.txt","HPR_NATIVE_TIMELINE_FIXTURE_SAVED");
 }
 public static void Witness(){
  Guard();var before=Hashes();
  var rows=new List<string>();
  var signals=AssetDatabase.LoadAllAssetsAtPath(Fixtures+"/Signals.asset").OfType<SignalAsset>().ToArray();
  Check(signals.Length==2,"two actual SignalAssets in the same file");
  string ga,gb;long ia=Id(signals[0],out ga),ib=Id(signals[1],out gb);
  Check(ga==gb&&ia!=ib,"native distinct local IDs in same file");
  rows.Add("signals "+ga+" "+ia+" "+ib+" names "+signals[0].name+" / "+signals[1].name);
  foreach(var file in Directory.GetFiles(Fixtures,"*.playable").OrderBy(x=>x)){
   var timeline=AssetDatabase.LoadAssetAtPath<TimelineAsset>(file);
   foreach(var tr in timeline.GetRootTracks()){string g;var id=Id(tr,out g);rows.Add(file+" "+g+" "+id);}
  }
  var report=HprTimelineSignalContractScan.ScanSavedPrefabs();
  Write("native-ids.txt",string.Join("\n",rows));Write("old-report.json",JsonUtility.ToJson(report,true));
  Check(before.SequenceEqual(Hashes()),"native old scan unchanged");
  Write("old-result.txt","HPR_NATIVE_TIMELINE_OLD_WITNESS "+report.status+" "+report.issueCount);
 }
 public static void Export(){
  Guard();Check(!File.Exists(Archive),"new archive");AssetDatabase.ExportPackage(Vendor,Archive,ExportPackageOptions.Recurse);
  Check(File.Exists(Archive)&&new FileInfo(Archive).Length>1000,"native package");
  Write("export-result.txt","HPR_NATIVE_TIMELINE_EXPORT_PASS");
 }
 public static void Verify(){
  Guard();var before=Hashes();var report=HprTimelineSignalContractScan.ScanSavedPrefabs();
  Write("actual-report.json",JsonUtility.ToJson(report,true));
  bool extended=File.Exists(Fixtures+"/DuplicateDirector.prefab");
  Check(report.status=="REVIEW_REQUIRED"&&report.coverageComplete&&report.prefabsInspected==(extended?8:7)&&report.directorsInspected==(extended?9:7)&&report.emittersInspected==(extended?10:8)&&report.issueCount==(extended?7:6),"native exact findings: "+report.reason+" "+report.issueCount);
  Check(report.schema=="HPR_TIMELINE_SIGNAL_CONTRACT_V3","exact report schema");
  var pair=AssetDatabase.LoadAllAssetsAtPath(Fixtures+"/Signals.asset").OfType<SignalAsset>().ToArray();
  if(extended)pair=pair.Where(x=>x.name=="SameName").ToArray();
  Check(pair.Length==2,"two real target sub-assets");
  string ga,gb;long ia=Id(pair[0],out ga),ib=Id(pair[1],out gb);
  Check(ga==gb&&ia!=ib,"same asset GUID distinct persistent IDs");
  var pf=report.findings.Single(x=>x.prefabPath==Fixtures+"/SameGuidPair.prefab");
  Check(pf.signalId==ga+":"+ia||pf.signalId==gb+":"+ib,"exact target signal ID in finding");
  if(extended){
   var f=report.findings.Single(x=>x.prefabPath==Fixtures+"/DuplicateDirector.prefab");
   Check(f.rule=="NO_MATCHING_SAVED_REACTION"&&f.directorOrdinal>0&&f.directorPath.EndsWith("/Director"),"same named director not suppressed");
   Check(pair.All(x=>x.name=="SameName"),"same-name native persistent signals");
  }
  Write("persistent-identities.txt",ga+" "+ia+" "+ib+" / "+pair[0].name+" / "+pair[1].name);
  var expected=new Dictionary<string,string>{{"SameGuidPair","NO_MATCHING_SAVED_REACTION"},{"MissingAsset","EMITTER_WITHOUT_SIGNAL_ASSET"},{"MissingReceiver","RECEIVER_OUTSIDE_INSPECTED_PREFAB"},{"UnboundTrack","SIGNAL_TRACK_NOT_BOUND_TO_SAVED_RECEIVER"},{"WrongReceiver","NO_MATCHING_SAVED_REACTION"},{"EmptyCallback","REACTION_HAS_NO_SAVED_CALLBACK"}};
  foreach(var x in expected){var f=report.findings.Where(y=>y.prefabPath==Fixtures+"/"+x.Key+".prefab").ToArray();Check(f.Length==1&&f[0].rule==x.Value,"native exact classification "+x.Key);}
  Check(!report.findings.Any(x=>x.prefabPath.EndsWith("/Valid.prefab")),"native valid reference");
  Check(report.findings.All(x=>x.directorOrdinal>0&&!string.IsNullOrEmpty(x.trackId)&&!string.IsNullOrEmpty(x.trackName)),"native exact finding identity");
  Check(before.SequenceEqual(Hashes()),"all saved files unchanged");
  Write("before.sha256",string.Join("\n",before));Write("after.sha256",string.Join("\n",Hashes()));
  Write("result.txt","HPR_NATIVE_TIMELINE_SIGNAL_PASS "+Application.unityVersion);
 }
}
#endif
