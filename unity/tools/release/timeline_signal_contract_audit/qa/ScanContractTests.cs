using System;
using System.Collections.Generic;
using System.Linq;
using HPR.TimelineSignalContract;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Events;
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
            markerTrack=new TrackAsset{
                name="MarkerTrack",sourcePath="Assets/Timeline/Sequence.playable",
                localFileId=9900001
            }
        };
        var signal=new SignalAsset {
            name="DOOR_OPEN",sourcePath="Assets/Signals/DoorOpen.asset"
        };
        var emitter=new SignalEmitter{asset=signalPresent?signal:null};
        if(onNestedTrack)
        {
            var parent=new TrackAsset{
                name="Group",sourcePath="Assets/Timeline/Sequence.playable",
                localFileId=9900002
            };
            var child=new TrackAsset{
                name="SignalChild",sourcePath="Assets/Timeline/Sequence.playable",
                localFileId=9900003
            };
            child.markers.Add(emitter);
            parent.children.Add(child);
            timeline.roots.Add(parent);
        }
        else timeline.markerTrack.markers.Add(emitter);
        // Multiple repeated emitters with same SignalAsset are legitimate.
        var director=go.Add(new PlayableDirector{playableAsset=timeline});
        if(receiver)
        {
            var sink=new SignalReceiver();
            if(reaction)
                sink.reactions[signal]=new FakeEvent{calls=callback?1:0};
            go.Add(sink);
            var track=onNestedTrack?timeline.roots.Single().children.Single():
                timeline.markerTrack;
            director.bindings[track]=sink;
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
        Fixture(true,true,true);
        var evt=PrefabUtility.prefabs["Assets/Example.prefab"].components.OfType<SignalReceiver>().Single().reactions.Values.Single();
        evt.states=new[]{UnityEventCallState.Off};
        CheckFound(HprTimelineSignalContractScan.ScanSavedPrefabs(),
            "REACTION_HAS_ONLY_DISABLED_SAVED_CALLBACKS");
        Fixture(true,true,true);
        evt=PrefabUtility.prefabs["Assets/Example.prefab"].components.OfType<SignalReceiver>().Single().reactions.Values.Single();
        evt.calls=3;evt.states=new[]{UnityEventCallState.Off,UnityEventCallState.RuntimeOnly,UnityEventCallState.EditorAndRuntime};
        Check(HprTimelineSignalContractScan.ScanSavedPrefabs().issueCount==0,
            "mixed Off and enabled callback records are not all disabled");
        evt.states=new[]{(UnityEventCallState)99,UnityEventCallState.RuntimeOnly,UnityEventCallState.Off};
        var invalidState=HprTimelineSignalContractScan.ScanSavedPrefabs();
        Check(invalidState.status=="INCOMPLETE"&&!invalidState.coverageComplete&&invalidState.issueCount==0,
            "unknown callback state fails closed");
        evt.calls=HprTimelineSignalContractCore.MaxCallbacksPerReaction+1;evt.states=null;
        Check(HprTimelineSignalContractScan.ScanSavedPrefabs().status=="INCOMPLETE","callback cap fails closed");
        Fixture(true,false,false,false);
        CheckFound(HprTimelineSignalContractScan.ScanSavedPrefabs(),
            "EMITTER_WITHOUT_SIGNAL_ASSET");
        Fixture(true,true,true,true,true);
        var nested=HprTimelineSignalContractScan.ScanSavedPrefabs();
        Check(nested.status=="NO_SOURCE_GAPS_IN_INSPECTED_SIGNALS"&&
            nested.emittersInspected==1,
            "child TrackAsset signal discoverable in optional public reflection API");
        // A same-prefab receiver may know the emitted SignalAsset while the
        // actual track output is unbound. Previously this falsely passed.
        Fixture(true,true,true);
        var brokenGo=PrefabUtility.prefabs["Assets/Example.prefab"];
        var brokenDirector=brokenGo.components.OfType<PlayableDirector>().Single();
        brokenDirector.bindings.Clear();
        CheckFound(HprTimelineSignalContractScan.ScanSavedPrefabs(),
            "SIGNAL_TRACK_NOT_BOUND_TO_SAVED_RECEIVER");

        // A different receiver in this prefab has the reaction, while the
        // actually bound receiver does not. No false source clear is allowed.
        Fixture(true,true,true);
        var wrongGo=PrefabUtility.prefabs["Assets/Example.prefab"];
        var wrongDirector=wrongGo.components.OfType<PlayableDirector>().Single();
        var wrongTrack=((TimelineAsset)wrongDirector.playableAsset).markerTrack;
        wrongDirector.bindings[wrongTrack]=wrongGo.Add(new SignalReceiver());
        CheckFound(HprTimelineSignalContractScan.ScanSavedPrefabs(),
            "NO_MATCHING_SAVED_REACTION");

        // Two distinct tracks in a single Timeline can emit the SAME
        // SignalAsset; only one track is bound. Must not dedupe away the
        // unbound track's finding because its local object ID differs.
        Fixture(true,true,true);
        var doubleTrackGo=PrefabUtility.prefabs["Assets/Example.prefab"];
        var doubleTrackDirector=doubleTrackGo.components.OfType<PlayableDirector>().Single();
        var doubleTrackTimeline=(TimelineAsset)doubleTrackDirector.playableAsset;
        var secondTrack=new TrackAsset{
            name="UnboundSignalTrack",
            sourcePath="Assets/Timeline/Sequence.playable",
            localFileId=9900004};
        secondTrack.markers.Add(new SignalEmitter{
            asset=doubleTrackTimeline.markerTrack.markers
                .OfType<SignalEmitter>().Single().asset});
        doubleTrackTimeline.roots.Add(secondTrack);
        var separateTracks=HprTimelineSignalContractScan.ScanSavedPrefabs();
        Check(separateTracks.emittersInspected==2 &&
              separateTracks.sourceObservations==2 &&
              separateTracks.issueCount==1 &&
              separateTracks.findings.Single().rule=="SIGNAL_TRACK_NOT_BOUND_TO_SAVED_RECEIVER",
              "same SignalAsset on distinct Timeline tracks retains unique track binding gap");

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

        // A persistent local identifier is signed, not necessarily positive.
        Fixture(true,true,true);
        var signedGo=PrefabUtility.prefabs["Assets/Example.prefab"];
        var signedDir=signedGo.components.OfType<PlayableDirector>().Single();
        var signedTrack=((TimelineAsset)signedDir.playableAsset).markerTrack;
        signedTrack.localFileId=-9900001;
        signedTrack.markers.OfType<SignalEmitter>().Single().asset.localFileId=-22334455;
        var signed=HprTimelineSignalContractScan.ScanSavedPrefabs();
        Check(signed.coverageComplete&&signed.issueCount==0,"negative persistent native-compatible IDs accepted");
        signedTrack.localFileId=0;
        var zero=HprTimelineSignalContractScan.ScanSavedPrefabs();
        Check(!zero.coverageComplete&&zero.status=="INCOMPLETE","zero ID remains refused");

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
