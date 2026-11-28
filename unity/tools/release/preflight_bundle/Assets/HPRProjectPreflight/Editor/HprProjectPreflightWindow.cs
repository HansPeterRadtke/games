// Original HPR Project Preflight bundle UI. Editor only, no asset mutations.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using HPR.InputReadiness;
using HPR.AnimatorContract;
using HPR.RenderReadiness;
using UnityEditor;
using UnityEngine;

namespace HPR.ProjectPreflight
{
    [Serializable]
    public sealed class HprProjectPreflightReport
    {
        public string unityVersion;
        public string status;
        public InputAuditReport input;
        public AnimatorContractReport animator;
        public HprRenderReadinessReport rendering;
    }

    public sealed class HprProjectPreflightWindow : EditorWindow
    {
        private HprProjectPreflightReport last;
        private DefaultAsset renderingFolder;
        private Vector2 scroll;
        private string message = "No project preflight has run.";

        [MenuItem("Tools/HPR/Project Preflight Bundle")]
        public static void Open()
        {
            var w = GetWindow<HprProjectPreflightWindow>("HPR Project Preflight");
            w.minSize = new Vector2(800, 520);
            w.Show();
        }

        // Legacy public name retained for integrations using the earlier two
        // modules. This now combines THREE independent read-only checks; no
        // PlayerSettings, Materials, prefabs or package dependencies change.
        public static HprProjectPreflightReport ScanBoth(string renderingFolder = "Assets")
        {
            var project = Directory.GetParent(Application.dataPath).FullName;
            var report = new HprProjectPreflightReport
            {
                unityVersion = Application.unityVersion,
                input = HprInputReadinessAudit.Analyze(project),
                animator = HprAnimatorContractAudit.ScanProject(),
                rendering = HprRenderReadinessScanner.Scan(renderingFolder)
            };
            report.status = Classify(report.input, report.animator, report.rendering);
            return report;
        }

        internal static string Classify(InputAuditReport input, AnimatorContractReport animator)
        {
            if (input == null || animator == null || input.result == "INCOMPLETE" ||
                animator.status == "INCOMPLETE" || input.findingsTruncated || input.scriptScanTruncated ||
                animator.incomplete) return "INCOMPLETE";
            if (input.definiteRisks > 0 || animator.definiteFindings > 0 || input.result == "RISKS_FOUND")
                return "ISSUES_FOUND";
            if (input.uncertainRisks > 0 || input.result == "REVIEW_REQUIRED")
                return "REVIEW_REQUIRED";
            return "NO_ISSUES_IN_CHECKED_CONTRACTS";
        }

        // Extend old two-module validation without weakening any legacy
        // errors or uncertainty. An unreadable renderer/material must never
        // be masked by a valid Animator or a missing input package.
        internal static string Classify(InputAuditReport input, AnimatorContractReport animator,
            HprRenderReadinessReport rendering)
        {
            string previous = Classify(input, animator);
            if (previous == "INCOMPLETE" || rendering == null ||
                rendering.status == "INCOMPLETE" || rendering.status == "NOT_SCANNED" ||
                rendering.unverified > 0)
                return "INCOMPLETE";
            if (previous == "ISSUES_FOUND" || rendering.definiteFailures > 0 ||
                rendering.status == "ERRORS_FOUND")
                return "ISSUES_FOUND";
            if (previous == "REVIEW_REQUIRED" || rendering.reviews > 0 ||
                rendering.status == "REVIEW_REQUIRED")
                return "REVIEW_REQUIRED";
            return rendering.status == "CLEAR_WITH_LIMITS" ?
                "NO_ISSUES_IN_CHECKED_CONTRACTS" : "INCOMPLETE";
        }

        // The only permitted disk write is explicit create-only JSON export.
        public static void SaveReportFresh(HprProjectPreflightReport report, string path)
        {
            if (report == null || string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path))
                throw new ArgumentException("A completed report and an absolute destination are required.");
            string full = Path.GetFullPath(path);
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            if (full.Equals(project, StringComparison.OrdinalIgnoreCase) ||
                full.StartsWith(project + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
                throw new IOException("Combined private report cannot be saved inside the Unity project.");
            using (var stream = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                writer.Write(JsonUtility.ToJson(report, true));
        }

        private void ExportManually()
        {
            if (last == null) return;
            var path = EditorUtility.SaveFilePanel("Save HPR Project Preflight", "",
                "hpr-project-preflight.json", "json");
            if (string.IsNullOrEmpty(path)) return;
            try { SaveReportFresh(last, path); message = "Report saved to the chosen NEW file."; }
            catch (IOException e) { message = "Report not written: " + e.Message; }
        }

        private void OnGUI()
        {
            GUILayout.Space(8);
            GUILayout.Label("HPR PROJECT PREFLIGHT", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Run three non-destructive audits for Input handling, Animator contracts, and saved Material/Renderer rendering risks. Possible pipeline mismatch is review only; no guaranteed Player compatibility.",
                MessageType.Info);
            EditorGUILayout.LabelField("Input and Animator: project-wide. Rendering: selected Assets folder only.",
                EditorStyles.miniLabel);
            renderingFolder = (DefaultAsset)EditorGUILayout.ObjectField(
                "Optional rendering Materials/prefabs folder", renderingFolder,
                typeof(DefaultAsset), false);
            if (GUILayout.Button("Run Input + Animator + Rendering audits (read only)", GUILayout.Height(32)))
            {
                string scope = renderingFolder == null ? "Assets" : AssetDatabase.GetAssetPath(renderingFolder);
                try { message = "Scanning three safe checks..."; last = ScanBoth(scope);
                      message = "Scan complete. Review any findings before modifying assets."; }
                catch (Exception e) { last = null; message = "Scan failed: " + e.Message;
                                      Debug.LogException(e); }
            }
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Open Input Auditor")) HprInputReadinessAudit.Open();
            if (GUILayout.Button("Open Animator Auditor")) HprAnimatorContractAudit.Open();
            if (GUILayout.Button("Open Rendering Auditor")) HprRenderReadinessWindow.Open();
            EditorGUILayout.EndHorizontal();
            EditorGUI.BeginDisabledGroup(last == null);
            if (GUILayout.Button("Export combined JSON to NEW file")) ExportManually();
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.HelpBox(message, MessageType.None);
            if (last == null) return;
            GUILayout.Label("Combined status: " + last.status, EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Label("Input — mode: " + last.input.inputHandling + ", input package: " +
                last.input.inputSystemPackage + ", definite: " + last.input.definiteRisks +
                ", review: " + last.input.uncertainRisks);
            foreach (var finding in last.input.findings)
            {
                EditorGUILayout.LabelField(finding.severity + " " + finding.rule + " — " + finding.asset +
                    (finding.line > 0 ? ":" + finding.line : ""), EditorStyles.wordWrappedLabel);
            }
            GUILayout.Space(8);
            GUILayout.Label("Animator — controllers: " + last.animator.controllersChecked +
                ", states: " + last.animator.statesChecked +
                ", findings: " + last.animator.definiteFindings);
            foreach (var finding in last.animator.findings)
                EditorGUILayout.LabelField(finding.rule + " — " + finding.asset + " > " +
                    finding.scope + " (" + finding.parameter + ")", EditorStyles.wordWrappedLabel);
            GUILayout.Space(8);
            if (last.rendering != null)
            {
                GUILayout.Label("Rendering — pipeline: " + last.rendering.pipeline +
                    ", saved materials: " + last.rendering.materialSubassetsInspected +
                    ", broken shaders: " + last.rendering.definiteFailures +
                    ", reviews: " + last.rendering.reviews +
                    ", unverified: " + last.rendering.unverified);
                foreach (var finding in last.rendering.findings)
                    EditorGUILayout.LabelField(finding.severity + " " + finding.code +
                        " — " + finding.assetPath + " > " + finding.host,
                        EditorStyles.wordWrappedLabel);
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
