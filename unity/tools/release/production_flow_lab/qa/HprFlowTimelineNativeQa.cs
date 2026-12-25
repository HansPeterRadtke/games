// Private native QA only, excluded from the buyer Assets.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using HPR.ProductionFlowLab;

public static class HprFlowTimelineNativeQa
{
    const string Root="Assets/HPRProductionFlowLab";
    static string Output=>Environment.GetEnvironmentVariable("HPR_FLOW_TIMELINE_OUT")??"";
    static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
    static void Scope()
    {
        Check(Application.isBatchMode&&Directory.Exists(Output)&&
              Directory.GetParent(Application.dataPath).FullName==Environment.GetEnvironmentVariable("HPR_FLOW_TIMELINE_PROJECT"),"Exact isolated project only.");
    }
    static void Write(string name,object result)
    {using(var f=new FileStream(Path.Combine(Output,name),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine(JsonUtility.ToJson(result,true));}
    static void Marker(string name,string result)
    {using(var f=new FileStream(Path.Combine(Output,name),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine(result);}
    static StationSpec Station(string id,int cycle,int machines=1,int waiting=0)
        =>new StationSpec{id=id,processingTicks=cycle,machines=machines,waitingSlots=waiting};
    static LineSpec Line(int horizon,int interval,int limit,params StationSpec[] s)
        =>new LineSpec{horizonTicks=horizon,arrivalIntervalTicks=interval,arrivalLimit=limit,stations=s};
    static void Same(object a,object b,string message)
        =>Check(JsonUtility.ToJson(a,true)==JsonUtility.ToJson(b,true),message);
    static void VerifyTrace(FlowTimeline t)
    {
        Check(t.intervals.Length>0&&t.intervals.Length<=60,"Interval count");
        var r=t.summary;
        Check(t.intervals.First().startTick==0&&t.intervals.Last().endTick==r.horizonTicks,"Full horizon");
        for(int i=0;i<t.intervals.Length;i++)
        {
            var b=t.intervals[i];
            Check(b.startTick==(i==0?0:t.intervals[i-1].endTick)&&b.endTick>b.startTick,"Contiguous nonempty partition");
            Check(b.offered==b.accepted+b.rejected,"Offer accounting");
            long dt=b.endTick-b.startTick;
            Check(b.stations.Length==r.stations.Length&&
                  b.stations.All(s=>s.busyMachineTicks+s.blockedMachineTicks+s.idleMachineTicks==dt*s.machines&&s.queueItemTicks<=dt*s.waitingSlots),"Machine capacity per interval");
            Check(b.stations.Sum(s=>s.busyMachineTicks+s.blockedMachineTicks+s.queueItemTicks)==b.wipItemTicks,"Per-interval WIP");
        }
        Check(t.intervals.Sum(b=>b.completed)==r.completed&&t.intervals.Sum(b=>b.offered)==r.offered&&
              t.intervals.Sum(b=>b.wipItemTicks)==r.wipItemTicks,"Full conservation");
    }
    public static void Verify()
    {
        Scope();HprProductionFlowScenarioNativeQa.Verify();
        var input=FlowSimulator.Example();string original=JsonUtility.ToJson(input,true);
        var pair=FlowSimulator.CompareTimeline(input,1,7,2,2);
        var cmp=FlowSimulator.Compare(input,1,7,2,2);
        VerifyTrace(pair.baseline);VerifyTrace(pair.variant);
        Same(pair.baseline.summary,cmp.baseline,"Base aggregate unchanged");
        Same(pair.variant.summary,cmp.variant,"Variant aggregate unchanged");
        Check(pair.scenario==FlowScenarioCodec.Encode(input,1,7,2,2)&&original==JsonUtility.ToJson(input,true),"Exact source scenario unchanged");
        var selected=new FlowIntervalSelection {
            scenario=pair.scenario,changedStationId=pair.changedStationId,stationId=pair.baseline.summary.stations[1].id,
            requestedIntervals=pair.requestedIntervals,intervalIndex=2,startTick=pair.baseline.intervals[2].startTick,endTick=pair.baseline.intervals[2].endTick,
            baseline=pair.baseline.intervals[2],variant=pair.variant.intervals[2]
        };
        var selectedRound=JsonUtility.FromJson<FlowIntervalSelection>(JsonUtility.ToJson(selected,true));
        Check(selectedRound.schema=="hpr-production-flow-interval-v1"&&selectedRound.scenario==pair.scenario&&
              selectedRound.changedStationId==pair.changedStationId&&selectedRound.stationId=="Inspect"&&
              selectedRound.requestedIntervals==pair.requestedIntervals&&selectedRound.intervalIndex==2&&selectedRound.startTick==pair.baseline.intervals[2].startTick&&
              selectedRound.endTick==pair.baseline.intervals[2].endTick&&
              JsonUtility.ToJson(selectedRound.baseline)==JsonUtility.ToJson(pair.baseline.intervals[2])&&
              JsonUtility.ToJson(selectedRound.variant)==JsonUtility.ToJson(pair.variant.intervals[2]),
              "Selected interval export preserves exact scenario and paired interval data");
        var selectedScenario=FlowScenarioCodec.Decode(selectedRound.scenario);
        var reproduced=FlowSimulator.CompareTimeline(selectedScenario.line,selectedScenario.stationIndex,
            selectedScenario.processingTicks,selectedScenario.machines,selectedScenario.waitingSlots,
            selectedRound.requestedIntervals);
        Check(JsonUtility.ToJson(reproduced.baseline.intervals[selectedRound.intervalIndex])==
              JsonUtility.ToJson(selectedRound.baseline)&&
              JsonUtility.ToJson(reproduced.variant.intervals[selectedRound.intervalIndex])==
              JsonUtility.ToJson(selectedRound.variant),
              "Selected interval is independently reproducible from exported scenario and partition count");
        var round=JsonUtility.FromJson<FlowTimelineComparison>(JsonUtility.ToJson(pair,true));
        Same(round,pair,"Native JSON exact roundtrip");
        var decoded=FlowScenarioCodec.Decode(round.scenario);
        Same(pair,FlowSimulator.CompareTimeline(decoded.line,decoded.stationIndex,decoded.processingTicks,decoded.machines,decoded.waitingSlots,round.requestedIntervals),"Native scenario reproduces all intervals");
        Write("timeline-example.json",pair);
        var boundary=Line(10,2,4,Station("A",2),Station("B",5));
        var t=FlowSimulator.Trace(boundary,3);VerifyTrace(t);
        Check(t.intervals[0].startTick==0&&t.intervals[0].endTick==3&&
              t.intervals[1].endTick==6&&t.intervals[2].endTick==10,"Unequal integer interval boundaries");
        Check(t.summary.stations[0].blockedMachineTicks==3&&t.summary.completed==1,"Known backpressure case");
        Same(t.summary,FlowSimulator.Simulate(boundary),"Boundary aggregate unchanged");
        Write("timeline-boundary.json",t);
        var horizon=FlowSimulator.Trace(Line(3,3,2,Station("Only",3)),3);
        VerifyTrace(horizon);Check(horizon.intervals[0].offered==1&&horizon.intervals[2].completed==1&&horizon.intervals[2].offered==0,"Exact horizon completion");
        Write("timeline-horizon.json",horizon);
        var empty=FlowSimulator.Trace(Line(8,1,0,Station("Idle",3,2)),3);
        VerifyTrace(empty);Check(empty.intervals.All(b=>b.stations[0].idleMachineTicks==2*(b.endTick-b.startTick)&&b.wipItemTicks==0),"Empty horizon idle");
        Write("timeline-empty.json",empty);
        var shortTrace=FlowSimulator.Trace(Line(1,1,1,Station("Short",1)),60);
        Check(shortTrace.intervals.Length==1&&shortTrace.intervals[0].completed==1,"Short interval clamping");
        Write("timeline-short.json",shortTrace);
        Marker("result.txt","HPR_FLOW_TIMELINE_NATIVE_PASS "+Application.unityVersion);
        Debug.Log("HPR_FLOW_TIMELINE_NATIVE_PASS "+Application.unityVersion);
    }
    public static void Export()
    {
        Scope();string p=Environment.GetEnvironmentVariable("HPR_FLOW_TIMELINE_ARCHIVE")??"";
        Check(Path.IsPathRooted(p)&&!File.Exists(p),"New private archive only.");
#pragma warning disable 0618
        AssetDatabase.ExportPackage(Root,p,ExportPackageOptions.Recurse);
#pragma warning restore 0618
        Check(File.Exists(p),"Native export missing.");Debug.Log("HPR_FLOW_TIMELINE_EXPORT_PASS");
    }
}
#endif
