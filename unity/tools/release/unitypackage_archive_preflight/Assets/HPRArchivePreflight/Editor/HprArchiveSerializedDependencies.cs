#if UNITY_EDITOR || HPR_ARCHIVE_HEADLESS
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace HPR.ArchivePreflight
{
    [Serializable]
    public sealed class HprArchiveDependencyCandidate
    {
        public string guid, fileID;
        public int line;
    }

    [Serializable]
    public sealed class HprArchivePayloadCoverage
    {
        public string assetPath, assetGuid, sourceHash, status;
        public int unclassifiedMentions;
        public HprArchiveDependencyCandidate[] candidates = new HprArchiveDependencyCandidate[0];
    }

    [Serializable]
    public sealed class HprArchiveDependencyFinding
    {
        public string kind, sourcePath, sourceGuid, targetGuid, fileID, baselinePath;
        public int line;
    }

    [Serializable]
    public sealed class HprArchiveDependencyReport
    {
        public int schemaVersion = 1;
        public string status = "INCOMPLETE", reason, limitation, proposedArchive, baselineArchive;
        public bool incomplete = true;
        public int archiveAssets, supportedPayloads, scannedPayloads, unsupportedPayloads,
            includedCandidates, builtinCandidates, externalCandidates, baselineOnlyCandidates,
            unclassifiedMentions;
        public HprArchivePayloadCoverage[] coverage = new HprArchivePayloadCoverage[0];
        public HprArchiveDependencyFinding[] findings = new HprArchiveDependencyFinding[0];
    }

    // Only canonical saved Unity text object-reference candidates. Neither the
    // existence of a target GUID nor a reserved builtin-looking GUID certifies
    // a local object/fileID, importer behavior, or a complete dependency graph.
    public static class HprArchiveSerializedDependencies
    {
        internal const int MaxCaptureBytes = 262144, MaxTotalCaptureBytes = 32 * 1024 * 1024,
            MaxCandidates = 20000, MaxPerFileCandidates = 2000;
        private const int MaxFindings = 1000;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly HashSet<string> Extensions = new HashSet<string>(
            new[] { ".unity", ".prefab", ".asset", ".mat", ".controller", ".anim",
                ".overrideController", ".playable", ".mask", ".physicMaterial", ".physicsMaterial2D" },
            StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> BuiltinGuids = new HashSet<string>(StringComparer.Ordinal)
        {
            "0000000000000000e000000000000000", "0000000000000000f000000000000000"
        };
        private static readonly Regex Header = new Regex(
            @"^--- !u![0-9]{1,10} &-?[0-9]{1,20}(?: stripped)?[ \t]*$",
            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(150));
        private static readonly Regex Map = new Regex(
            @"^[ \t]*(?:(?:-[ \t]*)?[A-Za-z_][A-Za-z0-9_.-]*[ \t]*:[ \t]*|-[ \t]*)\{[ \t]*fileID[ \t]*:[ \t]*(?<id>-?[0-9]{1,20})[ \t]*,[ \t]*guid[ \t]*:[ \t]*(?<guid>[a-fA-F0-9]{32})[ \t]*,[ \t]*type[ \t]*:[ \t]*[0-9]{1,4}[ \t]*\}[ \t]*$",
            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(150));
        private static readonly Regex GuidField = new Regex(
            @"(?<![A-Za-z0-9_])guid[ \t]*:", RegexOptions.CultureInvariant,
            TimeSpan.FromMilliseconds(150));
        private static readonly Regex BlockScalar = new Regex(
            @"^[ \t]*(?:(?:-[ \t]*)?[A-Za-z_][A-Za-z0-9_.-]*[ \t]*:[ \t]*|-[ \t]*)[|>](?:[1-9][+-]?|[+-][1-9]?|[+-])?[ \t]*(?:#.*)?$",
            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(150));
        private static readonly Regex Hex = new Regex("^[0-9a-f]{32}$", RegexOptions.CultureInvariant);
        private const string Limits = "Checks only canonical object-reference GUID candidates in bounded saved Unity " +
            "text payloads inside the proposed classic archive. No import, extraction or project write. " +
            "Binary assets, scripts, metadata importer dependencies, other formats, local fileID resolution and " +
            "dynamic references are not certified. An external GUID can legitimately belong to Unity, a package, " +
            "or a customer's project. A baseline archive is evidence of archive membership, not installation.";

        internal static bool Supports(string assetPath) => Extensions.Contains(Path.GetExtension(assetPath));

        internal static HprArchivePayloadCoverage Read(byte[] data, int remainingCandidates)
        {
            var result = new HprArchivePayloadCoverage { status = "NOT_SCANNED_LIMIT" };
            if (data == null) return result;
            var refs = new List<HprArchiveDependencyCandidate>();
            result.status = "NOT_SUPPORTED_SAVED_TEXT";
            try
            {
                // Check the header without decoding arbitrary binary assets.
                string prefix = Encoding.ASCII.GetString(data, 0, Math.Min(data.Length, 14));
                bool bom = data.Length >= 3 && data[0] == 239 && data[1] == 187 && data[2] == 191;
                if (!prefix.StartsWith("%YAML", StringComparison.Ordinal) && !bom) return result;
                string content = Utf8.GetString(data).TrimStart('\uFEFF');
                if (content.IndexOf('\0') >= 0) return result;
                using (var reader = new StringReader(content))
                {
                    if (reader.ReadLine() != "%YAML 1.1" ||
                        reader.ReadLine() != "%TAG !u! tag:unity3d.com,2011:") return result;
                    int number = 2, blockIndent = -1;
                    bool seenDocument = false;
                    result.status = "SCANNED_LIMITED_TEXT";
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        number++;
                        if (line.Length > 65536) { result.status = "PARTIAL"; break; }
                        if (line.StartsWith("---", StringComparison.Ordinal))
                        {
                            if (!Header.IsMatch(line)) { result.status = "PARTIAL"; break; }
                            seenDocument = true; blockIndent = -1; continue;
                        }
                        if (!seenDocument && !string.IsNullOrWhiteSpace(line))
                        { result.status = "PARTIAL"; break; }
                        int indent = 0;
                        while (indent < line.Length && line[indent] == ' ') indent++;
                        if (blockIndent >= 0 && !string.IsNullOrWhiteSpace(line) && indent <= blockIndent)
                            blockIndent = -1;
                        Match m = blockIndent < 0 ? Map.Match(line) : Match.Empty;
                        if (blockIndent < 0 && BlockScalar.IsMatch(line)) blockIndent = indent;
                        long id;
                        if (m.Success && long.TryParse(m.Groups["id"].Value, NumberStyles.AllowLeadingSign,
                            CultureInfo.InvariantCulture, out id) && id != 0 &&
                            m.Groups["guid"].Value != "00000000000000000000000000000000")
                        {
                            if (refs.Count >= Math.Min(MaxPerFileCandidates, remainingCandidates))
                            { result.status = "PARTIAL_LIMIT"; break; }
                            refs.Add(new HprArchiveDependencyCandidate
                            {
                                guid = m.Groups["guid"].Value.ToLowerInvariant(),
                                fileID = id.ToString(CultureInfo.InvariantCulture), line = number
                            });
                        }
                        else if (GuidField.IsMatch(line)) result.unclassifiedMentions++;
                    }
                    if (!seenDocument) result.status = "NOT_SUPPORTED_SAVED_TEXT";
                    if (result.status == "SCANNED_LIMITED_TEXT" && result.unclassifiedMentions != 0)
                        result.status = "SCANNED_WITH_UNCLASSIFIED_MENTIONS";
                }
            }
            catch (Exception e) when (e is DecoderFallbackException || e is RegexMatchTimeoutException)
            { result.status = "PARTIAL"; }
            result.candidates = refs.ToArray();
            return result;
        }

        public static HprArchiveDependencyReport Analyze(HprArchiveInspection proposed,
            HprArchiveInspection baseline = null)
        {
            var result = new HprArchiveDependencyReport { limitation = Limits,
                proposedArchive = proposed == null ? "" : proposed.archiveFilename,
                baselineArchive = baseline == null ? "" : baseline.archiveFilename };
            if (!HprArchiveCoexistence.Valid(proposed) || !proposed.serializedScanRequested ||
                proposed.serializedPayloads == null ||
                (baseline != null && !HprArchiveCoexistence.Valid(baseline)))
            { result.reason = "Complete strict proposed inventory with serialized scan requested, and valid optional baseline, required."; return result; }
            var expected = proposed.assets.Where(a => !a.isFolder && Supports(a.assetPath))
                .ToDictionary(a => a.guid, StringComparer.Ordinal);
            var proposedByGuid = proposed.assets.ToDictionary(a => a.guid, StringComparer.Ordinal);
            var baselineByGuid = baseline == null ? new Dictionary<string,HprArchivedAsset>() :
                baseline.assets.ToDictionary(a => a.guid, StringComparer.Ordinal);
            result.archiveAssets = proposed.assets.Length;
            result.supportedPayloads = expected.Count;
            result.unsupportedPayloads = proposed.assets.Count(a => !a.isFolder) - expected.Count;
            // Do not accept an inconsistent caller-supplied evidence snapshot.
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int total = 0;
            if (proposed.serializedPayloads.Length != expected.Count)
            { result.reason = "Incomplete serialized payload inventory."; return result; }
            foreach (var row in proposed.serializedPayloads)
            {
                HprArchivedAsset a;
                if (row == null || string.IsNullOrEmpty(row.assetGuid) || !expected.TryGetValue(row.assetGuid, out a) ||
                    !seen.Add(row.assetGuid) || row.assetPath != a.assetPath || row.sourceHash != a.sourceHash ||
                    row.candidates == null || row.candidates.Length > MaxPerFileCandidates ||
                    row.unclassifiedMentions < 0 || row.unclassifiedMentions > MaxCaptureBytes ||
                    row.candidates.Any(c => c == null || c.guid == null || !Hex.IsMatch(c.guid) ||
                        c.guid == "00000000000000000000000000000000" || c.line < 3 ||
                        c.line > MaxCaptureBytes || string.IsNullOrEmpty(c.fileID) ||
                        !long.TryParse(c.fileID, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long id) || id == 0))
                { result.reason = "Inconsistent serialized payload evidence."; return result; }
                total += row.candidates.Length;
                if (total > MaxCandidates) { result.reason = "Serialized candidate limit exceeded."; return result; }
            }
            var findings = new List<HprArchiveDependencyFinding>();
            result.incomplete = expected.Count == 0;
            foreach (var row in proposed.serializedPayloads.OrderBy(a => a.assetPath, StringComparer.Ordinal))
            {
                if (row.status == "SCANNED_LIMITED_TEXT" && row.unclassifiedMentions == 0) result.scannedPayloads++;
                else result.incomplete = true;
                result.unclassifiedMentions += row.unclassifiedMentions;
                foreach (var reference in row.candidates)
                {
                    HprArchivedAsset target;
                    if (proposedByGuid.TryGetValue(reference.guid, out target))
                    { result.includedCandidates++; continue; }
                    if (BuiltinGuids.Contains(reference.guid))
                    { result.builtinCandidates++; continue; }
                    result.externalCandidates++;
                    HprArchivedAsset prior;
                    bool inBaseline = baselineByGuid.TryGetValue(reference.guid, out prior);
                    if (inBaseline) result.baselineOnlyCandidates++;
                    if (findings.Count == MaxFindings) { result.incomplete = true; continue; }
                    findings.Add(new HprArchiveDependencyFinding
                    {
                        kind = inBaseline ? "GUID_ONLY_IN_BASELINE_ARCHIVE" : "GUID_NOT_IN_PROPOSED_ARCHIVE",
                        sourcePath = row.assetPath, sourceGuid = row.assetGuid, targetGuid = reference.guid,
                        fileID = reference.fileID, line = reference.line,
                        baselinePath = inBaseline ? prior.assetPath : ""
                    });
                }
            }
            result.coverage = proposed.serializedPayloads;
            result.findings = findings.ToArray();
            result.status = result.incomplete ? "INCOMPLETE" : result.externalCandidates != 0 ?
                "REVIEW_EXTERNAL_GUID_CANDIDATES" : "NO_EXTERNAL_GUID_CANDIDATES_IN_CHECKED_TEXT";
            result.reason = result.incomplete ?
                "No supported payloads, unclassified text, scan or finding limits; retained evidence is partial." :
                "Bounded saved-text inspection finished. Verify the required dependencies in a real disposable buyer project.";
            return result;
        }
    }
}
#endif
