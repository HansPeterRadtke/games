// Original first-party HPR Playable Director Binding Audit.
// Private Editor-only, non-destructive release safety candidate, NOT PUBLISHED.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;

namespace HPR.PlayableBindingAudit
{
    [Serializable]
    public sealed class BindingFinding
    {
        public string prefab;
        public string director;
        public string output;
        public string category;
        public string details;
    }

    [Serializable]
    public sealed class BindingReport
    {
        public string schema = "hpr-playable-director-binding-audit-v1";
        public string unityVersion;
        public string scannedUtc;
        public string scope = "PlayableDirector components in saved prefab assets under Assets only";
        public string status = "NOT_RUN";
        public int prefabsVisited;
        public int directorsVisited;
        public int outputBindingsVisited;
        public int outputsRequiringTarget;
        public int outputsWithBinding;
        public int outputsWithoutBinding;
        public int outputsWithoutInspectableKey;
        public int outputsNotRequiringTarget;
        public int directorsWithoutPlayableAsset;
        public int reviews;
        public bool incomplete;
        public string limitations = "Static saved prefab PlayableDirector generic output bindings only. Missing bindings may be injected at runtime or intentionally omitted; reported as review, not proven error. Does not inspect scene-only directors, Addressables remapping, ExposedReference values, playable runtime graphs, Timeline clip behavior, supported pipelines or Player builds.";
        public List<BindingFinding> findings = new List<BindingFinding>();
    }

    public static class BindingScanner
    {
        public const int MaximumPrefabs = 2000;
        public const int MaximumDirectors = 20000;
        public const int MaximumOutputs = 80000;
        public const int MaximumFindings = 2000;

        private static void Flag(BindingReport report, string prefab, string director,
            string output, string category, string detail)
        {
            if (report.findings.Count >= MaximumFindings)
            {
                report.incomplete = true;
                return;
            }
            report.reviews++;
            report.findings.Add(new BindingFinding {
                prefab = prefab, director = director, output = output,
                category = category, details = detail
            });
        }

        private static void ScanDirector(PlayableDirector director, string prefab, BindingReport report)
        {
            if (++report.directorsVisited > MaximumDirectors)
            {
                report.incomplete = true;
                return;
            }
            string label = director.gameObject == null ? "(missing GameObject)" : director.gameObject.name;
            var playable = director.playableAsset;
            if (playable == null)
            {
                report.directorsWithoutPlayableAsset++;
                Flag(report, prefab, label, "(no asset)", "DIRECTOR_HAS_NO_PLAYABLE_ASSET",
                    "This director has no assigned playable asset. It may be configured at runtime; check before release.");
                return;
            }
            var outputs = playable.outputs;
            if (outputs == null)
            {
                report.incomplete = true;
                Flag(report, prefab, label, "(outputs)", "INSPECTION_INCOMPLETE",
                    "Playable asset exposes no enumerable outputs; cannot inspect its track bindings.");
                return;
            }
            var seenKeys = new HashSet<UnityEngine.Object>();
            foreach (var output in outputs)
            {
                if (++report.outputBindingsVisited > MaximumOutputs)
                {
                    report.incomplete = true;
                    return;
                }
                string stream = string.IsNullOrEmpty(output.streamName) ? "(unnamed output)" : output.streamName;
                if (output.outputTargetType == null)
                {
                    report.outputsNotRequiringTarget++;
                    continue;
                }
                report.outputsRequiringTarget++;
                if (output.sourceObject == null)
                {
                    report.outputsWithoutInspectableKey++;
                    Flag(report, prefab, label, stream, "UNINSPECTABLE_OUTPUT_KEY",
                        "A typed output has no source object key, so its serialized binding cannot be checked.");
                    continue;
                }
                if (!seenKeys.Add(output.sourceObject))
                    Flag(report, prefab, label, stream, "REUSED_OUTPUT_BINDING_KEY_REVIEW",
                        "More than one typed output shares the same source-object binding key on this playable. Shared bindings may be intentional; verify both outputs receive their intended target.");
                if (report.incomplete) return;
                var bound = director.GetGenericBinding(output.sourceObject);
                if (bound == null)
                {
                    report.outputsWithoutBinding++;
                    Flag(report, prefab, label, stream, "MISSING_TRACK_BINDING_REVIEW",
                        "The saved director has no generic binding for this typed output. This may be assigned at runtime or provided by a scene; verify the intended playback environment.");
                    continue;
                }
                report.outputsWithBinding++;
                // Unity may accept GameObject/component conversion paths that
                // a basic Type check cannot prove. A mismatch is review only.
                if (!output.outputTargetType.IsInstanceOfType(bound))
                    Flag(report, prefab, label, stream, "BINDING_TYPE_REVIEW",
                        "Bound object type " + bound.GetType().Name +
                        " does not directly match required output type " +
                        output.outputTargetType.Name + ". Check Unity's binding conversion in the real Editor before treating this as a defect.");
            }
        }

        public static BindingReport Scan(string folder = "Assets")
        {
            var report = new BindingReport {
                unityVersion = Application.unityVersion,
                scannedUtc = DateTimeOffset.UtcNow.ToString("O")
            };
            if (EditorApplication.isCompiling || string.IsNullOrEmpty(folder) ||
                (folder != "Assets" && !folder.StartsWith("Assets/", StringComparison.Ordinal)) ||
                folder.Contains("..") || folder.Contains("\\") ||
                !AssetDatabase.IsValidFolder(folder))
            {
                report.incomplete = true;
                report.status = "INCOMPLETE";
                return report;
            }
            string[] guids;
            try { guids = AssetDatabase.FindAssets("t:Prefab", new[] { folder }); }
            catch (Exception) { report.incomplete = true; report.status = "INCOMPLETE"; return report; }
            if (guids == null || guids.Length > MaximumPrefabs)
            {
                report.incomplete = true;
                report.status = "INCOMPLETE";
                return report;
            }
            string[] paths;
            try
            {
                paths = guids.Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p => !string.IsNullOrEmpty(p) &&
                        p.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) &&
                        p.StartsWith(folder == "Assets" ? "Assets/" : folder + "/",
                            StringComparison.Ordinal) && !p.Contains("..") && !p.Contains("\\"))
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(p => p, StringComparer.Ordinal).ToArray();
            }
            catch (Exception) { report.incomplete = true; report.status = "INCOMPLETE"; return report; }
            if (paths.Length != guids.Length) report.incomplete = true;
            try
            {
                foreach (var path in paths)
                {
                    bool cancel;
                    try
                    {
                        cancel = EditorUtility.DisplayCancelableProgressBar(
                            "HPR Playable Director Binding Audit", "Inspecting " + path,
                            (float)report.prefabsVisited / Math.Max(paths.Length, 1));
                    }
                    catch (Exception) { report.incomplete = true; break; }
                    if (cancel)
                    {
                        report.incomplete = true;
                        Flag(report, path, "(scan)", "(canceled)", "SCAN_CANCELED",
                            "The user canceled before all prefab assets were inspected.");
                        break;
                    }
                    GameObject loaded = null;
                    try
                    {
                        loaded = PrefabUtility.LoadPrefabContents(path);
                        if (loaded == null) { report.incomplete = true; break; }
                        report.prefabsVisited++;
                        var directors = loaded.GetComponentsInChildren<PlayableDirector>(true);
                        if (directors == null) { report.incomplete = true; break; }
                        foreach (var director in directors)
                        {
                            if (director == null) { report.incomplete = true; break; }
                            ScanDirector(director, path, report);
                            if (report.incomplete) break;
                        }
                    }
                    catch (Exception e)
                    {
                        report.incomplete = true;
                        Flag(report, path, "(prefab)", "(scan)", "INSPECTION_INCOMPLETE",
                            "A native prefab or playable output could not be inspected (" + e.GetType().Name + ").");
                    }
                    finally
                    {
                        if (loaded != null)
                            try { PrefabUtility.UnloadPrefabContents(loaded); }
                            catch (Exception) { report.incomplete = true; }
                    }
                    if (report.incomplete) break;
                }
            }
            finally
            {
                try { EditorUtility.ClearProgressBar(); }
                catch (Exception) { report.incomplete = true; }
            }
            report.status = report.incomplete ? "INCOMPLETE" :
                report.reviews > 0 || report.directorsVisited == 0 ||
                report.outputsRequiringTarget == 0 ? "REVIEW_REQUIRED" :
                "CLEAR_WITH_LIMITS";
            return report;
        }
    }

    public sealed class BindingWindow : EditorWindow
    {
        private BindingReport report;
        private DefaultAsset selectedFolder;
        private Vector2 scroll;
        private string message = "No scan run. Review saved prefab PlayableDirector output bindings without repairs.";
        [MenuItem("Tools/HPR/Playable Director Binding Audit")]
        public static BindingWindow Open()
        {
            var window = GetWindow<BindingWindow>("Playable Bindings");
            window.minSize = new Vector2(790, 520);
            window.Show();
            return window;
        }

        private static void RequireUnlinkedPath(string existingFolder)
        {
            var current = new DirectoryInfo(existingFolder);
            while (current != null)
            {
                if (!current.Exists ||
                    (current.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Choose an ordinary existing unlinked output directory outside the Unity project.");
                current = current.Parent;
            }
        }

        public static void ExportFreshJson(string path, BindingReport report)
        {
            if (report == null || report.status == "NOT_RUN" ||
                string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) ||
                !path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                throw new IOException("Run a scan and choose a new absolute .json file outside the project.");
            string dest = Path.GetFullPath(path);
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            RequireUnlinkedPath(project);
            RequireUnlinkedPath(Path.GetDirectoryName(dest));
            if (dest.Equals(project, StringComparison.OrdinalIgnoreCase) ||
                dest.StartsWith(project + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Reports must not be stored in the Unity project.");
            byte[] bytes = new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(report, true));
            if (bytes.Length > 3 * 1024 * 1024)
                throw new IOException("JSON report exceeded the three-megabyte export cap.");
            using (var file = new FileStream(dest, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                file.Write(bytes, 0, bytes.Length);
        }

        private void OnGUI()
        {
            GUILayout.Space(8);
            GUILayout.Label("HPR PLAYABLE DIRECTOR BINDING AUDIT", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Read-only checks for saved prefab PlayableDirector output bindings. Missing tracks may be intentionally bound at runtime or in other scenes. Nothing is repaired or rewritten.", MessageType.Info);
            selectedFolder = (DefaultAsset)EditorGUILayout.ObjectField("Optional prefab Assets folder",
                selectedFolder, typeof(DefaultAsset), false);
            if (GUILayout.Button("Scan saved prefabs (read-only)", GUILayout.Height(34)))
            {
                string folder = selectedFolder == null ? "Assets" :
                    AssetDatabase.GetAssetPath(selectedFolder);
                report = BindingScanner.Scan(folder);
                message = "Scan outcome: " + report.status;
            }
            if (report == null) { EditorGUILayout.HelpBox(message, MessageType.None); return; }
            EditorGUILayout.HelpBox(message, report.incomplete ? MessageType.Error :
                report.status == "REVIEW_REQUIRED" ? MessageType.Warning : MessageType.Info);
            EditorGUILayout.LabelField("Prefabs: " + report.prefabsVisited +
                "  Directors: " + report.directorsVisited +
                "  Required outputs: " + report.outputsRequiringTarget +
                "  Bound: " + report.outputsWithBinding +
                "  Missing: " + report.outputsWithoutBinding +
                "  Reviews: " + report.reviews);
            if (report.directorsVisited == 0)
                EditorGUILayout.HelpBox("No prefab PlayableDirectors inspected. Scene-only directors are not covered.", MessageType.Warning);
            if (GUILayout.Button("Export NEW private JSON outside project"))
            {
                string dest = EditorUtility.SaveFilePanel("Save new private playable binding report",
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "hpr-playable-binding-audit", "json");
                if (!string.IsNullOrEmpty(dest))
                    try { ExportFreshJson(dest, report); message = "New report saved."; }
                    catch (Exception e) { message = "Export not saved: " + e.Message; }
            }
            const int MaxVisible = 80;
            int shown = Math.Min(MaxVisible, report.findings.Count);
            if (report.findings.Count > shown)
                EditorGUILayout.HelpBox("Showing " + shown + " of " + report.findings.Count +
                    " reviews. Export JSON for the complete bounded findings.", MessageType.Warning);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var group in report.findings.Take(shown).GroupBy(x => x.prefab, StringComparer.Ordinal))
            {
                EditorGUILayout.LabelField(group.Key + " (" + group.Count() + " reviews)", EditorStyles.boldLabel);
                if (GUILayout.Button("Select prefab: " + group.Key))
                {
                    var target = AssetDatabase.LoadMainAssetAtPath(group.Key);
                    if (target != null) { Selection.activeObject = target; EditorGUIUtility.PingObject(target); }
                }
                foreach (var finding in group)
                {
                    EditorGUILayout.LabelField(finding.category + " — " + finding.output, EditorStyles.miniLabel);
                    EditorGUILayout.LabelField(finding.details, EditorStyles.wordWrappedLabel);
                    GUILayout.Space(5);
                }
                GUILayout.Space(12);
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
