using System;
using System.Collections.Generic;
using System.Linq;
using HPR.TimelineSignalContract;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using UnityEditor;
public static class ScanContractTests
{
    private static int assertions;
    private static void Check(bool value,string reason)
    {
        if(!value)throw new Exception("HPR_TIMELINE_SCAN_SOURCE_CONTRACT_FAILED "+reason);
        assertions++;
    }
    private static void Fixture(bool receiver,bool reaction,bool callback,
        bool signalPresent=true,bool onNestedTrack=false)
    {
        AssetDatabase.prefabGuids=new[]{"prefab-guid"};
        AssetDatabase.prefabPaths.Clear();
        AssetDatabase.prefabPaths["prefab-guid"]="Assets/Example.prefab";
        PrefabUtility.prefabs.Clear();
        PrefabUtility.loaded=0;PrefabUtility.unloaded=0;
        PrefabUtility.throwOnLoad=false;
        EditorUtility.cancel=false;EditorUtility.cleared=false;
        var go=new GameObject("Cutscene");
        var timeline=new TimelineAsset {
            name="Sequence",
            markerTrack=new TrackAsset()
        };
        var signal=new SignalAsset {
            name="DOOR_OPEN",sourcePath="Assets/Signals/DoorOpen.asset"
        };
        var emitter=new SignalEmitter{asset=signalPresent?signal:null};
        if(onNestedTrack)
        {
            var parent=new TrackAsset();
            var child=new TrackAsset();
            child.markers.Add(emitter);
            parent.children.Add(child);
            timeline.roots.Add(parent);
        }
        else timeline.markerTrack.markers.Add(emitter);
        // Multiple repeated emitters with same SignalAsset are legitimate.
        go.Add(new PlayableDirector{playableAsset=timeline});
        if(receiver)
        {
            var sink=new SignalReceiver();
            if(reaction)
                sink.reactions[signal]=new FakeEvent{calls=callback?1:0};
            go.Add(sink);
        }
        PrefabUtility.prefabs["Assets/Example.prefab"]=go;
    }
    private static void CheckFound(SignalContractReport r,string rule)
    {
        Check(r.status=="REVIEW_REQUIRED"&&r.issueCount==1&&
            r.findings.Single().rule==rule,
            "actual source scanner detects proposed issue "+rule);
        Check(r.coverageComplete &&
            r.prefabsInspected==1 &&
            r.directorsInspected==1 &&
            r.emittersInspected==1,
            "scanner exact bounded source coverage for "+rule);
        Check(PrefabUtility.unloaded==1&&EditorUtility.cleared,
            "scanner always unloads visited original prefab and clears progress");
    }
    public static void Main()
    {
        Fixture(true,true,true);
        var good=HprTimelineSignalContractScan.ScanSavedPrefabs();
        Check(good.status=="NO_SOURCE_GAPS_IN_INSPECTED_SIGNALS" &&
            good.issueCount==0,"complete same-prefab signal receiver reaction");
        Check(good.limitations.Contains("NOT tested"),
            "no false coverage of actual Editor or Player runtime");
        Check(PrefabUtility.unloaded==1&&EditorUtility.cleared,
            "good source scan released every temporary prefab");
        Fixture(false,false,false);
        CheckFound(HprTimelineSignalContractScan.ScanSavedPrefabs(),
            "RECEIVER_OUTSIDE_INSPECTED_PREFAB");
        Fixture(true,false,false);
        CheckFound(HprTimelineSignalContractScan.ScanSavedPrefabs(),
            "NO_MATCHING_SAVED_REACTION");
        Fixture(true,true,false);
        CheckFound(HprTimelineSignalContractScan.ScanSavedPrefabs(),
            "REACTION_HAS_NO_SAVED_CALLBACK");
        Fixture(true,false,false,false);
        CheckFound(HprTimelineSignalContractScan.ScanSavedPrefabs(),
            "EMITTER_WITHOUT_SIGNAL_ASSET");
        Fixture(true,true,true,true,true);
        var nested=HprTimelineSignalContractScan.ScanSavedPrefabs();
        Check(nested.status=="NO_SOURCE_GAPS_IN_INSPECTED_SIGNALS"&&
            nested.emittersInspected==1,
            "child TrackAsset signal discoverable in optional public reflection API");
        // Distinct SignalAssets as sub-assets may have the SAME asset-file GUID
        // and SAME public name, but different local file IDs. The scanner must
        // keep them distinct and flag the second missing receiver reaction.
        Fixture(true,true,true);
        var shared=PrefabUtility.prefabs["Assets/Example.prefab"];
        var directed=shared.components.OfType<PlayableDirector>().Single();
        var nestedTimeline=(TimelineAsset)directed.playableAsset;
        nestedTimeline.markerTrack.markers.Add(new SignalEmitter{
            asset=new SignalAsset {
                name="DOOR_OPEN",
                sourcePath="Assets/Signals/DoorOpen.asset",
                localFileId=22334455
            }
        });
        var twoSubAssets=HprTimelineSignalContractScan.ScanSavedPrefabs();
        Check(twoSubAssets.emittersInspected==2 &&
              twoSubAssets.sourceObservations==2 &&
              twoSubAssets.issueCount==1 &&
              twoSubAssets.findings.Single().rule=="NO_MATCHING_SAVED_REACTION",
              "distinct signal sub-assets with shared .asset GUID/name cannot suppress a missing reaction");

        Fixture(true,true,true);
        EditorUtility.cancel=true;
        var canceled=HprTimelineSignalContractScan.ScanSavedPrefabs();
        Check(canceled.status=="INCOMPLETE" && !canceled.coverageComplete &&
            canceled.findings.Count==0 && EditorUtility.cleared,
            "scan cancellation fails closed and clears progress");
        Check(PrefabUtility.loaded==0&&PrefabUtility.unloaded==0,
            "cancel before load changes no prefab object state");
        Fixture(true,true,true);
        PrefabUtility.throwOnLoad=true;
        var fail=HprTimelineSignalContractScan.ScanSavedPrefabs();
        Check(fail.status=="INCOMPLETE"&&fail.findings.Count==0&&
            EditorUtility.cleared,"broken prefab load fails closed");
        Fixture(true,true,true);
        AssetDatabase.prefabGuids=new string[0];
        var noCoverage=HprTimelineSignalContractScan.ScanSavedPrefabs();
        Check(noCoverage.status=="INCOMPLETE"&&
            noCoverage.emittersInspected==0,
            "no saved Timeline signals cannot produce false clean result");
        Fixture(true,true,true);
        AssetDatabase.prefabPaths["prefab-guid"]="../outside.prefab";
        var invalidPath=HprTimelineSignalContractScan.ScanSavedPrefabs();
        Check(invalidPath.status=="INCOMPLETE"&&
            invalidPath.findings.Count==0,
            "unexpected non-Assets prefab path is rejected without scan");
        Console.WriteLine("HPR_TIMELINE_SIGNAL_ACTUAL_SCANNER_SYNTHETIC_UNITY_PASS assertions="+assertions);
        Console.WriteLine("THIS_IS_NOT_NATIVE_UNITY_EDITOR_OR_PLAYER_SIGNAL_ACCEPTANCE");
    }
}
