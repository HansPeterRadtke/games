// Private fixture, never part of the buyer Assets.
#if UNITY_EDITOR
using System;
using UnityEngine;
using HPR.ProductionFlowLab;

public static class HprProductionFlowNativeQa
{
    public static void Verify()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Run the private fixture in an isolated buyer.");
        var input=FlowSimulator.Example();
        FlowComparison comparison=FlowSimulator.Compare(input,1,7,2,2);
        var raw=JsonUtility.ToJson(comparison,true);
        FlowComparison read=JsonUtility.FromJson<FlowComparison>(raw);
        if (read==null || read.baseline==null || read.variant==null ||
            read.changedStationId!="Inspect" || read.baseline.stations.Length!=3 ||
            read.variant.stations.Length!=3 ||
            read.baseline.completed!=comparison.baseline.completed ||
            read.variant.completed!=comparison.variant.completed ||
            read.variant.completed<=read.baseline.completed ||
            read.baseline.stations[1].machines!=1 || read.variant.stations[1].machines!=2 ||
            read.baseline.offered!=read.variant.offered ||
            read.baseline.arrivalIntervalTicks!=read.variant.arrivalIntervalTicks ||
            read.baseline.arrivalLimit!=read.variant.arrivalLimit ||
            read.baseline.arrivalIntervalTicks!=input.arrivalIntervalTicks ||
            read.baseline.arrivalLimit!=input.arrivalLimit || input.stations[1].machines!=1)
            throw new InvalidOperationException("Native comparison or JSON roundtrip failed.");
        var study=FlowSimulator.RankSingleMachineUpgrades(input);
        var roundtrip=JsonUtility.FromJson<UpgradeReport>(JsonUtility.ToJson(study,true));
        if (roundtrip==null || roundtrip.upgrades==null || roundtrip.upgrades.Length!=3 ||
            roundtrip.upgrades[0].stationId!="Inspect" || roundtrip.upgrades[0].completedDelta<=0 ||
            roundtrip.baseline.completed!=study.baseline.completed ||
            roundtrip.upgrades[0].wipItemTicksDelta!=study.upgrades[0].wipItemTicksDelta)
            throw new InvalidOperationException("Native upgrade-ranking JSON roundtrip failed.");
        Debug.Log("HPR_PRODUCTION_FLOW_NATIVE_BUYER_PASS");
    }
}
#endif
