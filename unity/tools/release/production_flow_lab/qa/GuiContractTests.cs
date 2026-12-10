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
    static string Snapshot(HprProductionFlowWindow w)=>FlowScenarioCodec.Encode(
        Get<LineSpec>(w,"line"),Get<int>(w,"changeStation"),Get<int>(w,"variantCycle"),
        Get<int>(w,"variantMachines"),Get<int>(w,"variantBuffer"));
    static void ScenarioWorkflow()
    {
        var w=new HprProductionFlowWindow();Invoke(w,"OnEnable");
        EditorGUIUtility.ClipboardReads=EditorGUIUtility.ClipboardWrites=0;EditorUtility.Dialogs=0;
        EditorGUIUtility.ClipboardText="unrelated clipboard";
        Draw(w);
        Check(EditorGUIUtility.ClipboardReads==0&&EditorGUIUtility.ClipboardWrites==0,"no implicit clipboard access on repaint");
        Draw(w,"Compare base and variant");
        var baseline=Get<FlowComparison>(w,"comparison");
        Draw(w,"Copy current scenario");
        string saved=EditorGUIUtility.ClipboardText;
        Check(saved==Snapshot(w)&&EditorGUIUtility.ClipboardReads==0&&EditorGUIUtility.ClipboardWrites==1,"explicit copy of exact scenario");
        Check(ReferenceEquals(baseline,Get<FlowComparison>(w,"comparison")),"copy does not invalidate matching result");
        Check(EditorGUILayout.HelpBoxes.Any(x=>x.Contains("Scenario copied")),"visible copy status");
        EditorGUILayout.IntEdits["Horizon (ticks)"]=80;Draw(w);
        EditorGUILayout.NextSelection=2;Draw(w);
        EditorGUILayout.IntEdits["Variant machines"]=4;Draw(w);
        Draw(w,"Compare base and variant");
        var altered=Get<FlowComparison>(w,"comparison");
        string other=Snapshot(w);
        Check(other!=saved&&altered.changedStationId=="Pack","different valid window scenario");
        EditorGUIUtility.ClipboardText="not a scenario";
        Draw(w,"Replace scenario from clipboard");
        Check(EditorGUIUtility.ClipboardReads==1&&EditorUtility.Dialogs==0,"invalid clipboard rejected before confirmation");
        Check(Snapshot(w)==other&&ReferenceEquals(altered,Get<FlowComparison>(w,"comparison")),"invalid import transactional");
        Check(EditorGUILayout.HelpBoxes.Any(x=>x.Contains("current inputs and results kept")),"visible invalid-import explanation");
        EditorGUIUtility.ClipboardText=saved;EditorUtility.NextDialogResult=false;
        Draw(w,"Replace scenario from clipboard");
        Check(EditorUtility.Dialogs==1&&Snapshot(w)==other&&ReferenceEquals(altered,Get<FlowComparison>(w,"comparison")),"cancel preserves current input and report");
        Check(EditorGUILayout.HelpBoxes.Any(x=>x.Contains("replacement cancelled")),"cancel visible");
        EditorUtility.NextDialogResult=true;
        Draw(w,"Replace scenario from clipboard");
        Check(EditorUtility.Dialogs==2&&Snapshot(w)==saved,"confirmed replacement restores exact inputs and variant");
        Check(Get<FlowComparison>(w,"comparison")==null&&Get<UpgradeReport>(w,"upgrades")==null,"load invalidates previous results");
        Check(EditorGUIUtility.ClipboardReads==3&&EditorGUIUtility.ClipboardWrites==1&&EditorGUIUtility.ClipboardText==saved,"explicit read only, no load write");
        Check(EditorGUILayout.HelpBoxes.Any(x=>x.Contains("Run the study again")),"reload requires new calculation");
        Draw(w,"Compare base and variant");
        var result=Get<FlowComparison>(w,"comparison");
        Check(JsonUtility.ToJson(result,true)==JsonUtility.ToJson(baseline,true),"restored comparison exactly repeats");
        EditorGUILayout.IntEdits["Horizon (ticks)"]=0;Draw(w);
        Draw(w,"Copy current scenario");
        Check(EditorGUIUtility.ClipboardText==saved&&EditorGUIUtility.ClipboardWrites==1,"invalid copy preserves prior clipboard");
        Check(EditorGUILayout.HelpBoxes.Any(x=>x.Contains("Scenario not copied")),"invalid copy visible");
    }
    static void LabelLayout()
    {
        var w=new HprProductionFlowWindow();Invoke(w,"OnEnable");
        foreach(float width in new[]{560f,700f,1320f})
        {
            w.position=new Rect{width=width};
            EditorGUIUtility.labelWidth=137;EditorGUILayout.FieldWidths.Clear();
            Draw(w,"Compare base and variant");
            var fields=EditorGUILayout.FieldWidths;
            Check(fields.Any(x=>x.Item1=="Waiting slots (not machines)")&&
                fields.Any(x=>x.Item1=="Processing / blocked / idle")&&
                fields.All(x=>x.Item2>=230&&x.Item2<=310),
                "Full input and result labels need a reserved column");
            Check(EditorGUIUtility.labelWidth==137,"GUI width restored after draw");
        }
        Check(w.minSize.x>=560&&w.minSize.y>=360,"Minimum usable window size");
        EditorGUIUtility.labelWidth=173;EditorGUILayout.FailIntField=true;
        try { Draw(w);throw new Exception("Expected interrupted GUI"); }
        catch(TargetInvocationException ex) when (ex.InnerException is InvalidOperationException) {}
        finally { EditorGUILayout.FailIntField=false; }
        Check(EditorGUIUtility.labelWidth==173,"GUI width restored on interrupted draw");
    }
    static void Main()
    {
        LabelLayout();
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
        ScenarioWorkflow();
        Draw(w,"Load example");
        string snapshot=Snapshot(w);
        Draw(w,"Explore base / variant timeline");
        var timeline=HprProductionFlowTimelineWindow.Last;
        Draw(w);
        Check(timeline!=null&&timeline.scenario==snapshot&&timeline.baseline.intervals.Length==24,"actual main-window launch passes exact snapshot");
        Check(Snapshot(w)==snapshot&&EditorGUILayout.HelpBoxes.Any(x=>x.Contains("independent snapshot")),"launch does not modify inputs and explains scope");
        EditorGUILayout.IntEdits["Variant machines"]=4;Draw(w);
        Check(timeline.variant.summary.stations[1].machines==2&&Snapshot(w)!=snapshot,"old timeline is independent of later edits");
        Draw(w,"Explore base / variant timeline");
        Check(HprProductionFlowTimelineWindow.Last.variant.summary.stations[1].machines==4,"reopen uses current inputs");
        var last=HprProductionFlowTimelineWindow.Last;
        EditorGUILayout.IntEdits["Horizon (ticks)"]=0;Draw(w);Draw(w,"Explore base / variant timeline");
        Check(ReferenceEquals(last,HprProductionFlowTimelineWindow.Last)&&EditorGUILayout.HelpBoxes.Any(x=>x.Contains("Timeline not opened")),"invalid input preserves prior snapshot");
        Console.WriteLine("PRIVATE_PRODUCTION_FLOW_GUI_CONTRACT_PASS assertions="+checks);
    }
}
