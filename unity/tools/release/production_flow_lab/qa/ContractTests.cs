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

    static FlowReport TickReference(LineSpec spec)
    {
        var stations=spec.stations.Select(x=>new ReferenceStation(x)).ToArray();
        var result=new FlowReport { horizonTicks=spec.horizonTicks,
            arrivalIntervalTicks=spec.arrivalIntervalTicks, arrivalLimit=spec.arrivalLimit,
            stations=stations.Select(x=>x.result).ToArray() };
        for (int t=0;t<=spec.horizonTicks;t++)
        {
            if (t>0)
            {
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

    public static void Main()
    {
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
