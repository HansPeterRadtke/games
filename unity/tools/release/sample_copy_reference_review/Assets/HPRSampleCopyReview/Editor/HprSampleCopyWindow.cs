#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEngine;

namespace HPR.SampleCopyReview
{
    public sealed class HprSampleCopyWindow : EditorWindow
    {
        DefaultAsset folder;
        string packageName = "", filter = "", notice = "Select the imported sample folder and its installed package.";
        SampleCopyReport report;
        Vector2 scroll;
        bool busy, stale, showPaths = true;
        [MenuItem("Tools/HPR/Sample Copy Reference Review")]
        public static void Open()
        {
            var w = GetWindow<HprSampleCopyWindow>("Sample Copy References");
            w.minSize = new Vector2(680, 420); w.Show();
        }
        void OnEnable() { EditorApplication.projectChanged += MarkStale; }
        void OnDisable() { EditorApplication.projectChanged -= MarkStale; }
        void MarkStale() { if (report != null) { stale = true; Repaint(); } }
        void ResetResult() { report = null; stale = false; notice = "Inputs changed. Run a new review."; scroll = Vector2.zero; }
        void ChoosePackage()
        {
            var menu = new GenericMenu();
            foreach (var p in PackageInfo.GetAllRegisteredPackages().OrderBy(x => x.name, StringComparer.Ordinal))
            {
                string name = p.name;
                menu.AddItem(new GUIContent(name), name == packageName, () => { packageName = name; ResetResult(); Repaint(); });
            }
            menu.ShowAsContext();
        }
        void BeginReview()
        {
            if (busy) return;
            string root = folder == null ? "" : AssetDatabase.GetAssetPath(folder);
            string package = packageName;
            busy = true; report = null; stale = false; scroll = Vector2.zero;
            notice = "Reviewing resolved direct references.";
            EditorApplication.delayCall += () =>
            {
                try
                {
                    if (this == null) return;
                    report = HprSampleCopyReview.Scan(root, package, (i, n) =>
                        EditorUtility.DisplayCancelableProgressBar("Sample Copy References", "Reviewing saved sample assets", n == 0 ? 0f : (float)i / n));
                    notice = report.incomplete ? "Review is incomplete." : "Review finished. Inspect the current target and local candidates.";
                }
                finally { EditorUtility.ClearProgressBar(); busy = false; if (this != null) Repaint(); }
            };
        }
        void OnGUI()
        {
            GUILayout.Space(8);
            GUILayout.Label("Sample Copy Reference Review", new GUIStyle(EditorStyles.boldLabel){fontSize = 18});
            EditorGUILayout.LabelField("Find package-original references that have a same-name, same-type candidate inside an imported sample.", EditorStyles.wordWrappedLabel);
            EditorGUI.BeginDisabledGroup(busy);
            EditorGUI.BeginChangeCheck();
            folder = (DefaultAsset)EditorGUILayout.ObjectField("Imported sample folder", folder, typeof(DefaultAsset), false);
            packageName = EditorGUILayout.TextField("Installed package name", packageName);
            if (EditorGUI.EndChangeCheck()) ResetResult();
            if (GUILayout.Button("Choose installed package")) ChoosePackage();
            if (GUILayout.Button("Review sample references", GUILayout.Height(30))) BeginReview();
            EditorGUI.EndDisabledGroup();
            if (report == null) { EditorGUILayout.HelpBox(notice, MessageType.Info); return; }
            string title = report.incomplete ? "Incomplete review" : report.matchingEdges == 0 ?
                "No matching package-original edges observed" : report.matchingEdges + " references to review";
            GUILayout.Space(6);
            GUILayout.Label(title, new GUIStyle(EditorStyles.boldLabel){fontSize = 16,wordWrap = true});
            EditorGUILayout.LabelField(report.inspectedAssets + "/" + report.importedAssets +
                " assets reviewed  |  " + report.ambiguousEdges + " with multiple candidates  |  " +
                report.packageEdgesWithoutCandidate + " eligible package edges without a match", EditorStyles.wordWrappedLabel);
            EditorGUILayout.HelpBox(report.reason, report.incomplete ? MessageType.Error :
                report.matchingEdges > 0 ? MessageType.Warning : MessageType.Info);
            EditorGUILayout.HelpBox("Legitimate shared assets are possible. Scripts and unsupported file types are excluded. This does not detect missing, subasset, unsaved, or runtime references. No references are changed.", MessageType.Info);
            if (stale) EditorGUILayout.HelpBox("The project changed after this review. Run it again before exporting.", MessageType.Warning);
            EditorGUI.BeginDisabledGroup(stale);
            if (GUILayout.Button("Export to a new JSON file"))
            {
                string p = EditorUtility.SaveFilePanel("Save review outside project", "", "sample-copy-review.json", "json");
                if (!string.IsNullOrEmpty(p))
                    try { HprSampleCopyReview.ExportNew(report, p, Directory.GetParent(Application.dataPath).FullName); notice = "New report saved."; }
                    catch (Exception e) { notice = "Report not written: " + e.Message; }
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.LabelField(notice, EditorStyles.wordWrappedLabel);
            filter = EditorGUILayout.TextField("Filter paths", filter);
            showPaths = EditorGUILayout.ToggleLeft("Show full project asset paths", showPaths);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var row in report.findings.Where(Matches).Take(120))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label(row.localCandidates.Length > 1 ? "Multiple possible local counterparts" : "Possible editable local counterpart", EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Referenced by: " + Display(row.source), EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField("Current package target: " + Display(row.packageTarget) + " (" + row.assetType + ")", EditorStyles.wordWrappedLabel);
                foreach (string p in row.localCandidates)
                    EditorGUILayout.LabelField("Local candidate: " + Display(p), EditorStyles.wordWrappedLabel);
                if (GUILayout.Button("Ping current package target"))
                    EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(row.packageTarget));
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.LabelField("First 120 matching rows shown; use the filter to narrow results.", EditorStyles.miniLabel);
        }
        string Display(string p) => showPaths ? p : Path.GetFileName(p);
        bool Matches(SampleCopyFinding row) => string.IsNullOrEmpty(filter) ||
            row.source.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
            row.packageTarget.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
            row.localCandidates.Any(p => p.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0);
    }
}
#endif
