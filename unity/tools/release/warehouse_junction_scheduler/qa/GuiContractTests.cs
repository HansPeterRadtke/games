using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HPR.WarehouseJunction;
using UnityEngine;
using UnityEditor;
public static class GuiContractTests
{
    static int assertions;
    static void Check(bool good,string reason)
    {if(!good)throw new Exception("PRIVATE_UNITY_GUI_SOURCE_QA_FAILED "+reason);assertions++;}
    static void Private(HprWarehouseJunctionAuthoring target,string field,object value)
    {
        var info=typeof(HprWarehouseJunctionAuthoring).GetField(
            field,BindingFlags.Instance|BindingFlags.NonPublic);
        Check(info!=null,"Original inspector serialized field missing "+field);
        info.SetValue(target,value);
    }
    static HprWarehouseJunctionAuthoring Simple()
    {
        var source=new HprWarehouseJunctionAuthoring();
        Private(source,"horizonTicks",8);
        Private(source,"nodes",new List<HprJunctionNode>{
            new HprJunctionNode{id="WEST"},new HprJunctionNode{id="EAST"},
            new HprJunctionNode{id="NORTH"},new HprJunctionNode{id="SOUTH"}});
        Private(source,"lanes",new List<HprJunctionLane>{
            new HprJunctionLane{from="WEST",to="EAST",durationTicks=2,conflictZone="JUNCTION"},
            new HprJunctionLane{from="NORTH",to="SOUTH",durationTicks=1,conflictZone="JUNCTION"}});
        Private(source,"vehicles",new List<HprVehicleRoute>{
            new HprVehicleRoute{vehicle="AMR_EAST",priority=9,
                nodes=new List<string>{"WEST","EAST"}},
            new HprVehicleRoute{vehicle="AMR_SOUTH",priority=1,
                nodes=new List<string>{"NORTH","SOUTH"}}});
        return source;
    }
    static void NormalGui()
    {
        var source=Simple();
        var inspector=new HprWarehouseJunctionInspector{target=source};
        EditorGUILayout.Clear();
        inspector.OnInspectorGUI();
        Check(source.LastReport==null,"No automatic evaluation or source mutation on Inspector draw");
        Check(EditorGUILayout.HelpBoxes.Any(x=>x.Contains("one-node route")),
              "Buyer sees a simple setup hint before first evaluation");
        Check(inspector.DrawDefaultInspectorCalls==1,
              "Original serialized graph fields remain accessible in Unity default inspector");
        GUILayout.NextClickedButton="Evaluate explicit routes (read only)";
        inspector.OnInspectorGUI();
        Check(source.LastReport.status=="SCHEDULED_WITH_LIMITS" &&
              source.LastReport.bookings.Count==2,
              "Explicit synthetic Inspector evaluation calls exact original C# core");
        Check(EditorGUILayout.Labels.Any(x=>x.Contains("Result: SCHEDULED_WITH_LIMITS")),
              "Clear status displays with real source schedule");
        Check(EditorGUILayout.Labels.Any(x=>x.Contains("WEST -> EAST")) &&
              EditorGUILayout.Labels.Any(x=>x.Contains("NORTH -> SOUTH")),
              "Buyer sees both real source lane steps and time slots");
        Check(EditorGUILayout.HelpBoxes.Any(x=>x.Contains("NOT vehicle motion")),
              "Buyer never sees false robot physics/safety claim");
        Check(inspector.DrawDefaultInspectorCalls==2,
              "Re-evaluating does not hide serialized source fields");
        inspector.NextInspectorChanged=true;
        EditorGUILayout.Clear();
        inspector.OnInspectorGUI();
        Check(source.LastReport==null &&
              EditorGUILayout.HelpBoxes.Any(x=>x.Contains("one-node route")),
              "editing a serialized route must invalidate prior success immediately");
        GUILayout.NextClickedButton="Evaluate explicit routes (read only)";
        inspector.OnInspectorGUI();
        Check(source.LastReport!=null &&
              source.LastReport.status=="SCHEDULED_WITH_LIMITS",
              "explicit evaluation after source graph edit generates fresh result");
    }
    static void InvalidGui()
    {
        var source=Simple();
        Private(source,"lanes",new List<HprJunctionLane>());
        var gui=new HprWarehouseJunctionInspector{target=source};
        EditorGUILayout.Clear();
        GUILayout.NextClickedButton="Evaluate explicit routes (read only)";
        gui.OnInspectorGUI();
        Check(source.LastReport.status=="INCOMPLETE" &&
              source.LastReport.bookings.Count==0,
              "Invalid route source returns incomplete with zero partial bookings");
        Check(EditorGUILayout.HelpLevels.Any(x=>x==MessageType.Error),
              "Invalid state visually distinguished as an error");
        Check(EditorGUILayout.Labels.Any(x=>x.Contains("Result: INCOMPLETE")),
              "Inspector does not silently display stale successful data");
    }
    static void BoundedLargeGui()
    {
        var source=new HprWarehouseJunctionAuthoring();
        Private(source,"horizonTicks",40);
        var nodes=new List<HprJunctionNode>();
        var lanes=new List<HprJunctionLane>();
        var vehicles=new List<HprVehicleRoute>();
        for(int i=0;i<20;i++)
        {
            string a="START_"+i.ToString("D2"),b="END_"+i.ToString("D2");
            nodes.Add(new HprJunctionNode{id=a});
            nodes.Add(new HprJunctionNode{id=b});
            lanes.Add(new HprJunctionLane{from=a,to=b,durationTicks=1});
            vehicles.Add(new HprVehicleRoute{
                vehicle="VEH_"+i.ToString("D2"),nodes=new List<string>{a,b}});
        }
        Private(source,"nodes",nodes);Private(source,"lanes",lanes);
        Private(source,"vehicles",vehicles);
        var gui=new HprWarehouseJunctionInspector{target=source};
        EditorGUILayout.Clear();
        GUILayout.NextClickedButton="Evaluate explicit routes (read only)";
        gui.OnInspectorGUI();
        Check(source.LastReport.status=="SCHEDULED_WITH_LIMITS" &&
              source.LastReport.bookings.Count==20,
              "In-memory source still retains all twenty successful vehicles");
        Check(EditorGUILayout.Labels.Count(x=>x.StartsWith("VEH_"))==18,
              "Inspector shows only eighteen first-party source vehicle rows");
        Check(EditorGUILayout.HelpBoxes.Any(x=>x.Contains("Some vehicles")),
              "Buyer warned of visual-only bounded list");
        // Another private source fixture with 15 sequential legs verifies
        // the per-vehicle cap and full in-memory report preservation.
        nodes.Clear();lanes.Clear();vehicles.Clear();
        var chain=new List<string>();
        for(int i=0;i<17;i++)
        {
            string id="NODE_"+i.ToString("D2");
            nodes.Add(new HprJunctionNode{id=id});
            chain.Add(id);
            if(i>0)lanes.Add(new HprJunctionLane{
                from=chain[i-1],to=id,durationTicks=1});
        }
        vehicles.Add(new HprVehicleRoute{vehicle="CHAIN",nodes=chain});
        Private(source,"nodes",nodes);Private(source,"lanes",lanes);
        Private(source,"vehicles",vehicles);
        EditorGUILayout.Clear();
        GUILayout.NextClickedButton="Evaluate explicit routes (read only)";
        gui.OnInspectorGUI();
        Check(source.LastReport.status=="SCHEDULED_WITH_LIMITS" &&
              source.LastReport.bookings.Single().steps.Count==16,
              "Original full 16-step report retained in memory");
        Check(EditorGUILayout.Labels.Count(x=>x.Contains("NODE_")&&x.Contains(" -> "))==12,
              "Inspector bounds the visible steps to twelve");
        Check(EditorGUILayout.HelpBoxes.Any(x=>x.Contains("Some legs")),
              "Buyer sees explicit truncation warning");
    }
    public static void Main()
    {
        NormalGui();InvalidGui();BoundedLargeGui();
        Console.WriteLine("ORIGINAL_AMR_WAREHOUSE_JUNCTION_SYNTHETIC_INSPECTOR_GUI_PASS assertions="+assertions);
        Console.WriteLine("SOURCE_ONLY_NO_REAL_UNITY_EDITOR_SCREENS_OR_VISUAL_ACCEPTANCE");
    }
}
