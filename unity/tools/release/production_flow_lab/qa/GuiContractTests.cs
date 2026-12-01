// Private interaction test: executes actual window handlers against synthetic APIs.
using System;
using System.Linq;
using System.Reflection;
using HPR.ProductionFlowLab;
using UnityEditor;
using UnityEngine;
static class GuiContractTests
{
    static int checks;
    static void Check(bool value,string name){checks++;if(!value)throw new Exception(name);}
    static readonly Type Type=typeof(HprProductionFlowWindow);
    static T Get<T>(HprProductionFlowWindow w,string name)=>(T)Type.GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(w);
    static void Invoke(HprProductionFlowWindow w,string name)=>Type.GetMethod(name,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(w,null);
    static void Draw(HprProductionFlowWindow w,string button=null)
    {
        GUILayout.Labels.Clear();EditorGUILayout.Labels.Clear();EditorGUILayout.HelpBoxes.Clear();
        GUILayout.NextButton=button;Invoke(w,"OnGUI");
        if(button!=null&&GUILayout.NextButton!=null)throw new Exception("Missing button "+button);
    }
    static void Main()
    {
        var w=new HprProductionFlowWindow();
        Invoke(w,"OnEnable");
        var line=Get<LineSpec>(w,"line");
        Check(Get<int>(w,"changeStation")==1&&Get<int>(w,"variantMachines")==2,"example setup");
        Draw(w,"Compare base and variant");
        var comparison=Get<FlowComparison>(w,"comparison");
        Check(comparison!=null&&comparison.changedStationId=="Inspect"&&comparison.variant.completed>comparison.baseline.completed,"example compare");
        Draw(w,"Copy both results as JSON");
        var read=JsonUtility.FromJson<FlowComparison>(EditorGUIUtility.systemCopyBuffer);
        Check(read.changedStationId=="Inspect"&&read.variant.completed==comparison.variant.completed,"clipboard comparison");
        EditorGUILayout.NextSelection=2;Draw(w);
        Check(Get<FlowComparison>(w,"comparison")==null,"station selection invalidates old results");
        Check(Get<int>(w,"variantCycle")==line.stations[2].processingTicks&&
            Get<int>(w,"variantMachines")==line.stations[2].machines&&
            Get<int>(w,"variantBuffer")==line.stations[2].waitingSlots,"new selection must not inherit previous variant");
        Draw(w,"Compare base and variant");comparison=Get<FlowComparison>(w,"comparison");
        Check(comparison.changedStationId=="Pack"&&comparison.baseline.completed==comparison.variant.completed,"selected base equals variant");
        EditorGUILayout.IntEdits["Variant machines"]=2;Draw(w);
        Check(Get<FlowComparison>(w,"comparison")==null&&Get<int>(w,"variantMachines")==2,"edited variant invalidates evidence");
        Draw(w,"Reset variant from base");
        Check(Get<int>(w,"variantMachines")==line.stations[2].machines,"explicit reset copies base");
        Draw(w,"Rank single-machine upgrades");
        var rank=Get<UpgradeReport>(w,"upgrades");
        Check(rank!=null&&rank.upgrades[0].stationId=="Inspect","rank UI calls real core");
        Draw(w,"Copy upgrade ranking as JSON");
        var rankRead=JsonUtility.FromJson<UpgradeReport>(EditorGUIUtility.systemCopyBuffer);
        Check(rankRead.upgrades[0].completedDelta==rank.upgrades[0].completedDelta,"rank clipboard exact counts");
        EditorGUILayout.IntEdits["Horizon (ticks)"]=0;Draw(w);
        Check(Get<UpgradeReport>(w,"upgrades")==null,"input edit clears old rank");
        Draw(w,"Rank single-machine upgrades");
        Check(Get<UpgradeReport>(w,"upgrades")==null&&EditorGUILayout.HelpBoxes.Any(x=>x.StartsWith("Error:")),"invalid input fails closed");
        Draw(w,"Load example");line=Get<LineSpec>(w,"line");
        Check(Get<string>(w,"error")==null&&Get<int>(w,"variantMachines")==2,"example clears failure");
        EditorGUILayout.NextSelection=2;Draw(w);
        Draw(w,"Remove last");line=Get<LineSpec>(w,"line");
        Check(line.stations.Length==2&&Get<int>(w,"changeStation")==1&&Get<int>(w,"variantCycle")==line.stations[1].processingTicks,"removal clamps and reloads selection");
        Draw(w,"Compare base and variant");
        Check(Get<FlowComparison>(w,"comparison").changedStationId=="Inspect","comparison matches surviving station");
        EditorGUILayout.IntEdits["Maximum source offers"]=0;Draw(w);
        Draw(w,"Rank single-machine upgrades");
        Check(EditorGUILayout.HelpBoxes.Any(x=>x.Contains("No single extra machine increases")),"no false improvement message");
        Console.WriteLine("PRIVATE_PRODUCTION_FLOW_GUI_CONTRACT_PASS assertions="+checks);
    }
}
