// Private executable QA. Not part of buyer Assets.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using HPR.ProductionFlowLab;

static class ContractTests
{
    static int checks;
    static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new Exception(message);
    }

    static StationSpec Station(string id, int cycle, int machines=1, int buffer=0)
        => new StationSpec { id=id, processingTicks=cycle, machines=machines, waitingSlots=buffer };
    static LineSpec Line(int horizon, int interval, int limit, params StationSpec[] stations)
        => new LineSpec { horizonTicks=horizon, arrivalIntervalTicks=interval, arrivalLimit=limit, stations=stations };

    sealed class Job
    {
        public int id, arrival, left, doneAt = -1;
    }

    // Independent deliberately slow one-tick reference: active jobs are a list,
    // not machine slots. It never uses the production event scheduler.
    sealed class ReferenceStation
    {
        public StationSpec spec;
        public List<Job> waiting = new List<Job>(), active = new List<Job>();
        public StationResult result;
        public ReferenceStation(StationSpec s)
        {
            spec=s;
            result=new StationResult {id=s.id, machines=s.machines,
                waitingSlots=s.waitingSlots, processingTicks=s.processingTicks};
        }

        public void Start(Job j)
        {
            j.left=spec.processingTicks; j.doneAt=-1; active.Add(j);
        }
        public void Dispatch()
        {
            while (waiting.Count>0 && active.Count<spec.machines)
            {
                Job j=waiting[0]; waiting.RemoveAt(0); Start(j);
            }
        }
        public bool Admit(Job j)
        {
            Dispatch();
            if (active.Count<spec.machines) Start(j);
            else if (waiting.Count<spec.waitingSlots)
            {
                waiting.Add(j);
                result.peakWaiting=Math.Max(result.peakWaiting,waiting.Count);
            }
            else return false;
            result.admitted++;
            return true;
        }

        public int Count => active.Count+waiting.Count;

        public void AdvanceOneTick(int t)
        {
            int processing=active.Count(x=>x.doneAt<0);
            result.busyMachineTicks+=processing;
            result.blockedMachineTicks+=active.Count-processing;
            result.idleMachineTicks+=spec.machines-active.Count;
            result.queueItemTicks+=waiting.Count;
            foreach (Job j in active.Where(x=>x.doneAt<0))
            {
                if (--j.left==0) { j.doneAt=t; result.processed++; }
            }
        }
    }

    static FlowReport TickReference(LineSpec spec,
        Action<int,ReferenceStation[],FlowReport> beforeTick=null,Action<int,FlowReport> afterEvents=null)
    {
        var stations=spec.stations.Select(x=>new ReferenceStation(x)).ToArray();
        var result=new FlowReport { horizonTicks=spec.horizonTicks,
            arrivalIntervalTicks=spec.arrivalIntervalTicks, arrivalLimit=spec.arrivalLimit,
            stations=stations.Select(x=>x.result).ToArray() };
        for (int t=0;t<=spec.horizonTicks;t++)
        {
            if (t>0)
            {
                beforeTick?.Invoke(t-1,stations,result);
                result.wipItemTicks+=stations.Sum(x=>x.Count);
                foreach(var s in stations) s.AdvanceOneTick(t);
            }
            for(int i=stations.Length-1;i>=0;i--)
            {
                var s=stations[i];
                var finished=s.active.Where(j=>j.doneAt>=0).OrderBy(j=>j.doneAt).ThenBy(j=>j.id).ToArray();
                foreach(Job j in finished)
                {
                    if(i==stations.Length-1)
                    {result.completed++;result.completedLeadTicks+=t-j.arrival;}
                    else if(!stations[i+1].Admit(j))break;
                    s.active.Remove(j);s.result.released++;
                }
                s.Dispatch();
            }
            if(t<spec.horizonTicks && t%spec.arrivalIntervalTicks==0 && result.offered<spec.arrivalLimit)
            {
                var j=new Job {id=result.offered++,arrival=t};
                if(stations[0].Admit(j)) result.accepted++;
                else result.rejected++;
            }
            result.peakWip=Math.Max(result.peakWip,stations.Sum(x=>x.Count));
            afterEvents?.Invoke(t,result);
        }
        result.remaining=stations.Sum(x=>x.Count);
        foreach(var s in stations)
        {
            s.result.finalWaiting=s.waiting.Count;
            s.result.finalBlocked=s.active.Count(x=>x.doneAt>=0);
            s.result.finalProcessing=s.active.Count-s.result.finalBlocked;
        }
        return result;
    }

    static string Serialize(object o)=>JsonSerializer.Serialize(o,new JsonSerializerOptions {IncludeFields=true});
    static void Reject(LineSpec s, string context)
    {
        try { FlowSimulator.Simulate(s); }
        catch(ArgumentException) { Check(true,context);return; }
        throw new Exception("Invalid input accepted: "+context);
    }

    static void RejectScenario(string text,string context)
    {
        try { FlowScenarioCodec.Decode(text); }
        catch(FormatException) { Check(true,context);return; }
        catch(ArgumentException) { Check(true,context);return; }
        throw new Exception("Invalid scenario accepted: "+context);
    }

    static void ScenarioContracts()
    {
        var line=Line(120,2,60,Station("Unload",3,2,3),
            Station("Größe / 仕分け 🚚 %",7,1,2),Station("Pack\tlabel\nnext",3,1,2));
        string original=Serialize(line);
        var before=FlowSimulator.Compare(line,1,6,3,4);
        string encoded=FlowScenarioCodec.Encode(line,1,6,3,4);
        Check(encoded.StartsWith(FlowScenarioCodec.Header+"\nline\t120\t2\t60\t3\n",StringComparison.Ordinal),"version and full line settings");
        Check(encoded.Contains("variant\t1\t6\t3\t4\n")&&encoded.Contains("%25")&&encoded.Contains("%09")&&encoded.Contains("%0A"),"escaped Unicode and literal separators");
        var restored=FlowScenarioCodec.Decode(encoded);
        Check(Serialize(restored.line)==original&&restored.stationIndex==1&&restored.processingTicks==6&&restored.machines==3&&restored.waitingSlots==4,"full baseline and variant roundtrip");
        Check(FlowScenarioCodec.Encode(restored.line,restored.stationIndex,restored.processingTicks,restored.machines,restored.waitingSlots)==encoded,"stable canonical bytes");
        Check(Serialize(before)==Serialize(FlowSimulator.Compare(restored.line,restored.stationIndex,restored.processingTicks,restored.machines,restored.waitingSlots)),"exact reproduced comparison");
        Check(Serialize(FlowSimulator.RankSingleMachineUpgrades(line))==Serialize(FlowSimulator.RankSingleMachineUpgrades(restored.line)),"exact reproduced upgrade ranking");
        Check(Serialize(FlowScenarioCodec.Decode(encoded.Replace("\n","\r\n")).line)==original,"Windows line endings");
        Check(Serialize(FlowScenarioCodec.Decode(encoded.TrimEnd('\n')).line)==original,"text editor removed final newline");
        restored.line.stations[0].machines=8;
        Check(Serialize(line)==original,"restored settings independent");
        var max=Line(1000000,1000000,0,Enumerable.Range(0,12)
            .Select(i=>Station(i.ToString("D2")+new string('\u0800',78),1000000,8,4096)).ToArray());
        var longText=FlowScenarioCodec.Encode(max,11,1000000,8,4096);
        Check(longText.Length<FlowScenarioCodec.MaxCharacters&&Serialize(FlowScenarioCodec.Decode(longText).line)==Serialize(max),"maximum encoded names and numeric boundaries");
        RejectScenario(null,"null clipboard");
        RejectScenario("","empty clipboard");
        RejectScenario(new string('x',FlowScenarioCodec.MaxCharacters+1),"size cap");
        RejectScenario(encoded.Replace("SCENARIO_V1","SCENARIO_V2"),"unknown version");
        RejectScenario(encoded.Replace("\n","\r"),"bare carriage return");
        RejectScenario(encoded+"\n","extra blank row");
        RejectScenario(encoded+"station\tExtra\t1\t1\t0\n","extra record");
        RejectScenario(encoded.Replace("line\t120","line\t0120"),"noncanonical integer");
        RejectScenario(encoded.Replace("line\t120","line\t+120"),"signed integer");
        RejectScenario(encoded.Replace("line\t120","line\t2147483648"),"integer overflow");
        RejectScenario(encoded.Replace("line\t120","line\t0"),"invalid horizon");
        RejectScenario(encoded.Replace("line\t120\t2","line\t120\t0"),"invalid offer interval");
        RejectScenario(encoded.Replace("line\t120\t2\t60\t3","line\t120\t2\t60\t4"),"wrong count");
        RejectScenario(encoded.Replace("station\tUnload\t3\t2\t3","station\tUnload\t3\t2"),"missing field");
        RejectScenario(encoded.Replace("station\tUnload","station\t%55nload"),"noncanonical literal escape");
        RejectScenario(encoded.Replace("station\tUnload","station\t%u0041"),"invalid escape");
        RejectScenario(encoded.Replace("station\tUnload","station\t%C0%AF"),"invalid UTF-8");
        RejectScenario(encoded.Replace("station\tUnload","station\t%ED%A0%80"),"UTF-8 surrogate");
        RejectScenario(encoded.Replace("station\tUnload","station\t%20Unload"),"untrimmed name");
        RejectScenario(encoded.Replace("station\tUnload","station\t"+new string('a',721)),"encoded field size");
        RejectScenario(encoded.Replace("variant\t1\t6\t3\t4","variant\t3\t6\t3\t4"),"invalid variant index");
        RejectScenario(encoded.Replace("variant\t1\t6\t3\t4","variant\t1\t6\t9\t4"),"invalid variant machines");
        RejectScenario(encoded.Replace("variant\t1\t6\t3\t4","variant\t1\t0\t3\t4"),"invalid variant cycle");
        RejectScenario(encoded.Replace("variant\t1\t6\t3\t4","variant\t1\t6\t3\t4097"),"invalid variant buffer");
        RejectScenario(encoded.Replace("variant\t1\t6\t3\t4","variant\t1\t6\t3\t4\t0"),"unknown variant field");
        RejectScenario(encoded.Substring(0,encoded.IndexOf("variant\t",StringComparison.Ordinal)),"missing variant");
        var duplicate=FlowScenarioCodec.Encode(FlowSimulator.Example(),1,7,2,2);
        RejectScenario(duplicate.Replace("station\tPack","station\tUnload"),"duplicate station");
        var bad=line.Copy();bad.stations[0].id="\uD800";
        try { FlowScenarioCodec.Encode(bad,0,3,2,3);throw new Exception("Invalid UTF-16 accepted"); }
        catch(ArgumentException) { Check(true,"malformed source name rejected"); }
        var rng=new Random(7423);
        for(int i=0;i<100;i++)
        {
            var model=Line(rng.Next(1,100),rng.Next(1,8),rng.Next(0,60),
                Enumerable.Range(0,rng.Next(1,7)).Select(n=>Station("S "+n+" % \u03b1",rng.Next(1,9),rng.Next(1,4),rng.Next(0,6))).ToArray());
            int index=rng.Next(model.stations.Length),cycle=rng.Next(1,9),machines=rng.Next(1,4),buffer=rng.Next(0,5);
            string text=FlowScenarioCodec.Encode(model,index,cycle,machines,buffer);
            var doc=FlowScenarioCodec.Decode(text);
            Check(Serialize(doc.line)==Serialize(model),"random scenario inputs "+i);
            Check(FlowScenarioCodec.Encode(doc.line,doc.stationIndex,doc.processingTicks,doc.machines,doc.waitingSlots)==text,"random canonical roundtrip "+i);
            var exact=FlowSimulator.Compare(doc.line,doc.stationIndex,doc.processingTicks,doc.machines,doc.waitingSlots);
            var variant=model.Copy();variant.stations[index].processingTicks=cycle;variant.stations[index].machines=machines;variant.stations[index].waitingSlots=buffer;
            Check(Serialize(exact.baseline)==Serialize(TickReference(model))&&Serialize(exact.variant)==Serialize(TickReference(variant)),"random restored scenario independent oracle "+i);
        }
    }

    static void CheckTrace(LineSpec input,int requested)
    {
        string original=Serialize(input);
        var actual=FlowSimulator.Trace(input,requested);
        int n=Math.Min(requested,input.horizonTicks),h=input.horizonTicks;
        var expected=Enumerable.Range(0,n).Select(i=>new FlowInterval {
            startTick=(int)((long)i*h/n),endTick=(int)((long)(i+1)*h/n),
            stations=input.stations.Select(s=>new FlowIntervalStation {
                id=s.id,machines=s.machines,waitingSlots=s.waitingSlots
            }).ToArray()
        }).ToArray();
        int Bin(int t)=>Array.FindIndex(expected,b=>b.startTick<=t&&t<b.endTick);
        int lastOffered=0,lastAccepted=0,lastRejected=0,lastCompleted=0;
        var report=TickReference(input,(t,states,r)=>{
            var b=expected[Bin(t)];
            for(int i=0;i<states.Length;i++)
            {
                var state=states[i];var s=b.stations[i];int busy=state.active.Count(j=>j.doneAt<0);
                s.busyMachineTicks+=busy;s.blockedMachineTicks+=state.active.Count-busy;
                s.idleMachineTicks+=state.spec.machines-state.active.Count;
                s.queueItemTicks+=state.waiting.Count;b.wipItemTicks+=state.Count;
            }
        },(t,r)=>{
            if(t<h)
            {
                var b=expected[Bin(t)];b.offered+=r.offered-lastOffered;
                b.accepted+=r.accepted-lastAccepted;b.rejected+=r.rejected-lastRejected;
            }
            else Check(r.offered==lastOffered&&r.accepted==lastAccepted&&r.rejected==lastRejected,"no terminal source offer");
            if(t>0)expected[Bin(t-1)].completed+=r.completed-lastCompleted;
            else Check(r.completed==0,"no completion at time zero");
            lastOffered=r.offered;lastAccepted=r.accepted;lastRejected=r.rejected;lastCompleted=r.completed;
        });
        Check(Serialize(actual.summary)==Serialize(report),"trace exact full independent reference");
        Check(Serialize(actual.intervals)==Serialize(expected),"all time bin fields differ from independent tick reference");
        Check(Serialize(actual)==Serialize(FlowSimulator.Trace(input,requested)),"trace deterministic");
        Check(Serialize(input)==original,"trace does not mutate input");
    }
    static void TimelineContracts()
    {
        var boundary=Line(10,2,4,Station("A",2),Station("B",5));
        CheckTrace(boundary,1);CheckTrace(boundary,3);CheckTrace(boundary,60);
        var edge=Line(3,3,2,Station("A",3));
        var trace=FlowSimulator.Trace(edge,3);
        CheckTrace(edge,3);
        Check(trace.intervals[0].offered==1&&trace.intervals[1].offered==0&&
              trace.intervals[2].completed==1&&trace.intervals[2].offered==0,"horizon completion allocated once to last interval");
        CheckTrace(Line(1,1,1,Station("A",1)),60);
        CheckTrace(Line(8,1,0,Station("A",3,2)),3);
        foreach(int invalid in new[]{-1,0,61,int.MaxValue})
        {
            try{FlowSimulator.Trace(edge,invalid);throw new Exception("Invalid interval count accepted");}
            catch(ArgumentOutOfRangeException){Check(true,"invalid interval count refused");}
        }
        var rng=new Random(82741);
        for(int i=0;i<350;i++)
        {
            var model=Line(rng.Next(1,130),rng.Next(1,10),rng.Next(0,70),
                Enumerable.Range(0,rng.Next(1,9)).Select(n=>Station("S"+n,rng.Next(1,15),rng.Next(1,5),rng.Next(0,7))).ToArray());
            CheckTrace(model,rng.Next(1,61));
        }
        var source=FlowSimulator.Example();string original=Serialize(source);
        var pair=FlowSimulator.CompareTimeline(source,1,7,2,2);
        var ordinary=FlowSimulator.Compare(source,1,7,2,2);
        Check(pair.changedStationId=="Inspect"&&pair.requestedIntervals==24&&
              Serialize(pair.baseline.summary)==Serialize(ordinary.baseline)&&Serialize(pair.variant.summary)==Serialize(ordinary.variant),"timeline aggregates equal original comparison");
        Check(pair.scenario==FlowScenarioCodec.Encode(source,1,7,2,2)&&Serialize(source)==original,"timeline snapshot includes exact scenario, no mutation");
        var selected=FlowSimulator.SelectInterval(pair,1,2);
        Check(selected.schema=="hpr-production-flow-interval-v1"&&selected.requestedIntervals==pair.requestedIntervals&&
              selected.stationId=="Inspect"&&selected.intervalIndex==2&&
              Serialize(selected.baseline)==Serialize(pair.baseline.intervals[2])&&
              Serialize(selected.variant)==Serialize(pair.variant.intervals[2]),
              "selected interval export uses exact paired interval and partition identity");
        var reproducedScenario=FlowScenarioCodec.Decode(selected.scenario);
        var reproduced=FlowSimulator.CompareTimeline(reproducedScenario.line,reproducedScenario.stationIndex,
            reproducedScenario.processingTicks,reproducedScenario.machines,reproducedScenario.waitingSlots,
            selected.requestedIntervals);
        Check(Serialize(reproduced.baseline.intervals[selected.intervalIndex])==Serialize(selected.baseline)&&
              Serialize(reproduced.variant.intervals[selected.intervalIndex])==Serialize(selected.variant),
              "selected interval independently reproducible from copied scenario and bin count");
        bool badSelection=false;
        try{FlowSimulator.SelectInterval(pair,1,pair.baseline.intervals.Length);}
        catch(ArgumentException){badSelection=true;}
        Check(badSelection,"invalid selected interval refused");
        var restored=FlowScenarioCodec.Decode(pair.scenario);
        Check(Serialize(pair)==Serialize(FlowSimulator.CompareTimeline(restored.line,restored.stationIndex,restored.processingTicks,restored.machines,restored.waitingSlots)),"timeline exact reproducibility");
        source.stations[1].machines=4;
        Check(pair.baseline.summary.stations[1].machines==1&&pair.variant.summary.stations[1].machines==2,"later source edits do not change snapshot");
        var large=Line(FlowSimulator.MaxTicks,1,FlowSimulator.MaxArrivals,
            Enumerable.Range(0,FlowSimulator.MaxStations).Select(n=>Station("L"+n,1,FlowSimulator.MaxMachines,0)).ToArray());
        var maximum=FlowSimulator.Trace(large,60);
        Check(maximum.summary.completed==FlowSimulator.MaxArrivals&&maximum.intervals.Length==60&&maximum.intervals.Last().endTick==FlowSimulator.MaxTicks,"large bounded timeline");
        Console.WriteLine("PRIVATE_FLOW_TIMELINE_ORACLE_PASS 350 randomized per-tick cases plus boundary and maximum cases");
    }

    public static void Main()
    {
        TimelineContracts();
        ScenarioContracts();
        var one=FlowSimulator.Simulate(Line(7,1,7,Station("Only",3)));
        Check(one.offered==7&&one.accepted==3&&one.rejected==4&&one.completed==2&&one.remaining==1,"single finite server");
        Check(one.stations[0].busyMachineTicks==7&&one.stations[0].blockedMachineTicks==0&&one.completedLeadTicks==6,"single server time metrics");
        var two=FlowSimulator.Simulate(Line(10,2,4,Station("A",2),Station("B",5)));
        Check(two.offered==4&&two.accepted==2&&two.rejected==2&&two.completed==1&&two.remaining==1,"zero-buffer backpressure");
        Check(two.stations[0].busyMachineTicks==4&&two.stations[0].blockedMachineTicks==3&&two.stations[0].idleMachineTicks==3,"blocked time is not processing time");
        Check(two.stations[1].busyMachineTicks==8&&two.wipItemTicks==15&&two.completedLeadTicks==7,"time-weighted WIP and lead");
        var edge=FlowSimulator.Simulate(Line(3,3,2,Station("A",3)));
        Check(edge.offered==1&&edge.completed==1&&edge.remaining==0,"completion at horizon, no arrival at horizon");
        var none=FlowSimulator.Simulate(Line(8,1,0,Station("A",3,2)));
        Check(none.completed==0&&none.remaining==0&&none.stations[0].idleMachineTicks==16,"empty arrivals");
        var source=FlowSimulator.Example();
        string before=Serialize(source);
        FlowComparison pair=FlowSimulator.Compare(source,1,7,2,2);
        Check(Serialize(source)==before,"comparison does not change author input");
        Check(pair.changedStationId=="Inspect"&&pair.baseline.stations[1].machines==1&&pair.variant.stations[1].machines==2,"one selected scenario change");
        Check(pair.variant.completed>pair.baseline.completed,"sample capacity improvement");
        Check(pair.variant.offered==pair.baseline.offered&&
            pair.variant.arrivalIntervalTicks==pair.baseline.arrivalIntervalTicks&&
            pair.variant.arrivalLimit==pair.baseline.arrivalLimit,"identical external demand");
        Check(Serialize(pair.baseline)==Serialize(FlowSimulator.Simulate(source)),"baseline independently repeats");
        var rank=FlowSimulator.RankSingleMachineUpgrades(source);
        Check(Serialize(source)==before,"ranking does not mutate base");
        Check(Serialize(rank.baseline)==Serialize(pair.baseline),"ranking and manual base agree");
        Check(rank.upgrades.Length==3&&rank.atMachineLimit.Length==0,"all feasible stations included");
        Check(rank.upgrades[0].stationId=="Inspect"&&rank.upgrades[0].completedDelta>0,"known example ranks inspection capacity first");
        foreach(var row in rank.upgrades)
        {
            var changed=source.Copy();changed.stations[row.stationIndex].machines++;
            var expected=TickReference(changed);
            Check(row.completed==expected.completed&&row.completedDelta==expected.completed-rank.baseline.completed&&
                row.rejected==expected.rejected&&row.rejectedDelta==expected.rejected-rank.baseline.rejected&&
                row.remaining==expected.remaining&&row.remainingDelta==expected.remaining-rank.baseline.remaining&&
                row.wipItemTicks==expected.wipItemTicks&&row.wipItemTicksDelta==expected.wipItemTicks-rank.baseline.wipItemTicks&&
                row.upgradedMachines==row.originalMachines+1,"independent ranked variant oracle "+row.stationId);
        }
        Check(Serialize(rank)==Serialize(FlowSimulator.RankSingleMachineUpgrades(source)),"ranking deterministic");
        var limited=FlowSimulator.RankSingleMachineUpgrades(Line(20,1,0,Station("Limit",1,8),Station("B",2),Station("C",2)));
        Check(limited.atMachineLimit.SequenceEqual(new[]{"Limit"})&&limited.upgrades.Length==2,"explicit capacity-limit exclusions");
        Check(limited.upgrades[0].stationId=="B"&&limited.upgrades[1].stationId=="C"&&
            limited.upgrades.All(x=>x.completedDelta==0&&x.rejectedDelta==0&&x.wipItemTicksDelta==0),"stable ties, no false improvement");
        var allLimited=FlowSimulator.RankSingleMachineUpgrades(Line(20,1,20,Station("A",1,8)));
        Check(allLimited.upgrades.Length==0&&allLimited.atMachineLimit.SequenceEqual(new[]{"A"}),"no eligible upgrade");
        try { FlowSimulator.Compare(source,-1,1,1,0); throw new Exception("Invalid station index accepted"); }
        catch(ArgumentOutOfRangeException) { Check(true,"variant index rejected"); }
        Reject(null,"null line");Reject(Line(0,1,1,Station("a",1)),"zero horizon");
        Reject(Line(2,0,1,Station("a",1)),"zero interval");Reject(Line(2,1,-1,Station("a",1)),"negative source limit");
        Reject(Line(2,1,FlowSimulator.MaxArrivals+1,Station("a",1)),"bounded arrivals");
        Reject(Line(2,1,1,Station("a",0)),"zero service time");
        Reject(Line(2,1,1,Station("a",1,0)),"zero machines");
        Reject(Line(2,1,1,Station("a",1,9)),"too many machines");
        Reject(Line(2,1,1,Station("a",1,1,-1)),"negative buffer");
        Reject(Line(2,1,1,Station("a",1),Station("a",2)),"duplicate identities");
        Reject(Line(2,1,1,Station(" a",1)),"untrimmed identity");
        Reject(Line(2,1,1),"empty line");
        Reject(Line(2,1,1,new StationSpec[]{null}),"null station");
        var random=new Random(1159);
        for(int i=0;i<500;i++)
        {
            var s=Line(random.Next(1,100),random.Next(1,9),random.Next(0,50),
                Enumerable.Range(0,random.Next(1,7)).Select(n=>Station("S"+n,random.Next(1,12),random.Next(1,5),random.Next(0,5))).ToArray());
            string original=Serialize(s);
            var expected=TickReference(s);
            var actual=FlowSimulator.Simulate(s);
            Check(Serialize(actual)==Serialize(expected),"independent tick reference differs at case "+i+" input "+original);
            Check(Serialize(FlowSimulator.Simulate(s))==Serialize(actual),"determinism case "+i);
            Check(Serialize(s)==original,"input mutated case "+i);
            if(i<100)
            {
                var study=FlowSimulator.RankSingleMachineUpgrades(s);
                var independentlyRanked=Enumerable.Range(0,s.stations.Length)
                    .Where(n=>s.stations[n].machines<FlowSimulator.MaxMachines).Select(n=>{
                        var v=s.Copy();v.stations[n].machines++;var rr=TickReference(v);
                        return new {index=n,completed=rr.completed,rejected=rr.rejected,wip=rr.wipItemTicks};
                    }).OrderByDescending(x=>x.completed).ThenBy(x=>x.rejected).ThenBy(x=>x.wip).ThenBy(x=>x.index).ToArray();
                Check(study.upgrades.Select(x=>x.stationIndex).SequenceEqual(independentlyRanked.Select(x=>x.index)),"independent ranking case "+i);
                Check(study.upgrades.Zip(independentlyRanked,(a,b)=>a.completed==b.completed&&a.rejected==b.rejected&&a.wipItemTicks==b.wip).All(x=>x),"ranked metrics case "+i);
                Check(Serialize(s)==original,"rank input mutated case "+i);
            }
        }
        // Large horizon and maximum legal arrivals: bounded event-driven evaluation.
        var large=FlowSimulator.Simulate(Line(FlowSimulator.MaxTicks,1,FlowSimulator.MaxArrivals,
            Enumerable.Range(0,FlowSimulator.MaxStations).Select(n=>Station("L"+n,1,FlowSimulator.MaxMachines,0)).ToArray()));
        Check(large.completed==FlowSimulator.MaxArrivals&&large.rejected==0&&large.remaining==0,"large bounded conservation");
        Console.WriteLine("PRIVATE_PRODUCTION_FLOW_CORE_PASS assertions="+checks);
    }
}
