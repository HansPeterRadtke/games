// PRIVATE SOURCE-ONLY PREPARED, UNEXECUTED Unity Editor author QA fixture.
// Not distributed in Assets. Previous native workload denial remains in force.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using HPR.WarehouseJunction;

public static class HprWarehouseJunctionNativeQa
{
    private static void Must(bool value,string why)
    {
        if(!value)throw new InvalidOperationException(
            "HPR_WAREHOUSE_JUNCTION_NATIVE_QA_FAILED "+why);
    }
    private static void Field(HprWarehouseJunctionAuthoring target,
                              string name,object value)
    {
        var field=typeof(HprWarehouseJunctionAuthoring).GetField(
            name,BindingFlags.Instance|BindingFlags.NonPublic);
        Must(field!=null,"Original source field missing: "+name);
        field.SetValue(target,value);
    }
    public static void Run()
    {
        Must(Application.isBatchMode,
            "This private author QA must only run inside a separately authorized native batch Editor.");
        string receipt=Environment.GetEnvironmentVariable("HPR_JUNCTION_NATIVE_QA_RECEIPT");
        string allowed="/data/var/marketplace-account-setup/unity-producer-current/";
        Must(!string.IsNullOrEmpty(receipt) && Path.IsPathRooted(receipt) &&
             receipt.StartsWith(allowed,StringComparison.Ordinal) &&
             receipt.EndsWith(".txt",StringComparison.OrdinalIgnoreCase) &&
             !receipt.Contains("..") && !File.Exists(receipt),
             "Private create-only acceptance receipt must be in a protected producer directory.");
        var parent=new DirectoryInfo(Path.GetDirectoryName(receipt));
        while(parent!=null)
        {
            Must(parent.Exists &&
                (parent.Attributes & FileAttributes.ReparsePoint)==0,
                "Cannot write a linked or missing evidence parent.");
            parent=parent.Parent;
        }
        var go=new GameObject("HPR_Warehouse_Junction_Native_Author_QA");
        try
        {
            var component=go.AddComponent<HprWarehouseJunctionAuthoring>();
            Must(component!=null,"Native Unity could not attach the original MonoBehaviour.");
            Field(component,"horizonTicks",8);
            Field(component,"nodes",new List<HprJunctionNode>{
                new HprJunctionNode{id="WEST"},
                new HprJunctionNode{id="EAST"},
                new HprJunctionNode{id="NORTH"},
                new HprJunctionNode{id="SOUTH"}
            });
            Field(component,"lanes",new List<HprJunctionLane>{
                new HprJunctionLane{from="WEST",to="EAST",durationTicks=2,conflictZone="JUNCTION"},
                new HprJunctionLane{from="NORTH",to="SOUTH",durationTicks=1,conflictZone="JUNCTION"}
            });
            Field(component,"vehicles",new List<HprVehicleRoute>{
                new HprVehicleRoute{vehicle="AMR_EAST",priority=9,requestedStartTick=0,
                    nodes=new List<string>{"WEST","EAST"}},
                new HprVehicleRoute{vehicle="AMR_SOUTH",priority=1,requestedStartTick=0,
                    nodes=new List<string>{"NORTH","SOUTH"}}
            });
            var report=component.EvaluateReadOnly();
            Must(report.status=="SCHEDULED_WITH_LIMITS" && report.bookings.Count==2,
                "Native author component returned incomplete shared-junction schedule.");
            Must(report.bookings[0].steps.Count==1 &&
                 report.bookings[0].steps[0].arriveTick==2 &&
                 report.bookings[1].steps[0].departTick==2 &&
                 report.bookings[1].steps[0].arriveTick==3,
                "Native author saw overlapping source zone reservations.");
            using(var file=new FileStream(receipt,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var writer=new StreamWriter(file))
            {
                writer.WriteLine("HPR_WAREHOUSE_JUNCTION_NATIVE_AUTHOR_FIXTURE_PASS");
                writer.WriteLine("UnityVersion="+Application.unityVersion);
                writer.WriteLine("Status="+report.status);
                writer.WriteLine("AuthorVehicles="+report.bookings.Count);
                writer.WriteLine("AMREastArrival="+report.bookings[0].completionTick);
                writer.WriteLine("AMRSouthArrival="+report.bookings[1].completionTick);
                writer.WriteLine("NO_PHYSICS_OR_REAL_ROBOT_SAFETY_ACCEPTANCE");
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
#endif
