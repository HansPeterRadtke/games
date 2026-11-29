// Copyright (c) Multiverse. Private first-party source-only Unity Editor UI.
// Source list summary only; NEVER executes UnityEvent or runs a scene cue.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;
namespace HPR.CueClock
{
    [CustomEditor(typeof(HprCueClockRunner))]
    public sealed class HprCueClockInspector:Editor
    {
        private const int MaxVisibleCues=80;
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            EditorGUILayout.Space(7);
            EditorGUILayout.LabelField("DETERMINISTIC CUE CLOCK",
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Explicit game-clock callbacks only; NOT synchronized to Animator, Timeline or a rendered animation. Large time jumps CATCH UP due cues in one frame unless stopped. Disabling this component ends the active run. Catch-up does NOT make earlier visuals appear. Each cue callback is ATTEMPTED at most once per run; thrown callbacks may have unknown external effects and are NEVER retried automatically. No network, persistence or cross-session guarantee.",
                MessageType.Warning);
            var source=(HprCueClockRunner)target;
            if(!source.ValidateSourceWithoutEffects(out string reason))
            {
                EditorGUILayout.HelpBox("INCOMPLETE source plan: "+reason,
                    MessageType.Error);
            }
            else
                EditorGUILayout.HelpBox(
                    "Source plan validated. Preview is read-only and does not start, dispatch or preview any UnityEvent side effects.",
                    MessageType.Info);
            // To preserve source purity and avoid reflection accessing
            // gameplay callbacks, the actual run details are only displayed
            // through the public read-only report after explicit TryBegin.
            EditorGUILayout.LabelField("Current runtime: "+source.Status,
                EditorStyles.wordWrappedLabel);
            var report=source.LastReport;
            if(report!=null)
            {
                EditorGUILayout.LabelField("Last result: "+report.status,
                    EditorStyles.boldLabel);
                EditorGUILayout.LabelField(
                    "Attempted total: "+report.attemptedTotal+
                    " / "+report.totalCues,
                    EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(
                    "Explicit time: "+report.elapsedSeconds.ToString("F3")+
                    " / "+report.plannedDurationSeconds.ToString("F3"),
                    EditorStyles.wordWrappedLabel);
                if(report.uncertainCallbackEffect)
                    EditorGUILayout.HelpBox(
                        "UNCERTAIN: a UnityEvent listener threw; never auto-replay.",
                        MessageType.Error);
            }
        }
    }
}
#endif
