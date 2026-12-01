// Copyright (c) Multiverse. Original private evaluation source.
using System;
using System.Collections.Generic;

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
            public int Accumulate(long dt)
            {
                int busy = 0, blocked = 0;
                foreach (Slot s in slots)
                    if (s.item != null) { if (s.blocked) blocked++; else busy++; }
                result.busyMachineTicks += dt * busy;
                result.blockedMachineTicks += dt * blocked;
                result.idleMachineTicks += dt * (slots.Length - busy - blocked);
                result.queueItemTicks += dt * waiting.Count;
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

        public static FlowReport Simulate(LineSpec input)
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
                foreach (Station s in states) wip += s.Accumulate(dt);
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
                    if (states[0].Offer(new Item(arrival, (int)now), now)) report.accepted++;
                    else report.rejected++;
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
