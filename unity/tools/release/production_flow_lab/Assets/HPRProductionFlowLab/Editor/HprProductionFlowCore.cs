// Copyright (c) Multiverse. Original private evaluation source.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace HPR.ProductionFlowLab
{
    [Serializable]
    public sealed class StationSpec
    {
        public string id = "";
        public int processingTicks = 1, machines = 1, waitingSlots;
    }

    [Serializable]
    public sealed class LineSpec
    {
        public int horizonTicks = 100, arrivalIntervalTicks = 1, arrivalLimit = 100;
        public StationSpec[] stations;
        public LineSpec Copy()
        {
            return new LineSpec {
                horizonTicks = horizonTicks, arrivalIntervalTicks = arrivalIntervalTicks,
                arrivalLimit = arrivalLimit, stations = stations == null ? null :
                Array.ConvertAll(stations, s => s == null ? null : new StationSpec {
                    id = s.id, processingTicks = s.processingTicks, machines = s.machines,
                    waitingSlots = s.waitingSlots
                })
            };
        }
    }

    [Serializable]
    public sealed class StationResult
    {
        public string id;
        public int machines, waitingSlots, processingTicks;
        public int admitted, processed, released, finalWaiting, finalProcessing, finalBlocked, peakWaiting;
        public long busyMachineTicks, blockedMachineTicks, idleMachineTicks, queueItemTicks;
    }

    [Serializable]
    public sealed class FlowReport
    {
        public string schema = "hpr-production-flow-lab-v1";
        public int horizonTicks, arrivalIntervalTicks, arrivalLimit;
        public int offered, accepted, rejected, completed, remaining, peakWip;
        public long wipItemTicks, completedLeadTicks;
        public StationResult[] stations;
        public double CompletedPer100Ticks => completed * 100.0 / horizonTicks;
        public double MeanCompletedLeadTicks => completed == 0 ? 0 : (double)completedLeadTicks / completed;
        public double MeanWip => (double)wipItemTicks / horizonTicks;
    }

    [Serializable]
    public sealed class FlowComparison
    {
        public string changedStationId;
        public FlowReport baseline, variant;
    }

    // Exact interval integrals, not point-sampled utilization estimates.
    [Serializable]
    public sealed class FlowIntervalStation
    {
        public string id;
        public int machines, waitingSlots;
        public long busyMachineTicks, blockedMachineTicks, idleMachineTicks, queueItemTicks;
    }

    [Serializable]
    public sealed class FlowInterval
    {
        public int startTick, endTick, offered, accepted, rejected, completed;
        public long wipItemTicks;
        public FlowIntervalStation[] stations;
    }

    [Serializable]
    public sealed class FlowTimeline
    {
        public FlowReport summary;
        public FlowInterval[] intervals;
    }

    [Serializable]
    public sealed class FlowTimelineComparison
    {
        public string schema = "hpr-production-flow-timeline-v1";
        public string scenario, changedStationId;
        public int requestedIntervals;
        public FlowTimeline baseline, variant;
    }

    [Serializable]
    public sealed class FlowIntervalSelection
    {
        public string schema = "hpr-production-flow-interval-v1";
        public string scenario, changedStationId, stationId;
        public int requestedIntervals, intervalIndex, startTick, endTick;
        public FlowInterval baseline, variant;
    }

    [Serializable]
    public sealed class MachineUpgrade
    {
        public int stationIndex;
        public string stationId;
        public int originalMachines, upgradedMachines;
        public int completed, completedDelta, rejected, rejectedDelta, remaining, remainingDelta;
        public long wipItemTicks, wipItemTicksDelta;
    }

    [Serializable]
    public sealed class UpgradeReport
    {
        public string schema = "hpr-production-flow-upgrades-v1";
        public FlowReport baseline;
        public MachineUpgrade[] upgrades;
        public string[] atMachineLimit;
    }

    // A decoded document owns a fresh line; its settings are never applied
    // to the current Editor window until the complete document is validated.
    public sealed class FlowScenario
    {
        public readonly LineSpec line;
        public readonly int stationIndex, processingTicks, machines, waitingSlots;
        internal FlowScenario(LineSpec line, int index, int cycle, int machines, int buffer)
        {
            this.line=line; stationIndex=index; processingTicks=cycle;
            this.machines=machines; waitingSlots=buffer;
        }
    }

    /// <summary>
    /// Versioned, dependency-free scenario interchange. It stores exact inputs,
    /// not a stale result or a serialized Unity object. Only explicit clipboard
    /// actions use it. The bounded grammar avoids permissive deserialization
    /// that could silently default a missing field or accept a different schema.
    /// </summary>
    public static class FlowScenarioCodec
    {
        public const string Header = "HPR_PRODUCTION_FLOW_SCENARIO_V1";
        public const int MaxCharacters = 16384;
        static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);
        const string Hex = "0123456789ABCDEF";
        static string Number(int n) => n.ToString(CultureInfo.InvariantCulture);

        static bool Literal(byte b) => (b>=65&&b<=90)||(b>=97&&b<=122)||
            (b>=48&&b<=57)||b==45||b==46||b==95||b==126;

        static string EncodeName(string name)
        {
            byte[] bytes=StrictUtf8.GetBytes(name);
            var b=new StringBuilder(bytes.Length);
            foreach (byte value in bytes)
                if (Literal(value)) b.Append((char)value);
                else b.Append('%').Append(Hex[value>>4]).Append(Hex[value&15]);
            return b.ToString();
        }

        static string DecodeName(string value)
        {
            // At most 80 UTF-16 code units, at most three UTF-8 bytes per
            // code unit, and at most three characters per encoded byte.
            if (value.Length==0 || value.Length>720)
                throw new FormatException("Invalid encoded station name length.");
            var bytes=new List<byte>(value.Length);
            for (int i=0;i<value.Length;i++)
            {
                char c=value[i];
                if (c<=127&&Literal((byte)c)) bytes.Add((byte)c);
                else if (c=='%'&&i+2<value.Length)
                {
                    int hi=Hex.IndexOf(value[i+1]),lo=Hex.IndexOf(value[i+2]);
                    if(hi<0||lo<0) throw new FormatException("Invalid station name escape.");
                    bytes.Add((byte)((hi<<4)|lo));i+=2;
                }
                else throw new FormatException("Invalid encoded station name.");
            }
            string name=StrictUtf8.GetString(bytes.ToArray());
            if (EncodeName(name)!=value)
                throw new FormatException("Noncanonical station name encoding.");
            return name;
        }

        static int ReadNumber(string value)
        {
            int n;
            if (!int.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out n)||
                Number(n)!=value)
                throw new FormatException("Expected a nonnegative canonical integer.");
            return n;
        }

        static string[] Fields(string row,string tag,int count)
        {
            string[] fields=row.Split('\t');
            if(fields.Length!=count||fields[0]!=tag)
                throw new FormatException("Invalid or missing "+tag+" record.");
            return fields;
        }

        static FlowScenario ValidateAndCopy(LineSpec line,int index,int cycle,int machines,int buffer)
        {
            FlowSimulator.Validate(line);
            if(index<0||index>=line.stations.Length)
                throw new ArgumentOutOfRangeException(nameof(index),"Invalid variant station.");
            LineSpec original=line.Copy();
            LineSpec variant=original.Copy();
            var s=variant.stations[index];
            s.processingTicks=cycle;s.machines=machines;s.waitingSlots=buffer;
            FlowSimulator.Validate(variant);
            foreach(var station in original.stations) EncodeName(station.id);
            return new FlowScenario(original,index,cycle,machines,buffer);
        }

        public static string Encode(LineSpec line,int index,int cycle,int machines,int buffer)
        {
            var scenario=ValidateAndCopy(line,index,cycle,machines,buffer);
            var l=scenario.line;
            var text=new StringBuilder();
            text.Append(Header).Append('\n').Append("line\t")
                .Append(Number(l.horizonTicks)).Append('\t').Append(Number(l.arrivalIntervalTicks))
                .Append('\t').Append(Number(l.arrivalLimit)).Append('\t')
                .Append(Number(l.stations.Length)).Append('\n');
            foreach(var s in l.stations)
                text.Append("station\t").Append(EncodeName(s.id)).Append('\t')
                    .Append(Number(s.processingTicks)).Append('\t').Append(Number(s.machines))
                    .Append('\t').Append(Number(s.waitingSlots)).Append('\n');
            text.Append("variant\t").Append(Number(scenario.stationIndex)).Append('\t')
                .Append(Number(scenario.processingTicks)).Append('\t').Append(Number(scenario.machines))
                .Append('\t').Append(Number(scenario.waitingSlots)).Append('\n');
            if(text.Length>MaxCharacters)throw new FormatException("Scenario text exceeds its size limit.");
            return text.ToString();
        }

        public static FlowScenario Decode(string text)
        {
            if(string.IsNullOrEmpty(text)||text.Length>MaxCharacters)
                throw new FormatException("Clipboard does not contain a bounded HPR scenario.");
            // Preserve all fields exactly. Accept Windows line endings and
            // one optional final newline, but never silently ignore records.
            string normalized=text.Replace("\r\n","\n");
            if(normalized.IndexOf('\r')>=0)throw new FormatException("Invalid scenario line ending.");
            if(normalized.EndsWith("\n",StringComparison.Ordinal))
                normalized=normalized.Substring(0,normalized.Length-1);
            string[] rows=normalized.Split('\n');
            if(rows.Length<4||rows.Length>FlowSimulator.MaxStations+3||rows[0]!=Header)
                throw new FormatException("Unsupported or incomplete HPR scenario format.");
            string[] line=Fields(rows[1],"line",5);
            int count=ReadNumber(line[4]);
            if(count<1||count>FlowSimulator.MaxStations||rows.Length!=count+3)
                throw new FormatException("Station count differs from scenario records.");
            var model=new LineSpec {horizonTicks=ReadNumber(line[1]),arrivalIntervalTicks=ReadNumber(line[2]),
                arrivalLimit=ReadNumber(line[3]),stations=new StationSpec[count]};
            for(int i=0;i<count;i++)
            {
                string[] s=Fields(rows[i+2],"station",5);
                model.stations[i]=new StationSpec {id=DecodeName(s[1]),processingTicks=ReadNumber(s[2]),
                    machines=ReadNumber(s[3]),waitingSlots=ReadNumber(s[4])};
            }
            string[] v=Fields(rows[count+2],"variant",5);
            return ValidateAndCopy(model,ReadNumber(v[1]),ReadNumber(v[2]),ReadNumber(v[3]),ReadNumber(v[4]));
        }
    }

    /// <summary>
    /// Deterministic finite-buffer serial line. All times are integer ticks.
    /// No transforms, physics, randomness, threading, file writes or callbacks.
    /// This is a bounded scenario model, not an industrial control/safety system.
    /// </summary>
    public static class FlowSimulator
    {
        public const int MaxStations = 12, MaxMachines = 8, MaxBuffer = 4096,
            MaxArrivals = 4096, MaxTicks = 1000000;

        sealed class Item
        {
            public readonly int id, arrival;
            public Item(int id, int arrival) { this.id = id; this.arrival = arrival; }
        }

        sealed class Slot
        {
            public Item item;
            public long finish;
            public bool blocked;
        }

        sealed class Station
        {
            public readonly StationSpec spec;
            public readonly StationResult result;
            public readonly Queue<Item> waiting = new Queue<Item>();
            public readonly Slot[] slots;
            public Station(StationSpec spec)
            {
                this.spec = spec;
                result = new StationResult {
                    id = spec.id, machines = spec.machines, waitingSlots = spec.waitingSlots,
                    processingTicks = spec.processingTicks
                };
                slots = new Slot[spec.machines];
                for (int i = 0; i < slots.Length; ++i) slots[i] = new Slot();
            }
            public int IdleIndex()
            {
                for (int i = 0; i < slots.Length; ++i) if (slots[i].item == null) return i;
                return -1;
            }
            public void Start(int index, Item item, long now)
            {
                Slot s = slots[index];
                if (s.item != null) throw new InvalidOperationException("Machine already occupied.");
                s.item = item; s.finish = now + spec.processingTicks; s.blocked = false;
            }
            public void Fill(long now)
            {
                while (waiting.Count > 0)
                {
                    int i = IdleIndex();
                    if (i < 0) break;
                    Start(i, waiting.Dequeue(), now);
                }
            }
            public bool Offer(Item item, long now)
            {
                Fill(now); // older waiting jobs always have priority
                int i = IdleIndex();
                if (i >= 0) Start(i, item, now);
                else if (waiting.Count < spec.waitingSlots)
                {
                    waiting.Enqueue(item);
                    result.peakWaiting = Math.Max(result.peakWaiting, waiting.Count);
                }
                else return false;
                result.admitted++;
                return true;
            }
            public void CompleteDue(long now)
            {
                foreach (Slot s in slots)
                    if (s.item != null && !s.blocked && s.finish == now)
                    {
                        s.blocked = true;
                        result.processed++;
                    }
            }
            // FIFO by processing completion time, then stable source item identity.
            public int NextCompleted()
            {
                int best = -1;
                for (int i = 0; i < slots.Length; ++i)
                {
                    Slot s = slots[i];
                    if (s.item == null || !s.blocked) continue;
                    if (best < 0 || s.finish < slots[best].finish ||
                        (s.finish == slots[best].finish && s.item.id < slots[best].item.id))
                        best = i;
                }
                return best;
            }
            public void Release(int i)
            {
                Slot s = slots[i];
                if (s.item == null || !s.blocked) throw new InvalidOperationException("Invalid release.");
                s.item = null; s.blocked = false; s.finish = 0;
                result.released++;
            }
            public long NextFinish(long current)
            {
                foreach (Slot s in slots)
                    if (s.item != null && !s.blocked && s.finish < current) current = s.finish;
                return current;
            }
            public int Accumulate(long dt, TraceCollector trace, int stationIndex, long start)
            {
                int busy = 0, blocked = 0;
                foreach (Slot s in slots)
                    if (s.item != null) { if (s.blocked) blocked++; else busy++; }
                result.busyMachineTicks += dt * busy;
                result.blockedMachineTicks += dt * blocked;
                result.idleMachineTicks += dt * (slots.Length - busy - blocked);
                result.queueItemTicks += dt * waiting.Count;
                if (trace != null)
                    trace.Occupancy(stationIndex, start, dt, busy, blocked, slots.Length-busy-blocked, waiting.Count);
                return busy + blocked + waiting.Count;
            }
            public int FinalizeCounts()
            {
                result.finalWaiting = waiting.Count;
                result.finalProcessing = 0; result.finalBlocked = 0;
                foreach (Slot s in slots)
                    if (s.item != null)
                    {
                        if (s.blocked) result.finalBlocked++;
                        else result.finalProcessing++;
                    }
                return result.finalWaiting + result.finalProcessing + result.finalBlocked;
            }
        }

        public static void Validate(LineSpec line)
        {
            if (line == null) throw new ArgumentNullException(nameof(line));
            if (line.horizonTicks < 1 || line.horizonTicks > MaxTicks ||
                line.arrivalIntervalTicks < 1 || line.arrivalIntervalTicks > MaxTicks ||
                line.arrivalLimit < 0 || line.arrivalLimit > MaxArrivals)
                throw new ArgumentException("Horizon and interval must be positive bounded ticks; arrival count must be between zero and " + MaxArrivals + ".");
            if (line.stations == null || line.stations.Length == 0 || line.stations.Length > MaxStations)
                throw new ArgumentException("Use one to " + MaxStations + " stations.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (StationSpec s in line.stations)
            {
                if (s == null || string.IsNullOrWhiteSpace(s.id) || s.id.Length > 80 ||
                    !ids.Add(s.id) || s.id != s.id.Trim())
                    throw new ArgumentException("Station identities must be unique, nonempty, trimmed and at most 80 characters.");
                if (s.processingTicks < 1 || s.processingTicks > MaxTicks ||
                    s.machines < 1 || s.machines > MaxMachines ||
                    s.waitingSlots < 0 || s.waitingSlots > MaxBuffer)
                    throw new ArgumentException("Invalid cycle time, parallel machine count or buffer capacity at " + s.id + ".");
            }
        }

        public const int MaxTimelineIntervals = 60;

        // Bounded exact integration over event-state intervals. Each occupancy
        // duration belongs to [start,end); source offers use the same interval.
        // Sink completions belong to (start,end], so the terminal horizon is included.
        sealed class TraceCollector
        {
            readonly int horizon;
            readonly FlowInterval[] intervals;
            public TraceCollector(LineSpec line, int count)
            {
                if(count<1||count>MaxTimelineIntervals)
                    throw new ArgumentOutOfRangeException(nameof(count),"Use 1 to 60 intervals.");
                horizon=line.horizonTicks;
                count=Math.Min(count,horizon);
                intervals=new FlowInterval[count];
                for(int i=0;i<count;i++)
                    intervals[i]=new FlowInterval {
                        startTick=(int)((long)i*horizon/count),
                        endTick=(int)((long)(i+1)*horizon/count),
                        stations=Array.ConvertAll(line.stations,s=>new FlowIntervalStation {
                            id=s.id,machines=s.machines,waitingSlots=s.waitingSlots
                        })
                    };
            }
            int Index(long tick)
            {
                if(tick<0||tick>=horizon)throw new InvalidOperationException("Trace tick outside horizon.");
                return (int)(((tick+1)*intervals.Length-1)/horizon);
            }
            public void Occupancy(int station,long start,long duration,int busy,int blocked,int idle,int waiting)
            {
                long end=start+duration;
                while(start<end)
                {
                    var b=intervals[Index(start)];
                    long dt=Math.Min(end,b.endTick)-start;
                    if(dt<=0)throw new InvalidOperationException("Invalid timeline partition.");
                    var s=b.stations[station];
                    s.busyMachineTicks+=dt*busy;s.blockedMachineTicks+=dt*blocked;
                    s.idleMachineTicks+=dt*idle;s.queueItemTicks+=dt*waiting;
                    b.wipItemTicks+=dt*(busy+blocked+waiting);
                    start+=dt;
                }
            }
            public void Offer(long now,bool accepted)
            {
                var b=intervals[Index(now)];b.offered++;
                if(accepted)b.accepted++;else b.rejected++;
            }
            public void Completion(long now){intervals[Index(now-1)].completed++;}
            public FlowTimeline Finish(FlowReport report)
            {
                long wip=0;int offered=0,accepted=0,rejected=0,completed=0;
                foreach(var b in intervals)
                {
                    long binWip=0,dt=b.endTick-b.startTick;
                    foreach(var s in b.stations)
                    {
                        if(s.busyMachineTicks+s.blockedMachineTicks+s.idleMachineTicks!=dt*s.machines||
                           s.queueItemTicks>dt*s.waitingSlots)
                            throw new InvalidOperationException("Timeline station capacity mismatch.");
                        binWip+=s.busyMachineTicks+s.blockedMachineTicks+s.queueItemTicks;
                    }
                    if(binWip!=b.wipItemTicks||b.offered!=b.accepted+b.rejected)
                        throw new InvalidOperationException("Timeline interval conservation mismatch.");
                    wip+=b.wipItemTicks;offered+=b.offered;accepted+=b.accepted;rejected+=b.rejected;completed+=b.completed;
                }
                if(wip!=report.wipItemTicks||offered!=report.offered||accepted!=report.accepted||
                   rejected!=report.rejected||completed!=report.completed)
                    throw new InvalidOperationException("Timeline and full report disagree.");
                for(int i=0;i<report.stations.Length;i++)
                {
                    long busy=0,blocked=0,idle=0,queue=0;
                    foreach(var b in intervals)
                    {
                        var s=b.stations[i];busy+=s.busyMachineTicks;blocked+=s.blockedMachineTicks;
                        idle+=s.idleMachineTicks;queue+=s.queueItemTicks;
                    }
                    var r=report.stations[i];
                    if(busy!=r.busyMachineTicks||blocked!=r.blockedMachineTicks||
                       idle!=r.idleMachineTicks||queue!=r.queueItemTicks)
                        throw new InvalidOperationException("Timeline station totals disagree.");
                }
                return new FlowTimeline{summary=report,intervals=intervals};
            }
        }

        public static FlowTimeline Trace(LineSpec input,int requestedIntervals=24)
        {
            Validate(input);
            var original=input.Copy();
            var collector=new TraceCollector(original,requestedIntervals);
            return collector.Finish(SimulateInternal(original,collector));
        }

        public static FlowTimelineComparison CompareTimeline(LineSpec input,int stationIndex,
            int processingTicks,int machines,int waitingSlots,int requestedIntervals=24)
        {
            string scenario=FlowScenarioCodec.Encode(input,stationIndex,processingTicks,machines,waitingSlots);
            var original=FlowScenarioCodec.Decode(scenario);
            var changed=original.line.Copy();
            var s=changed.stations[original.stationIndex];s.processingTicks=original.processingTicks;
            s.machines=original.machines;s.waitingSlots=original.waitingSlots;
            return new FlowTimelineComparison{scenario=scenario,changedStationId=s.id,requestedIntervals=requestedIntervals,
                baseline=Trace(original.line,requestedIntervals),variant=Trace(changed,requestedIntervals)};
        }

        public static FlowIntervalSelection SelectInterval(FlowTimelineComparison study,int stationIndex,int intervalIndex)
        {
            if(study==null || study.baseline==null || study.variant==null ||
               study.baseline.summary==null || study.variant.summary==null ||
               study.baseline.intervals==null || study.variant.intervals==null ||
               study.baseline.summary.stations==null ||
               study.baseline.intervals.Length==0 ||
               study.baseline.intervals.Length!=study.variant.intervals.Length ||
               stationIndex<0 || stationIndex>=study.baseline.summary.stations.Length ||
               intervalIndex<0 || intervalIndex>=study.baseline.intervals.Length)
                throw new ArgumentException("Valid paired timeline and selection required.");
            var b=study.baseline.intervals[intervalIndex];
            var v=study.variant.intervals[intervalIndex];
            if(b==null || v==null || b.startTick!=v.startTick || b.endTick!=v.endTick ||
               b.endTick<=b.startTick || study.requestedIntervals<1 ||
               string.IsNullOrEmpty(study.scenario))
                throw new ArgumentException("Paired interval boundaries or scenario are invalid.");
            return new FlowIntervalSelection {
                scenario=study.scenario,changedStationId=study.changedStationId,
                stationId=study.baseline.summary.stations[stationIndex].id,
                requestedIntervals=study.requestedIntervals,intervalIndex=intervalIndex,
                startTick=b.startTick,endTick=b.endTick,baseline=b,variant=v
            };
        }

        public static FlowReport Simulate(LineSpec input)=>SimulateInternal(input,null);

        static FlowReport SimulateInternal(LineSpec input,TraceCollector trace)
        {
            Validate(input);
            LineSpec line = input.Copy();
            var states = Array.ConvertAll(line.stations, s => new Station(s));
            var report = new FlowReport {
                horizonTicks = line.horizonTicks, arrivalIntervalTicks = line.arrivalIntervalTicks,
                arrivalLimit = line.arrivalLimit, stations = Array.ConvertAll(states, s => s.result)
            };
            long now = 0;
            int arrival = 0;
            while (true)
            {
                long next = line.horizonTicks;
                long offeredAt = (long)arrival * line.arrivalIntervalTicks;
                if (arrival < line.arrivalLimit && offeredAt < line.horizonTicks)
                    next = Math.Min(next, offeredAt);
                foreach (Station s in states) next = s.NextFinish(next);
                if (next < now) throw new InvalidOperationException("Non-monotonic event time.");
                long dt = next - now;
                int wip = 0;
                for(int i=0;i<states.Length;i++) wip+=states[i].Accumulate(dt,trace,i,now);
                report.wipItemTicks += dt * wip;
                now = next;
                foreach (Station s in states) s.CompleteDue(now);
                // Downstream frees capacity first; transfers never discard or clone jobs.
                for (int i = states.Length - 1; i >= 0; --i)
                {
                    Station here = states[i];
                    while (true)
                    {
                        int slot = here.NextCompleted();
                        if (slot < 0) break;
                        Item job = here.slots[slot].item;
                        if (i + 1 == states.Length)
                        {
                            report.completed++;
                            report.completedLeadTicks += now - job.arrival;
                            if(trace!=null)trace.Completion(now);
                        }
                        else if (!states[i + 1].Offer(job, now)) break;
                        here.Release(slot);
                    }
                    here.Fill(now);
                }
                // Source offers happen at [0, horizon); completions at horizon count.
                if (arrival < line.arrivalLimit && offeredAt == now && now < line.horizonTicks)
                {
                    report.offered++;
                    bool admitted=states[0].Offer(new Item(arrival, (int)now), now);
                    if(admitted)report.accepted++;else report.rejected++;
                    if(trace!=null)trace.Offer(now,admitted);
                    arrival++;
                }
                wip = 0;
                foreach (Station s in states) wip += s.FinalizeCounts();
                report.peakWip = Math.Max(report.peakWip, wip);
                if (now == line.horizonTicks) { report.remaining = wip; break; }
            }
            if (report.offered != report.accepted + report.rejected ||
                report.accepted != report.completed + report.remaining)
                throw new InvalidOperationException("Flow conservation failed.");
            for (int i = 0; i < states.Length; ++i)
            {
                StationResult s = report.stations[i];
                if (s.admitted != s.released + s.finalWaiting + s.finalProcessing + s.finalBlocked ||
                    s.processed != s.released + s.finalBlocked ||
                    s.busyMachineTicks + s.blockedMachineTicks + s.idleMachineTicks != (long)line.horizonTicks * s.machines ||
                    (i == 0 ? report.accepted : report.stations[i-1].released) != s.admitted ||
                    s.peakWaiting > s.waitingSlots)
                    throw new InvalidOperationException("Station conservation failed: " + s.id);
            }
            if (report.stations[report.stations.Length-1].released != report.completed)
                throw new InvalidOperationException("Sink conservation failed.");
            return report;
        }

        public static FlowComparison Compare(LineSpec input, int stationIndex,
            int processingTicks, int machines, int waitingSlots)
        {
            Validate(input);
            if (stationIndex < 0 || stationIndex >= input.stations.Length)
                throw new ArgumentOutOfRangeException(nameof(stationIndex));
            LineSpec original = input.Copy();
            LineSpec changed = original.Copy();
            StationSpec s = changed.stations[stationIndex];
            s.processingTicks = processingTicks;
            s.machines = machines;
            s.waitingSlots = waitingSlots;
            Validate(changed);
            return new FlowComparison {
                changedStationId = s.id,
                baseline = Simulate(original),
                variant = Simulate(changed)
            };
        }

        // A bounded one-variable sensitivity study, not a financial recommendation.
        // Compare finished output first, fewer rejected offers second, lower
        // time-weighted WIP third, then stable source station order. No claim
        // that any option improves profit, or that a ranked tie is a bottleneck.
        public static UpgradeReport RankSingleMachineUpgrades(LineSpec input)
        {
            Validate(input);
            LineSpec original = input.Copy();
            FlowReport baseline = Simulate(original);
            var variants = new List<MachineUpgrade>();
            var skipped = new List<string>();
            for (int i = 0; i < original.stations.Length; ++i)
            {
                StationSpec s = original.stations[i];
                if (s.machines == MaxMachines)
                {
                    skipped.Add(s.id);
                    continue;
                }
                LineSpec changed = original.Copy();
                changed.stations[i].machines++;
                FlowReport r = Simulate(changed);
                variants.Add(new MachineUpgrade {
                    stationIndex = i, stationId = s.id,
                    originalMachines = s.machines, upgradedMachines = s.machines + 1,
                    completed = r.completed, completedDelta = r.completed - baseline.completed,
                    rejected = r.rejected, rejectedDelta = r.rejected - baseline.rejected,
                    remaining = r.remaining, remainingDelta = r.remaining - baseline.remaining,
                    wipItemTicks = r.wipItemTicks, wipItemTicksDelta = r.wipItemTicks - baseline.wipItemTicks
                });
            }
            variants.Sort((a, b) => {
                int cmp = b.completedDelta.CompareTo(a.completedDelta);
                if (cmp != 0) return cmp;
                cmp = a.rejectedDelta.CompareTo(b.rejectedDelta);
                if (cmp != 0) return cmp;
                cmp = a.wipItemTicksDelta.CompareTo(b.wipItemTicksDelta);
                return cmp != 0 ? cmp : a.stationIndex.CompareTo(b.stationIndex);
            });
            return new UpgradeReport {
                baseline = baseline, upgrades = variants.ToArray(), atMachineLimit = skipped.ToArray()
            };
        }

        public static LineSpec Example()
        {
            return new LineSpec { horizonTicks = 120, arrivalIntervalTicks = 2, arrivalLimit = 60,
                stations = new[] {
                    new StationSpec { id = "Unload", processingTicks = 3, machines = 2, waitingSlots = 3 },
                    new StationSpec { id = "Inspect", processingTicks = 7, machines = 1, waitingSlots = 2 },
                    new StationSpec { id = "Pack", processingTicks = 3, machines = 1, waitingSlots = 2 }
                }
            };
        }
    }
}
