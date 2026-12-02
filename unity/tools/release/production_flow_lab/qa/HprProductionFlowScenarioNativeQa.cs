// Private version-specific native fixture; never included in the buyer archive.
#if UNITY_EDITOR
using System;
using UnityEngine;
using HPR.ProductionFlowLab;
public static class HprProductionFlowScenarioNativeQa
{
    public static void Verify()
    {
        HprProductionFlowNativeQa.Verify();
        var input=FlowSimulator.Example();
        input.stations[1].id="Inspect % Größe";
        string text=FlowScenarioCodec.Encode(input,1,6,3,4);
        var restored=FlowScenarioCodec.Decode(text.Replace("\n","\r\n"));
        var first=FlowSimulator.Compare(input,1,6,3,4);
        var second=FlowSimulator.Compare(restored.line,restored.stationIndex,restored.processingTicks,
            restored.machines,restored.waitingSlots);
        if(FlowScenarioCodec.Encode(restored.line,restored.stationIndex,restored.processingTicks,
                restored.machines,restored.waitingSlots)!=text||
            JsonUtility.ToJson(first,true)!=JsonUtility.ToJson(second,true)||
            JsonUtility.ToJson(FlowSimulator.RankSingleMachineUpgrades(input),true)!=
                JsonUtility.ToJson(FlowSimulator.RankSingleMachineUpgrades(restored.line),true)||
            input.stations[1].machines!=1)
            throw new InvalidOperationException("Native scenario reproduction failed.");
        try
        {
            FlowScenarioCodec.Decode(text.Replace("variant\t1\t6\t3\t4","variant\t1\t6\t9\t4"));
            throw new InvalidOperationException("Invalid scenario accepted.");
        }
        catch(ArgumentException) {}
        Debug.Log("HPR_PRODUCTION_FLOW_SCENARIO_NATIVE_BUYER_PASS");
    }
}
#endif
