// Original first-party source. Private, read-only UXML reference checker.
// Does not claim to parse all Unity UXML/USS or replace the native importer.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;

namespace HPR.UxmlReferencePreflight
{
    [Serializable]
    public sealed class UxmlReferenceFinding
    {
        public string uxml;
        public int line;
        public string reference;
        public string kind;
        public string detail;
    }

    [Serializable]
    public sealed class UxmlReferenceReport
    {
        public string schema = "hpr-uxml-reference-preflight-v1";
        public string scannedUtc;
        public string unityVersion;
        public string scope = "Saved UXML Style/Template src/path references under Assets only";
        public string status = "NOT_RUN";
        public int directoriesVisited;
        public int uxmlFilesVisited;
        public int referenceRecordsVisited;
        public int referencesWithTargets;
        public int packageReferencesReviewed;
        public int malformedOrUninspectableXml;
        public int reviews;
        public bool incomplete;
        public string limitations = "Conservative XML source and file/reference existence checks only. A missing file path may still resolve through Unity GUID metadata. A valid path does not prove Unity importer, custom VisualElement, TSS/USS style semantics, runtime UI, localization, source generation, style order, Addressables, platforms or UI Builder compatibility. Package references are verified only via the installed AssetDatabase supplied by the Editor.";
        public List<UxmlReferenceFinding> findings = new List<UxmlReferenceFinding>();
    }

    public static class UxmlReferenceCore
    {
        public const int MaximumDirectories = 4000;
        public const int MaximumUxmlFiles = 2000;
        public const int MaximumReferences = 50000;
        public const int MaximumFindings = 2000;
        public const long MaximumUxmlBytes = 2 * 1024 * 1024;
        public const long MaximumTotalBytes = 80 * 1024 * 1024;

        private static void Review(UxmlReferenceReport r, string file, int line,
            string reference, string category, string detail)
        {
            if (r.findings.Count >= MaximumFindings) { r.incomplete = true; return; }
            r.reviews++;
            r.findings.Add(new UxmlReferenceFinding {
                uxml = file, line = line, reference = reference,
                kind = category, detail = detail
            });
        }

        private static bool Under(string root, string candidate)
        {
            return candidate.Equals(root, StringComparison.Ordinal) ||
                candidate.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        }

        private static bool LinkedPath(string path, string allowedParent)
        {
            // FileInfo.Exists is false for a directory, including a linked
            // Assets root: explicitly inspect attributes for both kinds.
            if (File.Exists(path) || Directory.Exists(path))
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return true;
            }
            var d = new DirectoryInfo(Path.GetDirectoryName(path));
            while (d != null && Under(allowedParent, d.FullName))
            {
                // A missing ordinary directory is a missing reference, NOT
                // evidence of a symlink. Check existing ancestors only.
                if (d.Exists && (d.Attributes & FileAttributes.ReparsePoint) != 0) return true;
                d = d.Parent;
            }
            return false;
        }

        private static string GuidInQuery(string raw)
        {
            var m = Regex.Match(raw, @"(?:\?|&)guid=([a-fA-F0-9]{32})(?:&|$)", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.ToLowerInvariant() : null;
        }

        private static void InspectReference(UxmlReferenceReport r, string current,
            string currentAbsolute, int line, string element, string raw,
            bool legacyPath, string rootAssets, string projectRoot, Func<string, bool> packageExists,
            Func<string, string> guidResolver)
        {
            if (++r.referenceRecordsVisited > MaximumReferences) { r.incomplete = true; return; }
            if (string.IsNullOrWhiteSpace(raw))
            {
                Review(r, current, line, raw ?? "", "EMPTY_REFERENCE_REVIEW",
                    "This Style/Template declaration has an empty src/path reference.");
                return;
            }
            // Unity 2022 and current manuals define `path` differently from
            // `src`: it uses legacy Resources / Editor Default Resources
            // lookup, with optional extension, never current-file-relative.
            // Never invent a missing relative filename from this attribute.
            if (legacyPath)
            {
                Review(r, current, line, raw, "LEGACY_RESOURCES_REFERENCE_REVIEW",
                    "Unity's legacy path attribute uses Resources or Editor Default Resources resolution, not the src filesystem rules. Inspect in the native Editor; this source audit cannot certify it.");
                return;
            }
            string guid = GuidInQuery(raw);
            string input = raw.Split(new[]{ '?', '#' }, 2)[0];
            // Unity UI Builder can emit GUID-only references such as
            // ?fileID=...&guid=...; there is no path to validate. Do not
            // incorrectly call these empty or missing relative references.
            if (string.IsNullOrEmpty(input) && guid != null)
            {
                string resolved = guidResolver == null ? null : guidResolver(guid);
                Review(r, current, line, raw, "GUID_ONLY_REFERENCE_REVIEW",
                    string.IsNullOrEmpty(resolved) ?
                        "GUID-only reference could not be verified by this source audit." :
                        "GUID-only reference resolves to " + resolved + ". The serialized sub-asset and native importer must be reviewed in Unity.");
                return;
            }
            try { input = Uri.UnescapeDataString(input); }
            catch (Exception) { r.incomplete = true; Review(r, current, line, raw,
                "UNDECODABLE_REFERENCE", "Could not decode this reference safely."); return; }
            if (string.IsNullOrWhiteSpace(input) || input.IndexOf('\0') >= 0 ||
                input.IndexOf('\\') >= 0)
            {
                Review(r, current, line, raw, "UNSUPPORTED_REFERENCE_PATH_REVIEW",
                    "The path is empty, encoded or uses unsupported path separators.");
                return;
            }
            string path;
            if (input.StartsWith("project://database/", StringComparison.OrdinalIgnoreCase))
                path = input.Substring("project://database/".Length);
            else if (input.StartsWith("project:/Assets/", StringComparison.OrdinalIgnoreCase) ||
                     input.StartsWith("project:/Packages/", StringComparison.OrdinalIgnoreCase))
                path = input.Substring("project:/".Length);
            else if (input.StartsWith("/Assets/", StringComparison.Ordinal) ||
                     input.StartsWith("/Packages/", StringComparison.Ordinal))
                path = input.Substring(1);
            else if (input.Contains("://") || Path.IsPathRooted(input) ||
                     input.StartsWith("Assets/", StringComparison.Ordinal) ||
                     input.StartsWith("Packages/", StringComparison.Ordinal))
            {
                Review(r, current, line, raw, "UNSUPPORTED_REFERENCE_SCHEME_REVIEW",
                    "The reference uses a URL or path scheme outside documented relative, /Assets or /Packages forms.");
                return;
            }
            else
            {
                string absolute = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(currentAbsolute),
                    input.Replace('/', Path.DirectorySeparatorChar)));
                if (!Under(rootAssets, absolute) || absolute == rootAssets)
                {
                    Review(r, current, line, raw, "REFERENCE_ESCAPES_ASSETS_REVIEW",
                        "Relative reference resolves outside the scanned Assets root; not inspected.");
                    return;
                }
                path = "Assets/" + absolute.Substring(rootAssets.Length + 1)
                    .Replace(Path.DirectorySeparatorChar, '/');
            }
            bool isStyle = element.Equals("Style", StringComparison.Ordinal);
            string suffix = Path.GetExtension(path);
            if (isStyle ? !(suffix.Equals(".uss", StringComparison.OrdinalIgnoreCase) ||
                    suffix.Equals(".tss", StringComparison.OrdinalIgnoreCase)) :
                    !suffix.Equals(".uxml", StringComparison.OrdinalIgnoreCase))
            {
                Review(r, current, line, raw, "UNEXPECTED_REFERENCE_EXTENSION_REVIEW",
                    "Style normally references USS/TSS and Template normally references UXML. Check the import meaning.");
                return;
            }
            bool withinAssets = path.StartsWith("Assets/", StringComparison.Ordinal);
            bool withinPackages = path.StartsWith("Packages/", StringComparison.Ordinal);
            if (!isStyle && path.Equals(current, StringComparison.Ordinal))
            {
                Review(r, current, line, raw, "POSSIBLE_SELF_TEMPLATE_REFERENCE_REVIEW",
                    "This UXML declares itself as a template source. Whether it is instantiated needs further inspection; a circular import is not safe to assume valid.");
                return;
            }
            if (!withinAssets && !withinPackages)
            {
                Review(r, current, line, raw, "UNSUPPORTED_REFERENCE_ROOT_REVIEW",
                    "Only explicit Assets or Packages roots are inspected.");
                return;
            }
            bool present = false;
            if (withinAssets)
            {
                string absolute = Path.GetFullPath(Path.Combine(projectRoot,
                    path.Replace('/', Path.DirectorySeparatorChar)));
                if (!Under(rootAssets, absolute) || LinkedPath(absolute, rootAssets))
                {
                    Review(r, current, line, raw, "UNSAFE_REFERENCE_LOCATION_REVIEW",
                        "The resolved path escapes Assets or goes through a symlink; it was not followed.");
                    return;
                }
                present = File.Exists(absolute);
            }
            else
            {
                r.packageReferencesReviewed++;
                if (packageExists == null)
                {
                    Review(r, current, line, raw, "PACKAGE_REFERENCE_NOT_CHECKED",
                        "This package reference needs the Unity AssetDatabase; it was not verified.");
                    return;
                }
                present = packageExists(path);
            }
            if (guid != null && guidResolver != null)
            {
                string canonical = guidResolver(guid);
                if (!string.IsNullOrEmpty(canonical) &&
                    !canonical.Equals(path, StringComparison.Ordinal))
                {
                    Review(r, current, line, raw, "PATH_DIFFERS_FROM_GUID_REVIEW",
                        "The referenced GUID resolves to a different asset path. This may be an intentional imported sub-asset; review the reference in Unity.");
                    return;
                }
                // A stale AssetDatabase GUID map must never cause a missing
                // physical Assets file to be considered present. Package
                // virtual assets still rely on the supplied native resolver.
            }
            if (present) r.referencesWithTargets++;
            else Review(r, current, line, raw, "MISSING_REFERENCE_PATH_REVIEW",
                    "The referenced UXML/USS/TSS path could not be found by this conservative source check. A serialized GUID may still resolve in Unity.");
        }

        public static UxmlReferenceReport Scan(string assetsDirectory, string folder = "Assets",
            Func<string, bool> packageExists = null, Func<string, string> guidResolver = null,
            Func<int, bool> cancelAtFile = null, string editorVersion = "source-only")
        {
            var r = new UxmlReferenceReport { scannedUtc = DateTimeOffset.UtcNow.ToString("O"),
                unityVersion = editorVersion };
            try
            {
                if (string.IsNullOrEmpty(assetsDirectory) || string.IsNullOrEmpty(folder) ||
                    (folder != "Assets" && !folder.StartsWith("Assets/", StringComparison.Ordinal)) ||
                    folder.Contains("..") || folder.IndexOf('\\') >= 0)
                    throw new IOException("Invalid Assets folder scope.");
                string root = Path.GetFullPath(assetsDirectory).TrimEnd(Path.DirectorySeparatorChar);
                string project = Path.GetDirectoryName(root);
                if (!Directory.Exists(root) || LinkedPath(root, project))
                    throw new IOException("Assets folder missing or linked.");
                string requested = folder == "Assets" ? root : Path.GetFullPath(Path.Combine(root,
                    folder.Substring(7).Replace('/', Path.DirectorySeparatorChar)));
                if (!Under(root, requested) || !Directory.Exists(requested) ||
                    LinkedPath(requested, root))
                    throw new IOException("Requested source scope not found or unsafe.");
                var dirs = new Stack<string>(); dirs.Push(requested);
                var xmlFiles = new List<string>();
                while (dirs.Count > 0)
                {
                    string dir = dirs.Pop();
                    if (++r.directoriesVisited > MaximumDirectories) { r.incomplete = true; break; }
                    foreach (var item in Directory.GetFileSystemEntries(dir).OrderBy(s => s, StringComparer.Ordinal))
                    {
                        var attrs = File.GetAttributes(item);
                        if ((attrs & FileAttributes.ReparsePoint) != 0)
                        {
                            r.incomplete = true;
                            Review(r, "Assets/" + item.Substring(root.Length + 1).Replace('\\','/'),
                                0, "(linked path)", "UNINSPECTED_LINKED_PATH",
                                "Symbolic links and reparse points are not traversed by this audit.");
                            continue;
                        }
                        if ((attrs & FileAttributes.Directory) != 0) dirs.Push(item);
                        else if (item.EndsWith(".uxml", StringComparison.OrdinalIgnoreCase))
                        {
                            xmlFiles.Add(item);
                            if (xmlFiles.Count > MaximumUxmlFiles) { r.incomplete = true; break; }
                        }
                    }
                    if (r.incomplete) break;
                }
                long bytes = 0;
                foreach (var full in xmlFiles.OrderBy(x => x, StringComparer.Ordinal))
                {
                    if (r.incomplete) break;
                    string rel = "Assets/" + full.Substring(root.Length + 1).Replace('\\', '/');
                    if (cancelAtFile != null && cancelAtFile(r.uxmlFilesVisited))
                    {
                        r.incomplete = true;
                        Review(r, rel, 0, "(cancelled)", "SCAN_CANCELLED",
                            "The scan was stopped before examining all saved UXML files.");
                        break;
                    }
                    long size = new FileInfo(full).Length;
                    if (size > MaximumUxmlBytes || bytes + size > MaximumTotalBytes)
                    {
                        r.incomplete = true;
                        Review(r, rel, 0, "(size limit)", "FILE_LIMIT_NOT_INSPECTED",
                            "An individual or total UXML source size limit was reached.");
                        break;
                    }
                    bytes += size;
                    r.uxmlFilesVisited++;
                    try
                    {
                        var settings = new XmlReaderSettings {
                            DtdProcessing = DtdProcessing.Prohibit,
                            XmlResolver = null,
                            MaxCharactersInDocument = MaximumUxmlBytes,
                            IgnoreComments = true,
                            IgnoreWhitespace = true
                        };
                        using (var stream = File.OpenRead(full))
                        using (var xml = XmlReader.Create(stream, settings))
                        {
                            var lines = (IXmlLineInfo)xml;
                            while (xml.Read())
                            {
                                if (xml.NodeType != XmlNodeType.Element ||
                                    (xml.LocalName != "Style" && xml.LocalName != "Template")) continue;
                                int line = lines.HasLineInfo() ? lines.LineNumber : 0;
                                string type = xml.LocalName;
                                string src = xml.GetAttribute("src");
                                string legacy = xml.GetAttribute("path");
                                if (src != null && legacy != null)
                                    Review(r, rel, line, src, "AMBIGUOUS_SRC_AND_PATH_REVIEW",
                                        "Both src and path are set; the imported Unity resolution requires review.");
                                InspectReference(r, rel, full, line, type, src ?? legacy,
                                    src == null && legacy != null,
                                    root, project, packageExists, guidResolver);
                                if (r.incomplete) break;
                            }
                        }
                    }
                    catch (XmlException e)
                    {
                        r.malformedOrUninspectableXml++;
                        Review(r, rel, e.LineNumber, "(XML)", "XML_PARSE_REVIEW",
                            "XML parser could not complete: " + e.Message);
                        r.incomplete = true;
                    }
                    catch (Exception e)
                    {
                        r.malformedOrUninspectableXml++;
                        Review(r, rel, 0, "(file)", "FILE_INSPECTION_INCOMPLETE",
                            "Unable to inspect file safely (" + e.GetType().Name + ").");
                        r.incomplete = true;
                    }
                }
            }
            catch (Exception e)
            {
                r.incomplete = true;
                Review(r, "(scan)", 0, "(scope)", "SCAN_INCOMPLETE",
                    "The project folder could not be enumerated safely (" + e.GetType().Name + ").");
            }
            r.status = r.incomplete ? "INCOMPLETE" :
                r.reviews > 0 || r.uxmlFilesVisited == 0 ||
                r.referenceRecordsVisited == 0 ? "REVIEW_REQUIRED" : "CLEAR_WITH_LIMITS";
            return r;
        }
    }
}
