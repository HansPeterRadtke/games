#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEditor.Presets;
using UnityEngine;

namespace HPR.ImportPresetReview
{
    [Serializable] public sealed class PresetDifference
    {
        public string asset, guid, property, label, actual, expected, preset;
        public int matchedPresets;
    }
    [Serializable] public sealed class PresetReviewWarning
    {
        public string asset, property, firstPreset, firstValue, winningPreset, winningValue, message;
    }

    [Serializable] public sealed class PresetReviewReport
    {
        public string status = "INCOMPLETE", reason, folder, unityVersion, activeTarget;
        public int inspectedTextures, matchedTextures, unmatchedTextures, comparedFields, unexaminedFields;
        public List<PresetDifference> differences = new List<PresetDifference>();
        public List<PresetReviewWarning> warnings = new List<PresetReviewWarning>();
    }

    [Serializable] public sealed class PresetCopyReport
    {
        public string schema = "hpr.import-preset-review.v1";
        public string status, reason, folder, unityVersion, activeTarget, filter;
        public int inspectedTextures, matchedTextures, unmatchedTextures, comparedFields, unexaminedFields;
        public int totalDifferences, includedDifferences, totalWarnings, includedWarnings;
        public List<PresetDifference> differences = new List<PresetDifference>();
        public List<PresetReviewWarning> warnings = new List<PresetReviewWarning>();
    }

    // Inspect existing imported texture settings, never apply a preset.
    public static class HprPresetReview
    {
        const int MaxPaths = 20000, MaxTextures = 5000, MaxRows = 50000, MaxFields = 200000;
        public static bool Stable => !EditorApplication.isCompiling && !EditorApplication.isUpdating &&
            !EditorApplication.isPlayingOrWillChangePlaymode;
        sealed class Expected
        {
            public PropertyModification modification;
            public string preset;
        }

        public static bool InScope(string folder)
        {
            return !string.IsNullOrEmpty(folder) &&
                (folder == "Assets" || folder.StartsWith("Assets/", StringComparison.Ordinal)) &&
                !folder.Contains("\\") && folder.Split('/').All(p => p.Length != 0 && p != "." && p != "..") &&
                AssetDatabase.IsValidFolder(folder);
        }

        static string CheckedPath(UnityEngine.Object asset)
        {
            string path = AssetDatabase.GetAssetPath(asset);
            string guid = AssetDatabase.AssetPathToGUID(path);
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(guid) ||
                AssetDatabase.GUIDToAssetPath(guid) != path || !EditorUtility.IsPersistent(asset) ||
                EditorUtility.IsDirty(asset))
                throw new InvalidOperationException("Use an imported, saved asset or preset.");
            return path;
        }

        static bool Excluded(string field, string[] exclusions)
        {
            return exclusions.Any(p => field == p || field.StartsWith(p + ".", StringComparison.Ordinal));
        }

        static bool Scalar(SerializedProperty property, PropertyModification modification, out string actual, out string expected)
        {
            actual = expected = null;
            // Do not infer platform array slots, references, floating-point, strings
            // or compound-property semantics from a serialization fragment.
            if (property == null || modification.objectReference != null ||
                modification.propertyPath.Contains(".Array.") || modification.propertyPath.Contains("[") ||
                property.isArray || property.hasChildren) return false;
            if (!long.TryParse(modification.value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long wanted))
                return false;
            long observed;
            switch (property.propertyType)
            {
                case SerializedPropertyType.Boolean:
                    if (wanted != 0 && wanted != 1) return false;
                    observed = property.boolValue ? 1 : 0; break;
                case SerializedPropertyType.Integer: observed = property.longValue; break;
                case SerializedPropertyType.Enum: observed = property.intValue; break;
                default: return false;
            }
            actual = observed.ToString(CultureInfo.InvariantCulture);
            expected = wanted.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        static void Inspect(TextureImporter importer, string path, PresetReviewReport report)
        {
            if (CheckedPath(importer) != path) throw new InvalidOperationException("Importer identity changed.");
            var presets = Preset.GetDefaultPresetsForObject(importer);
            if (presets == null) throw new InvalidOperationException("Native matching preset list unavailable.");
            report.inspectedTextures++;
            if (presets.Length == 0) { report.unmatchedTextures++; return; }
            report.matchedTextures++;
            if (presets.Length > 256) throw new InvalidOperationException("Too many matching presets for one texture.");
            var expected = new Dictionary<string, Expected>(StringComparer.Ordinal);
            var firstSeen = new Dictionary<string, Expected>(StringComparer.Ordinal);
            foreach (var preset in presets)
            {
                if (preset == null || !preset.IsValid() || !preset.CanBeAppliedTo(importer))
                    throw new InvalidOperationException("Invalid matching preset at " + path);
                string source = CheckedPath(preset);
                var exclusions = preset.excludedProperties;
                var modifications = preset.PropertyModifications;
                if (exclusions == null || modifications == null ||
                    exclusions.Any(string.IsNullOrEmpty) || modifications.Length > 4096)
                    throw new InvalidOperationException("Unverified preset property list: " + source);
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var mod in modifications)
                {
                    if (mod == null || string.IsNullOrEmpty(mod.propertyPath) || !seen.Add(mod.propertyPath))
                        throw new InvalidOperationException("Ambiguous native preset property: " + source);
                    if (Excluded(mod.propertyPath, exclusions)) continue;
                    if (firstSeen.TryGetValue(mod.propertyPath, out var first) &&
                        first.modification.value != mod.value)
                    {
                        report.warnings.Add(new PresetReviewWarning {
                            asset = path, property = mod.propertyPath, firstPreset = first.preset,
                            firstValue = first.modification.value, winningPreset = source, winningValue = mod.value,
                            message = "Multiple matching default presets assign different values. Unity's native matching order still determines the winning preset; review this overlap before assuming the final value is intentional."
                        });
                    }
                    if (!firstSeen.ContainsKey(mod.propertyPath))
                        firstSeen[mod.propertyPath] = new Expected { modification = mod, preset = source };
                    expected[mod.propertyPath] = new Expected { modification = mod, preset = source };
                }
            }

            // Native matching determines precedence. The last matching preset
            // that does not exclude this exact scalar supplies its expected value.
            using (var serialized = new SerializedObject(importer))
            {
                foreach (var pair in expected.OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    if (report.comparedFields + report.unexaminedFields >= MaxFields)
                        throw new InvalidOperationException("Property budget exceeded; choose a smaller folder.");
                    var property = serialized.FindProperty(pair.Key);
                    if (!Scalar(property, pair.Value.modification, out var actual, out var desired))
                    { report.unexaminedFields++; continue; }
                    report.comparedFields++;
                    if (actual == desired) continue;
                    if (report.differences.Count >= MaxRows)
                        throw new InvalidOperationException("Result budget exceeded; choose a smaller folder.");
                    report.differences.Add(new PresetDifference {
                        asset = path, guid = AssetDatabase.AssetPathToGUID(path), property = pair.Key,
                        label = property.displayName, actual = actual, expected = desired,
                        preset = pair.Value.preset, matchedPresets = presets.Length
                    });
                }
            }
        }

        public const int MaxCopyRows = 1000, MaxCopyCharacters = 2000000;

        public static bool MatchesFilter(PresetDifference row, string filter)
        {
            return string.IsNullOrEmpty(filter) ||
                (row.asset+" "+row.property+" "+row.label+" "+row.preset).IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0;
        }

        public static bool MatchesFilter(PresetReviewWarning row, string filter)
        {
            return string.IsNullOrEmpty(filter) ||
                (row.asset+" "+row.property+" "+row.firstPreset+" "+row.firstValue+" "+
                 row.winningPreset+" "+row.winningValue+" "+row.message).IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0;
        }

        // The text is a bounded current observation, never a partial or stale
        // clipboard payload. The same predicate serves UI and copied rows.
        public static bool TryBuildCopy(PresetReviewReport snapshot, string filter,
            out string output, out string reason, Func<int,int,bool> cancel = null)
        {
            output = null;
            reason = "Run a fresh inspection before copying.";
            if (snapshot == null || snapshot.status == "INCOMPLETE" || !Stable) return false;
            var fresh = Scan(snapshot.folder, cancel);
            if (fresh.status == "INCOMPLETE" || JsonUtility.ToJson(fresh) != JsonUtility.ToJson(snapshot))
            { reason = "Inspection interrupted or result changed; inspect again."; return false; }
            var rows = fresh.differences.Where(r => MatchesFilter(r, filter)).Take(MaxCopyRows+1).ToList();
            if (rows.Count > MaxCopyRows)
            { reason = "More than "+MaxCopyRows+" filtered differences; narrow the filter or folder. Nothing copied."; return false; }
            var warnings = fresh.warnings.Where(r => MatchesFilter(r, filter)).ToList();
            var payload = new PresetCopyReport {
                status=fresh.status, reason=fresh.reason, folder=fresh.folder, unityVersion=fresh.unityVersion,
                activeTarget=fresh.activeTarget, filter=filter??"", inspectedTextures=fresh.inspectedTextures,
                matchedTextures=fresh.matchedTextures, unmatchedTextures=fresh.unmatchedTextures,
                comparedFields=fresh.comparedFields, unexaminedFields=fresh.unexaminedFields,
                totalDifferences=fresh.differences.Count, includedDifferences=rows.Count,
                totalWarnings=fresh.warnings.Count, includedWarnings=warnings.Count,
                differences=rows, warnings=warnings
            };
            string text = JsonUtility.ToJson(payload, true);
            if (text.Length > MaxCopyCharacters)
            { reason = "Report exceeds the clipboard text limit; narrow the filter or folder. Nothing copied."; return false; }
            output = text;
            reason = "Copied "+rows.Count+" of "+fresh.differences.Count+" differences and "+warnings.Count+" filtered review warnings as JSON.";
            return true;
        }

        public static PresetReviewReport Scan(string folder, Func<int,int,bool> cancel = null)
        {
            var report = new PresetReviewReport {
                folder = folder, unityVersion = Application.unityVersion,
                activeTarget = EditorUserBuildSettings.activeBuildTarget.ToString()
            };
            try
            {
                if (!Stable || !InScope(folder)) throw new InvalidOperationException("Choose a saved Assets folder in stable Edit Mode.");
                var paths = AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith(folder + "/", StringComparison.Ordinal))
                    .OrderBy(p => p, StringComparer.Ordinal).Take(MaxPaths + 1).ToArray();
                if (paths.Length > MaxPaths) throw new InvalidOperationException("Folder exceeds path budget; choose a smaller folder.");
                for (int i = 0; i < paths.Length; i++)
                {
                    if (!Stable || (cancel != null && cancel(i, paths.Length))) throw new OperationCanceledException("Inspection interrupted.");
                    if (AssetDatabase.IsValidFolder(paths[i])) continue;
                    if (!(AssetImporter.GetAtPath(paths[i]) is TextureImporter importer)) continue;
                    if (report.inspectedTextures >= MaxTextures) throw new InvalidOperationException("Texture budget exceeded; choose a smaller folder.");
                    Inspect(importer, paths[i], report);
                }
                if (!Stable || report.activeTarget != EditorUserBuildSettings.activeBuildTarget.ToString())
                    throw new InvalidOperationException("Editor context changed during inspection.");
                report.status = report.matchedTextures == 0 ? "NO_MATCHED_DEFAULTS" :
                    report.comparedFields == 0 ? "NO_COMPARABLE_FIELDS" :
                    report.differences.Count == 0 ? "MATCHED_SCALARS_ONLY" : "DIFFERENCES";
                report.reason = "Saved scalar differences against the currently matched default presets. Not a complete import or runtime prediction.";
            }
            catch (Exception e)
            {
                report.status = "INCOMPLETE";
                report.reason = e.Message;
                report.differences.Clear();
            }
            return report;
        }
    }

    // Import notification only: no import settings, assets or callbacks are
    // changed by this observer. This complements project-window notifications.
    internal sealed class HprPresetReviewImportObserver : AssetPostprocessor
    {
        internal static event Action Changed;
        static void OnPostprocessAllAssets(string[] imported,string[] deleted,string[] moved,string[] from)
        {
            if (imported.Length+deleted.Length+moved.Length+from.Length != 0) Changed?.Invoke();
        }
    }

    public sealed class HprImportPresetReviewWindow : EditorWindow
    {
        [SerializeField] DefaultAsset folder;
        PresetReviewReport report;
        string search = "", copyStatus = "";
        bool stale = true;
        int page;
        Vector2 scroll;
        const int PageSize = 40;

        [MenuItem("Tools/HPR/Import Preset Review")]
        public static HprImportPresetReviewWindow Open()
        {
            var window = GetWindow<HprImportPresetReviewWindow>("Import Preset Review");
            window.minSize = new Vector2(740, 460);
            return window;
        }
        void Invalidate() { stale = true; copyStatus = ""; Repaint(); }
        void PlayChanged(PlayModeStateChange state) => Invalidate();
        void OnEnable()
        {
            report = null; stale = true;
            EditorApplication.projectChanged -= Invalidate; EditorApplication.projectChanged += Invalidate;
            HprPresetReviewImportObserver.Changed -= Invalidate; HprPresetReviewImportObserver.Changed += Invalidate;
            Undo.undoRedoPerformed -= Invalidate; Undo.undoRedoPerformed += Invalidate;
            EditorApplication.playModeStateChanged -= PlayChanged; EditorApplication.playModeStateChanged += PlayChanged;
        }
        void OnDisable()
        {
            EditorApplication.projectChanged -= Invalidate; Undo.undoRedoPerformed -= Invalidate;
            HprPresetReviewImportObserver.Changed -= Invalidate;
            EditorApplication.playModeStateChanged -= PlayChanged;
        }
        void Scan(string path)
        {
            try
            {
                report = HprPresetReview.Scan(path,(i,n) => i % 32 == 0 &&
                    EditorUtility.DisplayCancelableProgressBar("Import Preset Review","Inspecting saved importers", n == 0 ? 0f : (float)i/n));
                stale = report.status == "INCOMPLETE";
                page = 0; scroll = Vector2.zero; copyStatus = "";
            }
            finally { EditorUtility.ClearProgressBar(); }
        }
        void CopyCurrent(PresetDifference row)
        {
            // Save-only and settings-only changes are not guaranteed to emit
            // every editor notification. Re-observe the bounded scan on use.
            if (stale || report == null || !HprPresetReview.Stable) return;
            var fresh = HprPresetReview.Scan(report.folder);
            if (fresh.status == "INCOMPLETE" ||
                JsonUtility.ToJson(fresh) != JsonUtility.ToJson(report) ||
                AssetDatabase.GUIDToAssetPath(row.guid) != row.asset)
            { Invalidate(); return; }
            EditorGUIUtility.systemCopyBuffer = row.asset;
        }
        void CopyFilteredReport()
        {
            if (stale || report == null || !HprPresetReview.Stable) return;
            try
            {
                if (HprPresetReview.TryBuildCopy(report, search, out string text, out string reason,
                    (i,n) => i % 32 == 0 && EditorUtility.DisplayCancelableProgressBar(
                        "Import Preset Review", "Rechecking saved importers", n == 0 ? 0f : (float)i/n)))
                    EditorGUIUtility.systemCopyBuffer = text;
                else if (reason.StartsWith("Inspection interrupted", StringComparison.Ordinal)) Invalidate();
                copyStatus = reason;
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        void OnGUI()
        {
            GUILayout.Space(10);
            GUILayout.Label("Import Preset Review", new GUIStyle(EditorStyles.boldLabel){fontSize=22});
            EditorGUILayout.HelpBox("Review saved texture importer scalar settings against the default presets Unity matches today. Differences can be intentional. No preset is applied.",MessageType.Info);
            EditorGUI.BeginChangeCheck();
            folder = (DefaultAsset)EditorGUILayout.ObjectField("Folder (blank = Assets)",folder,typeof(DefaultAsset),false);
            if (EditorGUI.EndChangeCheck()) { report = null; stale = true; copyStatus = ""; }
            string path = folder == null ? "Assets" : AssetDatabase.GetAssetPath(folder);
            using (new EditorGUI.DisabledScope(!HprPresetReview.Stable || !HprPresetReview.InScope(path)))
                if (GUILayout.Button("Inspect saved import settings",GUILayout.Height(32))) Scan(path);
            if (report == null) return;
            if (!HprPresetReview.Stable || report.activeTarget != EditorUserBuildSettings.activeBuildTarget.ToString()) stale=true;
            if (stale) EditorGUILayout.HelpBox("Historical or incomplete result. Run a fresh inspection.",MessageType.Warning);
            else EditorGUILayout.LabelField("Saved snapshot, not a live monitor. Both copy actions recheck the observed result.",EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField(report.status+" — "+report.inspectedTextures+" textures; "+report.matchedTextures+" matched defaults; "+report.unmatchedTextures+" no match",EditorStyles.boldLabel);
            EditorGUILayout.LabelField(report.comparedFields+" scalar fields compared; "+report.unexaminedFields+" fields outside comparison; "+report.differences.Count+" differences; "+report.warnings.Count+" review warnings");
            EditorGUILayout.LabelField(report.reason,EditorStyles.wordWrappedLabel);
            foreach(var warning in report.warnings.Take(50))
                EditorGUILayout.HelpBox(warning.asset+" — "+warning.property+"\n"+warning.message+"\nFirst: "+warning.firstValue+" ("+warning.firstPreset+")  Winner: "+warning.winningValue+" ("+warning.winningPreset+")",MessageType.Warning);
            if (report.status=="INCOMPLETE") return;
            EditorGUI.BeginChangeCheck(); search=EditorGUILayout.TextField("Filter asset / property / preset",search);
            if (EditorGUI.EndChangeCheck()) { page=0; scroll=Vector2.zero; copyStatus=""; }
            var rows=report.differences.Where(r => HprPresetReview.MatchesFilter(r,search)).ToArray();
            using (new EditorGUI.DisabledScope(stale || rows.Length > HprPresetReview.MaxCopyRows))
                if (GUILayout.Button("Copy filtered report (JSON)",GUILayout.Height(25))) CopyFilteredReport();
            if (rows.Length > HprPresetReview.MaxCopyRows)
                EditorGUILayout.HelpBox("Narrow the filter or folder to copy at most "+HprPresetReview.MaxCopyRows+" differences. No truncated report is copied.",MessageType.Info);
            if (!string.IsNullOrEmpty(copyStatus)) EditorGUILayout.LabelField(copyStatus,EditorStyles.wordWrappedMiniLabel);
            int pages=Math.Max(1,(rows.Length+PageSize-1)/PageSize); page=Math.Min(page,pages-1);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(page==0))
                    if (GUILayout.Button("Previous",GUILayout.Width(90))) { page--;scroll=Vector2.zero; }
                GUILayout.Label("Page "+(page+1)+" / "+pages+" — "+rows.Length+" filtered rows");
                using (new EditorGUI.DisabledScope(page+1>=pages))
                    if (GUILayout.Button("Next",GUILayout.Width(90))) { page++;scroll=Vector2.zero; }
            }
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach (var row in rows.Skip(page*PageSize).Take(PageSize))
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(row.asset,EditorStyles.wordWrappedLabel);
                    EditorGUILayout.LabelField(row.label+"  ("+row.property+")",EditorStyles.wordWrappedLabel);
                    EditorGUILayout.LabelField("Saved: "+row.actual+"     Preset: "+row.expected,EditorStyles.boldLabel);
                    EditorGUILayout.LabelField("Source: "+row.preset,EditorStyles.wordWrappedMiniLabel);
                    using (new EditorGUI.DisabledScope(stale))
                        if (GUILayout.Button("Copy asset path",GUILayout.Width(145))) CopyCurrent(row);
                }
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
