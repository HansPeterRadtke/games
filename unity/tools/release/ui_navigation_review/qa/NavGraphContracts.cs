using System;
using System.Linq;
using System.Collections.Generic;
using HPR.UiNavigationReview;
static class NavGraphContracts
{
    static int checks;
    static void Check(bool v,string m){if(!v)throw new Exception(m);checks++;}
    static NavNode N(string id,int mode=4,bool active=true,bool enabled=true,bool interact=true,bool group=false)
    {
        var n=new NavNode{id=id,label="Repeated label",mode=mode,active=active,enabled=enabled,localInteractable=interact,groupPresent=group};
        if(mode==4)foreach(var dir in NavGraph.Directions)n.links.Add(new NavLink{direction=dir,targetId="",targetLabel="",referenceState="empty"});
        return n;
    }
    static void L(NavNode n,string dir,string to,string state="inside")
    {
        var l=n.links.Single(x=>x.direction==dir);l.targetId=to;l.targetLabel=to;l.referenceState=state;
    }
    static void Main()
    {
        var a=N("a");var b=N("b");var inactive=N("inactive",active:false);var disabled=N("disabled",enabled:false);
        var local=N("local",interact:false);var auto=N("auto",3);var group=N("group",group:true);var none=N("none",0);
        var isolated=N("isolated");var x=N("x");
        L(a,"Up","b");L(a,"Down","a");L(a,"Left","outside","outside");L(a,"Right","missing","unresolved");
        L(b,"Up","a");L(b,"Down","inactive");L(b,"Left","disabled");L(b,"Right","x");
        L(x,"Up","local");L(x,"Down","auto");L(x,"Left","group");L(x,"Right","none");
        var nodes=new[]{a,b,inactive,disabled,local,auto,group,none,isolated,x};
        var r=NavGraph.Review(nodes,"a");
        Check(!r.incomplete&&r.entryValid,"complete");
        Check(r.nodes==10&&r.explicitNodes==8&&r.otherNodes==2&&r.explicitEdges==32,"node/edge count");
        Check(r.emptyEdges==20&&r.eligibleEdges==5,"explicit and empty counts");
        Check(r.selfEdges==1&&r.outsideEdges==1&&r.suspectReferences==1,"reference classifications");
        Check(r.inactiveEdges==1&&r.disabledEdges==1&&r.localNonInteractableEdges==1,"unavailable targets");
        Check(r.uncertainEdges==1&&r.noneTargetEdges==1&&r.hasCanvasGroups,"uncertainty");
        Check(r.reachableNodes==5&&r.withoutExplicitPath==1,"reachable cycle and isolated node");
        Check(r.reachableFrontier&&r.reachableAutomaticFrontiers==1&&r.reachableOutsideFrontiers==1&&r.reachableUncertainFrontiers==2,"three frontier kinds");
        Check(r.reachability.Single(z=>z.id=="isolated").status=="NO_EXPLICIT_PATH_OTHER_ROUTES_UNKNOWN","do not assert unreachable");
        Check(r.reachability.Single(z=>z.id=="none").status=="EXPLICIT_PATH_OBSERVED","none target observed not assumed unavailable");
        Check(r.reachability.Single(z=>z.id=="group").status=="CANVAS_GROUP_CONTEXT_UNKNOWN","group uncertainty");
        Check(r.reachability.Single(z=>z.id=="inactive").status=="LOCALLY_UNAVAILABLE","inactive source");
        Check(r.findings.Single(z=>z.sourceId=="a"&&z.direction=="Up").targetId=="b","identical labels resolved by identity");
        Check(NavGraph.Review(nodes,"inactive").incomplete,"bad entry");
        Check(NavGraph.Review(nodes,"group").incomplete,"uncertain entry");
        Check(NavGraph.Review(nodes,"missing").incomplete,"outside entry");
        var noEntry=NavGraph.Review(nodes,null);
        Check(!noEntry.incomplete&&!noEntry.entryRequested&&noEntry.reachability.Count==0,"optional entry");
        Check(NavGraph.Review(nodes,"a",()=>true).incomplete,"cancel");
        Check(NavGraph.Review(new[]{a,a},"a").incomplete,"duplicate identity");
        Check(NavGraph.Review(new[]{N("bad",5)},"").incomplete,"unsupported mode");
        var wrong=N("wrong");wrong.links.RemoveAt(0);
        Check(NavGraph.Review(new[]{wrong},"").incomplete,"wrong field count");
        wrong=N("wrong");wrong.links[1].direction="Up";
        Check(NavGraph.Review(new[]{wrong},"").incomplete,"duplicate direction");
        wrong=N("wrong");L(wrong,"Up","absent");
        Check(NavGraph.Review(new[]{wrong},"").incomplete,"inside target absent");
        wrong=N("wrong");wrong.links[0].referenceState="mystery";
        Check(NavGraph.Review(new[]{wrong},"").incomplete,"unsupported reference");
        Check(NavGraph.Review(Enumerable.Range(0,2049).Select(i=>N(i.ToString(),0)),"").incomplete,"bound");
        Check(NavGraph.Review(new[]{N(new string('a',1025),0)},"").incomplete,"identity bound");
        Check(NavGraph.Review(new[]{N("a",0),N("b",0)},"a").reachability.Single(z=>z.id=="b").status=="NO_EXPLICIT_PATH","explicit only, no frontier");
        Check(NavGraph.Review(nodes.Reverse(),"a").findings.Select(z=>z.sourceId+z.direction+z.status)
            .SequenceEqual(r.findings.Select(z=>z.sourceId+z.direction+z.status)),"deterministic order");
        Console.WriteLine("UI_NAV_GRAPH_CONTRACTS_PASS "+checks);
    }
}
