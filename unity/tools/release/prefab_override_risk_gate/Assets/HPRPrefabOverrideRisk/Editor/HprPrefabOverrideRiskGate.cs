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
        public int transformsVisited;
        public int modificationsVisited;
        public int reviews;
        public int instancesWithUncoveredOverrides;
        public int instancesWithStructuralOverrides;
        public int structuralRecordsVisited;
        public int addedComponents;
        public int removedComponents;
        public int addedGameObjects;
        public int removedGameObjects;
        public int indexedCollectionOverrides;
        public bool incomplete;
        public string limitation = "Read-only review of stored property paths, index-based collection overrides and counts of added/removed components and GameObjects. Collection-index and structural overrides may be intentional, not proven defects; runtime results are NOT validated. Default Transform overrides are not treated as errors. No certification of scene overrides, nested override routing, migration, C# refactoring or Player behavior.";
        public List<RiskFinding> findings = new List<RiskFinding>();
    }

    public static class RiskScanner
    {
        public const int MaximumPrefabs = 2000;
        public const int MaximumTransforms = 50000;
        public const int MaximumModifications = 100000;
        public const int MaximumStructuralRecords = 10000;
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

        private static bool HasIndexedCollectionProperty(string property)
        {
            // Unity serializes array/list element overrides by index. A valid
            // indexed property may retarget a different element if the source
            // collection is later reordered; this is a review, not an error.
            if (string.IsNullOrEmpty(property)) return false;
            const string token = "Array.data[";
            int offset = 0;
            while (offset < property.Length)
            {
                int index = property.IndexOf(token, offset, StringComparison.Ordinal);
                if (index < 0) return false;
                int begin = index + token.Length;
                int end = property.IndexOf(']', begin);
                bool boundary = index == 0 || property[index - 1] == '.';
                bool numeric = end > begin;
                if (numeric)
                    for (int k = begin; k < end; ++k)
                        if (property[k] < '0' || property[k] > '9') { numeric = false; break; }
                if (boundary && numeric) return true;
                offset = begin;
            }
            return false;
        }

        private static void ScanInstance(GameObject instance, string assetPath, RiskReport r)
        {
            r.instancesVisited++;
            // Unity separates property modifications from structural changes.
            // Inspect all four official read-only structural lists even if
            // GetPropertyModifications returns valid non-default properties.
            var addedComponents = PrefabUtility.GetAddedComponents(instance);
            var removedComponents = PrefabUtility.GetRemovedComponents(instance);
            var addedObjects = PrefabUtility.GetAddedGameObjects(instance);
            var removedObjects = PrefabUtility.GetRemovedGameObjects(instance);
            if (addedComponents == null || removedComponents == null ||
                addedObjects == null || removedObjects == null)
            {
                r.incomplete = true;
                Flag(r, assetPath, instance.name, "(structural override)",
                    "INSPECTION_INCOMPLETE", "One or more structural override APIs returned no list; the scan cannot certify this prefab.");
                return;
            }
            int addedComponentCount = addedComponents.Count;
            int removedComponentCount = removedComponents.Count;
            int addedObjectCount = addedObjects.Count;
            int removedObjectCount = removedObjects.Count;
            long structural = (long)addedComponentCount + removedComponentCount +
                addedObjectCount + removedObjectCount;
            if (r.structuralRecordsVisited + structural > MaximumStructuralRecords)
            {
                r.incomplete = true;
                Flag(r, assetPath, instance.name, "(structural override)",
                    "SCAN_LIMIT", "The bounded structural override limit was reached; no clear result can be issued.");
                return;
            }
            r.structuralRecordsVisited += (int)structural;
            r.addedComponents += addedComponentCount;
            r.removedComponents += removedComponentCount;
            r.addedGameObjects += addedObjectCount;
            r.removedGameObjects += removedObjectCount;
            if (structural > 0)
            {
                r.instancesWithStructuralOverrides++;
                // Ordinary structural overrides are not errors: the scanner
                // does not know whether this edit was intentional.
                if (addedComponentCount > 0)
                    Flag(r, assetPath, instance.name, "(added components)",
                        "STRUCTURAL_OVERRIDE_REVIEW",
                        addedComponentCount + " added component override(s). These may be intentional; verify the prefab before release.");
                if (removedComponentCount > 0)
                    Flag(r, assetPath, instance.name, "(removed components)",
                        "STRUCTURAL_OVERRIDE_REVIEW",
                        removedComponentCount + " removed component override(s). These may be intentional; verify the prefab before release.");
                if (addedObjectCount > 0)
                    Flag(r, assetPath, instance.name, "(added GameObjects)",
                        "STRUCTURAL_OVERRIDE_REVIEW",
                        addedObjectCount + " added child GameObject override(s). These may be intentional; verify the prefab before release.");
                if (removedObjectCount > 0)
                    Flag(r, assetPath, instance.name, "(removed GameObjects)",
                        "STRUCTURAL_OVERRIDE_REVIEW",
                        removedObjectCount + " removed child GameObject override(s). These may be intentional; verify the prefab before release.");
                if (r.incomplete) return;
            }

            int reviewsBeforeProperties = r.reviews;
            var mods = PrefabUtility.GetPropertyModifications(instance);
            int nonDefaultPropertyRecords = 0;
            if (mods != null)
            {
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
                    // Default Transform/RectTransform overrides are normal.
                    if (PrefabUtility.IsDefaultOverride(mod)) continue;
                    nonDefaultPropertyRecords++;
                    try
                    {
                        var serialized = new SerializedObject(mod.target);
                        if (serialized.FindProperty(prop) == null)
                            Flag(r, assetPath, instance.name, prop, "SUSPECT_UNRESOLVED_PATH",
                                "Unity did not expose the target property path; this may be an unused override or an unsupported serialized property. Review before removal.");
                        else if (HasIndexedCollectionProperty(prop))
                        {
                            r.indexedCollectionOverrides++;
                            Flag(r, assetPath, instance.name, prop, "INDEXED_COLLECTION_OVERRIDE_REVIEW",
                                "This property override follows a collection index. Reordering the source array or list can redirect it to another entry; verify intended identity before release.");
                        }
                    }
                    catch (Exception e)
                    {
                        r.incomplete = true;
                        Flag(r, assetPath, instance.name, prop, "INSPECTION_INCOMPLETE",
                            "Unable to inspect this target using SerializedObject (" + e.GetType().Name + ").");
                    }
                    if (r.incomplete) return;
                }
            }
            // If Unity reports non-default overrides yet no property or
            // structural list explains them, do not silently return clean.
            if (structural == 0 && nonDefaultPropertyRecords == 0 &&
                reviewsBeforeProperties == r.reviews &&
                PrefabUtility.HasPrefabInstanceAnyOverrides(instance, false))
            {
                r.instancesWithUncoveredOverrides++;
                Flag(r, assetPath, instance.name, "(unexplained override)",
                    "OTHER_OVERRIDES_NOT_COVERED",
                    "Unity reports non-default overrides that are absent from the inspected categories; review this prefab in the Inspector.");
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
                        // Very large hierarchies can otherwise repeatedly
                        // inspect nested instances without a bounded traversal.
                        // This bounds processing, not Unity's native array allocation.
                        if (++r.transformsVisited > MaximumTransforms)
                        {
                            r.incomplete = true;
                            Flag(r, path, "(prefab)", "(hierarchy)", "SCAN_LIMIT",
                                "Too many Transform records were visited. The result is incomplete; narrow to a smaller Assets folder.");
                            break;
                        }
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
                "   Transforms: " + report.transformsVisited +
                "   Instances: " + report.instancesVisited +
                "   Property records: " + report.modificationsVisited +
                "   Structural records: " + report.structuralRecordsVisited +
                "   Uncovered instances: " + report.instancesWithUncoveredOverrides +
                "   Reviews: " + report.reviews);
            EditorGUILayout.LabelField("Structural types — components added: " + report.addedComponents +
                ", removed: " + report.removedComponents + "; objects added: " +
                report.addedGameObjects + ", removed: " + report.removedGameObjects +
                "; indexed collection overrides: " + report.indexedCollectionOverrides,
                EditorStyles.miniLabel);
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
