// Original Unity Editor-only inspector. PRIVATE, native GUI not tested.
#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
namespace HPR.WarehouseJunction
{
    [CustomEditor(typeof(HprWarehouseJunctionAuthoring))]
    public sealed class HprWarehouseJunctionInspector : Editor
    {
        const int MaxPreviewVehicles=18;
        const int MaxPreviewSteps=12;
        private Vector2 scroll;
        public override void OnInspectorGUI()
        {
            var component=(HprWarehouseJunctionAuthoring)target;
            if(DrawDefaultInspector())
                component.InvalidateReport();
            GUILayout.Space(7);
            EditorGUILayout.LabelField("HPR WAREHOUSE JUNCTION TIME SLOTS",
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Logical finite-slot reservations only, NOT vehicle motion, pathfinding, actual robot collision avoidance or safety approval. Physically crossing lanes MUST have the same explicit conflictZone.",
                MessageType.Warning);
            if(GUILayout.Button("Evaluate explicit routes (read only)",
                GUILayout.Height(31)))
                component.EvaluateReadOnly();
            var report=component.LastReport;
            if(report==null)
            {
                EditorGUILayout.HelpBox(
                    "Enter unique Nodes, directed Lanes and Vehicle node routes, then evaluate. A one-node route reserves a parked vehicle until the horizon.",
                    MessageType.Info);
                return;
            }
            EditorGUILayout.LabelField("Result: "+report.status,
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(report.reason,
                report.status=="SCHEDULED_WITH_LIMITS"?MessageType.Info:
                report.status=="REVIEW_REQUIRED"?MessageType.Warning:
                MessageType.Error);
            EditorGUILayout.LabelField(
                "Vehicles: "+report.requestsInspected+
                " | Horizon: "+report.horizonTicks+
                " | Search attempts: "+report.searchBranches,
                EditorStyles.wordWrappedLabel);
            if(!string.IsNullOrEmpty(report.blockedVehicle))
                EditorGUILayout.LabelField("Unscheduled: "+report.blockedVehicle,
                    EditorStyles.wordWrappedLabel);
            if(report.bookings==null || report.bookings.Count==0)return;
            scroll=EditorGUILayout.BeginScrollView(scroll,
                GUILayout.MinHeight(80));
            int show=Math.Min(MaxPreviewVehicles,report.bookings.Count);
            for(int i=0;i<show;i++)
            {
                var route=report.bookings[i];
                EditorGUILayout.LabelField(
                    route.vehicle+" | arrival tick "+route.completionTick,
                    EditorStyles.boldLabel);
                if(route.steps==null)continue;
                int steps=Math.Min(route.steps.Count,MaxPreviewSteps);
                for(int k=0;k<steps;k++)
                {
                    var move=route.steps[k];
                    EditorGUILayout.LabelField(
                        move.from+" -> "+move.to+
                        " | "+move.departTick+" to "+move.arriveTick+
                        (string.IsNullOrEmpty(move.conflictZone)?
                         "":" | zone "+move.conflictZone),
                        EditorStyles.wordWrappedLabel);
                }
                if(route.steps.Count>steps)
                    EditorGUILayout.HelpBox(
                        "Some legs are hidden in this bounded Inspector view. The full result is available from LastReport.",
                        MessageType.Warning);
                GUILayout.Space(6);
            }
            if(report.bookings.Count>show)
                EditorGUILayout.HelpBox(
                    "Some vehicles are hidden in this bounded Inspector view. Access LastReport to inspect the complete schedule.",
                    MessageType.Warning);
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
