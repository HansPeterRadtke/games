// Original private first-party Unity-compatible warehouse junction reservation core.
// Copyright (c) Multiverse. Private evaluation, not released for commercial use.
// This is discrete time-slot source planning, NOT a vehicle physics safety system.
using System;
using System.Collections.Generic;
using System.Linq;

namespace HPR.WarehouseJunction
{
    [Serializable]
    public sealed class HprJunctionNode
    {
        public string id;
        public bool allowWait = true;
    }
    [Serializable]
    public sealed class HprJunctionLane
    {
        public string from;
        public string to;
        // Positive discrete time slots for a directed traversal.
        public int durationTicks = 1;
        // Optional SHARED explicit conflict area, e.g. an aisle junction.
        // Every geometrically crossing lane must share the same non-empty zone ID.
        public string conflictZone;
    }
    [Serializable]
    public sealed class HprVehicleRoute
    {
        public string vehicle;
        public int requestedStartTick;
        public int priority;
        // One node reserves a stationary vehicle until horizon inclusive.
        public List<string> nodes = new List<string>();
    }
    [Serializable]
    public sealed class HprBookedStep
    {
        public string from;
        public string to;
        public string conflictZone;
        public int departTick;
        public int arriveTick;
    }
    [Serializable]
    public sealed class HprVehicleBooking
    {
        public string vehicle;
        public int requestedStartTick;
        public int completionTick;
        public List<HprBookedStep> steps = new List<HprBookedStep>();
        public List<string> nodePath = new List<string>();
    }
    [Serializable]
    public sealed class HprJunctionReport
    {
        public string schema = "hpr-warehouse-junction-time-slots-v1";
        public string status = "INCOMPLETE";
        public string reason = "Not scheduled.";
        public string blockedVehicle;
        public int horizonTicks;
        public int requestsInspected;
        public int searchBranches;
        public List<HprVehicleBooking> bookings = new List<HprVehicleBooking>();
        public string limitations = "Logical, bounded, discrete time-slot reservations for explicit routes, not pathfinding, optimal fleet dispatch, continuous-space collision avoidance, emergency braking, physical vehicle footprint, robot safety certification, runtime scene/play mode or autonomous mobile robot control. Every pair of physically crossing lanes MUST be assigned the same conflict zone manually. Unregistered vehicles and dynamically spawned obstacles are not modeled.";
    }

    public static class HprWarehouseJunctionScheduler
    {
        public const int MaxNodes = 500;
        public const int MaxLanes = 1600;
        public const int MaxRequests = 24;
        public const int MaxRouteNodes = 32;
        public const int MaxHorizonTicks = 128;
        public const int MaxDurationTicks = 12;
        public const int MaxSearchBranches = 25000;

        private static bool IdOkay(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || id.Length > 72) return false;
            for (int i=0;i<id.Length;i++)
            {
                char c=id[i];
                if (!((c>='a'&&c<='z') || (c>='A'&&c<='Z') ||
                      (c>='0'&&c<='9') || c=='_' || c=='-' || c=='.'))
                    return false;
            }
            return true;
        }
        private static string Pair(string from,string to) =>
            from.Length+":"+from+to.Length+":"+to;

        private static string UndirectedLane(string from,string to) =>
            string.CompareOrdinal(from,to)<0 ? Pair(from,to) : Pair(to,from);

        private static string NodeSlot(string id,int tick) =>
            "N:"+id.Length+":"+id+":"+tick;
        private static string LaneSlot(string from,string to,int tick) =>
            "L:"+UndirectedLane(from,to)+":"+tick;
        private static string ZoneSlot(string zone,int tick) =>
            "Z:"+zone.Length+":"+zone+":"+tick;

        private sealed class Validation
        {
            public Dictionary<string,HprJunctionNode> nodes;
            public Dictionary<string,HprJunctionLane> lanes;
            public List<HprVehicleRoute> routes;
            public int horizon;
        }

        private static Validation Validate(
            IList<HprJunctionNode> nodes, IList<HprJunctionLane> lanes,
            IList<HprVehicleRoute> routes,int horizon)
        {
            if (horizon < 1 || horizon > MaxHorizonTicks ||
                nodes == null || nodes.Count < 1 || nodes.Count > MaxNodes ||
                lanes == null || lanes.Count > MaxLanes ||
                routes == null || routes.Count < 1 || routes.Count > MaxRequests)
                return null;
            var graph=new Validation {
                nodes=new Dictionary<string,HprJunctionNode>(StringComparer.Ordinal),
                lanes=new Dictionary<string,HprJunctionLane>(StringComparer.Ordinal),
                routes=new List<HprVehicleRoute>(routes),horizon=horizon
            };
            foreach (var node in nodes)
            {
                if (node==null || !IdOkay(node.id) || graph.nodes.ContainsKey(node.id))
                    return null;
                graph.nodes.Add(node.id,node);
            }
            foreach(var lane in lanes)
            {
                if(lane==null || !IdOkay(lane.from) || !IdOkay(lane.to) ||
                    lane.from==lane.to || !graph.nodes.ContainsKey(lane.from) ||
                    !graph.nodes.ContainsKey(lane.to) || lane.durationTicks<1 ||
                    lane.durationTicks>MaxDurationTicks ||
                    (!string.IsNullOrEmpty(lane.conflictZone) &&
                     !IdOkay(lane.conflictZone)))
                    return null;
                string key=Pair(lane.from,lane.to);
                if(graph.lanes.ContainsKey(key))return null;
                graph.lanes.Add(key,lane);
            }
            var vehicles=new HashSet<string>(StringComparer.Ordinal);
            foreach(var request in routes)
            {
                if(request==null || !IdOkay(request.vehicle) ||
                    !vehicles.Add(request.vehicle) || request.priority<0 ||
                    request.priority>9 || request.requestedStartTick<0 ||
                    request.requestedStartTick>horizon ||
                    request.nodes==null || request.nodes.Count<1 ||
                    request.nodes.Count>MaxRouteNodes)
                    return null;
                for(int i=0;i<request.nodes.Count;i++)
                {
                    if(!IdOkay(request.nodes[i]) ||
                       !graph.nodes.ContainsKey(request.nodes[i]))
                        return null;
                    if(i>0 && !graph.lanes.ContainsKey(
                        Pair(request.nodes[i-1],request.nodes[i])))
                        return null;
                }
            }
            graph.routes.Sort((a,b)=>
            {
                int rank=b.priority.CompareTo(a.priority);
                return rank!=0 ? rank : string.CompareOrdinal(a.vehicle,b.vehicle);
            });
            return graph;
        }

        private static IEnumerable<string> WaitSlots(string node,int from,int through)
        {
            for(int t=from;t<=through;t++)yield return NodeSlot(node,t);
        }
        private static IEnumerable<string> MoveSlots(HprJunctionLane lane,int depart)
        {
            for(int t=depart;t<depart+lane.durationTicks;t++)
            {
                yield return LaneSlot(lane.from,lane.to,t);
                if(!string.IsNullOrEmpty(lane.conflictZone))
                    yield return ZoneSlot(lane.conflictZone,t);
            }
        }
        private static bool AddIfAvailable(
            IEnumerable<string> slots,
            Dictionary<string,string> committed,HashSet<string> provisional,
            List<string> additions)
        {
            foreach(string key in slots)
            {
                if(committed.ContainsKey(key) || provisional.Contains(key))
                {
                    for(int i=0;i<additions.Count;i++)provisional.Remove(additions[i]);
                    additions.Clear();
                    return false;
                }
                provisional.Add(key);
                additions.Add(key);
            }
            return true;
        }
        private static void Undo(HashSet<string> provisional,List<string> additions)
        {
            foreach(string key in additions)provisional.Remove(key);
        }

        private sealed class Attempt
        {
            public Validation graph;
            public HprVehicleRoute route;
            public Dictionary<string,string> committed;
            public HashSet<string> provisional = new HashSet<string>(StringComparer.Ordinal);
            public List<HprBookedStep> steps = new List<HprBookedStep>();
            public int completionTick;
            public int branches;
            public bool boundHit;

            public bool Search(int index,int arrivalTick)
            {
                string current=route.nodes[index];
                if(index==route.nodes.Count-1)
                {
                    var terminal=new List<string>();
                    if(!AddIfAvailable(WaitSlots(current,arrivalTick,graph.horizon),
                                       committed,provisional,terminal))return false;
                    completionTick=arrivalTick;
                    return true;
                }
                string next=route.nodes[index+1];
                var lane=graph.lanes[Pair(current,next)];
                var node=graph.nodes[current];
                int latest=node.allowWait ? graph.horizon-lane.durationTicks : arrivalTick;
                for(int depart=arrivalTick;depart<=latest;depart++)
                {
                    if (++branches>MaxSearchBranches)
                    {
                        boundHit=true;
                        return false;
                    }
                    int arrive=depart+lane.durationTicks;
                    if(arrive>graph.horizon)continue;
                    var own=new List<string>();
                    if(!AddIfAvailable(WaitSlots(current,arrivalTick,depart),
                                       committed,provisional,own))continue;
                    var edge=new List<string>();
                    if(!AddIfAvailable(MoveSlots(lane,depart),
                                       committed,provisional,edge))
                    {
                        Undo(provisional,own);
                        continue;
                    }
                    // Fail early on a known destination occupancy.
                    if(committed.ContainsKey(NodeSlot(next,arrive)) ||
                       provisional.Contains(NodeSlot(next,arrive)))
                    {
                        Undo(provisional,edge);
                        Undo(provisional,own);
                        continue;
                    }
                    steps.Add(new HprBookedStep {
                        from=current,to=next,conflictZone=lane.conflictZone,
                        departTick=depart,arriveTick=arrive
                    });
                    if(Search(index+1,arrive))return true;
                    steps.RemoveAt(steps.Count-1);
                    Undo(provisional,edge);
                    Undo(provisional,own);
                    if(boundHit)return false;
                }
                return false;
            }
        }

        // Multi-request admission is atomic: any failed/uncertain request
        // returns ZERO committed schedules. A caller owns the returned data;
        // this static planner has no Unity scene, disk, or global state.
        public static HprJunctionReport Schedule(
            IList<HprJunctionNode> nodes,IList<HprJunctionLane> lanes,
            IList<HprVehicleRoute> vehicles,int horizonTicks)
        {
            var result=new HprJunctionReport{horizonTicks=horizonTicks};
            var graph=Validate(nodes,lanes,vehicles,horizonTicks);
            if(graph==null)
            {
                result.reason="Malformed, duplicate, missing or out-of-range graph or vehicle route.";
                return result;
            }
            var committed=new Dictionary<string,string>(StringComparer.Ordinal);
            var planned=new List<HprVehicleBooking>();
            result.requestsInspected=graph.routes.Count;
            foreach(var route in graph.routes)
            {
                var state=new Attempt {
                    graph=graph,route=route,committed=committed
                };
                if(!state.Search(0,route.requestedStartTick))
                {
                    result.searchBranches+=state.branches;
                    result.blockedVehicle=route.vehicle;
                    result.status=state.boundHit?"INCOMPLETE":"REVIEW_REQUIRED";
                    result.reason=state.boundHit?
                        "Bounded search budget exceeded; no safety result established.":
                        "Route is not admitted in this fixed-order bounded schedule. Try more time, waiting bays or a different order; this is NOT a proof no possible solution exists.";
                    return result;
                }
                result.searchBranches+=state.branches;
                foreach(var key in state.provisional)
                    committed.Add(key,route.vehicle);
                planned.Add(new HprVehicleBooking {
                    vehicle=route.vehicle,
                    requestedStartTick=route.requestedStartTick,
                    completionTick=state.completionTick,
                    steps=new List<HprBookedStep>(state.steps),
                    nodePath=new List<string>(route.nodes)
                });
            }
            // Independently reconstructing all reservations from returned steps
            // helps detect accidental programming errors and source edits.
            if(!CheckSchedule(graph,planned))
            {
                result.status="INCOMPLETE";
                result.reason="Independent source reservation reconstruction failed.";
                return result;
            }
            result.bookings=planned;
            result.status="SCHEDULED_WITH_LIMITS";
            result.reason="All explicit routes reserved for a finite discrete horizon. This is not a physical collision or runtime safety certificate.";
            return result;
        }

        private static bool BookSlots(HashSet<string> occupied,
                                      IEnumerable<string> slots)
        {
            foreach(string key in slots)
                if(!occupied.Add(key))return false;
            return true;
        }
        private static bool CheckSchedule(Validation graph,List<HprVehicleBooking> plans)
        {
            if(plans.Count!=graph.routes.Count)return false;
            var occupied=new HashSet<string>(StringComparer.Ordinal);
            foreach(var plan in plans)
            {
                var request=graph.routes.FirstOrDefault(x=>x.vehicle==plan.vehicle);
                if(request==null || plan.steps.Count!=request.nodes.Count-1 ||
                    plan.nodePath.Count!=request.nodes.Count ||
                    !plan.nodePath.SequenceEqual(request.nodes))
                    return false;
                int arrive=request.requestedStartTick;
                for(int i=0;i<plan.steps.Count;i++)
                {
                    var step=plan.steps[i];
                    var lane=graph.lanes[Pair(request.nodes[i],request.nodes[i+1])];
                    if(step.from!=lane.from || step.to!=lane.to ||
                       step.arriveTick-step.departTick!=lane.durationTicks ||
                       step.departTick<arrive ||
                       step.arriveTick>graph.horizon ||
                       (!graph.nodes[step.from].allowWait && step.departTick!=arrive) ||
                       step.conflictZone!=lane.conflictZone)
                        return false;
                    if(!BookSlots(occupied,WaitSlots(step.from,arrive,step.departTick)) ||
                       !BookSlots(occupied,MoveSlots(lane,step.departTick)))
                        return false;
                    arrive=step.arriveTick;
                }
                if(plan.completionTick!=arrive ||
                   !BookSlots(occupied,WaitSlots(request.nodes.Last(),arrive,graph.horizon)))
                    return false;
            }
            return true;
        }
    }
}
