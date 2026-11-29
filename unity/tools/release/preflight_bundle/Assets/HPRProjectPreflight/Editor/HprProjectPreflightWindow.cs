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
        private bool showInput = false;
        private bool showAnimator = true;
        private bool showRendering = false;
        private const int MaxVisibleFindingsPerSection = 12;
        private const int MaximumCombinedJsonBytes = 4 * 1024 * 1024;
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
            // Only the current explicit module result vocabulary is evidence.
            // A newer or malformed module cannot accidentally imply a clear scan.
            if ((input.result != "NO_OBVIOUS_RISK_DETECTED" &&
                 input.result != "RISKS_FOUND" && input.result != "REVIEW_REQUIRED") ||
                (animator.status != "NO_ISSUES_IN_CHECKED_CONTRACTS" &&
                 animator.status != "ISSUES_FOUND") ||
                input.definiteRisks < 0 || input.uncertainRisks < 0 ||
                animator.definiteFindings < 0) return "INCOMPLETE";
            if (input.definiteRisks > 0 || animator.definiteFindings > 0 || input.result == "RISKS_FOUND" || animator.status == "ISSUES_FOUND")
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
                rendering.unverified != 0 || rendering.definiteFailures < 0 ||
                rendering.reviews < 0 ||
                (rendering.status != "CLEAR_WITH_LIMITS" &&
                 rendering.status != "ERRORS_FOUND" && rendering.status != "REVIEW_REQUIRED"))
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

        // Fail closed when a private report location is a symlink into Assets,
        // or when one of its parent folders is not an existing ordinary path.
        private static void RequireOrdinaryDirectory(string folder)
        {
            var current = new DirectoryInfo(folder);
            while (current != null)
            {
                if (!current.Exists || (current.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Select an existing ordinary unlinked output folder.");
                current = current.Parent;
            }
        }

        private static bool IsSelectableAssetPath(string path)
        {
            if (string.IsNullOrEmpty(path) ||
                !path.StartsWith("Assets/", StringComparison.Ordinal) ||
                path.IndexOf('\\') >= 0 || path.IndexOf('\0') >= 0)
                return false;
            var segments = path.Substring("Assets/".Length).Split('/');
            foreach (var segment in segments)
                if (segment.Length == 0 || segment == "." || segment == "..") return false;
            return true;
        }

        private static void SelectAssetIfPresent(string path)
        {
            if (!IsSelectableAssetPath(path)) return;
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset != null)
            {
                Selection.activeObject = asset;
                EditorGUIUtility.PingObject(asset);
            }
        }

        private static void DrawOverflowNotice(int total, int shown)
        {
            if (total > shown)
                EditorGUILayout.HelpBox("Showing first " + shown + " of " + total +
                    " findings in this category. Export the full JSON for all original evidence.",
                    MessageType.Warning);
        }

        // The only permitted disk write is explicit create-only JSON export.
        public static void SaveReportFresh(HprProjectPreflightReport report, string path)
        {
            if (report == null || string.IsNullOrWhiteSpace(report.status) ||
                string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) ||
                !path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("A completed report and a new absolute JSON filename are required.");
            string full = Path.GetFullPath(path);
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            RequireOrdinaryDirectory(project);
            RequireOrdinaryDirectory(Path.GetDirectoryName(full));
            if (full.Equals(project, StringComparison.OrdinalIgnoreCase) ||
                full.StartsWith(project + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
                throw new IOException("Combined private report cannot be saved inside the Unity project.");
            byte[] body = new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(report, true));
            if (body.Length > MaximumCombinedJsonBytes)
                throw new IOException("Combined JSON report exceeded the four-megabyte output limit. No report was created.");
            using (var stream = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                stream.Write(body, 0, body.Length);
        }

        private void ExportManually()
        {
            if (last == null) return;
            var path = EditorUtility.SaveFilePanel("Save HPR Project Preflight", "",
                "hpr-project-preflight.json", "json");
            if (string.IsNullOrEmpty(path)) return;
            try { SaveReportFresh(last, path); message = "Report saved to the chosen NEW file."; }
            catch (Exception e) { message = "Report not written: " + e.Message; }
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
            EditorGUILayout.HelpBox("Combined result: " + last.status +
                ". This is a source preflight, NOT a guarantee of Player, GPU or pipeline behavior.",
                last.status == "INCOMPLETE" ? MessageType.Error :
                last.status == "ISSUES_FOUND" ? MessageType.Warning : MessageType.Info);
            EditorGUILayout.LabelField("Summary: Input " + last.input.definiteRisks +
                " definite / " + last.input.uncertainRisks + " review  |  Animator " +
                last.animator.definiteFindings + " findings  |  Rendering " +
                (last.rendering == null ? 0 : last.rendering.definiteFailures) +
                " broken / " + (last.rendering == null ? 0 : last.rendering.reviews) + " review",
                EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Expand one category below. Detailed asset links can be opened in the Project window.",
                EditorStyles.wordWrappedLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            int inputCount = last.input.findings == null ? 0 : last.input.findings.Count;
            showInput = EditorGUILayout.Foldout(showInput, "INPUT  |  " + inputCount +
                " saved source findings  |  mode " + last.input.inputHandling);
            if (showInput)
            {
                EditorGUILayout.HelpBox("Input package: " + last.input.inputSystemPackage +
                    ". Project settings and runtime scripts are read-only; this is not a runtime input test.", MessageType.Info);
                int shown = 0;
                if (last.input.findings != null)
                    foreach (var finding in last.input.findings)
                    {
                        if (shown >= MaxVisibleFindingsPerSection) break;
                        GUILayout.Label(finding.severity + "  |  " + finding.rule, EditorStyles.boldLabel);
                        EditorGUILayout.LabelField(finding.asset +
                            (finding.line > 0 ? ":" + finding.line : ""), EditorStyles.wordWrappedLabel);
                        if (IsSelectableAssetPath(finding.asset) && GUILayout.Button("Select input source: " + finding.asset))
                            SelectAssetIfPresent(finding.asset);
                        GUILayout.Space(7);
                        shown++;
                    }
                DrawOverflowNotice(inputCount, shown);
            }
            GUILayout.Space(9);
            int animatorCount = last.animator.findings == null ? 0 : last.animator.findings.Count;
            showAnimator = EditorGUILayout.Foldout(showAnimator, "ANIMATOR  |  " + animatorCount +
                " findings  |  " + last.animator.controllersChecked + " controllers");
            if (showAnimator)
            {
                EditorGUILayout.HelpBox("Saved Animator parameter/transition contracts only; no animation playback simulation.", MessageType.Info);
                int shown = 0;
                if (last.animator.findings != null)
                    foreach (var finding in last.animator.findings)
                    {
                        if (shown >= MaxVisibleFindingsPerSection) break;
                        GUILayout.Label(finding.severity + "  |  " + finding.rule +
                            "  |  " + finding.parameter, EditorStyles.boldLabel);
                        EditorGUILayout.LabelField(finding.asset + " > " + finding.scope,
                            EditorStyles.wordWrappedLabel);
                        if (IsSelectableAssetPath(finding.asset) && GUILayout.Button("Select animator source: " + finding.asset))
                            SelectAssetIfPresent(finding.asset);
                        GUILayout.Space(7);
                        shown++;
                    }
                DrawOverflowNotice(animatorCount, shown);
            }
            GUILayout.Space(9);
            int renderCount = last.rendering == null || last.rendering.findings == null ?
                0 : last.rendering.findings.Count;
            showRendering = EditorGUILayout.Foldout(showRendering, "RENDERING  |  " + renderCount +
                " findings  |  " + (last.rendering == null ? "unknown" : last.rendering.pipeline));
            if (showRendering && last.rendering != null)
            {
                EditorGUILayout.HelpBox("Saved shaders, material slots and pipeline-family heuristics. Only native render/Player testing confirms visuals.", MessageType.Info);
                int shown = 0;
                if (last.rendering.findings != null)
                    foreach (var finding in last.rendering.findings)
                    {
                        if (shown >= MaxVisibleFindingsPerSection) break;
                        GUILayout.Label(finding.severity + "  |  " + finding.code, EditorStyles.boldLabel);
                        EditorGUILayout.LabelField(finding.assetPath + " > " + finding.host,
                            EditorStyles.wordWrappedLabel);
                        if (IsSelectableAssetPath(finding.assetPath) && GUILayout.Button("Select rendering source: " + finding.assetPath))
                            SelectAssetIfPresent(finding.assetPath);
                        GUILayout.Space(7);
                        shown++;
                    }
                DrawOverflowNotice(renderCount, shown);
            }
            GUILayout.Space(12);
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
