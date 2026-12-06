#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEngine;

namespace HPR.SampleCopyReview
{
    [Serializable]
    public sealed class SampleCopyFinding
    {
        public string source, packageTarget, targetGuid, assetType;
        public string[] localCandidates;
    }

    [Serializable]
    public sealed class SampleCopyReport
    {
        public int schemaVersion = 1;
        public string unityVersion, sampleRoot, packageName, status, reason;
        public bool incomplete = true;
        public int importedAssets, inspectedAssets, directEdges, eligiblePackageEdges,
            packageEdgesWithoutCandidate, excludedPackageEdges, matchingEdges, ambiguousEdges;
        public List<SampleCopyFinding> findings = new List<SampleCopyFinding>();
    }

    public static class HprSampleCopyReview
    {
        public const int MaxAssets = 1500, MaxEdges = 50000, MaxFindings = 600, MaxCandidates = 32;
        static readonly Regex PackageId = new Regex(@"^[a-z0-9][a-z0-9.-]{0,127}$");

        static string TypeKey(Type type) => type == null ? null :
            type.FullName + "@" + type.Assembly.GetName().Name;

        public static SampleCopyReport Scan(string sampleRoot, string packageName,
            Func<int, int, bool> cancel = null)
        {
            var report = new SampleCopyReport {unityVersion = Application.unityVersion,
                sampleRoot = sampleRoot ?? "", packageName = packageName ?? "",
                status = "INCOMPLETE", reason = "Review not completed."};
            try
            {
                if (string.IsNullOrEmpty(sampleRoot) || !SampleCopyMatch.IsBelow(sampleRoot, "Assets") ||
                    sampleRoot.EndsWith("/", StringComparison.Ordinal) ||
                    sampleRoot.Split('/').Any(s => s == "" || s == "." || s == "..") ||
                    !AssetDatabase.IsValidFolder(sampleRoot))
                    throw new ArgumentException("Select an existing imported sample folder under Assets.");
                if (string.IsNullOrEmpty(packageName) || !PackageId.IsMatch(packageName) ||
                    !PackageInfo.GetAllRegisteredPackages().Any(p => p.name == packageName))
                    throw new ArgumentException("Select the exact name of an installed package.");
                if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                    EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Run the review in a stable Edit Mode project.");
                string packageRoot = "Packages/" + packageName;
                var guids = AssetDatabase.FindAssets("", new[] { sampleRoot });
                if (guids.Length > MaxAssets)
                    throw new InvalidOperationException("Sample exceeds the supported asset inventory limit.");
                var inventory = guids.Select(AssetDatabase.GUIDToAssetPath).ToArray();
                if (inventory.Any(p => p != sampleRoot && !SampleCopyMatch.IsBelow(p, sampleRoot)))
                    throw new InvalidOperationException("The imported sample inventory contains an unresolved or out-of-scope asset.");
                var paths = inventory.Where(p => p != sampleRoot && !AssetDatabase.IsValidFolder(p))
                    .Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal).ToArray();
                report.importedAssets = paths.Length;
                if (paths.Length == 0) throw new InvalidOperationException("No imported assets were found in this folder.");
                var locals = new List<SampleAssetIdentity>();
                foreach (string path in paths)
                {
                    if (cancel != null && cancel(0, paths.Length)) throw new OperationCanceledException();
                    if (!SampleCopyMatch.Eligible(path)) continue;
                    string type = TypeKey(AssetDatabase.GetMainAssetTypeAtPath(path));
                    if (type == null) throw new InvalidOperationException("Could not classify a supported sample asset: " + path);
                    locals.Add(new SampleAssetIdentity {path = path, type = type});
                }
                var byName = new HashSet<string>(locals.Select(x => Path.GetFileName(x.path)), StringComparer.Ordinal);
                foreach (string source in paths)
                {
                    if (cancel != null && cancel(report.inspectedAssets, paths.Length)) throw new OperationCanceledException();
                    string[] deps = AssetDatabase.GetDependencies(source, false);
                    if (deps == null || deps.Length > MaxEdges - report.directEdges)
                        throw new InvalidOperationException("Direct dependency limit reached.");
                    foreach (string target in deps.Distinct(StringComparer.Ordinal))
                    {
                        if (target == source) continue;
                        report.directEdges++;
                        if (!SampleCopyMatch.IsBelow(target, packageRoot)) continue;
                        if (!SampleCopyMatch.Eligible(target))
                        { report.excludedPackageEdges++; continue; }
                        report.eligiblePackageEdges++;
                        if (!byName.Contains(Path.GetFileName(target)))
                        { report.packageEdgesWithoutCandidate++; continue; }
                        Type type = AssetDatabase.GetMainAssetTypeAtPath(target);
                        if (type == null) throw new InvalidOperationException("Could not classify package target: " + target);
                        string[] matches = SampleCopyMatch.Candidates(target, TypeKey(type), sampleRoot, locals);
                        if (matches.Length == 0)
                        { report.packageEdgesWithoutCandidate++; continue; }
                        if (matches.Length > MaxCandidates || report.findings.Count >= MaxFindings)
                            throw new InvalidOperationException("Candidate or finding limit reached.");
                        string guid = AssetDatabase.AssetPathToGUID(target);
                        if (string.IsNullOrEmpty(guid))
                            throw new InvalidOperationException("Package target has no resolved asset identity: " + target);
                        report.findings.Add(new SampleCopyFinding {source = source, packageTarget = target,
                            targetGuid = guid, assetType = type.Name, localCandidates = matches});
                        report.matchingEdges++;
                        if (matches.Length > 1) report.ambiguousEdges++;
                    }
                    report.inspectedAssets++;
                }
                report.incomplete = false;
                report.status = report.matchingEdges == 0 ? "NO_MATCHING_EDGES_OBSERVED" : "REVIEW_MATCHING_EDGES";
                report.reason = "Direct resolved asset paths only. A matching name and main asset type suggests a local counterpart, not an intended replacement.";
            }
            catch (OperationCanceledException) { report.reason = "Canceled; partial results are not a complete review."; }
            catch (Exception e) { report.reason = e.Message; }
            return report;
        }

        public static void ExportNew(SampleCopyReport report, string destination, string projectRoot)
        {
            if (report == null || string.IsNullOrEmpty(destination) || !Path.IsPathRooted(destination) ||
                string.IsNullOrEmpty(projectRoot) || !Path.IsPathRooted(projectRoot))
                throw new ArgumentException("Choose a new absolute report path outside the project.");
            string root = Path.GetFullPath(projectRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string target = Path.GetFullPath(destination);
            if (target.Equals(root, StringComparison.OrdinalIgnoreCase) ||
                target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Report must be outside the Unity project.");
            foreach (string start in new[] { root, Path.GetDirectoryName(target) })
                for (DirectoryInfo d = new DirectoryInfo(start); d != null; d = d.Parent)
                    if (!d.Exists || (d.Attributes & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("Choose existing ordinary directories, not a link.");
            string json = JsonUtility.ToJson(report, true);
            if (json.Length > 8 * 1024 * 1024) throw new IOException("Report exceeds output limit.");
            using (var stream = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false))) writer.Write(json);
        }
    }
}
#endif
