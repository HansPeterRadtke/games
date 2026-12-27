// Original HPR Project Preflight bundle UI. Editor only, no asset mutations.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using HPR.InputReadiness;
using HPR.AnimatorContract;
using HPR.RenderReadiness;
using UnityEditor;
using UnityEngine;

namespace HPR.ProjectPreflight
{
    [Serializable]
    public sealed class HprProjectPreflightReport
    {
        public string unityVersion;
        public string status;
        public InputAuditReport input;
        public AnimatorContractReport animator;
        public HprRenderReadinessReport rendering;
        public HprPipelineCompatibilityReport pipeline;
        public HprUnity7MigrationReport unity7;
    }

    [Serializable]
    public sealed class HprPipelineCompatibilityReport
    {
        public string unityVersion;
        public string pipelineVersion;
        public string status;
        public Finding[] findings;
    }

    [Serializable]
    public sealed class Finding
    {
        public string severity, code, detail;
    }

    public static class HprPipelineCompatibilityScanner
    {
        private const string Pipeline = "com.unity.pipeline";
        private static int SkipString(string json, int i)
        {
            for (i++; i < json.Length; i++)
            {
                if (json[i] == '\\' && i + 1 < json.Length) { i++; continue; }
                if (json[i] == '\"') return i;
            }
            return -1;
        }
        private static int FindMatchingObject(string json, int open)
        {
            int depth = 0;
            for (int i = open; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '\"') { i = SkipString(json, i); if (i < 0) return -1; continue; }
                if (ch == '{') depth++; else if (ch == '}' && --depth == 0) return i;
            }
            return -1;
        }
        private static string FieldString(string json, string field)
        {
            string key = "\"" + field + "\"";
            int depth = 0;
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '\"')
                {
                    int end = SkipString(json, i); if (end < 0) return "";
                    if (depth == 1 && json.Substring(i, end - i + 1) == key)
                    {
                        for (int j = end + 1; j < json.Length; j++)
                        {
                            if (char.IsWhiteSpace(json[j])) continue;
                            if (json[j] != ':') return "";
                            for (j++; j < json.Length; j++)
                            {
                                if (char.IsWhiteSpace(json[j])) continue;
                                if (json[j] != '\"') return "";
                                int valueEnd = SkipString(json, j);
                                return valueEnd > j ? json.Substring(j + 1, valueEnd - j - 1) : "";
                            }
                            return "";
                        }
                        return "";
                    }
                    i = end; continue;
                }
                if (ch == '{') depth++; else if (ch == '}') depth--;
                if (depth == 0 && i > 0) break;
            }
            return "";
        }
        private static string Resolved(string json)
        {
            string key = "\"" + Pipeline + "\"";
            int k = json.IndexOf(key, StringComparison.Ordinal);
            if (k < 0) return "";
            int open = json.IndexOf('{', k + key.Length);
            if (open < 0) return "";
            int close = FindMatchingObject(json, open);
            if (close < 0) return "";
            return FieldString(json.Substring(open, close - open + 1), "version");
        }
        private static int Major(string v)
        {
            int dot = v.IndexOf('.');
            int n;
            return int.TryParse(dot < 0 ? v : v.Substring(0, dot), out n) ? n : -1;
        }
        public static HprPipelineCompatibilityReport Scan(string project, string unityVersion)
        {
            var findings = new List<Finding>();
            try
            {
                string manifest = File.ReadAllText(Path.Combine(project, "Packages/manifest.json"));
                string lockJson = File.Exists(Path.Combine(project, "Packages/packages-lock.json")) ?
                    File.ReadAllText(Path.Combine(project, "Packages/packages-lock.json")) : "{}";
                bool declared = manifest.IndexOf("\"" + Pipeline + "\"", StringComparison.Ordinal) >= 0;
                bool hasDeps = lockJson.IndexOf("\"dependencies\"", StringComparison.Ordinal) >= 0;
                string pv = hasDeps ? Resolved(lockJson) : "";
                if (!hasDeps && declared) findings.Add(new Finding { severity = "REVIEW", code = "PIPELINE_LOCK_FORMAT", detail = "Packages lock file has no dependencies object; the resolved Pipeline version cannot be trusted." });
                else if (string.IsNullOrEmpty(pv) && declared) findings.Add(new Finding { severity = "REVIEW", code = "PIPELINE_UNRESOLVED", detail = "Pipeline is declared but its resolved version was not read from the lock file." });
                if (!string.IsNullOrEmpty(pv))
                {
                    int major = Major(pv);
                    if (major < 0) findings.Add(new Finding { severity = "REVIEW", code = "PIPELINE_VERSION_INVALID", detail = "The resolved Pipeline version is not a numeric major version; verify the saved lock file." });
                    else if (major < 1) findings.Add(new Finding { severity = "REVIEW", code = "PRE_1_PIPELINE", detail = "Pipeline " + pv + " predates the 1.x command-stability policy. Check obsolete command names and update CLI/agent skills before automation." });
                    else findings.Add(new Finding { severity = "INFO", code = "STABLE_1X_POLICY", detail = "Pipeline " + pv + " is in the 1.x command-stability generation. Still verify the installed CLI, agent skills and project extensions." });
                }
                else if (!declared) findings.Add(new Finding { severity = "INFO", code = "NO_RESOLVED_PIPELINE", detail = "No resolved com.unity.pipeline package was declared." });
                return new HprPipelineCompatibilityReport { unityVersion = unityVersion, pipelineVersion = pv, status = findings.Any(f => f.severity == "REVIEW") ? "REVIEW_REQUIRED" : "NO_ISSUES_IN_CHECKED_CONTRACTS", findings = findings.ToArray() };
            }
            catch (Exception e)
            {
                findings.Add(new Finding { severity = "REVIEW", code = "PROJECT_FILES_UNREADABLE", detail = e.GetType().Name + ": " + e.Message });
                return new HprPipelineCompatibilityReport { unityVersion = unityVersion, pipelineVersion = "", status = "REVIEW_REQUIRED", findings = findings.ToArray() };
            }
        }
    }

    public sealed class HprProjectPreflightWindow : EditorWindow
    {
        private HprProjectPreflightReport last;
        private DefaultAsset renderingFolder;
        private Vector2 scroll;
        private HprProjectPreflightReport groupedReport;
        private List<TriageGroup> groups = new List<TriageGroup>();
        private List<TriageGroup> filteredGroups = new List<TriageGroup>();
        private string searchText = "", previousSearch = null;
        private int categoryFilter, severityFilter, previousCategory = -1, previousSeverity = -1;
        private int groupPage, detailPage;
        private TriageGroup selectedGroup;
        private GUIStyle heading, section, readable;
        private const int GroupPageSize = 6, DetailPageSize = 8;
        private static readonly string[] Categories = { "All checks", "Input", "Animator", "Rendering", "Pipeline", "Unity 7" };
        private static readonly string[] Severities = { "All findings", "Definite risks", "Incomplete coverage", "Review and other" };
        private const int MaximumCombinedJsonBytes = 4 * 1024 * 1024;
        private string message = "No project preflight has run.";
        private bool historical;
        private string auditedRenderingScope;
        private Dictionary<string,string> savedNavigation = new Dictionary<string,string>(StringComparer.Ordinal);
        private const int MaximumNavigationAssets = 256;
        private const long MaximumIdentityFileBytes = 8L * 1024 * 1024;
        private const long MaximumIdentityScanBytes = 32L * 1024 * 1024;
        private static bool StableEditMode => !EditorApplication.isCompiling && !EditorApplication.isUpdating &&
            !EditorApplication.isPlayingOrWillChangePlaymode;
        private string RenderingScope() => renderingFolder == null ? "Assets" : AssetDatabase.GetAssetPath(renderingFolder);

        private void OnEnable()
        {
            EditorApplication.projectChanged -= MarkHistorical; EditorApplication.projectChanged += MarkHistorical;
            Undo.undoRedoPerformed -= MarkHistorical; Undo.undoRedoPerformed += MarkHistorical;
            EditorApplication.playModeStateChanged -= PlayModeChanged; EditorApplication.playModeStateChanged += PlayModeChanged;
            MarkHistorical();
        }

        private void OnDisable()
        {
            EditorApplication.projectChanged -= MarkHistorical;
            Undo.undoRedoPerformed -= MarkHistorical;
            EditorApplication.playModeStateChanged -= PlayModeChanged;
        }

        private void PlayModeChanged(PlayModeStateChange state) => MarkHistorical();
        private void MarkHistorical()
        {
            if (last == null || historical) return;
            historical = true;
            Repaint();
        }

        private bool CurrentAudit => last != null && !historical && StableEditMode &&
            string.Equals(auditedRenderingScope, RenderingScope(), StringComparison.Ordinal);

        private void AcceptScan(HprProjectPreflightReport report, string scope)
        {
            var identities = new Dictionary<string,string>(StringComparer.Ordinal);
            long remaining = MaximumIdentityScanBytes;
            foreach (var path in GroupFindings(report).Select(g => g.Asset).Where(IsSelectableAssetPath)
                .Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).Take(MaximumNavigationAssets))
            {
                if (remaining <= 0) break;
                if (TrySavedIdentity(path, ref remaining, out string identity)) identities.Add(path, identity);
            }
            if (!StableEditMode || !string.Equals(scope, RenderingScope(), StringComparison.Ordinal))
                throw new InvalidOperationException("Editor or rendering scope changed during audit.");
            last = report;
            auditedRenderingScope = scope;
            savedNavigation = identities;
            historical = false;
        }


        [MenuItem("Tools/HPR/Project Preflight Bundle")]
        public static void Open()
        {
            var w = GetWindow<HprProjectPreflightWindow>("HPR Project Preflight");
            w.minSize = new Vector2(800, 520);
            w.Show();
        }

        // Legacy public name retained for integrations using the earlier two
        // modules. This now combines THREE independent read-only checks; no
        // PlayerSettings, Materials, prefabs or package dependencies change.
        public static HprProjectPreflightReport ScanBoth(string renderingFolder = "Assets")
        {
            var project = Directory.GetParent(Application.dataPath).FullName;
            var report = new HprProjectPreflightReport
            {
                unityVersion = Application.unityVersion,
                input = HprInputReadinessAudit.Analyze(project),
                animator = HprAnimatorContractAudit.ScanProject(),
                rendering = HprRenderReadinessScanner.Scan(renderingFolder),
                pipeline = HprPipelineCompatibilityScanner.Scan(project, Application.unityVersion),
                unity7 = HprUnity7MigrationScanner.Scan(project)
            };
            report.status = Classify(report.input, report.animator, report.rendering, report.pipeline, report.unity7);
            return report;
        }

        internal static string Classify(InputAuditReport input, AnimatorContractReport animator)
        {
            if (input == null || animator == null || input.result == "INCOMPLETE" ||
                animator.status == "INCOMPLETE" || input.findingsTruncated || input.scriptScanTruncated ||
                animator.incomplete) return "INCOMPLETE";
            // Only the current explicit module result vocabulary is evidence.
            // A newer or malformed module cannot accidentally imply a clear scan.
            if ((input.result != "NO_OBVIOUS_RISK_DETECTED" &&
                 input.result != "RISKS_FOUND" && input.result != "REVIEW_REQUIRED") ||
                (animator.status != "NO_ISSUES_IN_CHECKED_CONTRACTS" &&
                 animator.status != "ISSUES_FOUND") ||
                input.definiteRisks < 0 || input.uncertainRisks < 0 ||
                animator.definiteFindings < 0 ||
                input.findings == null || animator.findings == null) return "INCOMPLETE";
            var severities = input.findings.Select(f=>f?.severity)
                .Concat(animator.findings.Select(f=>f?.severity)).ToArray();
            if (severities.Any(v=>SeverityRank(v)==0)) return "INCOMPLETE";
            if (input.definiteRisks > 0 || animator.definiteFindings > 0 ||
                input.result == "RISKS_FOUND" || animator.status == "ISSUES_FOUND" ||
                severities.Any(v=>SeverityRank(v)==1))
                return "ISSUES_FOUND";
            if (input.uncertainRisks > 0 || input.result == "REVIEW_REQUIRED" ||
                severities.Any(IsReviewSeverity))
                return "REVIEW_REQUIRED";
            return "NO_ISSUES_IN_CHECKED_CONTRACTS";
        }

        // Extend old two-module validation without weakening any legacy
        // errors or uncertainty. An unreadable renderer/material must never
        // be masked by a valid Animator or a missing input package.
        internal static string Classify(InputAuditReport input, AnimatorContractReport animator,
            HprRenderReadinessReport rendering)
        {
            return Classify(input, animator, rendering, null, null);
        }

        internal static string Classify(InputAuditReport input, AnimatorContractReport animator,
            HprRenderReadinessReport rendering, HprPipelineCompatibilityReport pipeline, HprUnity7MigrationReport unity7)
        {
            string previous = Classify(input, animator);
            if (previous == "INCOMPLETE" || rendering == null ||
                rendering.status == "INCOMPLETE" || rendering.status == "NOT_SCANNED" ||
                rendering.unverified != 0 || rendering.definiteFailures < 0 ||
                rendering.reviews < 0 ||
                (rendering.status != "CLEAR_WITH_LIMITS" &&
                 rendering.status != "ERRORS_FOUND" && rendering.status != "REVIEW_REQUIRED"))
                return "INCOMPLETE";
            if (rendering.findings == null) return "INCOMPLETE";
            var severities=rendering.findings.Select(f=>f?.severity).ToArray();
            if (severities.Any(v=>SeverityRank(v)==0)) return "INCOMPLETE";
            if (previous == "ISSUES_FOUND" || rendering.definiteFailures > 0 ||
                rendering.status == "ERRORS_FOUND" || severities.Any(v=>SeverityRank(v)==1))
                return "ISSUES_FOUND";
            if (previous == "REVIEW_REQUIRED" || rendering.reviews > 0 ||
                rendering.status == "REVIEW_REQUIRED" || severities.Any(IsReviewSeverity))
                return "REVIEW_REQUIRED";
            if (pipeline != null)
            {
                if (pipeline.findings == null ||
                    (pipeline.status != "NO_ISSUES_IN_CHECKED_CONTRACTS" && pipeline.status != "REVIEW_REQUIRED"))
                    return "INCOMPLETE";
                if (pipeline.findings.Any(f => f == null || string.IsNullOrEmpty(f.severity) ||
                    (f.severity != "INFO" && f.severity != "REVIEW" && f.severity != "WARNING")))
                    return "INCOMPLETE";
                if (pipeline.status == "REVIEW_REQUIRED" || pipeline.findings.Any(f => f.severity == "REVIEW" || f.severity == "WARNING"))
                    return "REVIEW_REQUIRED";
            }
            if (unity7 != null)
            {
                if (unity7.findings == null ||
                    (unity7.status != "NO_ISSUES_IN_CHECKED_CONTRACTS" && unity7.status != "REVIEW_REQUIRED"))
                    return "INCOMPLETE";
                if (unity7.findings.Any(f => f == null || f.severity != "REVIEW"))
                    return "INCOMPLETE";
                if (unity7.status == "REVIEW_REQUIRED" || unity7.findings.Length > 0)
                    return "REVIEW_REQUIRED";
            }
            return rendering.status == "CLEAR_WITH_LIMITS" ?
                "NO_ISSUES_IN_CHECKED_CONTRACTS" : "INCOMPLETE";
        }

        private static bool IsReviewSeverity(string v)=>v=="REVIEW"||v=="WARNING";

        // One conservative outcome for screen and exported report. A caller's
        // previously declared worse result is never silently weakened.
        private static string EffectiveStatus(HprProjectPreflightReport report)
        {
            if (report==null) return "INCOMPLETE";
            string actual=Classify(report.input,report.animator,report.rendering,report.pipeline,report.unity7);
            string declared=report.status;
            if (actual=="INCOMPLETE" || (declared!="ISSUES_FOUND" &&
                declared!="REVIEW_REQUIRED" && declared!="NO_ISSUES_IN_CHECKED_CONTRACTS"))
                return "INCOMPLETE";
            if (actual=="ISSUES_FOUND"||declared=="ISSUES_FOUND")return "ISSUES_FOUND";
            if (actual=="REVIEW_REQUIRED"||declared=="REVIEW_REQUIRED")return "REVIEW_REQUIRED";
            return "NO_ISSUES_IN_CHECKED_CONTRACTS";
        }

        // Fail closed when a private report location is a symlink into Assets,
        // or when one of its parent folders is not an existing ordinary path.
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

        private static bool IsSelectableAssetPath(string path)
        {
            if (string.IsNullOrEmpty(path) ||
                !path.StartsWith("Assets/", StringComparison.Ordinal) ||
                path.IndexOf('\\') >= 0 || path.IndexOf('\0') >= 0)
                return false;
            var segments = path.Substring("Assets/".Length).Split('/');
            foreach (var segment in segments)
                if (segment.Length == 0 || segment == "." || segment == "..") return false;
            return true;
        }

        private static string HashSavedFile(string absolute, ref long remaining)
        {
            var attributes = File.GetAttributes(absolute);
            if ((attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                throw new IOException("Expected an ordinary saved file.");
            using (var stream = new FileStream(absolute, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                long length = stream.Length;
                if (length > MaximumIdentityFileBytes || length > remaining)
                    throw new IOException("Saved identity budget exceeded.");
                remaining -= length;
                using (var hash = SHA256.Create())
                {
                    string value = Convert.ToBase64String(hash.ComputeHash(stream));
                    if (stream.Length != length) throw new IOException("Saved file changed during identity check.");
                    return value;
                }
            }
        }

        // A path is only a locator, not evidence that the audited source still
        // occupies it. Bind navigation to a bounded saved identity, not to an
        // unsaved object or an arbitrary linked path.
        private static bool TrySavedIdentity(string path, ref long remaining, out string identity)
        {
            identity = null;
            if (!IsSelectableAssetPath(path)) return false;
            try
            {
                string project = Directory.GetParent(Application.dataPath).FullName;
                string absolute = Path.GetFullPath(Path.Combine(project, path));
                RequireOrdinaryDirectory(Path.GetDirectoryName(absolute));
                string guid = AssetDatabase.AssetPathToGUID(path);
                var asset = AssetDatabase.LoadMainAssetAtPath(path);
                if (asset == null || string.IsNullOrEmpty(guid) || AssetDatabase.GUIDToAssetPath(guid) != path ||
                    AssetDatabase.GetAssetPath(asset) != path || EditorUtility.IsDirty(asset) ||
                    AssetDatabase.LoadAllAssetsAtPath(path).Any(a => a != null && EditorUtility.IsDirty(a))) return false;
                string payload = HashSavedFile(absolute, ref remaining);
                string meta = HashSavedFile(absolute + ".meta", ref remaining);
                identity = guid + "|" + payload + "|" + meta;
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException ||
                e is NotSupportedException || e is InvalidOperationException)
            { return false; }
        }

        private void SelectAssetIfPresent(string path)
        {
            if (!CurrentAudit)
            {
                MarkHistorical();
                message = "Selection refused: audit again before opening a source asset.";
                return;
            }
            if (!savedNavigation.TryGetValue(path, out string reviewed))
            {
                message = "Selection refused: no bounded saved identity was captured for this source. Inspect it manually.";
                Repaint();
                return;
            }
            long remaining = MaximumIdentityScanBytes;
            if (!TrySavedIdentity(path, ref remaining, out string current) || reviewed != current)
            {
                MarkHistorical();
                message = "Selection refused: saved source identity changed. Audit again.";
                return;
            }
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset == null || AssetDatabase.GetAssetPath(asset) != path)
            {
                MarkHistorical();
                message = "Selection refused: saved source is no longer available. Audit again.";
                return;
            }
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
            message = "Selected saved source from the current audit.";
            Repaint();
        }

        internal sealed class TriageItem
        {
            internal string Location, Detail;
        }

        internal sealed class TriageGroup
        {
            internal int Category;
            internal string Severity, Rule, Asset;
            internal readonly List<TriageItem> Items = new List<TriageItem>();
            internal string Title => FriendlyRule(Rule);
            internal string CategoryName => Categories[Category];
        }

        private static int SeverityRank(string severity)
        {
            if (severity == "ERROR" || severity == "RISK") return 1;
            if (severity == "REVIEW" || severity == "WARNING" || severity == "INFO") return 2;
            // Unknown or future module severity cannot silently become a benign review.
            return 0;
        }

        private static string SeverityTitle(string severity)
        {
            switch (SeverityRank(severity))
            {
                case 0: return "Incomplete coverage";
                case 1: return "Definite risk";
                default: return "Review";
            }
        }

        internal static string FriendlyRule(string rule)
        {
            switch (rule)
            {
                case "UNSATISFIABLE_TRANSITION_CONDITIONS": return "Transition conditions cannot all be true";
                case "MISSING_PARAMETER": return "Animator parameter is missing";
                case "DUPLICATE_PARAMETER": return "Duplicate Animator parameter";
                case "PARAMETER_TYPE_MISMATCH": return "Transition parameter has the wrong type";
                case "STATE_PARAMETER_TYPE_MISMATCH": return "State parameter has the wrong type";
                case "BLEND_PARAMETER_TYPE_MISMATCH": return "Blend Tree parameter has the wrong type";
                case "BROKEN_SHADER_REFERENCE": return "Material shader reference is missing";
                case "EMPTY_RENDERER_MATERIAL_SLOT": return "Prefab has an empty material slot";
                case "POTENTIAL_PIPELINE_SHADER_MISMATCH": return "Shader may not match this rendering pipeline";
                case "LEGACY_API_IN_NEW_ONLY": return "Legacy input call in new-input-only project";
                case "NEW_API_IN_LEGACY_ONLY": return "New input call in legacy-input-only project";
                case "NEW_API_WITHOUT_PACKAGE": return "Input System call without the package";
                case "SCAN_INCOMPLETE": return "Part of the scan could not be verified";
                case "SCAN_LIMIT": return "Scan limit reached";
                case "PIPELINE_LOCK_FORMAT": return "Saved Pipeline lock data is incomplete";
                case "PIPELINE_UNRESOLVED": return "Saved Pipeline version could not be resolved";
                case "PIPELINE_VERSION_INVALID": return "Saved Pipeline version is invalid";
                case "PRE_1_PIPELINE": return "Pre-1.x Pipeline package requires review";
                case "STABLE_1X_POLICY": return "Pipeline is in the 1.x command-stability generation";
                case "NO_RESOLVED_PIPELINE": return "No resolved Pipeline package was declared";
                case "CORECLR_MANAGED_DEBUGGER": return "ManagedDebugger API is not CoreCLR-compatible";
                case "CORECLR_APPDOMAIN_GETASSEMBLIES": return "AppDomain assembly enumeration needs CoreCLR review";
                case "CORECLR_APPDOMAIN_DOMAINUNLOAD": return "AppDomain.DomainUnload no longer fires on code reload";
                case "CORECLR_BINARYFORMATTER": return "BinaryFormatter is obsolete under Unity 7 CoreCLR";
                case "CORECLR_MONOPOSIX_PINVOKE": return "MonoPosixHelper P/Invoke may fail under CoreCLR";
                case "CORECLR_NONCOMMON_ENCODING": return "Non-common text encoding needs CoreCLR review";
                case "UNITY7_SURFACE_SHADER": return "Surface shader syntax is removed in Unity 7";
                case "UNITY7_DOTS_JOURNALING": return "Legacy Entities journaling/debug API needs Unity 7 migration";
                case "UNITY7_DOTS_HIERARCHY_MENU": return "Legacy Entities Hierarchy API is removed in Unity 7";
                case "UNITY7_SERIALIZE_REFERENCE": return "SerializeReference usage needs Unity 7 serialization review";
                case "UNITY7_PROGRESSIVE_CPU": return "Progressive CPU lightmapping is removed in Unity 7";
                case "UNITY7_OPTIX_DENOISER": return "Optix denoiser is removed in Unity 7";
                case "UNITY7_SCAN_LIMIT": return "Unity 7 migration scan hit its safety limit";
                case "UNITY7_SCAN_INCOMPLETE": return "Unity 7 migration scan was incomplete";
                case "UNITY7_ASSETS_UNREADABLE": return "Unity 7 migration scan could not read Assets";
                case "PROJECT_FILES_UNREADABLE": return "Project package files could not be read";
                case "UNREADABLE_CONTROLLER": return "Animator Controller could not be inspected";
                default:
                    if (string.IsNullOrWhiteSpace(rule)) return "Unspecified source finding";
                    string text = rule.Replace('_', ' ').ToLowerInvariant();
                    return char.ToUpperInvariant(text[0]) + text.Substring(1);
            }
        }

        internal static List<TriageGroup> GroupFindings(HprProjectPreflightReport report)
        {
            var map = new Dictionary<Tuple<int,string,string,string>,TriageGroup>();
            Action<int,string,string,string,string,string> add = (category,severity,rule,asset,location,detail) =>
            {
                var key = Tuple.Create(category, severity ?? "", rule ?? "", asset ?? "");
                TriageGroup g;
                if (!map.TryGetValue(key, out g))
                {
                    g = new TriageGroup { Category=category, Severity=key.Item2, Rule=key.Item3, Asset=key.Item4 };
                    map.Add(key,g);
                }
                g.Items.Add(new TriageItem { Location=location ?? "", Detail=detail ?? "" });
            };
            if (report?.input?.findings != null)
                foreach (var f in report.input.findings)
                    if (f != null) add(1,f.severity,f.rule,f.asset,
                        f.line>0 ? "Line "+f.line : "",f.detail);
            if (report?.animator?.findings != null)
                foreach (var f in report.animator.findings)
                    if (f != null) add(2,f.severity,f.rule,f.asset,
                        (f.scope ?? "") + (string.IsNullOrEmpty(f.parameter) ? "" : " | Parameter: "+f.parameter),f.detail);
            if (report?.rendering?.findings != null)
                foreach (var f in report.rendering.findings)
                    if (f != null) add(3,f.severity,f.code,f.assetPath,
                        (f.host ?? "") + (string.IsNullOrEmpty(f.shader) ? "" : " | Shader: "+f.shader),f.explanation);
            if (report?.pipeline?.findings != null)
                foreach (var f in report.pipeline.findings)
                    if (f != null) add(4,f.severity,f.code,"", "", f.detail);
            if (report?.unity7?.findings != null)
                foreach (var f in report.unity7.findings)
                    if (f != null) add(5,f.severity,f.code,f.assetPath, f.line > 0 ? "Line "+f.line : "", f.detail);
            return map.Values.OrderBy(g=>SeverityRank(g.Severity)).ThenBy(g=>g.Category)
                .ThenBy(g=>g.Rule,StringComparer.Ordinal).ThenBy(g=>g.Asset,StringComparer.Ordinal)
                .ThenBy(g=>g.Severity,StringComparer.Ordinal).ToList();
        }

        internal static List<TriageGroup> FilterGroups(IEnumerable<TriageGroup> source,string query,int category,int severity)
        {
            string q=(query??"").Trim();
            Func<string,bool> matches = value => (value??"").IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;
            return source.Where(g =>
                (category==0 || g.Category==category) &&
                (severity==0 || (severity==1 && SeverityRank(g.Severity)==1) ||
                 (severity==2 && SeverityRank(g.Severity)==0) || (severity==3 && SeverityRank(g.Severity)==2)) &&
                (q.Length==0 || matches(g.CategoryName) || matches(g.Severity) || matches(g.Rule) ||
                 matches(g.Title) || matches(g.Asset) || g.Items.Any(i=>matches(i.Location)||matches(i.Detail))))
                .ToList();
        }

        private void RefreshGroups()
        {
            if (!ReferenceEquals(groupedReport,last))
            {
                groupedReport=last;
                groups=GroupFindings(last);
                previousSearch=null;
            }
            if (previousSearch!=searchText || previousCategory!=categoryFilter || previousSeverity!=severityFilter)
            {
                previousSearch=searchText;
                previousCategory=categoryFilter;
                previousSeverity=severityFilter;
                filteredGroups=FilterGroups(groups,searchText,categoryFilter,severityFilter);
                groupPage=detailPage=0;
                selectedGroup=null;
                scroll=new Vector2();
            }
        }

        private void EnsureStyles()
        {
            if (heading!=null) return;
            heading=new GUIStyle(EditorStyles.boldLabel){fontSize=20,wordWrap=true};
            section=new GUIStyle(EditorStyles.boldLabel){fontSize=14,wordWrap=true};
            readable=new GUIStyle(EditorStyles.wordWrappedLabel){fontSize=12,wordWrap=true};
        }

        private static int Pager(int page,int count,int size,string noun)
        {
            int pages=Math.Max(1,(count+size-1)/size);
            page=Math.Max(0,Math.Min(page,pages-1));
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(page==0);
            if (GUILayout.Button("Previous "+noun) && page>0) page--;
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.LabelField("Page "+(page+1)+" of "+pages);
            EditorGUI.BeginDisabledGroup(page>=pages-1);
            if (GUILayout.Button("Next "+noun) && page<pages-1) page++;
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
            return page;
        }

        private void DrawTriage()
        {
            if (selectedGroup!=null)
            {
                var group=selectedGroup;
                if (GUILayout.Button("Back to matching groups"))
                {
                    selectedGroup=null;
                    detailPage=0;
                    scroll=new Vector2();
                }
                GUILayout.Space(8);
                GUILayout.Label(group.Title,section);
                EditorGUILayout.LabelField(group.CategoryName+" | "+SeverityTitle(group.Severity)+
                    " | "+group.Items.Count+" original findings",readable);
                EditorGUILayout.LabelField(group.Asset,readable);
                if (IsSelectableAssetPath(group.Asset))
                {
                    EditorGUI.BeginDisabledGroup(!CurrentAudit || !savedNavigation.ContainsKey(group.Asset));
                    if (GUILayout.Button("Select source asset")) SelectAssetIfPresent(group.Asset);
                    EditorGUI.EndDisabledGroup();
                    if (!savedNavigation.ContainsKey(group.Asset))
                        EditorGUILayout.LabelField("No bounded saved source identity; inspect this finding manually.",readable);
                }
                EditorGUILayout.LabelField("Original rule: "+group.Rule+" | "+group.Severity,readable);
                detailPage=Pager(detailPage,group.Items.Count,DetailPageSize,"details");
                int first=detailPage*DetailPageSize;
                for(int i=first;i<Math.Min(first+DetailPageSize,group.Items.Count);i++)
                {
                    var item=group.Items[i];
                    GUILayout.Space(8);
                    GUILayout.Label("Finding "+(i+1),EditorStyles.boldLabel);
                    if(!string.IsNullOrEmpty(item.Location)) EditorGUILayout.LabelField(item.Location,readable);
                    if(!string.IsNullOrEmpty(item.Detail)) EditorGUILayout.LabelField(item.Detail,readable);
                }
                return;
            }

            EditorGUILayout.LabelField(filteredGroups.Count+" matching groups | "+
                filteredGroups.Sum(g=>g.Items.Count)+" findings in matched groups | "+
                groups.Sum(g=>g.Items.Count)+" total findings",readable);
            if(filteredGroups.Count==0)
            {
                EditorGUILayout.HelpBox(groups.Count==0?
                    "No finding records are present. Check the overall audit coverage above.":
                    "No groups match these filters. The original audit outcome has not changed.",MessageType.Info);
                return;
            }
            groupPage=Pager(groupPage,filteredGroups.Count,GroupPageSize,"groups");
            int start=groupPage*GroupPageSize;
            for(int n=start;n<Math.Min(start+GroupPageSize,filteredGroups.Count);n++)
            {
                var g=filteredGroups[n];
                GUILayout.Space(7);
                GUILayout.Label(g.Title,section);
                EditorGUILayout.LabelField(g.CategoryName+" | "+SeverityTitle(g.Severity)+" | "+
                    g.Items.Count+(g.Items.Count==1?" finding":" findings"),readable);
                EditorGUILayout.LabelField(string.IsNullOrEmpty(g.Asset)?"Project-wide finding":g.Asset,readable);
                if(GUILayout.Button("Inspect group "+(n+1)))
                {
                    selectedGroup=g;
                    detailPage=0;
                    scroll=new Vector2();
                }
            }
        }

        // The only permitted disk write is explicit create-only JSON export.
        public static void SaveReportFresh(HprProjectPreflightReport report, string path)
        {
            if (report == null || string.IsNullOrWhiteSpace(report.status) ||
                string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) ||
                !path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("A completed report and a new absolute JSON filename are required.");
            string full = Path.GetFullPath(path);
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            RequireOrdinaryDirectory(project);
            RequireOrdinaryDirectory(Path.GetDirectoryName(full));
            if (full.Equals(project, StringComparison.OrdinalIgnoreCase) ||
                full.StartsWith(project + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase))
                throw new IOException("Combined private report cannot be saved inside the Unity project.");
            // Preserve every original module record without mutating the caller.
            var snapshot=new HprProjectPreflightReport {unityVersion=report.unityVersion,
                status=EffectiveStatus(report),input=report.input,animator=report.animator,
                rendering=report.rendering};
            byte[] body = new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(snapshot, true));
            if (body.Length > MaximumCombinedJsonBytes)
                throw new IOException("Combined JSON report exceeded the four-megabyte output limit. No report was created.");
            using (var stream = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                stream.Write(body, 0, body.Length);
        }

        private void ExportManually()
        {
            if (!CurrentAudit) { MarkHistorical(); message = "Report not written: audit again before exporting."; return; }
            var path = EditorUtility.SaveFilePanel("Save HPR Project Preflight", "",
                "hpr-project-preflight.json", "json");
            if (string.IsNullOrEmpty(path)) return;
            if (!CurrentAudit) { MarkHistorical(); message = "Report not written: audit changed during export dialog."; return; }
            try { SaveReportFresh(last, path); message = "Report saved to the chosen NEW file."; }
            catch (Exception e) { message = "Report not written: " + e.Message; }
        }

        private void OnGUI()
        {
            EnsureStyles();
            GUILayout.Space(8);
            GUILayout.Label("Project preflight",heading);
            EditorGUILayout.LabelField("Find and prioritize saved input, animation and rendering problems before release.",readable);
            EditorGUILayout.HelpBox("Read-only checks. No automatic repairs or Player compatibility certification.",MessageType.Info);
            renderingFolder=(DefaultAsset)EditorGUILayout.ObjectField("Optional rendering folder",renderingFolder,typeof(DefaultAsset),false);
            if (last != null && !CurrentAudit) MarkHistorical();
            EditorGUI.BeginDisabledGroup(!StableEditMode);
            if (GUILayout.Button("Run Input + Animator + Rendering audits (read only)",GUILayout.Height(32)) && StableEditMode)
            {
                string scope=RenderingScope();
                try
                {
                    message="Scanning saved project assets...";
                    AcceptScan(ScanBoth(scope),scope);
                    message="Audit complete. Review coverage and prioritize the findings.";
                }
                catch(Exception e)
                {
                    last=null;
                    savedNavigation.Clear();
                    historical=true;
                    message="Scan failed: "+e.Message;
                    Debug.LogException(e);
                }
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Open Input Auditor")) HprInputReadinessAudit.Open();
            if(GUILayout.Button("Open Animator Auditor")) HprAnimatorContractAudit.Open();
            if(GUILayout.Button("Open Rendering Auditor")) HprRenderReadinessWindow.Open();
            EditorGUILayout.EndHorizontal();
            EditorGUI.BeginDisabledGroup(!CurrentAudit);
            if(GUILayout.Button("Export combined JSON to NEW file")) ExportManually();
            EditorGUI.EndDisabledGroup();
            if(last==null)
            {
                EditorGUILayout.HelpBox(message,MessageType.None);
                return;
            }
            EditorGUILayout.HelpBox(message,message.StartsWith("Report not written:",StringComparison.Ordinal)?
                MessageType.Warning:MessageType.None);
            if (!CurrentAudit)
                EditorGUILayout.HelpBox("Displayed results are historical or the Editor is busy. Audit again before navigating or exporting.",MessageType.Warning);
            RefreshGroups();
            string status=EffectiveStatus(last);
            bool missing=last.input==null||last.animator==null||last.rendering==null;
            string outcome=status=="ISSUES_FOUND"?"Definite release risks found":
                status=="REVIEW_REQUIRED"?"Review required":
                status=="NO_ISSUES_IN_CHECKED_CONTRACTS"?"No issues in checked contracts":"Audit incomplete";
            GUILayout.Space(8);
            EditorGUILayout.HelpBox(outcome+". "+(status=="INCOMPLETE"||missing?"Some coverage is not established. ":"")+
                "This is not a guarantee of runtime or rendering compatibility.",
                status=="INCOMPLETE"||missing?MessageType.Error:
                status=="ISSUES_FOUND"?MessageType.Warning:MessageType.Info);
            EditorGUILayout.LabelField("Input: "+(last.input==null?"unavailable":
                last.input.definiteRisks+" risks, "+last.input.uncertainRisks+" reviews")+
                "     Animator: "+(last.animator==null?"unavailable":last.animator.definiteFindings+" findings")+
                "     Rendering: "+(last.rendering==null?"unavailable":
                last.rendering.definiteFailures+" broken, "+last.rendering.reviews+" reviews")+
                "     Pipeline: "+(last.pipeline==null?"unavailable":(last.pipeline.pipelineVersion??"not resolved")),readable);
            EditorGUILayout.LabelField("Input and Animator are project-wide. Rendering scope: "+(last.rendering==null?"unavailable":last.rendering.folder??"Assets")+
                " | Rendering Pipeline: "+(last.rendering?.pipeline??"unknown")+
                " | Compatibility: "+(last.pipeline?.status??"unavailable")+
                " | Unity 7: "+(last.unity7?.status??"unavailable"),readable);
            GUILayout.Space(5);
            GUILayout.Label("Issue triage",section);
            searchText=EditorGUILayout.TextField("Search findings",searchText??"");
            categoryFilter=EditorGUILayout.Popup("Area",categoryFilter,Categories);
            severityFilter=EditorGUILayout.Popup("Severity",severityFilter,Severities);
            if(GUILayout.Button("Clear filters"))
            {
                // IMGUI keeps the focused TextField's edit buffer independently
                // of its backing string. Release that focus before the next
                // repaint so the visible field agrees with the restored results.
                GUI.FocusControl(null);
                GUIUtility.keyboardControl=0;
                EditorGUIUtility.editingTextField=false;
                searchText="";
                categoryFilter=severityFilter=0;
            }
            RefreshGroups();
            scroll=EditorGUILayout.BeginScrollView(scroll);
            DrawTriage();
            GUILayout.Space(10);
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
