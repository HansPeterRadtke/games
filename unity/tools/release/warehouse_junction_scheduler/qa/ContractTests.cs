using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using HPR.WarehouseJunction;
public static class ContractTests
{
  static int n;
  static void Check(bool b,string why){if(!b)throw new Exception("JUNCTION_QA_FAIL "+why);n++;}
  static List<HprJunctionNode> Nodes(params string[] s)=>s.Select(x=>new HprJunctionNode{id=x}).ToList();
  static HprJunctionLane E(string a,string b,int t=1,string z=null)=>new HprJunctionLane{from=a,to=b,durationTicks=t,conflictZone=z};
  static HprVehicleRoute R(string id,int start,int priority,params string[] path)=>new HprVehicleRoute{vehicle=id,requestedStartTick=start,priority=priority,nodes=path.ToList()};
  static HprJunctionReport Run(List<HprJunctionNode> nodes,List<HprJunctionLane> edges,int h,params HprVehicleRoute[] vehicles)=>HprWarehouseJunctionScheduler.Schedule(nodes,edges,vehicles,h);
  static HprVehicleBooking V(HprJunctionReport report,string id)=>report.bookings.Single(x=>x.vehicle==id);
  static void Good(HprJunctionReport r,int c,string why)=>Check(r.status=="SCHEDULED_WITH_LIMITS"&&r.bookings.Count==c,why);
  static void Block(HprJunctionReport r,string id,string why)=>Check(r.status=="REVIEW_REQUIRED"&&r.blockedVehicle==id&&r.bookings.Count==0,why);
  static string Json(object o)=>JsonSerializer.Serialize(o,new JsonSerializerOptions{IncludeFields=true});
  static void MainScenarios()
  {
    var pair=Nodes("A","B");var ab=new List<HprJunctionLane>{E("A","B")};
    var one=Run(pair,ab,8,R("AMR",0,9,"A","B"));
    Good(one,1,"single route");
    Check(V(one,"AMR").steps.Single().departTick==0&&V(one,"AMR").completionTick==1,"single travel tick");
    Check(V(one,"AMR").nodePath.SequenceEqual(new[]{"A","B"}),"source route identity");
    var idle=Run(Nodes("Park"),new List<HprJunctionLane>(),8,R("PARKED",0,1,"Park"));
    Good(idle,1,"stationary robot occupies terminal node");
    Check(V(idle,"PARKED").steps.Count==0,"no phantom motion");
    Block(Run(Nodes("X","Park"),new List<HprJunctionLane>{E("X","Park")},8,R("PARKED",0,9,"Park"),R("MOVE",0,1,"X","Park")),"MOVE","reserved parked endpoint");
    var crossing=Run(Nodes("A","B","C","D"),new List<HprJunctionLane>{E("A","B",2,"X"),E("C","D",1,"X")},8,R("HIGH",0,9,"A","B"),R("LOW",0,1,"C","D"));
    Good(crossing,2,"shared crossing zone");
    Check(V(crossing,"HIGH").completionTick==2&&V(crossing,"LOW").steps.Single().departTick==2,"crossing lane must wait two slots");
    Check(crossing.bookings[0].vehicle=="HIGH","priority sort");
    var unmarked=Run(Nodes("A","B","C","D"),new List<HprJunctionLane>{E("A","B",2),E("C","D")},8,R("HIGH",0,9,"A","B"),R("LOW",0,1,"C","D"));
    Good(unmarked,2,"independent unmarked lanes");
    Check(V(unmarked,"LOW").steps.Single().departTick==0&&unmarked.limitations.Contains("MUST"),"unmarked physical crossing not guaranteed");
    Block(Run(pair,new List<HprJunctionLane>{E("A","B"),E("B","A")},8,R("HIGH",0,9,"A","B"),R("LOW",0,1,"B","A")),"LOW","opposing lane swap blocked");
    Block(Run(pair,ab,8,R("HIGH",0,9,"A","B"),R("LOW",0,1,"A","B")),"LOW","same node cannot be double occupied");
    Block(Run(Nodes("A","B","C"),new List<HprJunctionLane>{E("A","B"),E("C","B")},8,R("HIGH",0,9,"A","B"),R("LOW",0,1,"C","B")),"LOW","shared end parking conflict");
    Check(crossing.reason.Contains("not a physical"),"no safety claims");
    var late=Run(pair,ab,8,R("LATE",4,1,"A","B"));
    Good(late,1,"later arriving request");
    Check(V(late,"LATE").steps.Single().departTick==4,"not reserved before start");
    var noWait=Nodes("A","B","C","D");noWait.Single(x=>x.id=="C").allowWait=false;
    var zone=new List<HprJunctionLane>{E("A","B",2,"Z"),E("C","D",1,"Z")};
    Block(Run(noWait,zone,8,R("HIGH",0,9,"A","B"),R("LOW",0,1,"C","D")),"LOW","no-wait waypoint");
    noWait.Single(x=>x.id=="C").allowWait=true;
    Good(Run(noWait,zone,8,R("HIGH",0,9,"A","B"),R("LOW",0,1,"C","D")),2,"waiting bay permits queue");
    Block(Run(noWait,zone,1,R("HIGH",0,9,"A","B")),"HIGH","horizon insufficient");
    var back=Run(Nodes("X","A","B","C","Y"),new List<HprJunctionLane>{
      E("X","B",2,"ZONE"),E("B","Y"),E("A","B"),E("B","C",1,"ZONE")},
      9,R("HIGH",0,9,"X","B","Y"),R("LOW",0,0,"A","B","C"));
    Good(back,2,"bounded recursive search");
    Check(V(back,"LOW").steps.Count==2&&V(back,"LOW").steps[0].departTick==2&&V(back,"LOW").steps[1].departTick==3,"backtracks failed early bottleneck");
    var ambiguous=Run(Nodes("A","BC","AB","C"),new List<HprJunctionLane>{E("A","BC"),E("AB","C")},7,R("Z",0,1,"A","BC"),R("A",0,1,"AB","C"));
    Good(ambiguous,2,"length-prefix slot keys");
    Check(ambiguous.bookings[0].vehicle=="A"&&V(ambiguous,"Z").steps.Single().departTick==0,"ordinal sorting stable");
    Check(Json(ambiguous)==Json(Run(Nodes("A","BC","AB","C"),new List<HprJunctionLane>{E("A","BC"),E("AB","C")},7,R("Z",0,1,"A","BC"),R("A",0,1,"AB","C"))),"repeatable JSON");
  }
  static void BadCases()
  {
    var nodes=Nodes("A","B");var edges=new List<HprJunctionLane>{E("A","B")};var req=R("AMR",0,1,"A","B");
    void Bad(List<HprJunctionNode> a,List<HprJunctionLane> b,int h,params HprVehicleRoute[] requests)
    {var p=Run(a,b,h,requests);Check(p.status=="INCOMPLETE"&&p.bookings.Count==0&&p.reason.StartsWith("Malformed"),"invalid input fails closed");}
    Bad(nodes,edges,0,req);Bad(nodes,edges,129,req);Bad(Nodes("A","A","B"),edges,8,req);Bad(Nodes("A","B","bad name"),edges,8,req);
    Bad(nodes,new List<HprJunctionLane>{E("A","A")},8,req);Bad(nodes,new List<HprJunctionLane>{E("A","B"),E("A","B")},8,req);
    Bad(nodes,new List<HprJunctionLane>{E("A","Missing")},8,req);Bad(nodes,new List<HprJunctionLane>{E("A","B",0)},8,req);
    Bad(nodes,new List<HprJunctionLane>{E("A","B",13)},20,req);Bad(nodes,new List<HprJunctionLane>{E("A","B",1,"bad zone")},8,req);
    Bad(nodes,edges,8,R("AMR",0,1,"A","Unknown"));Bad(nodes,edges,8,R("AMR",-1,1,"A","B"));
    Bad(nodes,edges,8,R("AMR",9,1,"A","B"));Bad(nodes,edges,8,R("AMR",0,-1,"A","B"));
    Bad(nodes,edges,8,R("AMR",0,10,"A","B"));Bad(nodes,edges,8,R("AMR",0,1));
    Bad(nodes,edges,8,R("AMR",0,1,"B","A"));Bad(nodes,edges,8,R("AMR",0,1,"A","B"),R("AMR",0,1,"A","B"));
    Bad(nodes,edges,8,R("bad/name",0,1,"A","B"));Bad(nodes,edges,8,new HprVehicleRoute{vehicle="AMR",nodes=null});
    Bad(null,edges,8,req);Bad(nodes,null,8,req);Bad(nodes,edges,8);
    Bad(nodes,edges,8,Enumerable.Range(0,25).Select(i=>R("R"+i,0,0,"A","B")).ToArray());
    Bad(Enumerable.Range(0,501).Select(i=>new HprJunctionNode{id="N"+i}).ToList(),edges,8,req);
    var longPath=new List<string>{"A"};for(int i=0;i<32;i++)longPath.Add(i%2==0?"B":"A");
    Bad(nodes,new List<HprJunctionLane>{E("A","B"),E("B","A")},120,new HprVehicleRoute{vehicle="TOOLONG",nodes=longPath});
  }
  static void Immutable()
  {
    var nodes=Nodes("A","B","C");var edges=new List<HprJunctionLane>{E("A","B"),E("C","B")};
    var routes=new List<HprVehicleRoute>{R("HIGH",0,9,"A","B"),R("LOW",0,0,"C","B")};
    string before=Json(new {nodes,edges,routes});
    Block(HprWarehouseJunctionScheduler.Schedule(nodes,edges,routes,8),"LOW","all-or-nothing route batch");
    Check(before==Json(new {nodes,edges,routes}),"failure never changes original graph");
    Good(HprWarehouseJunctionScheduler.Schedule(nodes,edges,new[]{routes[0]},8),1,"success after rejected batch");
    Check(before==Json(new {nodes,edges,routes}),"success never changes original graph");
  }
  static void IndependentlyInspect(HprJunctionReport report)
  {
    if(report.status!="SCHEDULED_WITH_LIMITS")return;
    var occupied=new HashSet<string>(StringComparer.Ordinal);
    void Slot(string key)
    {Check(occupied.Add(key),"independent source verifier found duplicate junction resource occupancy");}
    foreach(var route in report.bookings)
    {
      int arrival=route.requestedStartTick;
      for(int i=0;i<route.steps.Count;i++)
      {
        var leg=route.steps[i];
        Check(leg.from==route.nodePath[i]&&leg.to==route.nodePath[i+1],
            "source verifier ensures each scheduled lane matches supplied explicit waypoint list");
        Check(leg.departTick>=arrival&&leg.arriveTick>leg.departTick &&
              leg.arriveTick<=report.horizonTicks,"source verifier checks finite time windows");
        for(int t=arrival;t<=leg.departTick;t++)Slot("NODE|"+leg.from+"|"+t);
        var lane=string.CompareOrdinal(leg.from,leg.to)<0?
              leg.from+"|"+leg.to:leg.to+"|"+leg.from;
        for(int t=leg.departTick;t<leg.arriveTick;t++)
        {
          Slot("LANE|"+lane+"|"+t);
          if(!string.IsNullOrEmpty(leg.conflictZone))
            Slot("ZONE|"+leg.conflictZone+"|"+t);
        }
        arrival=leg.arriveTick;
      }
      Check(route.completionTick==arrival,
          "source verifier checks report final time equals last real arrival");
      for(int t=arrival;t<=report.horizonTicks;t++)
        Slot("NODE|"+route.nodePath.Last()+"|"+t);
    }
  }
  static void RandomizedSourceStress()
  {
    var rand=new Random(145739);
    int scheduled=0,review=0;
    for(int trial=0;trial<150;trial++)
    {
      var nodes=Nodes("A","B","C","D","E");
      var lanes=new List<HprJunctionLane>();
      foreach(var from in nodes)
        foreach(var to in nodes)
          if(from.id!=to.id)
            lanes.Add(E(from.id,to.id,rand.Next(1,4),
              rand.Next(3)==0?"SHARED_ZONE":null));
      var routes=new List<HprVehicleRoute>();
      int count=rand.Next(1,5);
      for(int v=0;v<count;v++)
      {
        var path=new List<string>();
        path.Add(nodes[rand.Next(nodes.Count)].id);
        int legs=rand.Next(0,4);
        for(int step=0;step<legs;step++)
        {
          string next;
          do {next=nodes[rand.Next(nodes.Count)].id;}
          while(next==path.Last());
          path.Add(next);
        }
        routes.Add(new HprVehicleRoute {
          vehicle="AMR_"+v,priority=rand.Next(0,10),
          requestedStartTick=rand.Next(0,4),nodes=path
        });
      }
      var saved=Json(new {nodes,lanes,routes});
      var answer=HprWarehouseJunctionScheduler.Schedule(nodes,lanes,routes,25);
      if(answer.status=="SCHEDULED_WITH_LIMITS")
      {
        IndependentlyInspect(answer);
        scheduled++;
        Check(answer.bookings.Count==routes.Count,
            "source stress case does not silently exclude any vehicle");
      }
      else
      {
        Check(answer.bookings.Count==0 &&
             (answer.status=="REVIEW_REQUIRED"||answer.status=="INCOMPLETE"),
             "source stress rejection has no leaked partially admitted bookings");
        review++;
      }
      Check(saved==Json(new {nodes,lanes,routes}),
            "source stress scheduling never modifies serialized vehicle definitions");
      var replay=HprWarehouseJunctionScheduler.Schedule(nodes,lanes,routes,25);
      Check(Json(answer)==Json(replay),"150 bounded source trials produce deterministic reports");
    }
    Check(scheduled>20&&review>5,
       "random source stress exercised both successful and rejected original schedules");
    Console.WriteLine("FIRSTPARTY_JUNCTION_RANDOM_SCENARIOS=150 admitted="+scheduled+" review="+review);
  }
  static void FirstPartyExample()
  {
    var result=HprWarehouseJunctionExamples.EvaluateCrossingExample();
    Good(result,2,"original built-in in-memory sample is complete");
    Check(V(result,"AMR_EAST").completionTick==2 &&
          V(result,"AMR_SOUTH").completionTick==3 &&
          V(result,"AMR_SOUTH").steps.Single().departTick==2,
          "documented public first-party sample has exact expected crossing slots");
    IndependentlyInspect(result);
    Check(Json(result)==Json(HprWarehouseJunctionExamples.EvaluateCrossingExample()),
          "first-party sample output is deterministic and has no Unity/file side effects");
  }
  public static void Main()
  {
    MainScenarios();BadCases();Immutable();RandomizedSourceStress();FirstPartyExample();
    Console.WriteLine("HPR_AMR_JUNCTION_ORIGINAL_CSHARP_SOURCE_QA_PASS assertions="+n);
    Console.WriteLine("NOT_NATIVE_UNITY_EDITOR_OR_PHYSICAL_ROBOT_SAFETY_ACCEPTED");
  }
}
