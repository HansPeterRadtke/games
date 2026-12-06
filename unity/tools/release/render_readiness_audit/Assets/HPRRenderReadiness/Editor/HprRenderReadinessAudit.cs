// Copyright (c) Multiverse. Original private pre-release Unity Editor tool.
// Read-only: never reassign shaders/materials or alter a prefab/source asset.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HPR.RenderReadiness
{
    [Serializable]
    public sealed class HprRenderingFinding
    {
        public string severity;
        public string code;
        public string assetPath;
        public string host;
        public string shader;
        public string explanation;
    }

    [Serializable]
    public sealed class HprRenderReadinessReport
    {
        public string schema = "hpr-render-readiness-v1";
        public string status = "NOT_SCANNED";
        public string unityVersion;
        public string scannedUtc;
        public string folder;
        public string pipeline;
        public string limitations = "Read-only saved AssetDatabase materials and prefab Renderers under Assets. No scenes, registry/remote Addressables, ShaderGraph target compilation, shader keyword/variant stripping, real Player GPU support or actual material rendering test. Potential pipeline mismatch is REVIEW, not proof of a broken shader.";
        public int materialPathsInspected;
        public int materialSubassetsInspected;
        public int prefabPathsInspected;
        public int rendererSlotsInspected;
        public int definiteFailures;
        public int reviews;
        public int unverified;
        public List<HprRenderingFinding> findings = new List<HprRenderingFinding>();
    }

    public static class HprRenderReadinessScanner
    {
        public const int MaxMaterialPaths = 1500;
        public const int MaxPrefabPaths = 1500;
        public const int MaxMaterialObjects = 3500;
        public const int MaxRendererSlots = 16000;
        public const int MaxFindings = 4000;
        public const int MaxExportBytes = 2 * 1024 * 1024;

        private static void Add(HprRenderReadinessReport result, string severity,
            string code, string path, string host, string shader, string explanation)
        {
            if (result.findings.Count >= MaxFindings)
                throw new InvalidOperationException("Finding limit reached. Rescan a narrower Assets folder.");
            result.findings.Add(new HprRenderingFinding
            {
                severity = severity, code = code, assetPath = path,
                host = host, shader = shader, explanation = explanation
            });
            if (severity == "ERROR") result.definiteFailures++;
            else if (severity == "REVIEW") result.reviews++;
            else result.unverified++;
        }

        private static string Pipeline()
        {
            var current = GraphicsSettings.currentRenderPipeline;
            if (current == null) return "BUILT_IN";
            string name = current.GetType().Name;
            if (name == "UniversalRenderPipelineAsset") return "URP";
            if (name == "HDRenderPipelineAsset") return "HDRP";
            return "CUSTOM_OR_UNRECOGNIZED_SRP";
        }

        private static string RelativeHierarchy(Transform child)
        {
            var names = new List<string>();
            for (var current = child; current != null; current = current.parent)
                names.Add(current.name + "[" + current.GetSiblingIndex() + "]");
            names.Reverse();
            return string.Join("/", names.ToArray());
        }

        private static bool MightBePipelineMismatch(string shader, string pipeline)
        {
            if (string.IsNullOrEmpty(shader)) return false;
            if ((pipeline == "URP" || pipeline == "HDRP") &&
                (shader == "Standard" || shader == "Standard (Specular setup)" ||
                 shader.StartsWith("Legacy Shaders/", StringComparison.Ordinal)))
                return true;
            if (pipeline == "BUILT_IN" &&
                (shader.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal) ||
                 shader.StartsWith("HDRP/", StringComparison.Ordinal) ||
                 shader.StartsWith("High Definition Render Pipeline/", StringComparison.Ordinal)))
                return true;
            if (pipeline == "URP" &&
                (shader.StartsWith("HDRP/", StringComparison.Ordinal) ||
                 shader.StartsWith("High Definition Render Pipeline/", StringComparison.Ordinal)))
                return true;
            if (pipeline == "HDRP" &&
                shader.StartsWith("Universal Render Pipeline/", StringComparison.Ordinal))
                return true;
            return false;
        }

        public static HprRenderReadinessReport Scan(string folder = "Assets")
        {
            var report = new HprRenderReadinessReport
            {
                unityVersion = Application.unityVersion,
                scannedUtc = DateTimeOffset.UtcNow.ToString("O"),
                folder = folder ?? "(null)",
                pipeline = Pipeline()
            };
            try
            {
                if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                    throw new InvalidOperationException("Editor is compiling or importing; rerun later.");
                if (string.IsNullOrWhiteSpace(folder) ||
                    (folder != "Assets" && !folder.StartsWith("Assets/", StringComparison.Ordinal)) ||
                    !AssetDatabase.IsValidFolder(folder))
                    throw new InvalidOperationException("Select an existing saved folder under Assets.");
                string[] materialGuids = AssetDatabase.FindAssets("t:Material", new[] { folder });
                string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { folder });
                if (materialGuids == null || prefabGuids == null ||
                    materialGuids.Length > MaxMaterialPaths || prefabGuids.Length > MaxPrefabPaths)
                    throw new InvalidOperationException("Scan scope exceeds material/prefab path cap; select a smaller folder.");
                var paths = materialGuids.Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p => !string.IsNullOrEmpty(p)).Distinct(StringComparer.Ordinal)
                    .OrderBy(p => p, StringComparer.Ordinal);
                foreach (string path in paths)
                {
                    report.materialPathsInspected++;
                    var assets = AssetDatabase.LoadAllAssetsAtPath(path);
                    if (assets == null || assets.Length == 0)
                    {
                        Add(report, "UNKNOWN", "MATERIAL_PATH_UNAVAILABLE", path, "", "",
                            "Unity could not load this material-containing asset; inspection incomplete.");
                        continue;
                    }
                    var materials = assets.OfType<Material>().ToArray();
                    if (materials.Length == 0)
                    {
                        Add(report, "UNKNOWN", "MATERIAL_SUBASSET_UNAVAILABLE", path, "", "",
                            "AssetDatabase matched a material but did not load a Material object.");
                        continue;
                    }
                    foreach (var material in materials)
                    {
                        if (++report.materialSubassetsInspected > MaxMaterialObjects)
                            throw new InvalidOperationException("Loaded material object limit exceeded.");
                        var shader = material.shader;
                        string shaderName = shader == null ? "" : shader.name;
                        if (shader == null || shaderName == "Hidden/InternalErrorShader")
                            Add(report, "ERROR", "BROKEN_SHADER_REFERENCE", path, material.name,
                                shaderName, "Unity returned no shader or its explicit error placeholder. " +
                                "Review the original shader asset and supported render pipeline before changing this material.");
                        else if (MightBePipelineMismatch(shaderName, report.pipeline))
                            Add(report, "REVIEW", "POTENTIAL_PIPELINE_SHADER_MISMATCH", path,
                                material.name, shaderName, "This known shader family is usually associated with " +
                                "another render pipeline. It may have a compatible fallback; confirm in scene and Player.");
                        // isSupported is device-specific and build variants may
                        // be stripped. Never infer Player compatibility from it.
                    }
                }
                var prefabs = prefabGuids.Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p => !string.IsNullOrEmpty(p)).Distinct(StringComparer.Ordinal)
                    .OrderBy(p => p, StringComparer.Ordinal);
                foreach (string path in prefabs)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab == null)
                    {
                        Add(report, "UNKNOWN", "PREFAB_UNAVAILABLE", path, "", "",
                            "Unity could not load a saved prefab; inspection incomplete.");
                        continue;
                    }
                    report.prefabPathsInspected++;
                    foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
                    {
                        if (renderer == null) continue;
                        var materials = renderer.sharedMaterials;
                        if (materials == null)
                        {
                            Add(report, "UNKNOWN", "RENDERER_MATERIALS_UNAVAILABLE", path,
                                RelativeHierarchy(renderer.transform), "", "Renderer materials could not be read.");
                            continue;
                        }
                        for (int i = 0; i < materials.Length; i++)
                        {
                            if (++report.rendererSlotsInspected > MaxRendererSlots)
                                throw new InvalidOperationException("Renderer slot cap exceeded; narrow the folder.");
                            if (materials[i] == null)
                                Add(report, "REVIEW", "EMPTY_RENDERER_MATERIAL_SLOT", path,
                                    RelativeHierarchy(renderer.transform) + "/Slot " + i, "",
                                    "The saved Renderer references no Material in this slot. An empty slot may be intentional; check the real mesh and scene before changing it.");
                        }
                    }
                }
                if (report.materialSubassetsInspected == 0 && report.rendererSlotsInspected == 0)
                    Add(report, "REVIEW", "NO_RENDERING_ASSETS_IN_SCOPE", folder, "", "",
                        "No saved Material or Renderer slot inspected. This is not proof the project has none.");
                report.status = report.unverified > 0 ? "INCOMPLETE" :
                    report.definiteFailures > 0 ? "ERRORS_FOUND" :
                    report.reviews > 0 ? "REVIEW_REQUIRED" : "CLEAR_WITH_LIMITS";
            }
            catch (Exception error)
            {
                // Preserve previous evidence and avoid representing partial
                // scans as clean, including when finding capacity is exceeded.
                if (report.findings.Count >= MaxFindings) report.findings.RemoveAt(report.findings.Count - 1);
                report.findings.Add(new HprRenderingFinding
                {
                    severity = "UNKNOWN", code = "SCAN_INCOMPLETE", assetPath = folder ?? "",
                    explanation = error.GetType().Name + ": " + error.Message
                });
                report.unverified++;
                report.status = "INCOMPLETE";
            }
            return report;
        }

        private static void RequireOrdinaryDirectory(string folder)
        {
            for (var directory = new DirectoryInfo(folder); directory != null; directory = directory.Parent)
                if (!directory.Exists || (directory.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Choose existing ordinary directories, not a linked directory.");
        }

        public static void ExportFreshJson(string path, HprRenderReadinessReport report)
        {
            if (report == null || report.status == "NOT_SCANNED")
                throw new InvalidOperationException("Run an actual scan first.");
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) ||
                !path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                throw new IOException("Choose a new absolute JSON report path.");
            string full = Path.GetFullPath(path);
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            // A lexical outside-project check alone accepts a directory
            // symlink that redirects the write back into Assets.
            RequireOrdinaryDirectory(project);
            RequireOrdinaryDirectory(Path.GetDirectoryName(full));
            if (full.Equals(project, StringComparison.OrdinalIgnoreCase) ||
                full.StartsWith(project + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Reports cannot be written into this Unity project.");
            var bytes = new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(report, true));
            if (bytes.Length > MaxExportBytes)
                throw new IOException("Report is too large; narrow the Assets folder.");
            using (var output = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                output.Write(bytes, 0, bytes.Length);
        }
    }

    public sealed class HprRenderReadinessWindow : EditorWindow
    {
        private DefaultAsset folder;
        private HprRenderReadinessReport report;
        private Vector2 scroll;
        private string message = "No scan has run. This is read-only.";

        [MenuItem("Tools/HPR/Rendering Readiness Audit")]
        public static HprRenderReadinessWindow Open()
        {
            var w = GetWindow<HprRenderReadinessWindow>("Rendering Readiness");
            w.minSize = new Vector2(850, 615);
            w.Show(); return w;
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("HPR RENDERING READINESS AUDIT", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Detect broken saved shader references and review possible pipeline mismatches or empty prefab material slots. No conversion or automatic fixes. Shader variant problems can remain in Player builds even if this check is clear.", MessageType.Info);
            folder = (DefaultAsset)EditorGUILayout.ObjectField("Optional Assets folder", folder, typeof(DefaultAsset), false);
            if (GUILayout.Button("Scan saved Materials + prefab Renderers (read-only)", GUILayout.Height(32)))
            {
                string scope = folder == null ? "Assets" : AssetDatabase.GetAssetPath(folder);
                report = HprRenderReadinessScanner.Scan(scope);
                message = "Read-only scan complete: " + report.status;
            }
            if (report == null) { EditorGUILayout.HelpBox(message, MessageType.None); return; }
            var type = report.status == "INCOMPLETE" || report.status == "ERRORS_FOUND" ? MessageType.Error :
                report.status == "REVIEW_REQUIRED" ? MessageType.Warning : MessageType.Info;
            EditorGUILayout.HelpBox("Result: " + report.status + " | Pipeline: " + report.pipeline +
                " | Materials: " + report.materialSubassetsInspected + " | Prefabs: " + report.prefabPathsInspected +
                " | Broken shaders: " + report.definiteFailures + " | Reviews: " + report.reviews +
                " | Unverified: " + report.unverified, type);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var issue in report.findings)
            {
                EditorGUILayout.LabelField(issue.severity + ": " + issue.code, EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Asset: " + issue.assetPath + " | Host: " + issue.host,
                    EditorStyles.wordWrappedLabel);
                if (!string.IsNullOrEmpty(issue.shader))
                    EditorGUILayout.LabelField("Shader: " + issue.shader, EditorStyles.wordWrappedLabel);
                EditorGUILayout.HelpBox(issue.explanation,
                    issue.severity == "ERROR" ? MessageType.Error :
                    issue.severity == "UNKNOWN" ? MessageType.Warning : MessageType.Info);
                if (GUILayout.Button("Select affected saved asset", GUILayout.Width(210)))
                    Selection.activeObject = AssetDatabase.LoadMainAssetAtPath(issue.assetPath);
                EditorGUILayout.Space(10);
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.HelpBox(report.limitations, MessageType.Info);
            if (GUILayout.Button("Export a NEW JSON report outside project", GUILayout.Height(28)))
            {
                string selected = EditorUtility.SaveFilePanel("Create new private rendering check",
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "hpr-render-readiness", "json");
                if (!string.IsNullOrEmpty(selected))
                {
                    try { HprRenderReadinessScanner.ExportFreshJson(selected, report); message = "New report saved."; }
                    catch (Exception error) { message = "Export refused: " + error.Message; }
                }
            }
            EditorGUILayout.LabelField(message, EditorStyles.miniLabel);
        }
    }
}
#endif
