// Copyright (c) Multiverse. Private pre-release, all rights reserved.
// Editor-only and read-only: no asset repair, prefab apply, mutation or purge.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HPR.ManagedReferenceRisk
{
    [Serializable]
    public sealed class HprMissingTypeFinding
    {
        public string severity;
        public string code;
        public string assetPath;
        public string hostPath;
        public string hostType;
        public string assemblyName;
        public string namespaceName;
        public string className;
        public string managedReferenceId;
        public string explanation;
    }

    [Serializable]
    public sealed class HprManagedRiskReport
    {
        public string scanner = "HPR Managed Reference Recovery Risk Audit";
        public string unityVersion;
        public string scannedUtc;
        public string scope;
        public string status = "NOT_SCANNED";
        public string limitation = "Saved Assets prefabs and ScriptableObject subassets only. Nested prefab sources must be scanned as separate saved prefab assets; no scene-only or runtime-generated objects, Registry/Packages or automatic recovery. No serialized field contents exported.";
        public int prefabAssetsInspected;
        public int scriptableAssetPathsInspected;
        public int hostsInspected;
        public int missingTypeReferences;
        public int notInspected;
        public List<HprMissingTypeFinding> findings = new List<HprMissingTypeFinding>();
    }

    public static class HprManagedReferenceScanner
    {
        // Bounded scan limits protect large projects from accidental slow scans.
        // A user can select a narrower Assets folder and inspect the remainder.
        private const int MaxPrefabPaths = 1500;
        private const int MaxScriptablePaths = 1500;
        private const int MaxHostObjects = 16000;
        private const int MaxFindings = 10000;
        private const int MaxExportBytes = 2 * 1024 * 1024;

        private static void Add(HprManagedRiskReport r, string severity, string code,
            string path, string hostPath, string hostType, string assembly, string ns,
            string cls, string id, string message)
        {
            if (r.findings.Count >= MaxFindings)
                throw new InvalidOperationException("Finding cap exceeded. Select a narrower folder and rescan.");
            r.findings.Add(new HprMissingTypeFinding
            {
                severity = severity, code = code, assetPath = path, hostPath = hostPath,
                hostType = hostType, assemblyName = assembly, namespaceName = ns,
                className = cls, managedReferenceId = id, explanation = message
            });
        }

        private static string SceneHierarchy(Transform transform)
        {
            var names = new List<string>();
            for (Transform current = transform; current != null; current = current.parent)
                names.Add(current.name + "[" + current.GetSiblingIndex() + "]");
            names.Reverse();
            return string.Join("/", names.ToArray());
        }

        private static void CheckHost(UnityEngine.Object host, string path,
            string hostLabel, HprManagedRiskReport report)
        {
            if (host == null) return;
            report.hostsInspected++;
            if (report.hostsInspected > MaxHostObjects)
                throw new InvalidOperationException("Host cap exceeded. Select an Assets subfolder.");
            try
            {
                if (!UnityEditor.SerializationUtility.HasManagedReferencesWithMissingTypes(host))
                    return;
                var missing = UnityEditor.SerializationUtility.GetManagedReferencesWithMissingTypes(host);
                if (missing == null || missing.Length == 0)
                    throw new InvalidOperationException("Missing type indicated but details were unavailable.");
                foreach (var entry in missing)
                {
                    report.missingTypeReferences++;
                    Add(report, "RISK", "MISSING_SERIALIZED_TYPE", path, hostLabel,
                        host.GetType().FullName, entry.assemblyName ?? "",
                        entry.namespaceName ?? "", entry.className ?? "",
                        entry.referenceId.ToString(),
                        "Unity retained a managed reference whose class could not be resolved. " +
                        "Find the original assembly/class/namespace before editing this asset. " +
                        "Do not clear or auto-replace the missing data.");
                }
            }
            catch (Exception error)
            {
                if (error is InvalidOperationException &&
                    (error.Message.Contains("Finding cap") || error.Message.Contains("Host cap")))
                    throw;
                report.notInspected++;
                Add(report, "UNKNOWN", "HOST_INSPECTION_FAILED", path, hostLabel,
                    host.GetType().FullName, "", "", "", "", error.GetType().Name +
                    " prevented a verified scan of this host; do not treat it as clear.");
            }
        }

        public static HprManagedRiskReport Scan(string folder = "Assets")
        {
            var report = new HprManagedRiskReport
            {
                unityVersion = Application.unityVersion,
                scannedUtc = DateTimeOffset.UtcNow.ToString("O"),
                scope = "Saved prefabs and ScriptableObject assets under " + (folder ?? "(null)")
            };
            try
            {
                if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                    throw new InvalidOperationException("Editor is importing or compiling. Rescan when finished.");
                if (string.IsNullOrEmpty(folder) ||
                    (folder != "Assets" && !folder.StartsWith("Assets/", StringComparison.Ordinal)) ||
                    !AssetDatabase.IsValidFolder(folder))
                    throw new InvalidOperationException("Choose a real saved directory under Assets.");

                var prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { folder });
                var scriptableGuids = AssetDatabase.FindAssets("t:ScriptableObject", new[] { folder });
                if (prefabGuids == null || scriptableGuids == null ||
                    prefabGuids.Length > MaxPrefabPaths || scriptableGuids.Length > MaxScriptablePaths)
                    throw new InvalidOperationException("Asset cap or discovery failure. Select a smaller Assets folder.");

                var prefabPaths = prefabGuids.Select(AssetDatabase.GUIDToAssetPath)
                    .Where(x => !string.IsNullOrEmpty(x)).Distinct(StringComparer.Ordinal)
                    .OrderBy(x => x, StringComparer.Ordinal);
                foreach (string path in prefabPaths)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab == null)
                    {
                        report.notInspected++;
                        Add(report, "UNKNOWN", "PREFAB_NOT_LOADED", path, "", "", "", "", "", "",
                            "Could not inspect prefab. Scan is incomplete.");
                        continue;
                    }
                    report.prefabAssetsInspected++;
                    // Unity's cached Prefab Asset MonoBehaviour can return
                    // FALSE from SerializationUtility.Has... even while
                    // PrefabUtility.Has... reports a missing SerializeReference
                    // class. When flagged, load into an isolated Prefab Mode
                    // Scene, inspect in memory, and always UNLOAD without save.
                    // This avoids the catastrophic false CLEAN result for
                    // a prefab whose missing data is still recoverable.
                    GameObject scanRoot = prefab;
                    bool isolated = false;
                    bool prefabFlagged = false;
                    int previousMissing = report.missingTypeReferences;
                    try
                    {
                        prefabFlagged = PrefabUtility.HasManagedReferencesWithMissingTypes(prefab);
                        if (prefabFlagged)
                        {
                            scanRoot = PrefabUtility.LoadPrefabContents(path);
                            if (scanRoot == null)
                                throw new InvalidOperationException("Missing-type prefab could not be loaded into an isolated scene.");
                            isolated = true;
                        }
                        foreach (var script in scanRoot.GetComponentsInChildren<MonoBehaviour>(true))
                        {
                            if (script == null)
                            {
                                report.notInspected++;
                                Add(report, "UNKNOWN", "MISSING_MONOBEHAVIOUR_SCRIPT", path, "(unknown)",
                                    "", "", "", "", "", "A missing MonoBehaviour script prevents complete inspection.");
                                continue;
                            }
                            CheckHost(script, path, SceneHierarchy(script.transform) +
                                " / " + script.GetType().Name, report);
                        }
                        if (prefabFlagged && report.missingTypeReferences == previousMissing)
                        {
                            report.notInspected++;
                            Add(report, "UNKNOWN", "PREFAB_MISSING_TYPE_DETAILS_UNRESOLVED", path,
                                "(prefab)", "", "", "", "", "",
                                "Unity detected a missing SerializeReference type in this prefab, but " +
                                "the isolated host inspection could not retrieve its class details. " +
                                "Do not edit this asset or consider this scan clear.");
                        }
                    }
                    catch (Exception error)
                    {
                        report.notInspected++;
                        Add(report, "UNKNOWN", "PREFAB_INSPECTION_FAILED", path,
                            "(prefab)", "", "", "", "", "",
                            error.GetType().Name + " prevented verified prefab inspection; do not treat it as clear.");
                    }
                    finally
                    {
                        if (isolated && scanRoot != null)
                            PrefabUtility.UnloadPrefabContents(scanRoot);
                    }
                }

                var scriptablePaths = scriptableGuids.Select(AssetDatabase.GUIDToAssetPath)
                    .Where(x => !string.IsNullOrEmpty(x)).Distinct(StringComparer.Ordinal)
                    .OrderBy(x => x, StringComparer.Ordinal);
                foreach (string path in scriptablePaths)
                {
                    var objects = AssetDatabase.LoadAllAssetsAtPath(path);
                    if (objects == null || objects.Length == 0)
                    {
                        report.notInspected++;
                        Add(report, "UNKNOWN", "SCRIPTABLE_ASSET_NOT_LOADED", path, "", "",
                            "", "", "", "", "Asset could not be loaded; scan incomplete.");
                        continue;
                    }
                    report.scriptableAssetPathsInspected++;
                    foreach (var asset in objects.OfType<ScriptableObject>())
                        CheckHost(asset, path, asset.name + " / " + asset.GetType().Name, report);
                }
                report.status = report.notInspected > 0 ? "INCOMPLETE" :
                    report.missingTypeReferences > 0 ? "RISK" : "CLEAR_WITH_LIMITS";
            }
            catch (Exception error)
            {
                report.notInspected++;
                AddIncompleteSafely(report, error.GetType().Name + ": " + error.Message);
                report.status = "INCOMPLETE";
            }
            return report;
        }

        private static void AddIncompleteSafely(HprManagedRiskReport report, string message)
        {
            // An exceeded report cap must still yield a visible INCOMPLETE
            // status instead of truncating silently or crashing the window.
            if (report.findings.Count >= MaxFindings) report.findings.RemoveAt(report.findings.Count - 1);
            report.findings.Add(new HprMissingTypeFinding
            {
                severity = "UNKNOWN", code = "SCAN_INCOMPLETE",
                explanation = message, assetPath = "", hostPath = ""
            });
        }

        public static void ExportNewJson(string absolutePath, HprManagedRiskReport report)
        {
            if (report == null) throw new ArgumentNullException("report");
            if (string.IsNullOrWhiteSpace(absolutePath) || !Path.IsPathRooted(absolutePath))
                throw new IOException("Select an absolute output path outside the Unity project.");
            string full = Path.GetFullPath(absolutePath);
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            if (full.Equals(projectRoot, StringComparison.OrdinalIgnoreCase) ||
                full.StartsWith(projectRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Reports cannot be created inside the Unity project.");
            string data = JsonUtility.ToJson(report, true);
            if (System.Text.Encoding.UTF8.GetByteCount(data) > MaxExportBytes)
                throw new IOException("Report exceeds export cap. Select a narrower Assets folder.");
            using (var stream = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false)))
                writer.Write(data);
        }
    }

    public sealed class HprManagedReferenceRiskWindow : EditorWindow
    {
        private HprManagedRiskReport report;
        private DefaultAsset selectedFolder;
        private Vector2 scroll;
        private bool showRisks = true;
        private bool showUnknown = true;
        private string statusMessage = "Read-only project inspector. No automatic type changes or data deletion.";

        [MenuItem("Tools/HPR/Managed Reference Recovery Risk Audit")]
        public static HprManagedReferenceRiskWindow Open()
        {
            var window = GetWindow<HprManagedReferenceRiskWindow>("Managed Reference Risk");
            window.minSize = new Vector2(830, 580);
            window.Show();
            return window;
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("HPR MANAGED REFERENCE RECOVERY RISK AUDIT", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Detect missing SerializeReference types before renaming assemblies or changing prefabs. Read-only. Missing data may be recoverable if the original class is restored.", MessageType.Info);
            selectedFolder = (DefaultAsset)EditorGUILayout.ObjectField("Scan folder (optional)",
                selectedFolder, typeof(DefaultAsset), false);
            if (GUILayout.Button("Scan saved prefab and ScriptableObject types", GUILayout.Height(32)))
            {
                string folder = selectedFolder == null ? "Assets" : AssetDatabase.GetAssetPath(selectedFolder);
                report = HprManagedReferenceScanner.Scan(folder);
                statusMessage = "Read-only scan: " + report.status;
            }
            if (report == null)
            {
                EditorGUILayout.HelpBox(statusMessage, MessageType.None);
                return;
            }
            var boxType = report.status == "INCOMPLETE" ? MessageType.Error :
                report.status == "RISK" ? MessageType.Warning : MessageType.Info;
            EditorGUILayout.HelpBox("Result: " + report.status + "  ·  " + report.prefabAssetsInspected +
                " prefabs  ·  " + report.scriptableAssetPathsInspected + " ScriptableObject asset paths  ·  " +
                report.hostsInspected + " inspected hosts  ·  " + report.missingTypeReferences +
                " missing type references  ·  " + report.notInspected + " unverified", boxType);
            EditorGUILayout.LabelField("Scope: " + report.scope, EditorStyles.wordWrappedLabel);
            showRisks = EditorGUILayout.ToggleLeft("Show missing managed types", showRisks);
            showUnknown = EditorGUILayout.ToggleLeft("Show not inspected / partial", showUnknown);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var finding in report.findings)
            {
                bool risk = finding.severity == "RISK";
                if (risk && !showRisks || !risk && !showUnknown) continue;
                EditorGUILayout.LabelField(finding.severity + "  |  " + finding.code, EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Asset: " + finding.assetPath, EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField("Host: " + finding.hostPath, EditorStyles.wordWrappedLabel);
                if (risk)
                {
                    EditorGUILayout.LabelField("Expected: " + finding.assemblyName + " / " +
                        finding.namespaceName + "." + finding.className +
                        "  ·  Reference ID: " + finding.managedReferenceId, EditorStyles.wordWrappedLabel);
                }
                EditorGUILayout.HelpBox(finding.explanation, risk ? MessageType.Warning : MessageType.Error);
                if (!string.IsNullOrEmpty(finding.assetPath) && GUILayout.Button("Locate saved asset"))
                    Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(finding.assetPath);
                EditorGUILayout.Space(10);
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.HelpBox(report.limitation, MessageType.Info);
            if (GUILayout.Button("Export a NEW read-only JSON report outside project", GUILayout.Height(27)))
            {
                string path = EditorUtility.SaveFilePanel("Create new private recovery risk report",
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "hpr-managed-reference-risk", "json");
                if (!string.IsNullOrEmpty(path))
                {
                    try
                    {
                        HprManagedReferenceScanner.ExportNewJson(path, report);
                        statusMessage = "Report created outside project.";
                    }
                    catch (Exception error)
                    {
                        statusMessage = "Export refused: " + error.Message;
                    }
                }
            }
            EditorGUILayout.LabelField(statusMessage, EditorStyles.miniLabel);
        }
    }
}
#endif
