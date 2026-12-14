using System;
using System.Linq;
using System.Collections.Generic;
using HPR.TimelineSignalContract;
public static class ContractTests
{
    static int checks=0;
    static void Check(bool b,string name)
    {if(!b)throw new Exception("HPR_PRIVATE_SIGNAL_CONTRACT_SOURCE_FAILED "+name);checks++;}
    static SignalObservation Input(string id="unique-guid-1",bool hasReceiver=true,
        int events=1,int callbacks=1,bool missing=false,int? enabled=null)
    {
        return new SignalObservation{
            prefabPath="Assets/Cutscene.prefab",
            directorPath="Cutscene/Director",
            signalId=missing?null:id,
            signalName=missing?"(missing SignalAsset)":"DoorOpen",
            trackId="track-guid:9900001",trackName="Signals",
            bindingInspected=true,boundToSavedCandidateReceiver=hasReceiver,
            missingSignalAsset=missing,
            anyReceiverInPrefab=hasReceiver,
            persistentReceivers=hasReceiver?1:0,
            persistentReactionEvents=events,
            persistentCallbacks=callbacks,
            persistentEnabledCallbacks=enabled??callbacks
        };
    }
    static SignalContractReport Run(params SignalObservation[] o)=>
        HprTimelineSignalContractCore.Analyze(o,1,1,o.Length,true);
    static void Has(SignalContractReport r,string rule)
    {
        Check(r.status=="REVIEW_REQUIRED"&&r.issueCount==1 &&
            r.findings.Single().rule==rule &&
            r.findings[0].confidence=="REVIEW",
            "review signal contract "+rule);
        Check(!r.reason.Contains("certif",StringComparison.OrdinalIgnoreCase),
            "review report never claims runtime certification");
    }
    static void Scenarios()
    {
        var good=Run(Input());
        Check(good.status=="NO_SOURCE_GAPS_IN_INSPECTED_SIGNALS" &&
              good.issueCount==0 && good.coverageComplete,
              "fully found persistent in-prefab reaction is not falsely flagged");
        Check(good.reason.Contains("cannot certify Unity scene overrides, Player build"),
              "source result never implies Player/PlayMode success");
        Has(Run(Input(missing:true,events:0,callbacks:0)),
            "EMITTER_WITHOUT_SIGNAL_ASSET");
        Has(Run(Input(hasReceiver:false,events:0,callbacks:0)),
            "RECEIVER_OUTSIDE_INSPECTED_PREFAB");
        Has(Run(Input(events:0,callbacks:0)),
            "NO_MATCHING_SAVED_REACTION");
        Has(Run(Input(events:1,callbacks:0)),
            "REACTION_HAS_NO_SAVED_CALLBACK");
        Has(Run(Input(callbacks:2,enabled:0)),
            "REACTION_HAS_ONLY_DISABLED_SAVED_CALLBACKS");
        Check(Run(Input(callbacks:2,enabled:1)).issueCount==0,
            "mixed disabled and enabled saved callback records do not imply all disabled");
        var unbound=Input();
        unbound.boundToSavedCandidateReceiver=false;
        unbound.persistentReactionEvents=0;
        unbound.persistentCallbacks=0;
        unbound.persistentEnabledCallbacks=0;
        Has(Run(unbound),"SIGNAL_TRACK_NOT_BOUND_TO_SAVED_RECEIVER");
        var duplicate=Run(Input(),Input());
        Check(duplicate.status=="NO_SOURCE_GAPS_IN_INSPECTED_SIGNALS" &&
              duplicate.sourceObservations==2 && duplicate.issueCount==0,
              "legitimate multiple emitters using same signal are not diagnosed as duplicate keys");
        var d1=Input();d1.directorOrdinal=1;
        var d2=Input(events:0,callbacks:0);d2.directorOrdinal=2;
        var separate=HprTimelineSignalContractCore.Analyze(new[]{d1,d2},1,2,2,true);
        Check(separate.issueCount==1&&separate.findings[0].directorOrdinal==2&&
              separate.findings[0].trackId==d2.trackId&&separate.findings[0].signalId==d2.signalId,
              "same-name separate directors cannot conceal the other finding");
        var pairs=new[]{
            new SignalObservation{prefabPath="Assets/Z.prefab",directorPath="Root",signalId="z",
                signalName="Alarm",trackId="z-track:1",trackName="Signals",
                bindingInspected=true,boundToSavedCandidateReceiver=true,
                persistentReceivers=1,anyReceiverInPrefab=true,persistentReactionEvents=0},
            new SignalObservation{prefabPath="Assets/A.prefab",directorPath="Root",signalId="a",
                signalName="Open",trackId="a-track:1",trackName="Signals",
                bindingInspected=true,boundToSavedCandidateReceiver=true,
                persistentReceivers=1,anyReceiverInPrefab=true,persistentReactionEvents=0}
        };
        var sorted=HprTimelineSignalContractCore.Analyze(pairs,2,2,2,true);
        Check(sorted.status=="REVIEW_REQUIRED" && sorted.findings.Count==2 &&
              sorted.findings[0].prefabPath=="Assets/A.prefab" &&
              sorted.findings[1].prefabPath=="Assets/Z.prefab",
              "independent prefabs are deterministic by ordinal path");
        var existing=Input();
        var before=existing.signalName;
        Run(existing);
        Check(existing.signalName==before && existing.persistentCallbacks==1,
              "source observations are never mutated during analysis");
    }
    static void Invalid()
    {
        void Fail(IList<SignalObservation> observations,int prefabs,int directors,
                  int emitters,bool complete,string label)
        {
            var r=HprTimelineSignalContractCore.Analyze(
                observations,prefabs,directors,emitters,complete);
            Check(r.status=="INCOMPLETE"&&r.findings.Count==0 &&
                  r.coverageComplete==false &&
                  !r.reason.Contains("certif"),
                  "invalid bounded input fails closed "+label);
        }
        Fail(null,1,1,1,true,"null array");
        Fail(new[]{Input()},0,1,1,true,"no prefab");
        Fail(new[]{Input()},1,0,1,true,"no directors");
        Fail(new SignalObservation[0],1,1,0,true,"no emitters");
        Fail(new[]{Input()},1,1,2,true,"mismatched emitter count");
        Fail(new[]{Input()},1,1,1,false,"incomplete graph");
        Fail(new[]{Input()},HprTimelineSignalContractCore.MaxPrefabs+1,1,1,true,"prefabs beyond cap");
        Fail(new[]{Input()},1,HprTimelineSignalContractCore.MaxDirectors+1,1,true,"directors beyond cap");
        Fail(new[]{Input()},1,1,HprTimelineSignalContractCore.MaxEmitters+1,true,"emitters beyond cap");
        Fail(new[]{(SignalObservation)null},1,1,1,true,"null observation");
        var x=Input();x.prefabPath="";
        Fail(new[]{x},1,1,1,true,"empty path");
        x=Input();x.signalId=null;
        Fail(new[]{x},1,1,1,true,"null persistent GUID");
        x=Input();x.trackId=null;
        Fail(new[]{x},1,1,1,true,"null TrackAsset persistent identity");
        x=Input();x.bindingInspected=false;
        Fail(new[]{x},1,1,1,true,"uncertain track binding cannot produce clean status");
        x=Input();x.boundToSavedCandidateReceiver=false;
        Fail(new[]{x},1,1,1,true,"unbound track cannot have positive bound reaction");
        x=Input();x.signalName=new string('X',300);
        Fail(new[]{x},1,1,1,true,"oversized name");
        x=Input();x.persistentReactionEvents=2;
        Fail(new[]{x},1,1,1,true,"more reactions than receivers");
        x=Input();x.persistentCallbacks=-1;
        Fail(new[]{x},1,1,1,true,"negative callbacks");
        x=Input();x.persistentEnabledCallbacks=-1;
        Fail(new[]{x},1,1,1,true,"negative enabled callbacks");
        x=Input();x.persistentEnabledCallbacks=2;
        Fail(new[]{x},1,1,1,true,"enabled exceeds total");
        x=Input(callbacks:HprTimelineSignalContractCore.MaxCallbacksPerReaction+1);
        Fail(new[]{x},1,1,1,true,"callback cap");
        x=Input();x.persistentReactionEvents=0;x.persistentCallbacks=1;
        Fail(new[]{x},1,1,1,true,"callbacks but no reactions");
        x=Input();x.anyReceiverInPrefab=false;x.persistentReceivers=1;
        Fail(new[]{x},1,1,1,true,"contradictory source receiver coverage");
        // Missing signal is a valid deliberate review rather than null deref.
        x=Input(missing:true,events:0,callbacks:0);
        Has(Run(x),"EMITTER_WITHOUT_SIGNAL_ASSET");
    }
    public static void Main()
    {
        Scenarios();Invalid();
        Console.WriteLine("HPR_PRIVATE_TIMELINE_SIGNAL_CONTRACT_ORIGINAL_CSHARP_PASS assertions="+checks);
        Console.WriteLine("NO_NATIVE_UNITY_TIMELINE_OR_BUILD_SIGNAL_ACCEPTANCE");
    }
}
