// Original HPR Animation Release Gate, private evaluation only.
// Read-only Editor product combining two original first-party safety scans.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using HPR.AnimatorContract;
using HPR.AnimationEventAudit;
using UnityEditor;
using UnityEngine;

namespace HPR.AnimationReleaseGate
{
    [Serializable]
    public sealed class HprAnimationReleaseReport
    {
        public string schema = "hpr-animation-release-gate-v1";
        public string unityVersion;
        public string scannedUtc;
        public string status = "NOT_RUN";
        public string animatorScope = "All saved Animator Controllers under Assets/";
        public string eventScope;
        public string limitations = "Static saved Animator Controller contracts and prefab-referenced Animation Events only. No simulation, runtime dispatch, scene-only Animator, AnimatorOverrideController binding, external Registry prefabs, or Player/platform proof. Animator scan is always project-wide; optional folder only narrows prefab Animation Events.";
        public AnimatorContractReport animator;
        public HprEventAuditReport events;
    }

    public sealed class HprAnimationReleaseGateWindow : EditorWindow
    {
        private const int MaxReportBytes = 4 * 1024 * 1024;
        private HprAnimationReleaseReport report;
        private DefaultAsset selectedPrefabFolder;
        private Vector2 scroll;
        private string message = "No scan run. Both checks are read-only.";

        [MenuItem("Tools/HPR/Animation Release Gate")]
        public static HprAnimationReleaseGateWindow Open()
        {
            var window = GetWindow<HprAnimationReleaseGateWindow>("Animation Release Gate");
            window.minSize = new Vector2(940, 670);
            window.Show();
            return window;
        }

        public static HprAnimationReleaseReport ScanBoth(string eventPrefabFolder = "Assets")
        {
            var r = new HprAnimationReleaseReport
            {
                unityVersion = Application.unityVersion,
                scannedUtc = DateTimeOffset.UtcNow.ToString("O"),
                eventScope = "Saved prefab event receivers under " + (eventPrefabFolder ?? "(null)")
            };
            // Partial failures cannot be reported as a clean scan. Each
            // existing original product independently returns INCOMPLETE.
            try { r.animator = HprAnimatorContractAudit.ScanProject(); }
            catch (Exception) { r.status = "INCOMPLETE"; return r; }
            try { r.events = HprEventReceiverScanner.Scan(eventPrefabFolder); }
            catch (Exception) { r.status = "INCOMPLETE"; return r; }
            r.status = Classify(r.animator, r.events);
            return r;
        }

        public static string Classify(AnimatorContractReport animator, HprEventAuditReport events)
        {
            if (animator == null || events == null || animator.incomplete ||
                animator.status == "INCOMPLETE" || animator.status == "NOT_RUN" ||
                events.status == "INCOMPLETE" || events.status == "NOT_RUN")
                return "INCOMPLETE";
            if (animator.definiteFindings > 0 || events.failures > 0 ||
                animator.status == "ISSUES_FOUND" || events.status == "FAIL")
                return "ERRORS_FOUND";
            if (events.reviews > 0 || events.status == "REVIEW" ||
                animator.controllersChecked == 0 || events.animationEventsInspected == 0)
                return "REVIEW_REQUIRED";
            if (animator.status != "NO_ISSUES_IN_CHECKED_CONTRACTS" ||
                events.status != "CLEAR_WITH_LIMITS")
                return "INCOMPLETE";
            return "CLEAR_WITH_LIMITS";
        }

        // A lexical outside-project path is not sufficient when a parent
        // directory is a link. Refuse linked/reparse-point ancestors and
        // missing directories, including the project root itself.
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

        public static void ExportFreshJson(string absolutePath, HprAnimationReleaseReport current)
        {
            if (current == null || current.status == "NOT_RUN")
                throw new InvalidOperationException("Run a real combined scan first.");
            if (string.IsNullOrWhiteSpace(absolutePath) || !Path.IsPathRooted(absolutePath) ||
                !absolutePath.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                throw new IOException("Choose a new absolute JSON path outside this Unity project.");
            string target = Path.GetFullPath(absolutePath);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            RequireOrdinaryDirectory(projectRoot);
            RequireOrdinaryDirectory(Path.GetDirectoryName(target));
            if (target.Equals(projectRoot, StringComparison.OrdinalIgnoreCase) ||
                target.StartsWith(projectRoot + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
                throw new IOException("Refusing to write reports inside the Unity project.");
            string serialized = JsonUtility.ToJson(current, true);
            byte[] bytes = new UTF8Encoding(false).GetBytes(serialized);
            if (bytes.Length > MaxReportBytes)
                throw new IOException("Combined report exceeds safety cap. Limit the event prefab folder.");
            using (var writer = new FileStream(target, FileMode.CreateNew,
                FileAccess.Write, FileShare.None))
                writer.Write(bytes, 0, bytes.Length);
        }

        // Saved dispatch reviews have no callback name or event time. Display
        // their actual saved Animator hierarchy and explanation instead of a
        // misleading empty callback column.
        private static string FormatEventFinding(HprEventFinding finding)
        {
            string subject = string.IsNullOrEmpty(finding.functionName) ?
                "saved configuration" : finding.functionName;
            return finding.severity + " · " + finding.code + " · " +
                finding.prefabPath + " · " + finding.animatorPath + " · " + subject +
                " — " + finding.explanation;
        }

        private void OnGUI()
        {
            GUILayout.Space(8);
            GUILayout.Label("HPR ANIMATION RELEASE GATE", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Check Animator parameter contracts, impossible transition conditions, and saved prefab Animation Event callbacks and disabled/inactive configuration together. No automatic repairs or changes to your Unity assets.", MessageType.Info);
            EditorGUILayout.LabelField("Animator scope: ALL saved controllers in Assets/", EditorStyles.miniLabel);
            selectedPrefabFolder = (DefaultAsset)EditorGUILayout.ObjectField("Animation Event prefab folder (optional)",
                selectedPrefabFolder, typeof(DefaultAsset), false);
            if (GUILayout.Button("Run BOTH animation release checks (read-only)", GUILayout.Height(34)))
            {
                string folder = selectedPrefabFolder == null ? "Assets" :
                    AssetDatabase.GetAssetPath(selectedPrefabFolder);
                report = ScanBoth(folder);
                message = "Completed combined scan: " + report.status;
            }
            if (report == null)
            {
                EditorGUILayout.HelpBox(message, MessageType.None);
                return;
            }
            var kind = report.status == "ERRORS_FOUND" || report.status == "INCOMPLETE" ?
                MessageType.Error : report.status == "REVIEW_REQUIRED" ?
                    MessageType.Warning : MessageType.Info;
            EditorGUILayout.HelpBox("Combined result: " + report.status, kind);
            if (report.animator != null && report.events != null)
                EditorGUILayout.LabelField("Controllers: " + report.animator.controllersChecked +
                    " | Animator findings: " + report.animator.definiteFindings +
                    " | Event prefabs: " + report.events.prefabsInspected +
                    " | Required callback failures: " + report.events.failures +
                    " | Reviews: " + report.events.reviews, EditorStyles.wordWrappedLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Open detailed Animator Contract Audit")) HprAnimatorContractAudit.Open();
            if (GUILayout.Button("Open detailed Event Receiver Audit")) HprAnimationEventAuditWindow.Open();
            EditorGUILayout.EndHorizontal();
            EditorGUI.BeginDisabledGroup(report.animator == null || report.events == null);
            if (GUILayout.Button("Export a NEW combined JSON report outside project", GUILayout.Height(27)))
            {
                string selected = EditorUtility.SaveFilePanel("Save new private Animation Release Gate report",
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "hpr-animation-release-gate", "json");
                if (!string.IsNullOrEmpty(selected))
                {
                    try { ExportFreshJson(selected, report); message = "New report saved outside project."; }
                    catch (Exception error) { message = "Report not saved: " + error.Message; }
                }
            }
            EditorGUI.EndDisabledGroup();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            if (report.animator != null)
            {
                GUILayout.Space(6);
                EditorGUILayout.LabelField("ANIMATOR CONTRACTS", EditorStyles.boldLabel);
                foreach (var finding in report.animator.findings)
                    EditorGUILayout.LabelField(finding.rule + " · " + finding.asset +
                        " · " + finding.scope + " · " + finding.parameter,
                        EditorStyles.wordWrappedLabel);
            }
            if (report.events != null)
            {
                GUILayout.Space(10);
                EditorGUILayout.LabelField("SAVED ANIMATION EVENTS", EditorStyles.boldLabel);
                foreach (var finding in report.events.findings)
                    EditorGUILayout.LabelField(FormatEventFinding(finding),
                        EditorStyles.wordWrappedLabel);
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.HelpBox(report.limitations, MessageType.Info);
            EditorGUILayout.LabelField(message, EditorStyles.miniLabel);
        }
    }
}
#endif
