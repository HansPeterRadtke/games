using System;
using System.Collections.Generic;
using System.Linq;

namespace HPR.UiNavigationReview
{
    [Serializable] public sealed class NavNode
    {
        public string id, label;
        public int mode;
        public bool active, enabled, localInteractable, groupPresent;
        public List<NavLink> links=new List<NavLink>();
    }
    [Serializable] public sealed class NavLink
    {
        public string direction, targetId, targetLabel, referenceState;
    }
    [Serializable] public sealed class NavFinding
    {
        public string sourceId, sourceLabel, direction, targetId, targetLabel, status;
    }
    [Serializable] public sealed class NavReachability
    {
        public string id,label,status;
    }
    [Serializable] public sealed class NavReport
    {
        public int schemaVersion=1;
        public string unityVersion, rootLabel, rootAsset, entryId, reason;
        public bool incomplete=true, entryRequested, entryValid, reachableFrontier, hasCanvasGroups;
        public int transforms, nodes, explicitNodes, otherNodes, explicitEdges, eligibleEdges,
            emptyEdges, suspectReferences, selfEdges, outsideEdges, inactiveEdges, disabledEdges,
            localNonInteractableEdges, uncertainEdges, noneTargetEdges, reachableNodes, withoutExplicitPath,
            reachableAutomaticFrontiers, reachableOutsideFrontiers, reachableUncertainFrontiers;
        public List<NavFinding> findings=new List<NavFinding>();
        public List<NavReachability> reachability=new List<NavReachability>();
    }

    public static class NavGraph
    {
        public const int MaxNodes=2048, MaxTransforms=4096, MaxComponents=16384, MaxLabel=1024;
        public static readonly string[] Directions={"Up","Down","Left","Right"};
        static bool TextOK(string x)=>x!=null&&x.Length<=MaxLabel&&x.IndexOf('\0')<0;
        static bool LocalAvailable(NavNode n)=>n.active&&n.enabled&&n.localInteractable;
        public static NavReport Review(IEnumerable<NavNode> nodes,string entryId,Func<bool> cancel=null)
        {
            var r=new NavReport{entryId=entryId??"",entryRequested=!string.IsNullOrEmpty(entryId)};
            try
            {
                void Check(){if(cancel!=null&&cancel())throw new OperationCanceledException();}
                var all=new Dictionary<string,NavNode>(StringComparer.Ordinal);
                if(nodes==null)throw new ArgumentException("No hierarchy snapshot.");
                foreach(var n in nodes)
                {
                    Check();
                    if(all.Count>=MaxNodes||n==null||string.IsNullOrEmpty(n.id)||!TextOK(n.id)||!TextOK(n.label)||
                        n.mode<0||n.mode>4||n.links==null||all.ContainsKey(n.id))
                        throw new InvalidOperationException("Unsupported, duplicate or oversized node snapshot.");
                    if(n.mode==4)
                    {
                        if(n.links.Count!=4||n.links.Any(x=>x==null||!Directions.Contains(x.direction)||
                          !TextOK(x.targetId)||!TextOK(x.targetLabel)||!new[]{"empty","unresolved","outside","inside"}.Contains(x.referenceState))||
                          n.links.Select(x=>x.direction).Distinct().Count()!=4)
                            throw new InvalidOperationException("Unknown explicit directional layout.");
                    }
                    else if(n.links.Count!=0)throw new InvalidOperationException("Non-explicit links are not traversed.");
                    all.Add(n.id,n);
                }
                r.nodes=all.Count;r.explicitNodes=all.Values.Count(n=>n.mode==4);
                r.otherNodes=r.nodes-r.explicitNodes;r.hasCanvasGroups=all.Values.Any(n=>n.groupPresent);
                var next=new Dictionary<string,List<string>>(StringComparer.Ordinal);
                var external=new HashSet<string>(StringComparer.Ordinal);
                var uncertain=new HashSet<string>(StringComparer.Ordinal);
                foreach(var n in all.Values.OrderBy(x=>x.id,StringComparer.Ordinal))
                {
                    Check();next[n.id]=new List<string>();
                    if(n.mode!=4)continue;
                    foreach(var l in n.links.OrderBy(x=>Array.IndexOf(Directions,x.direction)))
                    {
                        Check();r.explicitEdges++;string status;
                        if(l.referenceState=="empty")
                        {status="UNASSIGNED";r.emptyEdges++;}
                        else if(l.referenceState=="unresolved")
                        {status="UNRESOLVED_REFERENCE";r.suspectReferences++;uncertain.Add(n.id);}
                        else if(l.referenceState=="outside")
                        {status="OUTSIDE_SELECTED_ROOT";r.outsideEdges++;external.Add(n.id);}
                        else
                        {
                            if(!all.TryGetValue(l.targetId,out var t))throw new InvalidOperationException("Inside link has no snapshot target.");
                            if(n.id==t.id){status="SELF_LINK";r.selfEdges++;}
                            else if(!t.active){status="INACTIVE_TARGET";r.inactiveEdges++;}
                            else if(!t.enabled){status="DISABLED_TARGET";r.disabledEdges++;}
                            else if(!t.localInteractable){status="LOCAL_NON_INTERACTABLE_TARGET";r.localNonInteractableEdges++;}
                            else if(!LocalAvailable(n))
                            {status="SOURCE_LOCALLY_UNAVAILABLE";r.uncertainEdges++;}
                            else if(n.groupPresent||t.groupPresent)
                            {status="CANVAS_GROUP_CONTEXT_UNKNOWN";r.uncertainEdges++;uncertain.Add(n.id);}
                            else
                            {
                                next[n.id].Add(t.id);r.eligibleEdges++;
                                if(t.mode==0){status="TARGET_MODE_NONE";r.noneTargetEdges++;}
                                else status="EXPLICIT_LINK";
                            }
                        }
                        r.findings.Add(new NavFinding{sourceId=n.id,sourceLabel=n.label,direction=l.direction,
                          targetId=l.targetId,targetLabel=l.targetLabel,status=status});
                    }
                }
                if(r.entryRequested)
                {
                    if(!all.TryGetValue(entryId,out var entry)||!LocalAvailable(entry)||entry.groupPresent)
                        throw new InvalidOperationException("Choose a locally available entry without unresolved CanvasGroup context.");
                    r.entryValid=true;
                    var reached=new HashSet<string>(StringComparer.Ordinal){entry.id};var q=new Queue<string>();q.Enqueue(entry.id);
                    while(q.Count>0)
                    {
                        Check();string id=q.Dequeue();var n=all[id];
                        if(n.mode>=1&&n.mode<=3)r.reachableAutomaticFrontiers++;
                        if(external.Contains(id))r.reachableOutsideFrontiers++;
                        if(uncertain.Contains(id))r.reachableUncertainFrontiers++;
                        foreach(string to in next[id])if(reached.Add(to))q.Enqueue(to);
                    }
                    r.reachableNodes=reached.Count;
                    r.reachableFrontier=r.reachableAutomaticFrontiers+r.reachableOutsideFrontiers+r.reachableUncertainFrontiers>0;
                    foreach(var n in all.Values.OrderBy(x=>x.id,StringComparer.Ordinal))
                    {
                        Check();string status;
                        if(reached.Contains(n.id))status="EXPLICIT_PATH_OBSERVED";
                        else if(!LocalAvailable(n))status="LOCALLY_UNAVAILABLE";
                        else if(n.groupPresent)status="CANVAS_GROUP_CONTEXT_UNKNOWN";
                        else{status=r.reachableFrontier?"NO_EXPLICIT_PATH_OTHER_ROUTES_UNKNOWN":"NO_EXPLICIT_PATH";r.withoutExplicitPath++;}
                        r.reachability.Add(new NavReachability{id=n.id,label=n.label,status=status});
                    }
                }
                r.incomplete=false;r.reason="Saved/current explicit structural links only. Unassigned and self links may be intentional; no runtime reachability verdict.";
            }
            catch(OperationCanceledException){r.reason="Canceled; partial evidence is incomplete.";}
            catch(Exception e){r.reason=e.Message;}
            return r;
        }
    }
}
