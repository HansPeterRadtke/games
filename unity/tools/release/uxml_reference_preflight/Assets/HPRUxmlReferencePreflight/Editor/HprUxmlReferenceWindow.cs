// Original first-party private Unity Editor UI for UXML Style/Template refs.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HPR.UxmlReferencePreflight
{
    public sealed class UxmlReferenceWindow : EditorWindow
    {
        private DefaultAsset selectedFolder;
        private UxmlReferenceReport report;
        private Vector2 scroll;
        private string lastAction = "No scan yet. Scan saved UXML Style and Template references read-only.";

        [MenuItem("Tools/HPR/UI Toolkit UXML Reference Preflight")]
        public static UxmlReferenceWindow Open()
        {
            var window = GetWindow<UxmlReferenceWindow>("UXML References");
            window.minSize = new Vector2(790, 515);
            window.Show();
            return window;
        }

        private static void VerifyOrdinaryPath(string directory)
        {
            var cursor = new DirectoryInfo(directory);
            while (cursor != null)
            {
                if (!cursor.Exists ||
                    (cursor.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Choose an ordinary existing directory with no symlinks or reparse points.");
                cursor = cursor.Parent;
            }
        }

        public static void ExportFreshJson(string filename, UxmlReferenceReport result)
        {
            if (result == null || result.status == "NOT_RUN" ||
                string.IsNullOrWhiteSpace(filename) || !Path.IsPathRooted(filename) ||
                !filename.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                throw new IOException("Run a scan and select a new absolute JSON path outside the project.");
            string dest = Path.GetFullPath(filename);
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            VerifyOrdinaryPath(project);
            VerifyOrdinaryPath(Path.GetDirectoryName(dest));
            if (dest.Equals(project, StringComparison.OrdinalIgnoreCase) ||
                dest.StartsWith(project + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
                throw new IOException("Reports must be saved outside the Unity project.");
            byte[] bytes = new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(result, true));
            if (bytes.Length > 3 * 1024 * 1024)
                throw new IOException("Report exceeds its three-megabyte output safety cap.");
            using (var stream = new FileStream(dest, FileMode.CreateNew,
                FileAccess.Write, FileShare.None))
                stream.Write(bytes, 0, bytes.Length);
        }

        private void ScanNow()
        {
            string folder = selectedFolder == null ? "Assets" :
                AssetDatabase.GetAssetPath(selectedFolder);
            try
            {
                report = UxmlReferenceCore.Scan(Application.dataPath, folder,
                    path => AssetDatabase.LoadMainAssetAtPath(path) != null,
                    guid => AssetDatabase.GUIDToAssetPath(guid),
                    index => EditorUtility.DisplayCancelableProgressBar(
                        "HPR UXML Reference Preflight",
                        "Reviewing UXML files (up to " + UxmlReferenceCore.MaximumUxmlFiles + "): " + index,
                        (float)index / Math.Max(1, UxmlReferenceCore.MaximumUxmlFiles)),
                    Application.unityVersion);
                lastAction = "Scan finished: " + report.status;
            }
            catch (Exception e)
            {
                report = new UxmlReferenceReport {
                    incomplete = true, status = "INCOMPLETE", unityVersion = Application.unityVersion
                };
                lastAction = "Scan could not finish: " + e.GetType().Name;
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        private void OnGUI()
        {
            GUILayout.Space(8);
            GUILayout.Label("HPR UI TOOLKIT UXML REFERENCE PREFLIGHT", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Read-only inspection of saved UXML Style/Template src/path references. A warning is not proof of broken UI; a clear source scan is NOT native UI Builder or Player validation.",
                MessageType.Info);
            selectedFolder = (DefaultAsset)EditorGUILayout.ObjectField(
                "Optional Assets folder", selectedFolder, typeof(DefaultAsset), false);
            if (GUILayout.Button("Scan saved UXML dependencies (read-only)", GUILayout.Height(34)))
                ScanNow();
            if (report == null) { EditorGUILayout.HelpBox(lastAction, MessageType.None); return; }
            EditorGUILayout.HelpBox(lastAction, report.incomplete ? MessageType.Error :
                report.status == "REVIEW_REQUIRED" ? MessageType.Warning : MessageType.Info);
            EditorGUILayout.LabelField("UXML documents: " + report.uxmlFilesVisited +
                "   References: " + report.referenceRecordsVisited +
                "   Resolved: " + report.referencesWithTargets +
                "   Reviews: " + report.reviews);
            if (report.uxmlFilesVisited == 0)
                EditorGUILayout.HelpBox("No source UXML documents were inspected; this does not certify UI Toolkit references.", MessageType.Warning);
            if (GUILayout.Button("Export NEW JSON report outside Unity project"))
            {
                string file = EditorUtility.SaveFilePanel("New private UXML reference report",
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "hpr-uxml-reference-preflight", "json");
                if (!string.IsNullOrEmpty(file))
                {
                    try { ExportFreshJson(file, report); lastAction = "New private report saved."; }
                    catch (Exception e) { lastAction = "Export rejected: " + e.Message; }
                }
            }
            const int MaxVisible = 80;
            int displayed = Math.Min(MaxVisible, report.findings.Count);
            if (report.findings.Count > displayed)
                EditorGUILayout.HelpBox("Showing first " + displayed + " of " +
                    report.findings.Count + " review entries. Export complete bounded JSON for the rest.",
                    MessageType.Warning);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var group in report.findings.Take(displayed)
                .GroupBy(x => x.uxml, StringComparer.Ordinal))
            {
                EditorGUILayout.LabelField(group.Key + "  (" + group.Count() + " reviews)",
                    EditorStyles.boldLabel);
                if (GUILayout.Button("Select UXML: " + group.Key))
                {
                    var target = AssetDatabase.LoadMainAssetAtPath(group.Key);
                    if (target != null)
                    {
                        Selection.activeObject = target;
                        EditorGUIUtility.PingObject(target);
                    }
                }
                foreach (var finding in group)
                {
                    EditorGUILayout.LabelField(finding.kind + " — line " + finding.line,
                        EditorStyles.miniLabel);
                    EditorGUILayout.LabelField(finding.detail, EditorStyles.wordWrappedLabel);
                    GUILayout.Space(5);
                }
                GUILayout.Space(11);
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
