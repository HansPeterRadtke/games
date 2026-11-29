// Original private first-party Unity adapter. No asset, disk or network writes.
using System;
using System.Collections.Generic;
using UnityEngine;
namespace HPR.WarehouseJunction
{
    [DisallowMultipleComponent]
    [AddComponentMenu("HPR/Warehouse Junction Schedule Source")]
    public sealed class HprWarehouseJunctionAuthoring : MonoBehaviour
    {
        [SerializeField] private int horizonTicks=32;
        [SerializeField] private bool evaluateAtStart=false;
        [SerializeField] private List<HprJunctionNode> nodes=
            new List<HprJunctionNode>();
        [SerializeField] private List<HprJunctionLane> lanes=
            new List<HprJunctionLane>();
        [SerializeField] private List<HprVehicleRoute> vehicles=
            new List<HprVehicleRoute>();
        [NonSerialized] private HprJunctionReport lastReport;
        public HprJunctionReport LastReport { get { return lastReport; } }

        // A modified route definition invalidates old evidence rather than
        // displaying a stale successful schedule for a different topology.
        public void InvalidateReport()
        {
            lastReport=null;
        }

        public HprJunctionReport EvaluateReadOnly()
        {
            lastReport=HprWarehouseJunctionScheduler.Schedule(
                nodes,lanes,vehicles,horizonTicks);
            return lastReport;
        }
        private void Start()
        {
            if(evaluateAtStart)EvaluateReadOnly();
        }
    }
}
