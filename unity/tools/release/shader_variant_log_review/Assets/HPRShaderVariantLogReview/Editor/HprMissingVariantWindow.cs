#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HPR.ShaderVariantLogReview
{
    public sealed class HprMissingVariantWindow : EditorWindow
    {
        string baselinePath = "", currentPath = "", filter = "";
        VariantLogReport current;
        VariantLogComparison comparison;
        bool busy, showInputs = true, showDetails;
        string exportNotice = "";
        Vector2 scroll;
        string notice = "Choose a saved Player log from a completed test run.";
        [MenuItem("Tools/HPR/Missing Shader Variant Review")]
        public static void Open()
        {
            var w = GetWindow<HprMissingVariantWindow>("Missing Shader Variants");
            w.minSize = new Vector2(640, 430);
            w.Show();
        }
        void Clear()
        {
            current = null; comparison = null; scroll = Vector2.zero; showInputs = true;
            notice = "Input changed. Run a new review."; exportNotice = "";
        }
        void Pick(bool baseline)
        {
            string p = EditorUtility.OpenFilePanel(baseline ? "Earlier saved Player log" : "Current saved Player log", "", "");
            if (string.IsNullOrEmpty(p)) return;
            if (baseline) baselinePath = p; else currentPath = p;
            Clear();
        }
        void PathRow(bool baseline)
        {
            string path = baseline ? baselinePath : currentPath;
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(baseline ? "Earlier log (optional)" : "Choose current log", GUILayout.Width(170))) Pick(baseline);
            GUILayout.Label(new GUIContent(string.IsNullOrEmpty(path) ? "Not selected" : Path.GetFileName(path), path),
                EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndHorizontal();
        }
        void BeginReview()
        {
            if (busy || string.IsNullOrEmpty(currentPath)) return;
            busy = true; current = null; comparison = null; scroll = Vector2.zero; exportNotice = "";
            string b = baselinePath, c = currentPath;
            notice = "Reading saved log snapshots.";
            Repaint();
            EditorApplication.delayCall += () =>
            {
                try
                {
                    if (this == null) return;
                    Func<bool> cancel = () => EditorUtility.DisplayCancelableProgressBar(
                        "Missing Shader Variants", "Reading bounded saved log", 0.5f);
                    current = HprMissingVariantLog.Scan(c, cancel);
                    if (!string.IsNullOrEmpty(b))
                        comparison = HprMissingVariantLog.Compare(HprMissingVariantLog.Scan(b, cancel), current);
                    notice = current.incomplete ? current.reason : "Review finished within the supported log format.";
                    showInputs = false;
                }
                catch (Exception e) { current = null; comparison = null; notice = "Review stopped: " + e.Message; }
                finally { EditorUtility.ClearProgressBar(); busy = false; if (this != null) Repaint(); }
            };
        }
        void LoadExample()
        {
            string root = Path.Combine(Application.dataPath, "HPRShaderVariantLogReview/Samples");
            baselinePath = Path.Combine(root, "Earlier-example.txt");
            currentPath = Path.Combine(root, "Current-example.txt");
            Clear(); BeginReview();
        }
        bool TeachingExampleSelected()
        {
            string root = Path.Combine(Application.dataPath, "HPRShaderVariantLogReview/Samples");
            return string.Equals(currentPath, Path.Combine(root, "Current-example.txt"), StringComparison.Ordinal) ||
                string.Equals(baselinePath, Path.Combine(root, "Earlier-example.txt"), StringComparison.Ordinal);
        }
        void OnGUI()
        {
            GUILayout.Space(8);
            GUILayout.Label("Missing Shader Variants", new GUIStyle(EditorStyles.boldLabel){fontSize = 18});
            EditorGUILayout.LabelField("Find and compare missing shader-variant messages from saved Player logs.", EditorStyles.wordWrappedLabel);
            EditorGUI.BeginDisabledGroup(busy);
            showInputs = EditorGUILayout.Foldout(showInputs, "Log selection", true);
            if (showInputs)
            {
                PathRow(false); PathRow(true);
                if (!string.IsNullOrEmpty(baselinePath) && GUILayout.Button("Remove earlier log")) { baselinePath = ""; Clear(); }
                EditorGUI.BeginDisabledGroup(string.IsNullOrEmpty(currentPath));
                if (GUILayout.Button("Review saved logs", GUILayout.Height(30))) BeginReview();
                EditorGUI.EndDisabledGroup();
                if (GUILayout.Button("Try original teaching examples")) LoadExample();
                EditorGUILayout.LabelField("Examples are synthetic diagnostic messages, not native Player output. Use closed UTF-8 snapshots.", EditorStyles.wordWrappedLabel);
            }
            else
                EditorGUILayout.LabelField("Current: " + Path.GetFileName(currentPath) +
                    (string.IsNullOrEmpty(baselinePath) ? "" : " | Earlier: " + Path.GetFileName(baselinePath)), EditorStyles.wordWrappedLabel);
            EditorGUI.EndDisabledGroup();
            if (current == null)
            { EditorGUILayout.HelpBox(notice, busy ? MessageType.Info : MessageType.None); return; }
            if (TeachingExampleSelected())
                EditorGUILayout.HelpBox("Teaching example: synthetic diagnostic messages, not an actual Player run.", MessageType.Info);
            bool incomplete = current.incomplete || (comparison != null && comparison.incomplete);
            string headline = incomplete ? "Incomplete review" : current.distinctSignatures == 0 ?
                "No supported missing messages observed" : current.distinctSignatures + " distinct missing variant signatures";
            GUILayout.Space(6);
            GUILayout.Label(headline, new GUIStyle(EditorStyles.boldLabel){fontSize = 16,wordWrap = true});
            EditorGUILayout.LabelField(current.recognizedOccurrences + " matching messages  |  " +
                current.lines + " lines read  |  " + current.unclassifiedCandidates + " unclassified or overlong lines",
                EditorStyles.wordWrappedLabel);
            if (comparison != null && !comparison.incomplete)
            {
                EditorGUILayout.LabelField("Newly observed: " + comparison.newSignatures + "  |  In both: " +
                    comparison.repeatedSignatures + "  |  Not observed again: " + comparison.notObservedAgain,
                    EditorStyles.wordWrappedLabel);
            }
            EditorGUILayout.HelpBox(incomplete ? (comparison != null && comparison.incomplete ? comparison.reason : current.reason) :
                "These are logged observations, not proof of shader completeness or a fix. Test the same target, settings and scenes. No shaders or project settings are changed.",
                incomplete ? MessageType.Error : current.distinctSignatures > 0 ? MessageType.Warning : MessageType.Info);
            if (comparison != null && !comparison.incomplete)
                EditorGUILayout.LabelField(comparison.reason, EditorStyles.wordWrappedLabel);
            if (GUILayout.Button("Export review to a new JSON file"))
            {
                string path = EditorUtility.SaveFilePanel("Save review outside the project", "", "missing-variant-review.json", "json");
                if (!string.IsNullOrEmpty(path))
                {
                    try {
                        HprMissingVariantLog.ExportNew(comparison == null ? JsonUtility.ToJson(current, true) :
                            JsonUtility.ToJson(comparison, true), path, Directory.GetParent(Application.dataPath).FullName);
                        exportNotice = "New report saved.";
                    } catch (Exception e) { exportNotice = "Report not written: " + e.Message; }
                }
            }
            if (!string.IsNullOrEmpty(exportNotice)) EditorGUILayout.HelpBox(exportNotice, MessageType.None);
            filter = EditorGUILayout.TextField("Filter shader or keywords", filter);
            showDetails = EditorGUILayout.ToggleLeft("Show source line numbers", showDetails);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            if (comparison != null && !comparison.incomplete)
            {
                foreach (var row in comparison.rows.Where(x => Matches(x.signature)).Take(150))
                    DrawRow(row.signature, row.change == "NEWLY_OBSERVED" ? "Newly observed" :
                        row.change == "NOT_OBSERVED_AGAIN" ? "Not observed again" : "Observed in both",
                        row.baselineOccurrences + " earlier → " + row.currentOccurrences + " current");
            }
            else foreach (var row in current.findings.Where(Matches).Take(150))
                DrawRow(row, "Observed", row.occurrences + " messages");
            EditorGUILayout.EndScrollView();
            EditorGUILayout.LabelField("First 150 matching rows shown; use the filter to narrow the results.", EditorStyles.miniLabel);
        }
        bool Matches(MissingVariant x) => string.IsNullOrEmpty(filter) ||
            x.shader.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
            x.keywords.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        void DrawRow(MissingVariant x, string change, string count)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(x.shader, EditorStyles.wordWrappedLabel);
            GUILayout.Label(change + " — " + count, EditorStyles.boldLabel);
            EditorGUILayout.LabelField(string.IsNullOrEmpty(x.keywords) ? "No keywords" : x.keywords, EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField("Subshader " + x.subshader + " | Pass index " + x.pass + " | Stage: " + x.stage,
                EditorStyles.wordWrappedLabel);
            if (showDetails)
                EditorGUILayout.LabelField("Snapshot lines " + x.firstLine + "–" + x.lastLine, EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndVertical();
        }
    }
}
#endif
