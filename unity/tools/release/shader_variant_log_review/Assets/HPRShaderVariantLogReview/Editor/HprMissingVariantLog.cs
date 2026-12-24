#if UNITY_EDITOR || HPR_LOG_CONTRACT_TEST
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace HPR.ShaderVariantLogReview
{
    [Serializable]
    public sealed class MissingVariant
    {
        public string shader, stage, keywords;
        public int subshader, pass, occurrences, firstLine, lastLine;
        // A length-independent key: no separator is admitted in any input field.
        internal string Key => shader + "\u001f" + subshader.ToString(CultureInfo.InvariantCulture) + "\u001f" +
            pass.ToString(CultureInfo.InvariantCulture) + "\u001f" + stage + "\u001f" + keywords;
    }

    [Serializable]
    public sealed class VariantLogReport
    {
        public string filename, sha256, status, reason;
        public bool incomplete = true;
        public int lines, recognizedOccurrences, unclassifiedCandidates, distinctSignatures;
        public MissingVariant[] findings = new MissingVariant[0];
    }

    [Serializable]
    public sealed class VariantComparisonRow
    {
        public MissingVariant signature;
        public int baselineOccurrences, currentOccurrences;
        public string change;
    }

    [Serializable]
    public sealed class VariantLogComparison
    {
        public string status, reason;
        public bool incomplete;
        public VariantLogReport baseline, current;
        public int newSignatures, repeatedSignatures, notObservedAgain;
        public VariantComparisonRow[] rows = new VariantComparisonRow[0];
    }

    /// <summary>
    /// Reads only explicitly supplied, closed, bounded UTF-8 log snapshots.
    /// No shader loading, stripping hook, settings mutation or build is performed.
    /// </summary>
    public static class HprMissingVariantLog
    {
        public const int MaxBytes = 32 * 1024 * 1024;
        public const int MaxLines = 250000;
        public const int MaxLineLength = 8192;
        public const int MaxSignatures = 5000;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly Regex Pattern = new Regex(
            @"^Shader (?<shader>[^,\x00-\x1f]+), subshader (?<sub>[0-9]+), pass (?<pass>[0-9]+), stage (?<stage>[a-zA-Z0-9_]+): variant (?<keys>.+) not found\.?$",
            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
        private static readonly Regex Keyword = new Regex(@"^[A-Za-z0-9_]+$",
            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

        private static bool Candidate(string line)
        {
            return line.IndexOf("Shader ", StringComparison.OrdinalIgnoreCase) >= 0 &&
                line.IndexOf("variant", StringComparison.OrdinalIgnoreCase) >= 0 &&
                (line.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 line.IndexOf("missing", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static MissingVariant Parse(string line)
        {
            // The documented terminal full stop follows "not found"; it is
            // not a shader keyword character. Do not normalize punctuation
            // inside the keyword list.
            if (line.EndsWith("not found.", StringComparison.Ordinal)) line = line.Substring(0, line.Length - 1);
            var match = Pattern.Match(line);
            if (!match.Success) return null;
            int sub, pass;
            if (!int.TryParse(match.Groups["sub"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out sub) ||
                !int.TryParse(match.Groups["pass"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out pass))
                return null;
            string shader = match.Groups["shader"].Value.Trim();
            if (shader.Length == 0 || shader.Length > 512) return null;
            string value = match.Groups["keys"].Value.Trim();
            string[] keys = value == "<no keywords>" ? new string[0] :
                value.Split(new[] {' ', '\t'}, StringSplitOptions.RemoveEmptyEntries);
            if (keys.Length > 256 || keys.Any(k => k.Length > 128 || !Keyword.IsMatch(k))) return null;
            if (keys.Distinct(StringComparer.Ordinal).Count() != keys.Length) return null;
            Array.Sort(keys, StringComparer.Ordinal);
            return new MissingVariant { shader = shader, subshader = sub, pass = pass,
                stage = match.Groups["stage"].Value, keywords = string.Join(" ", keys) };
        }

        private static void OrdinaryDirectoryChain(string path)
        {
            if (string.IsNullOrEmpty(path) || !Path.IsPathRooted(path)) throw new IOException("Absolute directory required.");
            for (var dir = new DirectoryInfo(Path.GetFullPath(path)); dir != null; dir = dir.Parent)
                if (!dir.Exists || (dir.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Choose a path through existing ordinary directories, not a link.");
        }

        public static void ExportNew(string json, string destination, string projectRoot)
        {
            if (string.IsNullOrEmpty(json) || json.Length > 16 * 1024 * 1024 ||
                string.IsNullOrEmpty(destination) || !Path.IsPathRooted(destination) ||
                string.IsNullOrEmpty(projectRoot) || !Path.IsPathRooted(projectRoot))
                throw new ArgumentException("Valid bounded JSON and absolute destination required.");
            string root = Path.GetFullPath(projectRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string target = Path.GetFullPath(destination);
            OrdinaryDirectoryChain(root);
            OrdinaryDirectoryChain(Path.GetDirectoryName(target));
            if (target.Equals(root, StringComparison.OrdinalIgnoreCase) ||
                target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Choose a new report outside the Unity project.");
            using (var stream = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                writer.Write(json);
        }

        public static VariantLogReport Scan(string path, Func<bool> cancel = null)
        {
            var result = new VariantLogReport {status = "INCOMPLETE", reason = "No complete log snapshot."};
            var groups = new Dictionary<string, MissingVariant>(StringComparer.Ordinal);
            try
            {
                if (string.IsNullOrEmpty(path) || !Path.IsPathRooted(path))
                    throw new IOException("Choose an explicit absolute local log path.");
                path = Path.GetFullPath(path);
                result.filename = Path.GetFileName(path);
                OrdinaryDirectoryChain(Path.GetDirectoryName(path));
                var info = new FileInfo(path);
                if (!info.Exists || (info.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint | FileAttributes.Device)) != 0)
                    throw new IOException("Choose an ordinary saved log, not a directory or link.");
                if (info.Length == 0) throw new IOException("Empty log snapshot; no test evidence.");
                if (info.Length > MaxBytes) throw new IOException("Log exceeds the 32 MiB supported snapshot limit.");
                long length = info.Length;
                DateTime modified = info.LastWriteTimeUtc;
                byte[] bytes;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (stream.Length != length) throw new IOException("Log changed before reading.");
                    bytes = new byte[(int)length];
                    int offset = 0;
                    while (offset < bytes.Length)
                    {
                        if (cancel != null && cancel()) throw new OperationCanceledException();
                        int n = stream.Read(bytes, offset, Math.Min(65536, bytes.Length - offset));
                        if (n <= 0) throw new IOException("Log changed while reading.");
                        offset += n;
                    }
                    if (stream.ReadByte() != -1) throw new IOException("Log grew while reading.");
                }
                info.Refresh();
                if (!info.Exists || info.Length != length || info.LastWriteTimeUtc != modified)
                    throw new IOException("Log changed while reading; use a closed snapshot.");
                using (var hash = SHA256.Create())
                    result.sha256 = BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
                string text = Utf8.GetString(bytes);
                if (text.Length != 0 && text[0] == '\ufeff') text = text.Substring(1);
                if (text.IndexOf('\0') >= 0) throw new IOException("Unsupported binary or non-UTF-8 log.");
                using (var reader = new StringReader(text))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        if (++result.lines > MaxLines) throw new IOException("Log exceeds line limit.");
                        if (result.lines % 1024 == 0 && cancel != null && cancel()) throw new OperationCanceledException();
                        if (line.Length > MaxLineLength)
                        {
                            result.unclassifiedCandidates++;
                            continue;
                        }
                        line = line.Trim();
                        if (!Candidate(line)) continue;
                        var signature = Parse(line);
                        if (signature == null) { result.unclassifiedCandidates++; continue; }
                        MissingVariant old;
                        if (!groups.TryGetValue(signature.Key, out old))
                        {
                            if (groups.Count >= MaxSignatures) throw new IOException("Unique missing-signature limit reached.");
                            old = signature; old.firstLine = result.lines; groups.Add(old.Key, old);
                        }
                        old.occurrences++; old.lastLine = result.lines; result.recognizedOccurrences++;
                    }
                }
                // A trailing unfinished candidate must not become an affirmative result.
                result.incomplete = result.unclassifiedCandidates != 0;
                result.status = result.incomplete ? "INCOMPLETE" :
                    groups.Count > 0 ? "MISSING_VARIANTS_OBSERVED" : "NO_SUPPORTED_MISSING_MESSAGES_OBSERVED";
                result.reason = result.incomplete ? "Some lines exceed the supported format or limits." :
                    "Only the explicit supported missing-variant messages in this saved snapshot are counted.";
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException ||
                e is ArgumentException || e is OperationCanceledException || e is RegexMatchTimeoutException ||
                e is NotSupportedException)
            { result.incomplete = true; result.status = "INCOMPLETE"; result.reason = e is OperationCanceledException ?
                "Canceled. No clean result." : e.Message; }
            result.findings = groups.Values.OrderByDescending(x => x.occurrences).ThenBy(x => x.Key, StringComparer.Ordinal).ToArray();
            result.distinctSignatures = result.findings.Length;
            return result;
        }

        public static VariantLogComparison Compare(VariantLogReport baseline, VariantLogReport current)
        {
            if (baseline == null || current == null) throw new ArgumentNullException("Both explicit saved snapshots are required.");
            var result = new VariantLogComparison {baseline = baseline, current = current,
                incomplete = baseline.incomplete || current.incomplete};
            if (result.incomplete)
            {
                result.status = "INCOMPLETE";
                result.reason = "Do not interpret changes: at least one snapshot is incomplete.";
                return result;
            }
            var before = baseline.findings.ToDictionary(x => x.Key, StringComparer.Ordinal);
            var after = current.findings.ToDictionary(x => x.Key, StringComparer.Ordinal);
            var rows = new List<VariantComparisonRow>();
            foreach (var key in before.Keys.Union(after.Keys, StringComparer.Ordinal))
            {
                MissingVariant a, b;
                before.TryGetValue(key, out a); after.TryGetValue(key, out b);
                string change;
                if (a == null) { change = "NEWLY_OBSERVED"; result.newSignatures++; }
                else if (b == null) { change = "NOT_OBSERVED_AGAIN"; result.notObservedAgain++; }
                else { change = "OBSERVED_IN_BOTH"; result.repeatedSignatures++; }
                rows.Add(new VariantComparisonRow {signature = b ?? a, baselineOccurrences = a == null ? 0 : a.occurrences,
                    currentOccurrences = b == null ? 0 : b.occurrences, change = change});
            }
            result.rows = rows.OrderBy(x => x.change == "NEWLY_OBSERVED" ? 0 : x.change == "OBSERVED_IN_BOTH" ? 1 : 2)
                .ThenByDescending(x => x.currentOccurrences).ThenBy(x => x.signature.Key, StringComparer.Ordinal).ToArray();
            result.status = "SNAPSHOTS_COMPARED";
            result.reason = baseline.sha256 == current.sha256 ?
                "The two inputs have identical bytes. This does not establish two independent test runs." :
                "Not observed again is not proof of a fix. Compare the same build target, settings and exercised scenes.";
            return result;
        }
    }
}
#endif
