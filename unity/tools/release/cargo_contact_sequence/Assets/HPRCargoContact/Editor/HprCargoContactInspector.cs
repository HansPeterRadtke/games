// Copyright (c) Multiverse. Original private source-only Unity Editor UX.
// Only renders profile and calculated source preview; never changes transforms.
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace HPR.CargoContact
{
    [CustomEditor(typeof(HprCargoContactPlayer))]
    public sealed class HprCargoContactInspector : Editor
    {
        private float sampleSeconds;
        private HprCargoContactFrame preview;
        private const float MaximumPreviewSeconds=360.0f;
        public override void OnInspectorGUI()
        {
            // Built-in serialized property editing is the only Unity Editor
            // mutation. Any edit invalidates previously displayed source QA.
            if(DrawDefaultInspector())preview=null;
            GUILayout.Space(6);
            EditorGUILayout.LabelField("HPR CARGO CONTACT SEQUENCE",
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Game-scene kinematic pose preview only. Explicit contact anchors and geometry must match. No collision tests, mesh clearance, Rigidbody control, real forklift safety or Player/physics certification. Play On Start is OFF by default.",
                MessageType.Warning);
            float bound=((HprCargoContactPlayer)target).PlannedTotalSeconds;
            if(bound<=0 || float.IsNaN(bound) || float.IsInfinity(bound))
                bound=MaximumPreviewSeconds;
            else if(bound>MaximumPreviewSeconds)
                bound=MaximumPreviewSeconds;
            if(sampleSeconds>bound)sampleSeconds=bound;
            sampleSeconds=EditorGUILayout.Slider(
                "Inspect source time (seconds)",sampleSeconds,0.0f,bound);
            if(GUILayout.Button("Inspect source contact frame (read only)",
                GUILayout.Height(30)))
            {
                preview=((HprCargoContactPlayer)target).InspectAt(sampleSeconds);
            }
            if(preview==null)
            {
                EditorGUILayout.HelpBox(
                    "Select explicit carrier, fork and cargo Transforms, set matching pickup and dock anchors, then inspect a time. Inspection NEVER moves scene objects.",
                    MessageType.Info);
                return;
            }
            EditorGUILayout.LabelField("Status: "+preview.status,
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(preview.reason,
                preview.status=="INCOMPLETE"?MessageType.Error:MessageType.Info);
            if(preview.status!="SAMPLED_WITH_LIMITS")return;
            EditorGUILayout.LabelField("Phase: "+preview.phase,
                EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Cargo attached to source fork: "+
                preview.cargoAttached+
                " | on configured support: "+preview.cargoOnSupport,
                EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField(
                "Carrier world: "+Format(preview.carrier),
                EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField(
                "Fork world: "+Format(preview.fork),
                EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField(
                "Cargo world: "+Format(preview.cargo),
                EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField(
                "Source sample "+preview.sampleSeconds.ToString("F2")+
                " / "+preview.totalSeconds.ToString("F2")+" seconds",
                EditorStyles.wordWrappedLabel);
        }
        private static string Format(HprCargoPoint p)
        {
            return "("+p.x.ToString("F2")+", "+
                p.y.ToString("F2")+", "+p.z.ToString("F2")+")";
        }
    }
}
#endif
