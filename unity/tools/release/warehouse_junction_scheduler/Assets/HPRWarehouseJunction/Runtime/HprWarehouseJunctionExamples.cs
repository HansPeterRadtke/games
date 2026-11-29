// Original first-party in-memory sample; never writes or spawns Unity objects.
// This demonstrates only time-slot contention, not actual AMR movement.
using System.Collections.Generic;
namespace HPR.WarehouseJunction
{
    public static class HprWarehouseJunctionExamples
    {
        public static HprJunctionReport EvaluateCrossingExample()
        {
            return HprWarehouseJunctionScheduler.Schedule(
                new List<HprJunctionNode> {
                    new HprJunctionNode{id="WEST"},
                    new HprJunctionNode{id="EAST"},
                    new HprJunctionNode{id="NORTH"},
                    new HprJunctionNode{id="SOUTH"},
                },
                new List<HprJunctionLane> {
                    new HprJunctionLane {
                        from="WEST",to="EAST",
                        durationTicks=2,conflictZone="JUNCTION"
                    },
                    new HprJunctionLane {
                        from="NORTH",to="SOUTH",
                        durationTicks=1,conflictZone="JUNCTION"
                    },
                },
                new List<HprVehicleRoute> {
                    new HprVehicleRoute {
                        vehicle="AMR_EAST",priority=9,requestedStartTick=0,
                        nodes=new List<string>{"WEST","EAST"}
                    },
                    new HprVehicleRoute {
                        vehicle="AMR_SOUTH",priority=1,requestedStartTick=0,
                        nodes=new List<string>{"NORTH","SOUTH"}
                    },
                },8);
        }
    }
}
