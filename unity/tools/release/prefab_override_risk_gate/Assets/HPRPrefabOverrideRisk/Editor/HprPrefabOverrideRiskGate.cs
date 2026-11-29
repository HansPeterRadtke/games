// HPR original private Prefab Override Risk Gate. First-party, Editor-only.
// A read-only, conservative review of stored overrides in prefab assets.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HPR.PrefabOverrideRisk
{
    [Serializable]
    public sealed class RiskFinding
    {
        public string prefab;
        public string objectPath;
        public string property;
        public string kind;
        public string detail;
    }

    [Serializable]
    public sealed class RiskReport
    {
        public string schema = "hpr-prefab-override-risk-v1";
        public string unityVersion;
        public string scannedUtc;
        public string scope = "Prefab assets under Assets/ only; not scene instances or runtime changes";
        public string status = "NOT_RUN";
        public int prefabsVisited;
        public int instancesVisited;
        public int modificationsVisited;
        public int reviews;
        public int instancesWithUncoveredOverrides;
        public bool incomplete;
        public string limitation = "Conservative, read-only check of stored prefab override target/property paths. Added/removed component and GameObject overrides are not inspected; they are marked for review if Unity reports non-default overrides without property records. Default Transform overrides and modifications without inspectable targets are not diagnosed as runtime failures. Does not prove scene overrides, C# refactor compatibility, prefab merge correctness, or live Player results.";
        public List<RiskFinding> findings = new List<RiskFinding>();
    }

    public static class RiskScanner
    {
        public const int MaximumPrefabs = 2000;
        public const int MaximumModifications = 100000;
        public const int MaximumFindings = 2000;
        private static void Flag(RiskReport r, string prefab, string objectPath,
            string property, string kind, string detail)
        {
            // Reaching an output bound is not a clean report, even when the
            // bounded findings do not include every affected object.
            if (r.findings.Count >= MaximumFindings)
            {
                r.incomplete = true;
                return;
            }
            r.findings.Add(new RiskFinding { prefab = prefab, objectPath = objectPath,
                property = property, kind = kind, detail = detail });
            r.reviews++;
        }

        private static void ScanInstance(GameObject instance, string assetPath, RiskReport r)
        {
            r.instancesVisited++;
            var mods = PrefabUtility.GetPropertyModifications(instance);
            // Unity explicitly allows null here, even though it may report
            // non-default overrides of a different kind on the same instance.
            // Never infer an absence of ALL overrides from an empty property list.
            if (mods == null || mods.Length == 0)
            {
                if (PrefabUtility.HasPrefabInstanceAnyOverrides(instance, false))
                {
                    r.instancesWithUncoveredOverrides++;
                    Flag(r, assetPath, instance.name, "(other override)",
                        "OTHER_OVERRIDES_NOT_COVERED",
                        "Unity reports non-default overrides but exposes no property modification records. Added/removed objects or components are outside this scanner; review this prefab in the Inspector.");
                }
                return;
            }
            int nonDefaultPropertyRecords = 0;
            foreach (var mod in mods)
            {
                if (++r.modificationsVisited > MaximumModifications)
                {
                    r.incomplete = true;
                    return;
                }
                if (mod == null)
                {
                    Flag(r, assetPath, instance.name, "(unknown)", "SUSPECT_OVERRIDE",
                        "Null serialized override record; review source prefab in Inspector.");
                    continue;
                }
                string prop = mod.propertyPath ?? "";
                if (mod.target == null)
                {
                    Flag(r, assetPath, instance.name, prop, "SUSPECT_MISSING_TARGET",
                        "The stored override target could not be resolved by this Editor; verify the parent prefab and intended override.");
                    continue;
                }
                if (string.IsNullOrEmpty(prop))
                {
                    Flag(r, assetPath, instance.name, "(empty)", "SUSPECT_EMPTY_PATH",
                        "An override has no property path; inspect the parent prefab before changing anything.");
                    continue;
                }
                // Default Transform/RectTransform overrides are a normal Unity
                // construct. They are not used as evidence of a stale edit.
                if (PrefabUtility.IsDefaultOverride(mod)) continue;
                nonDefaultPropertyRecords++;
                try
                {
                    var serialized = new SerializedObject(mod.target);
                    if (serialized.FindProperty(prop) == null)
                        Flag(r, assetPath, instance.name, prop, "SUSPECT_UNRESOLVED_PATH",
                            "Unity did not expose the target property path; this may be an unused override or an unsupported serialized property. Review before removal.");
                }
                catch (Exception e)
                {
                    r.incomplete = true;
                    Flag(r, assetPath, instance.name, prop, "INSPECTION_INCOMPLETE",
                        "Unable to inspect this target using SerializedObject (" + e.GetType().Name + ").");
                }
                if (r.incomplete) return;
            }
            if (nonDefaultPropertyRecords == 0 &&
                PrefabUtility.HasPrefabInstanceAnyOverrides(instance, false))
            {
                r.instancesWithUncoveredOverrides++;
                Flag(r, assetPath, instance.name, "(other override)",
                    "OTHER_OVERRIDES_NOT_COVERED",
                    "Only default property records were inspectable, but Unity reports non-default overrides. Inspect added/removed objects and components separately.");
            }
        }

        public static RiskReport Scan(string folder = "Assets")
        {
            var r = new RiskReport { unityVersion = Application.unityVersion,
                scannedUtc = DateTimeOffset.UtcNow.ToString("O") };
            if (EditorApplication.isCompiling || string.IsNullOrEmpty(folder) ||
                (folder != "Assets" && !folder.StartsWith("Assets/", StringComparison.Ordinal)) ||
                folder.Contains("..") || !AssetDatabase.IsValidFolder(folder))
            {
                r.incomplete = true;
                r.status = "INCOMPLETE";
                return r;
            }
            string[] guids;
            try { guids = AssetDatabase.FindAssets("t:Prefab", new [] { folder }); }
            catch (Exception) { r.incomplete = true; r.status = "INCOMPLETE"; return r; }
            if (guids == null || guids.Length > MaximumPrefabs)
            {
                r.incomplete = true;
                r.status = "INCOMPLETE";
                return r;
            }
            string[] paths;
            try
            {
                paths = guids.Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p => !string.IsNullOrEmpty(p) &&
                        p.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) &&
                        (p.StartsWith(folder + "/", StringComparison.Ordinal) || folder == "Assets" &&
                            p.StartsWith("Assets/", StringComparison.Ordinal)) &&
                        !p.Contains("..") && !p.Contains("\\"))
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(p => p, StringComparer.Ordinal).ToArray();
            }
            catch (Exception) { r.incomplete = true; r.status = "INCOMPLETE"; return r; }
            // Missing, duplicate, escaped or unresolvable GUIDs do not pass.
            if (paths.Length != guids.Length) r.incomplete = true;
            try
            {
                foreach (var path in paths)
                {
                    // The preview scene may take time to load in a large
                    // customer project. Cancellation is a declared INCOMPLETE
                    // scan, never a clean empty result.
                    bool cancel;
                    try
                    {
                        cancel = EditorUtility.DisplayCancelableProgressBar(
                            "HPR Prefab Override Risk Gate", "Reviewing " + path,
                            (float)r.prefabsVisited / Math.Max(paths.Length, 1));
                    }
                    catch (Exception)
                    {
                        r.incomplete = true;
                        break;
                    }
                    if (cancel)
                    {
                        r.incomplete = true;
                        Flag(r, path, "(scan)", "(cancelled)", "SCAN_CANCELLED",
                            "The scan was canceled; results are incomplete and must not be treated as clear.");
                        break;
                    }
                    GameObject loaded = null;
                try
                {
                    loaded = PrefabUtility.LoadPrefabContents(path);
                    if (loaded == null) { r.incomplete = true; continue; }
                    r.prefabsVisited++;
                    // Nested prefab instance roots and variant bases are both
                    // represented in a loaded prefab's preview scene.
                    foreach (var transform in loaded.GetComponentsInChildren<Transform>(true))
                    {
                        if (transform == null) { r.incomplete = true; continue; }
                        var candidate = transform.gameObject;
                        if (PrefabUtility.IsAnyPrefabInstanceRoot(candidate))
                            ScanInstance(candidate, path, r);
                        if (r.incomplete) break;
                    }
                }
                catch (Exception e)
                {
                    r.incomplete = true;
                    Flag(r, path, "(prefab)", "(scan)", "INSPECTION_INCOMPLETE",
                        "Prefab could not be examined (" + e.GetType().Name + ").");
                }
                finally
                {
                    if (loaded != null)
                    {
                        try { PrefabUtility.UnloadPrefabContents(loaded); }
                        catch (Exception) { r.incomplete = true; }
                    }
                }
                    if (r.incomplete) break;
                }
            }
            finally
            {
                try { EditorUtility.ClearProgressBar(); }
                catch (Exception) { r.incomplete = true; }
            }
            r.status = r.incomplete ? "INCOMPLETE" :
                (r.reviews > 0 || r.prefabsVisited == 0 || r.instancesVisited == 0) ?
                "REVIEW_REQUIRED" : "CLEAR_WITH_LIMITS";
            return r;
        }
    }

    public sealed class RiskWindow : EditorWindow
    {
        private RiskReport report;
        private DefaultAsset folder;
        private Vector2 scroll;
        private string feedback = "Choose a folder or scan saved prefab assets under Assets/.";

        [MenuItem("Tools/HPR/Prefab Override Risk Gate")]
        public static RiskWindow Open()
        {
            var window = GetWindow<RiskWindow>("Prefab Override Risk");
            window.minSize = new Vector2(710, 460);
            window.Show();
            return window;
        }

        // Output creation must never follow a linked directory into Assets.
        // Resolve-free refusal is intentional on older Unity Mono runtimes:
        // a symlink/reparse point anywhere in either path makes the project
        // boundary uncertain, so exporting fails instead of guessing.
        private static void RequireUnlinkedDirectories(string absoluteDirectory)
        {
            var current = new DirectoryInfo(absoluteDirectory);
            while (current != null)
            {
                if (!current.Exists ||
                    (current.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Report path has a missing or linked directory; choose an ordinary existing folder.");
                current = current.Parent;
            }
        }

        public static void ExportFreshJson(string filename, RiskReport result)
        {
            if (result == null || result.status == "NOT_RUN" ||
                string.IsNullOrWhiteSpace(filename) || !Path.IsPathRooted(filename) ||
                !filename.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                throw new IOException("Choose a new absolute JSON filename after running the scan.");
            string target = Path.GetFullPath(filename);
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            // Comparing strings alone is not enough: an output folder can
            // link into Assets, or the project itself can be a linked alias.
            RequireUnlinkedDirectories(project);
            RequireUnlinkedDirectories(Path.GetDirectoryName(target));
            if (target.Equals(project, StringComparison.OrdinalIgnoreCase) ||
                target.StartsWith(project + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
                throw new IOException("Reports must be outside the Unity project.");
            byte[] body = new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(result, true));
            if (body.Length > 2 * 1024 * 1024)
                throw new IOException("Report exceeds the two-megabyte export limit.");
            using (var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                output.Write(body, 0, body.Length);
        }

        private void OnGUI()
        {
            GUILayout.Space(7);
            GUILayout.Label("HPR PREFAB OVERRIDE RISK GATE", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Review potentially stale prefab/variant property overrides. Read-only. A warning is not proof that a prefab is broken. Scene instances and runtime behavior are not inspected.", MessageType.Info);
            folder = (DefaultAsset)EditorGUILayout.ObjectField("Optional Assets folder", folder, typeof(DefaultAsset), false);
            if (GUILayout.Button("Scan saved prefab overrides (read-only)", GUILayout.Height(34)))
            {
                string path = folder == null ? "Assets" : AssetDatabase.GetAssetPath(folder);
                report = RiskScanner.Scan(path);
                feedback = "Scan result: " + report.status;
            }
            if (report == null) { EditorGUILayout.HelpBox(feedback, MessageType.None); return; }
            EditorGUILayout.HelpBox(feedback, report.incomplete ? MessageType.Error :
                report.status == "REVIEW_REQUIRED" ? MessageType.Warning : MessageType.Info);
            EditorGUILayout.LabelField("Prefabs: " + report.prefabsVisited +
                "   Instances: " + report.instancesVisited +
                "   Property records: " + report.modificationsVisited +
                "   Uncovered instances: " + report.instancesWithUncoveredOverrides +
                "   Reviews: " + report.reviews);
            if (report.instancesVisited == 0)
                EditorGUILayout.HelpBox("No prefab instance roots or variant roots were inspected in the selected scope. This does NOT certify override safety.", MessageType.Warning);
            if (GUILayout.Button("Export NEW JSON report outside this project"))
            {
                string path = EditorUtility.SaveFilePanel("New private prefab override report",
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "hpr-prefab-override-risk", "json");
                if (!string.IsNullOrEmpty(path))
                {
                    try { ExportFreshJson(path, report); feedback = "New report saved."; }
                    catch (Exception e) { feedback = "Export not saved: " + e.Message; }
                }
            }
            if (report.findings.Count == 0)
                EditorGUILayout.HelpBox(report.instancesVisited == 0 ?
                    "No instance/variant override coverage in this scan." :
                    "No suspicious property paths found in the checked instances. This is not a full prefab release certification.",
                    MessageType.Info);
            const int MaxVisibleFindings = 80;
            int visible = Math.Min(MaxVisibleFindings, report.findings.Count);
            if (report.findings.Count > visible)
                EditorGUILayout.HelpBox("Showing the first " + visible + " of " +
                    report.findings.Count + " review entries. Export JSON to inspect all findings.",
                    MessageType.Warning);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            // Group entries by prefab so a large project is not dominated by
            // repeated navigation buttons and long unbroken identifier rows.
            foreach (var group in report.findings.Take(visible)
                .GroupBy(f => f.prefab, StringComparer.Ordinal))
            {
                EditorGUILayout.LabelField(group.Key + "  (" + group.Count() + " reviews)",
                    EditorStyles.boldLabel);
                if (GUILayout.Button("Select prefab: " + group.Key))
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
                    EditorGUILayout.LabelField(finding.kind + " — " + finding.property,
                        EditorStyles.miniLabel);
                    EditorGUILayout.LabelField(finding.detail, EditorStyles.wordWrappedLabel);
                    GUILayout.Space(4);
                }
                GUILayout.Space(10);
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
