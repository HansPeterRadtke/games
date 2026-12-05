#if UNITY_EDITOR || HPR_ARCHIVE_HEADLESS
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace HPR.ArchivePreflight
{
    [Serializable]
    public sealed class HprSavedReferenceImpactFinding
    {
        public string kind, assetPath, fileID, oldGuid, oldArchivePath, updatedGuid,
            updatedArchivePath, oldPathOccupantGuid, guidance;
        public int line;
        public bool pathChanged, sourceChanged, importerChanged, assetKindChanged;
    }

    [Serializable]
    public sealed class HprSavedReferenceFileCoverage
    {
        public string assetPath, status, sha256, detail;
        public int oldGuidCandidates, affectedCandidates, unclassifiedMentions;
    }

    [Serializable]
    public sealed class HprSavedReferenceImpactReport
    {
        public int schemaVersion = 1;
        public string status = "INCOMPLETE", limitation, oldArchiveName, updatedArchiveName,
            oldInventoryFingerprint, updatedInventoryFingerprint, reason;
        public bool incomplete = true;
        public int selectedFiles, scannedFiles, oldGuidCandidates, affectedCandidates,
            stableCandidates, unclassifiedMentions;
        public HprSavedReferenceFileCoverage[] files = new HprSavedReferenceFileCoverage[0];
        public HprSavedReferenceImpactFinding[] findings = new HprSavedReferenceImpactFinding[0];
    }

    /// <summary>
    /// A bounded textual candidate review, not a Unity YAML deserializer or an
    /// importer. Matches only canonical saved single-line object-reference maps.
    /// Explicitly selected files; no project traversal, asset opening or saving.
    /// Unsupported mentions are reported separately, never counted as stable.
    /// </summary>
    public static class HprArchiveSavedReferenceImpact
    {
        private const int MaxFiles = 128, MaxFileBytes = 4 * 1024 * 1024,
            MaxTotalBytes = 32 * 1024 * 1024, MaxLineChars = 65536, MaxFindings = 1000;
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);
        private static readonly HashSet<string> Extensions = new HashSet<string>(
            new[] { ".unity", ".prefab", ".asset", ".mat", ".controller",
                ".anim", ".overrideController", ".playable", ".mask", ".physicMaterial",
                ".physicsMaterial2D" }, StringComparer.OrdinalIgnoreCase);
        private static readonly Regex GuidToken = new Regex(
            @"(?<![0-9A-Za-z])[0-9a-fA-F]{32}(?![0-9A-Za-z])", RegexOptions.CultureInvariant,
            TimeSpan.FromMilliseconds(150));
        private static readonly Regex ObjectMap = new Regex(
            @"^[ \t]*(?:(?:-[ \t]*)?[A-Za-z_][A-Za-z0-9_.-]*[ \t]*:[ \t]*|-[ \t]*)\{[ \t]*fileID[ \t]*:[ \t]*(?<id>-?[0-9]{1,20})[ \t]*,[ \t]*guid[ \t]*:[ \t]*(?<guid>[a-fA-F0-9]{32})[ \t]*,[ \t]*type[ \t]*:[ \t]*[0-9]{1,4}[ \t]*\}[ \t]*$",
            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(150));
        // A canonical-looking line inside a YAML block scalar is only a mention.
        private static readonly Regex BlockScalar = new Regex(
            @"^[ \t]*(?:(?:-[ \t]*)?[A-Za-z_][A-Za-z0-9_.-]*[ \t]*:[ \t]*|-[ \t]*)[|>](?:[1-9][+-]?|[+-][1-9]?|[+-])?[ \t]*(?:#.*)?$",
            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(150));
        private static readonly Regex DocumentHeader = new Regex(
            @"^--- !u![0-9]{1,10} &-?[0-9]{1,20}(?: stripped)?[ \t]*$",
            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(150));
        private const string Limits = "Selected saved text files only; one-line canonical Unity object-reference " +
            "candidates are not proof of resolved objects. Binary/unsupported files, other YAML forms, " +
            "unsaved edits, dynamic/path-based lookups, imported subasset fileID survival, project-wide reachability " +
            "and actual import behavior are not certified. An asset omitted from a proposed classic archive " +
            "is not proof that Unity removes it on import. Test a disposable populated buyer project.";

        private static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        // Stable fingerprint of the strictly inspected supported archive asset
        // inventory, not a claim about equality of the compressed TAR container.
        private static string Fingerprint(HprArchiveInspection report)
        {
            var text = new StringBuilder();
            foreach (var a in report.assets.OrderBy(x => x.guid, StringComparer.Ordinal))
            {
                text.Append(a.guid).Append('|').Append(a.assetPath.Length).Append(':')
                    .Append(a.assetPath).Append('|').Append(a.isFolder ? 'D' : 'F').Append('|')
                    .Append(a.sourceBytes.ToString(CultureInfo.InvariantCulture)).Append('|')
                    .Append(a.sourceHash).Append('|').Append(a.importerHash).Append('\n');
            }
            return Hash(StrictUtf8.GetBytes(text.ToString()));
        }

        private static bool IsSelectedAssetPath(string path)
        {
            return !string.IsNullOrEmpty(path) && path.Length <= 512 &&
                path.StartsWith("Assets/", StringComparison.Ordinal) &&
                path.IndexOfAny(new[] {'\\', ':', '\0'}) < 0 && !path.Any(char.IsControl) &&
                path.Split('/').All(x => x.Length != 0 && x != "." && x != "..") &&
                Extensions.Contains(Path.GetExtension(path));
        }

        private static void OrdinaryDirectoryChain(string path)
        {
            for (var dir = new DirectoryInfo(path); dir != null; dir = dir.Parent)
            {
                if (!dir.Exists || (dir.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory)
                    throw new IOException("Missing or linked directory in selected path.");
            }
        }

        private static byte[] ReadSavedFile(string root, string relative, int remaining)
        {
            string file = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
            OrdinaryDirectoryChain(Path.GetDirectoryName(file));
            var before = new FileInfo(file);
            if (!before.Exists ||
                (before.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint | FileAttributes.Device)) != 0 ||
                before.Length < 1 || before.Length > MaxFileBytes || before.Length > remaining)
                throw new IOException("Missing, linked, unsupported or oversized selected file.");
            long bytes = before.Length;
            DateTime stamp = before.LastWriteTimeUtc;
            var raw = new byte[(int)bytes];
            using (var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (!input.CanSeek || input.Length != bytes)
                    throw new IOException("Selected file changed or is not seekable.");
                int total = 0;
                while (total < raw.Length)
                {
                    int n = input.Read(raw, total, raw.Length - total);
                    if (n <= 0) throw new IOException("Selected file was truncated during scan.");
                    total += n;
                }
                if (input.ReadByte() != -1) throw new IOException("Selected file grew during scan.");
            }
            before.Refresh();
            if (!before.Exists || before.Length != bytes || before.LastWriteTimeUtc != stamp ||
                (before.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint | FileAttributes.Device)) != 0)
                throw new IOException("Selected file changed during scan; save and retry.");
            return raw;
        }

        public static HprSavedReferenceImpactReport Analyze(HprArchiveInspection oldArchive,
            HprArchiveInspection proposed, string projectRoot, string[] selectedPaths,
            Func<bool> canceled = null)
        {
            var report = new HprSavedReferenceImpactReport { limitation = Limits,
                oldArchiveName = oldArchive == null ? "" : oldArchive.archiveFilename,
                updatedArchiveName = proposed == null ? "" : proposed.archiveFilename,
                selectedFiles = selectedPaths == null ? 0 : selectedPaths.Length };
            if (!HprArchiveCoexistence.Valid(oldArchive) || !HprArchiveCoexistence.Valid(proposed))
            { report.reason = "Two complete strict archive inventories required."; return report; }
            if (selectedPaths == null || selectedPaths.Length == 0 || selectedPaths.Length > MaxFiles)
            { report.reason = "Select one to 128 saved Assets files; no folders expanded."; return report; }
            if (selectedPaths.Distinct(StringComparer.OrdinalIgnoreCase).Count() != selectedPaths.Length)
            { report.reason = "Duplicate or case-conflicting selections."; return report; }
            if (string.IsNullOrEmpty(projectRoot) || !Path.IsPathRooted(projectRoot))
            { report.reason = "Absolute saved project root required."; return report; }
            string root;
            try { root = Path.GetFullPath(projectRoot); OrdinaryDirectoryChain(root); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            { report.reason = "Invalid or linked project root."; return report; }

            report.oldInventoryFingerprint = Fingerprint(oldArchive);
            report.updatedInventoryFingerprint = Fingerprint(proposed);
            var oldByGuid = oldArchive.assets.ToDictionary(a => a.guid, StringComparer.Ordinal);
            var newByGuid = proposed.assets.ToDictionary(a => a.guid, StringComparer.Ordinal);
            var newByPath = proposed.assets.ToDictionary(a => a.assetPath, StringComparer.OrdinalIgnoreCase);
            var files = new List<HprSavedReferenceFileCoverage>();
            var findings = new List<HprSavedReferenceImpactFinding>();
            report.incomplete = false;
            int remaining = MaxTotalBytes;
            bool Add(HprSavedReferenceImpactFinding row)
            {
                if (findings.Count >= MaxFindings)
                {
                    report.incomplete = true;
                    report.reason = "Finding cap reached; further matches not enumerated.";
                    return false;
                }
                findings.Add(row);
                return true;
            }

            foreach (string relative in selectedPaths.OrderBy(x => x, StringComparer.Ordinal))
            {
                if (canceled != null && canceled())
                { report.incomplete = true; report.reason = "Selection scan canceled."; break; }
                var coverage = new HprSavedReferenceFileCoverage
                {
                    assetPath = IsSelectedAssetPath(relative) ? relative : "(unsupported selection)", status = "NOT_SCANNED", detail = ""
                };
                files.Add(coverage);
                if (!IsSelectedAssetPath(relative))
                {
                    report.incomplete = true;
                    coverage.detail = "Not an explicitly supported saved Assets file.";
                    continue;
                }
                try
                {
                    byte[] raw = ReadSavedFile(root, relative, remaining);
                    remaining -= raw.Length;
                    coverage.sha256 = Hash(raw);
                    string contents = StrictUtf8.GetString(raw).TrimStart('\uFEFF');
                    if (!contents.StartsWith("%YAML 1.1", StringComparison.Ordinal) ||
                        contents.IndexOf('\0') >= 0)
                        throw new InvalidDataException("Not a supported saved Unity YAML text file.");
                    using (var reader = new StringReader(contents))
                    {
                        if (reader.ReadLine() != "%YAML 1.1" ||
                            reader.ReadLine() != "%TAG !u! tag:unity3d.com,2011:")
                            throw new InvalidDataException("Expected Unity YAML header is absent.");
                        string line;
                        int number = 2;
                        bool finished = true, seenDocument = false;
                        int blockIndent = -1;
                        while ((line = reader.ReadLine()) != null)
                        {
                            number++;
                            if (number % 256 == 0 && canceled != null && canceled())
                            {
                                report.incomplete = true;
                                report.reason = "Selection scan canceled.";
                                finished = false; break;
                            }
                            if (line.Length > MaxLineChars)
                            { report.incomplete = true; coverage.detail = "Line cap reached."; finished = false; break; }
                            if (line.StartsWith("---", StringComparison.Ordinal))
                            {
                                if (!DocumentHeader.IsMatch(line))
                                { report.incomplete = true; coverage.detail = "Unsupported Unity document boundary."; finished = false; break; }
                                seenDocument = true; blockIndent = -1; continue;
                            }
                            if (!seenDocument && !string.IsNullOrWhiteSpace(line))
                            { report.incomplete = true; coverage.detail = "Missing Unity document boundary."; finished = false; break; }

                            // One exact canonical object map, not an arbitrary GUID substring.
                            int indent = 0;
                            while (indent < line.Length && line[indent] == ' ') indent++;
                            if (blockIndent >= 0 && !string.IsNullOrWhiteSpace(line) && indent <= blockIndent)
                                blockIndent = -1;
                            Match map = blockIndent < 0 ? ObjectMap.Match(line) : Match.Empty;
                            if (blockIndent < 0 && BlockScalar.IsMatch(line)) blockIndent = indent;
                            long id;
                            string recognized = null;
                            HprArchivedAsset old;
                            if (map.Success && long.TryParse(map.Groups["id"].Value, NumberStyles.AllowLeadingSign,
                                CultureInfo.InvariantCulture, out id) && id != 0 &&
                                oldByGuid.TryGetValue(map.Groups["guid"].Value.ToLowerInvariant(), out old))
                            {
                                recognized = old.guid;
                                coverage.oldGuidCandidates++; report.oldGuidCandidates++;
                                HprArchivedAsset next, occupant;
                                newByGuid.TryGetValue(old.guid, out next);
                                newByPath.TryGetValue(old.assetPath, out occupant);
                                bool moved = next != null && old.assetPath != next.assetPath;
                                bool source = next != null && (old.sourceHash != next.sourceHash || old.sourceBytes != next.sourceBytes);
                                bool importer = next != null && old.importerHash != next.importerHash;
                                bool kind = next != null && old.isFolder != next.isFolder;
                                bool reused = occupant != null && occupant.guid != old.guid;
                                if (next != null && !moved && !source && !importer && !kind && !reused)
                                    report.stableCandidates++;
                                else
                                {
                                    report.affectedCandidates++; coverage.affectedCandidates++;
                                    string code = next == null ? (reused ? "OLD_GUID_MISSING_PATH_REUSED" : "OLD_GUID_NOT_IN_PROPOSED_ARCHIVE") :
                                        (kind ? "ASSET_KIND_CHANGED" : reused ? "OLD_PATH_REUSED_GUID_RETAINED" :
                                        moved ? "GUID_RETAINED_PATH_MOVED" : "GUID_RETAINED_CONTENT_OR_IMPORT_CHANGED");
                                    string advice = next == null ?
                                        "This saved candidate uses the old GUID, which is not included in the proposed archive. Actual deletion/import behavior is not established." :
                                        "The GUID remains in the proposed archive. Verify path lookups, actual imported object and local fileID; a retained GUID alone is not compatibility.";
                                    if (!Add(new HprSavedReferenceImpactFinding
                                    {
                                        kind = code, assetPath = relative, line = number,
                                        fileID = id.ToString(CultureInfo.InvariantCulture), oldGuid = old.guid,
                                        oldArchivePath = old.assetPath, updatedGuid = next == null ? "" : next.guid,
                                        updatedArchivePath = next == null ? "" : next.assetPath,
                                        oldPathOccupantGuid = occupant == null ? "" : occupant.guid,
                                        pathChanged = moved, sourceChanged = source, importerChanged = importer,
                                        assetKindChanged = kind, guidance = advice
                                    }))
                                    { finished = false; break; }
                                }
                            }
                            // Mention-only rows deliberately exclude the text itself: it could
                            // contain project secrets or be prose rather than an object reference.
                            foreach (Match token in GuidToken.Matches(line))
                            {
                                string guid = token.Value.ToLowerInvariant();
                                if (guid == recognized || !oldByGuid.ContainsKey(guid)) continue;
                                report.unclassifiedMentions++; coverage.unclassifiedMentions++;
                                report.incomplete = true;
                                if (!Add(new HprSavedReferenceImpactFinding
                                {
                                    kind = "UNCLASSIFIED_OLD_GUID_MENTION", assetPath = relative, line = number,
                                    oldGuid = guid, oldArchivePath = oldByGuid[guid].assetPath,
                                    guidance = "Possible old GUID in unsupported or non-reference text; inspect manually."
                                }))
                                { finished = false; break; }
                            }
                            if (!finished) break;
                        }
                        if (!seenDocument)
                        { finished = false; coverage.detail = "No Unity document boundary."; report.incomplete = true; }
                        if (finished)
                        {
                            report.scannedFiles++;
                            coverage.status = coverage.unclassifiedMentions == 0 ? "SCANNED_LIMITED_TEXT" : "SCANNED_WITH_UNCLASSIFIED_MENTIONS";
                        }
                        else coverage.status = "PARTIAL";
                    }
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException ||
                    e is ArgumentException || e is InvalidDataException || e is DecoderFallbackException || e is RegexMatchTimeoutException)
                {
                    report.incomplete = true;
                    coverage.status = "NOT_SCANNED_OR_PARTIAL";
                    coverage.detail = "Unsupported, changed, unreadable or oversized file: " + e.GetType().Name;
                }
                if (report.reason != null) break;
            }
            if (files.Count != selectedPaths.Length || report.scannedFiles != selectedPaths.Length)
                report.incomplete = true;
            report.files = files.ToArray(); report.findings = findings.ToArray();
            report.status = report.incomplete ? "INCOMPLETE" :
                report.affectedCandidates > 0 ? "REVIEW_AFFECTED_SAVED_CANDIDATES" : "NO_AFFECTED_CANDIDATES_IN_CHECKED_TEXT";
            if (report.reason == null)
                report.reason = report.incomplete ? "Not every selected saved reference candidate was classified." :
                    "Bounded saved text review completed; this is not a native compatibility result.";
            return report;
        }

        // Only a new out-of-project report is allowed. No asset modification.
        public static void ExportNew(string json, string fullPath, string projectRoot)
        {
            if (string.IsNullOrEmpty(json) || json.Length > 8 * 1024 * 1024 ||
                string.IsNullOrEmpty(fullPath) || !Path.IsPathRooted(fullPath) ||
                string.IsNullOrEmpty(projectRoot) || !Path.IsPathRooted(projectRoot))
                throw new ArgumentException("Valid bounded JSON and absolute destination required.");
            string root = Path.GetFullPath(projectRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string target = Path.GetFullPath(fullPath);
            if (target.Equals(root, StringComparison.OrdinalIgnoreCase) ||
                target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Choose a new report outside the Unity project.");
            OrdinaryDirectoryChain(Path.GetDirectoryName(target));
            using (var file = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(file, new UTF8Encoding(false)))
                writer.Write(json);
        }
    }
}
#endif
