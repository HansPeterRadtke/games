#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using UnityEngine.SceneManagement;
using HPR.TimelineSignalContract;

public static class TimelinePlaybackProbe
{
    const string Fixture="Assets/PrivatePlaybackProbe";
    static string Out=>Environment.GetEnvironmentVariable("HPR_PLAYBACK_OUT");
    static string ScenePath=>Fixture+"/Probe.unity";
    static void Check(bool yes,string message){if(!yes)throw new InvalidOperationException(message);}
    static void Guard(){Check(Application.isBatchMode && Application.dataPath==Out+"/project/Assets","isolated test project");}
    static void Write(string name,string contents){File.WriteAllText(Path.Combine(Out,name),contents);}
    static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
        .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+"="+Convert.ToBase64String(h.ComputeHash(f));}).ToArray();
    static void Make(string name,SignalAsset signal,bool enabled)
    {
        var timeline=ScriptableObject.CreateInstance<TimelineAsset>();
        timeline.name=name; timeline.durationMode=TimelineAsset.DurationMode.FixedLength; timeline.fixedDuration=1.0;
        AssetDatabase.CreateAsset(timeline,Fixture+"/"+name+".playable");
        var track=timeline.CreateTrack<SignalTrack>(null,"Signal output");
        var marker=track.CreateMarker<SignalEmitter>(.15);
        marker.asset=signal; marker.emitOnce=true;
        EditorUtility.SetDirty(marker);EditorUtility.SetDirty(track);EditorUtility.SetDirty(timeline);
        var root=new GameObject(name);
        try{
            var director=root.AddComponent<PlayableDirector>();
            director.playableAsset=timeline; director.playOnAwake=false;
            director.timeUpdateMode=DirectorUpdateMode.GameTime;
            var receiver=root.AddComponent<SignalReceiver>();
            var target=new GameObject("Target");
            target.transform.SetParent(root.transform,false);target.SetActive(false);
            var evt=new UnityEvent();
            UnityEventTools.AddBoolPersistentListener(evt,target.SetActive,true);
            evt.SetPersistentListenerState(0,enabled?UnityEventCallState.RuntimeOnly:UnityEventCallState.Off);
            receiver.AddReaction(signal,evt);
            director.SetGenericBinding(track,receiver);
            Check(PrefabUtility.SaveAsPrefabAsset(root,Fixture+"/"+name+".prefab")!=null,"save "+name);
        }finally{UnityEngine.Object.DestroyImmediate(root);}
    }
    public static void Build()
    {
        Guard(); Check(!AssetDatabase.IsValidFolder(Fixture),"fresh fixture only");
        AssetDatabase.CreateFolder("Assets","PrivatePlaybackProbe");
        var signal=ScriptableObject.CreateInstance<SignalAsset>();signal.name="ProbeSignal";
        AssetDatabase.CreateAsset(signal,Fixture+"/Signal.asset");
        Make("Enabled",signal,true);Make("Disabled",signal,false);
        AssetDatabase.SaveAssets();AssetDatabase.Refresh();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        foreach(var name in new[]{"Enabled","Disabled"}){
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Fixture+"/"+name+".prefab");
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
            Check(instance && instance.name==name,"scene instance "+name);
        }
        Check(EditorSceneManager.SaveScene(scene,ScenePath),"save isolated scene");
        Write("fixture-result.txt","SAVED");
    }
    public static void Scan()
    {
        Guard();var before=Hashes();
        var signal=AssetDatabase.LoadAssetAtPath<SignalAsset>(Fixture+"/Signal.asset");
        foreach(var name in new[]{"Enabled","Disabled"}){
            var root=AssetDatabase.LoadAssetAtPath<GameObject>(Fixture+"/"+name+".prefab");
            var evt=root.GetComponent<SignalReceiver>().GetReaction(signal);
            Check(evt.GetPersistentEventCount()==1,"persistent callback record "+name);
            Check(evt.GetPersistentTarget(0)!=null && evt.GetPersistentMethodName(0)=="SetActive","persistent target and method "+name);
            Check(evt.GetPersistentListenerState(0)==(name=="Enabled"?UnityEventCallState.RuntimeOnly:UnityEventCallState.Off),"saved callback state "+name);
        }
        var report=HprTimelineSignalContractScan.ScanSavedPrefabs();
        Write("scan-report.json",JsonUtility.ToJson(report,true));
        Check(report.coverageComplete && report.prefabsInspected==2 && report.directorsInspected==2 && report.emittersInspected==2,"exact isolated scan: "+report.reason);
        Check(before.SequenceEqual(Hashes()),"saved asset bytes unchanged");
        Write("asset-hashes-before.txt",string.Join("\n",before));
        Write("asset-hashes-after.txt",string.Join("\n",Hashes()));
        Write("scan-result.txt",report.status+" "+report.issueCount);
        if(Environment.GetEnvironmentVariable("HPR_PLAYBACK_EXPECT_CORRECTED")=="1"){
            Check(report.schema=="HPR_TIMELINE_SIGNAL_CONTRACT_V4" &&
                report.status=="REVIEW_REQUIRED" && report.issueCount==1 &&
                report.findings.Single().prefabPath==Fixture+"/Disabled.prefab" &&
                report.findings.Single().rule=="REACTION_HAS_ONLY_DISABLED_SAVED_CALLBACKS",
                "exact corrected saved disabled-callback review");
        }
    }
    public static void Export()
    {
        Guard();var archive=Environment.GetEnvironmentVariable("HPR_PLAYBACK_ARCHIVE");
        Check(!string.IsNullOrEmpty(archive)&&!File.Exists(archive),"new private archive");
        AssetDatabase.ExportPackage("Assets/HPRTimelineSignalContract",archive,ExportPackageOptions.Recurse);
        Check(File.Exists(archive)&&new FileInfo(archive).Length>1000,"native package created");
    }
    static double started;
    static bool entered,finished;
    static string outcome;
    static string[] savedBefore;
    public static void Play()
    {
        Guard();
        savedBefore=Hashes();
        EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
        EditorSettings.enterPlayModeOptionsEnabled=true;
        EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        Application.runInBackground=true;
        EditorApplication.playModeStateChanged+=Changed;
        EditorApplication.update+=Tick;
        started=EditorApplication.timeSinceStartup;
        EditorApplication.EnterPlaymode();
    }
    static void Changed(PlayModeStateChange state)
    {
        try{
            if(state==PlayModeStateChange.EnteredPlayMode){
                entered=true;started=EditorApplication.timeSinceStartup;
                foreach(var name in new[]{"Enabled","Disabled"}){
                    var root=GameObject.Find(name);
                    Check(root && !root.transform.Find("Target").gameObject.activeSelf,"inactive start "+name);
                    root.GetComponent<PlayableDirector>().Play();
                }
            }
            if(state==PlayModeStateChange.EnteredEditMode && finished){
                Check(savedBefore.SequenceEqual(Hashes()),"no saved asset changes after actual Play Mode");
                Write("play-result.txt",outcome+"; saved assets unchanged; "+Application.unityVersion);
                EditorApplication.update-=Tick;
                EditorApplication.playModeStateChanged-=Changed;
                EditorApplication.Exit(outcome.StartsWith("PASS")?0:1);
            }
        }catch(Exception e){Fail(e.ToString());}
    }
    static void Fail(string reason)
    {
        outcome="FAIL "+reason; finished=true;Write("play-error.txt",outcome);
        if(EditorApplication.isPlaying)EditorApplication.ExitPlaymode();
        else EditorApplication.Exit(1);
    }
    static void Tick()
    {
        if(finished)return;
        try{
            double elapsed=EditorApplication.timeSinceStartup-started;
            if(!entered){if(elapsed>35)Fail("no EnteredPlayMode");return;}
            if(elapsed<1.6)return;
            var enabled=GameObject.Find("Enabled").transform.Find("Target").gameObject.activeSelf;
            var disabled=GameObject.Find("Disabled").transform.Find("Target").gameObject.activeSelf;
            Check(enabled && !disabled,"actual signal reaction enabled="+enabled+" disabled="+disabled);
            outcome="PASS actual Play Mode enabled reaction invoked; disabled reaction not invoked";
            finished=true;EditorApplication.ExitPlaymode();
        }catch(Exception e){Fail(e.ToString());}
    }
}
#endif
