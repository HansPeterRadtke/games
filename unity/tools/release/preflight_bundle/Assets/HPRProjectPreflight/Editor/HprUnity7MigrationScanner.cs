#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace HPR.ProjectPreflight
{
    [Serializable]
    public sealed class HprUnity7MigrationReport
    {
        public string status;
        public int filesScanned;
        public int filesSkipped;
        public HprUnity7Finding[] findings;
    }

    [Serializable]
    public sealed class HprUnity7Finding
    {
        public string severity;
        public string code;
        public string detail;
        public string assetPath;
        public int line;
    }

    public static class HprUnity7MigrationScanner
    {
        private const int MaxFiles = 1200;
        private const long MaxFileBytes = 2L * 1024 * 1024;
        private const long MaxTotalBytes = 64L * 1024 * 1024;

        private sealed class Rule
        {
            internal readonly string Code;
            internal readonly string Pattern;
            internal readonly string Detail;

            internal Rule(string code, string pattern, string detail)
            {
                Code = code;
                Pattern = pattern;
                Detail = detail;
            }
        }

        private static readonly Rule[] Rules =
        {
            new Rule("CORECLR_MANAGED_DEBUGGER",
                @"UnityEditor\.Scripting\.ManagedDebugger",
                "UnityEditor.Scripting.ManagedDebugger is not supported by CoreCLR; use System.Diagnostics.Debugger instead."),
            new Rule("CORECLR_APPDOMAIN_GETASSEMBLIES",
                @"AppDomain\s*\.\s*CurrentDomain\s*\.\s*GetAssemblies\s*\(",
                "Unity's CoreCLR guidance discourages AppDomain.CurrentDomain.GetAssemblies during code reload; use UnityEngine.Assemblies.CurrentAssemblies.GetLoadedAssemblies()."),
            new Rule("CORECLR_APPDOMAIN_DOMAINUNLOAD",
                @"AppDomain\s*\.\s*CurrentDomain\s*\.\s*DomainUnload",
                "AppDomain.DomainUnload no longer fires for Unity Editor code reload under CoreCLR; move cleanup to Unity's lifecycle callbacks."),
            new Rule("CORECLR_BINARYFORMATTER",
                @"\bBinaryFormatter\b",
                "BinaryFormatter is obsolete under .NET 10; replace it with a supported serializer."),
            new Rule("CORECLR_MONOPOSIX_PINVOKE",
                @"MonoPosixHelper\.dll",
                "MonoPosixHelper.dll is no longer shipped with Unity's CoreCLR transition and direct P/Invoke can fail at runtime."),
            new Rule("CORECLR_NONCOMMON_ENCODING",
                @"Encoding\s*\.\s*GetEncoding\s*\(",
                "Non-common text encodings may not be registered by default in .NET 10; review encoding provider registration or replace the encoding."),
            new Rule("UNITY7_SURFACE_SHADER",
                @"#pragma\s+surface",
                "Unity 7 removes Built-In Render Pipeline surface-shader syntax; migrate affected shaders before upgrading."),
            new Rule("UNITY7_DOTS_JOURNALING",
                @"EntitiesJournaling|EntityManagerDebug\.GetAuthoringObjectForEntity|EntityManagerDebug\.GetEntitiesForAuthoringObject",
                "Unity 7 removes Entities journaling and several legacy Entities debug APIs; update affected tooling before upgrading."),
            new Rule("UNITY7_DOTS_HIERARCHY_MENU",
                @"""Window/DOTS/Hierarchy""|HierarchySearchProvider",
                "Unity 7 removes the old Entities Hierarchy window and the HierarchySearchProvider API."),
            new Rule("UNITY7_SERIALIZE_REFERENCE",
                @"\[SerializeReference\]",
                "Unity 7 hardens serialization validation and promotes some serialization warnings to errors; verify referenced field types have valid serialization contracts."),
            new Rule("UNITY7_PROGRESSIVE_CPU",
                @"ProgressiveCPU|Progressive CPU|ProgressiveCPU\.Lightmapper",
                "Unity 7 removes the Progressive CPU lightmapping backend; migrate to Unity Compute or another supported backend."),
            new Rule("UNITY7_OPTIX_DENOISER",
                @"OptiX|Optix|OPTIX",
                "Unity 7 removes the Optix denoiser; migrate to OpenImage and verify rendered output.")
        };

        public static HprUnity7MigrationReport Scan(string project)
        {
            var findings = new List<HprUnity7Finding>();
            int filesScanned = 0;
            int filesSkipped = 0;
            long totalBytes = 0;

            try
            {
                string assets = Path.Combine(project, "Assets");
                if (!Directory.Exists(assets))
                {
                    findings.Add(new HprUnity7Finding
                    {
                        severity = "REVIEW",
                        code = "UNITY7_ASSETS_UNREADABLE",
                        detail = "The Assets directory could not be read."
                    });
                    return new HprUnity7MigrationReport
                    {
                        status = "REVIEW_REQUIRED",
                        findings = findings.ToArray()
                    };
                }

                foreach (string file in Directory.EnumerateFiles(assets, "*.*", SearchOption.AllDirectories)
                    .Where(IsCandidateSource)
                    .OrderBy(x => x, StringComparer.Ordinal))
                {
                    if (filesScanned + filesSkipped >= MaxFiles)
                        break;

                    FileInfo info;
                    try { info = new FileInfo(file); }
                    catch { filesSkipped++; continue; }

                    if (info.Length <= 0 || info.Length > MaxFileBytes || totalBytes + info.Length > MaxTotalBytes)
                    {
                        filesSkipped++;
                        continue;
                    }

                    string text;
                    try { text = File.ReadAllText(file); }
                    catch { filesSkipped++; continue; }

                    totalBytes += info.Length;
                    filesScanned++;

                    foreach (Rule rule in Rules)
                    {
                        Match match;
                        try { match = Regex.Match(text, rule.Pattern, RegexOptions.IgnoreCase | RegexOptions.Multiline); }
                        catch { continue; }

                        if (!match.Success) continue;

                        int line = 1;
                        for (int i = 0; i < match.Index && i < text.Length; i++)
                            if (text[i] == '\n') line++;

                        findings.Add(new HprUnity7Finding
                        {
                            severity = "REVIEW",
                            code = rule.Code,
                            detail = rule.Detail,
                            assetPath = ToAssetPath(project, file),
                            line = line
                        });
                    }
                }

                if (filesScanned == 0 && filesSkipped > 0)
                    findings.Add(new HprUnity7Finding
                    {
                        severity = "REVIEW",
                        code = "UNITY7_SCAN_INCOMPLETE",
                        detail = "No eligible source files could be inspected within the scan limits."
                    });

                if (filesScanned >= MaxFiles || filesSkipped > 0)
                    findings.Add(new HprUnity7Finding
                    {
                        severity = "REVIEW",
                        code = "UNITY7_SCAN_LIMIT",
                        detail = "The Unity 7 migration scan was bounded; some Assets files were skipped because of file-count, file-size, or total-size limits."
                    });

                return new HprUnity7MigrationReport
                {
                    status = findings.Any() ? "REVIEW_REQUIRED" : "NO_ISSUES_IN_CHECKED_CONTRACTS",
                    filesScanned = filesScanned,
                    filesSkipped = filesSkipped,
                    findings = findings.ToArray()
                };
            }
            catch (Exception e)
            {
                findings.Add(new HprUnity7Finding
                {
                    severity = "REVIEW",
                    code = "UNITY7_SCAN_INCOMPLETE",
                    detail = e.GetType().Name + ": " + e.Message
                });
                return new HprUnity7MigrationReport
                {
                    status = "REVIEW_REQUIRED",
                    filesScanned = filesScanned,
                    filesSkipped = filesSkipped,
                    findings = findings.ToArray()
                };
            }
        }

        private static bool IsCandidateSource(string path)
        {
            string ext = Path.GetExtension(path);
            if (!string.Equals(ext, ".cs", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(ext, ".shader", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(ext, ".compute", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(ext, ".asmdef", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(ext, ".asmref", StringComparison.OrdinalIgnoreCase))
                return false;
            return path.IndexOf(Path.DirectorySeparatorChar + "Library" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) < 0;
        }

        private static string ToAssetPath(string project, string absolute)
        {
            string fullProject = Path.GetFullPath(project).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string full = Path.GetFullPath(absolute);
            if (!full.StartsWith(fullProject + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return "";
            return full.Substring(fullProject.Length + 1).Replace(Path.DirectorySeparatorChar, '/');
        }
    }
}
#endif
