// Original first-party, private UXML template *usage* impact map.
// Separate from missing Style/Template text-path audit. No project writes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;

namespace HPR.UxmlTemplateImpact
{
    [Serializable]
    public sealed class TemplateImpactFinding
    {
        public string document;
        public int line;
        public string reference;
        public string kind;
        public string detail;
    }

    [Serializable]
    public sealed class TemplateImpactEdge
    {
        public string consumer;
        public string template;
        public string templateAlias;
        public int line;
    }

    [Serializable]
    public sealed class TemplateImpactNode
    {
        public string path;
        public int directConsumers;
        public int transitiveConsumers;
        public int distinctTemplatesUsed;
    }

    [Serializable]
    public sealed class TemplateImpactReport
    {
        public string schema = "hpr-uxml-template-impact-map-v1";
        public string scannedUtc;
        public string unityVersion;
        public string scope = "Used UXML Template/Instance relationships in saved Assets sources, read-only";
        public string status = "NOT_RUN";
        public int uxmlFilesVisited;
        public int directoryEntriesVisited;
        public int filesystemEntriesVisited;
        public int templateDeclarationsVisited;
        public int templateInstancesVisited;
        public int edgesValidated;
        public int possibleCycles;
        public int reviews;
        public bool incomplete;
        public string limitations = "Only Template declarations actively referenced by an Instance are impact edges; declarations not instantiated are not dependencies. `path` Resources references, package references, editor-generated GUID-only subassets without mapping, custom runtime/UI remapping and scene-only documents cannot be certified. A potential graph cycle is a review, not proof of observed import failure. No UI Builder/Play Mode/Player/Asset Store validation.";
        public List<TemplateImpactFinding> findings = new List<TemplateImpactFinding>();
        public List<TemplateImpactEdge> edges = new List<TemplateImpactEdge>();
        public List<TemplateImpactNode> nodes = new List<TemplateImpactNode>();
    }

    public static class TemplateImpactScanner
    {
        public const int MaximumUxml = 1200;
        public const int MaximumDirectories = 4000;
        public const int MaximumFilesystemEntries = 30000;
        // A single valid two-megabyte UXML can contain tens of thousands of
        // Template/Instance records. Bound their in-memory cardinality too.
        public const int MaximumDeclarations = 12000;
        public const int MaximumInstances = 24000;
        public const int MaximumEdges = 12000;
        public const int MaximumFindings = 1600;
        public const int MaximumCycles = 200;
        public const int MaximumTraversalSteps = 2500000;
        public const long MaximumFileBytes = 2 * 1024 * 1024;
        public const long MaximumTotalBytes = 40 * 1024 * 1024;
        private sealed class Declaration
        {
            public string alias;
            public string src;
            public string path;
            public int line;
        }
        private sealed class Instance
        {
            public string alias;
            public int line;
        }
        private sealed class SourceDocument
        {
            public readonly Dictionary<string, Declaration> declarations =
                new Dictionary<string, Declaration>(StringComparer.Ordinal);
            public readonly HashSet<string> ambiguousAliases =
                new HashSet<string>(StringComparer.Ordinal);
            public readonly List<Instance> used = new List<Instance>();
        }
        private static void Review(TemplateImpactReport r, string document, int line,
            string reference, string kind, string detail)
        {
            if (r.findings.Count >= MaximumFindings) { r.incomplete = true; return; }
            r.reviews++;
            r.findings.Add(new TemplateImpactFinding { document = document,
                line = line, reference = reference, kind = kind, detail = detail });
        }
        private static bool Inside(string root, string path) =>
            path.Equals(root, StringComparison.Ordinal) ||
            path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal);

        private static bool UntrustedRootAncestor(string folder)
        {
            var parent = new DirectoryInfo(folder);
            while (parent != null)
            {
                if (!parent.Exists ||
                    (parent.Attributes & FileAttributes.ReparsePoint) != 0) return true;
                parent = parent.Parent;
            }
            return false;
        }
        private static bool LinkedOrMissing(string path, string root)
        {
            string check = path;
            while (Inside(root, check))
            {
                if (!File.Exists(check) && !Directory.Exists(check)) return true;
                if ((File.GetAttributes(check) & FileAttributes.ReparsePoint) != 0) return true;
                var parent = Path.GetDirectoryName(check);
                if (parent == null || parent == check) break;
                check = parent;
            }
            return false;
        }
        private static string GuidFrom(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            var match = Regex.Match(raw, @"(?:\?|&)guid=([0-9a-fA-F]{32})(?:&|$)", RegexOptions.IgnoreCase);
            return match.Success ? match.Groups[1].Value.ToLowerInvariant() : null;
        }
        private static string ResolveTemplate(TemplateImpactReport r, string source,
            Declaration decl, string root, string project,
            Func<string, string> guidResolver)
        {
            string raw = decl.src;
            if (string.IsNullOrWhiteSpace(raw))
            {
                Review(r, source, decl.line, decl.path ?? "(empty)",
                    decl.path == null ? "MISSING_USED_TEMPLATE_REFERENCE" :
                    "LEGACY_RESOURCES_TEMPLATE_NOT_INSPECTED",
                    "This used template cannot be resolved by the supported src paths. Legacy path is a Resources lookup and requires the native Editor.");
                return null;
            }
            string guid = GuidFrom(raw);
            string input = raw.Split(new[]{ '?', '#' }, 2)[0];
            if (string.IsNullOrWhiteSpace(input) && guid != null)
            {
                if (guidResolver == null)
                {
                    Review(r, source, decl.line, raw, "GUID_ONLY_TEMPLATE_NOT_VERIFIED",
                        "A GUID-only template has no filesystem path and requires native GUID resolution.");
                    return null;
                }
                input = guidResolver(guid);
            }
            if (string.IsNullOrWhiteSpace(input))
            {
                Review(r, source, decl.line, raw, "EMPTY_USED_TEMPLATE_REFERENCE",
                    "Used template has no inspectable source path.");
                return null;
            }
            try { input = Uri.UnescapeDataString(input); }
            catch (Exception)
            {
                Review(r, source, decl.line, raw, "UNDECODABLE_TEMPLATE_REFERENCE",
                    "Template source URI could not be decoded safely."); return null;
            }
            if (input.Contains("\\") || input.IndexOf('\0') >= 0)
            {
                Review(r, source, decl.line, raw, "UNSAFE_TEMPLATE_PATH_REVIEW",
                    "Backslashes or embedded control characters are not followed."); return null;
            }
            string path;
            if (input.StartsWith("project://database/", StringComparison.OrdinalIgnoreCase))
                path = input.Substring("project://database/".Length);
            else if (input.StartsWith("project:/Assets/", StringComparison.OrdinalIgnoreCase))
                path = input.Substring("project:/".Length);
            else if (input.StartsWith("/Assets/", StringComparison.Ordinal))
                path = input.Substring(1);
            else if (input.StartsWith("/Packages/", StringComparison.Ordinal) ||
                     input.StartsWith("project:/Packages/", StringComparison.Ordinal) ||
                     input.StartsWith("Packages/", StringComparison.Ordinal) ||
                     input.StartsWith("project://database/Packages/", StringComparison.Ordinal))
            {
                Review(r, source, decl.line, raw, "PACKAGE_TEMPLATE_OUTSIDE_SCOPE",
                    "Template resides in Packages, which this Assets-only impact map cannot traverse.");
                return null;
            }
            else if (Path.IsPathRooted(input) || input.Contains("://") ||
                     input.StartsWith("Assets/", StringComparison.Ordinal))
            {
                Review(r, source, decl.line, raw, "UNSUPPORTED_TEMPLATE_URI",
                    "Only documented relative, /Assets and project://database/Assets sources are inspected.");
                return null;
            }
            else
            {
                string from = Path.GetFullPath(Path.Combine(project,
                    source.Replace('/', Path.DirectorySeparatorChar)));
                string resolved = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(from),
                    input.Replace('/', Path.DirectorySeparatorChar)));
                if (!Inside(root, resolved) || resolved.Equals(root, StringComparison.Ordinal))
                {
                    Review(r, source, decl.line, raw, "TEMPLATE_ESCAPES_ASSETS_REVIEW",
                        "Template reference resolves outside the original Assets source root.");
                    return null;
                }
                path = "Assets/" + resolved.Substring(root.Length + 1)
                    .Replace(Path.DirectorySeparatorChar, '/');
            }
            if (path.StartsWith("Packages/", StringComparison.Ordinal))
            {
                Review(r, source, decl.line, raw, "PACKAGE_TEMPLATE_OUTSIDE_SCOPE",
                    "A referenced package UXML is outside the Assets-only source impact map.");
                return null;
            }
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) ||
                !path.EndsWith(".uxml", StringComparison.OrdinalIgnoreCase))
            {
                Review(r, source, decl.line, raw, "NON_UXML_TEMPLATE_REVIEW",
                    "Used templates must resolve to a saved UXML file inside Assets.");
                return null;
            }
            var file = Path.GetFullPath(Path.Combine(project,
                path.Replace('/', Path.DirectorySeparatorChar)));
            if (!Inside(root, file) || LinkedOrMissing(file, root))
            {
                Review(r, source, decl.line, raw, "TEMPLATE_MISSING_OR_LINKED_REVIEW",
                    "Used template source is missing or passes through a linked/uninspectable path.");
                return null;
            }
            if (guid != null && guidResolver != null)
            {
                string canonical = guidResolver(guid);
                if (!string.IsNullOrEmpty(canonical) && canonical != path)
                {
                    Review(r, source, decl.line, raw, "TEMPLATE_PATH_DIFFERS_FROM_GUID",
                        "The template path and GUID resolve to different sources; native import intent requires review.");
                    return null;
                }
            }
            return path;
        }

        private static void TraverseCycle(string current,
            Dictionary<string, SortedSet<string>> adjacency,
            Dictionary<string, int> state, List<string> stack,
            TemplateImpactReport r, HashSet<string> reported,
            ref int steps)
        {
            if (r.incomplete) return;
            state[current] = 1;stack.Add(current);
            foreach (var next in adjacency[current])
            {
                if (++steps > MaximumTraversalSteps) { r.incomplete = true; break; }
                if (state[next] == 0)
                    TraverseCycle(next, adjacency, state, stack, r, reported, ref steps);
                else if (state[next] == 1)
                {
                    var index = stack.IndexOf(next);
                    var cycle = stack.Skip(index).ToList();
                    string key = string.Join("|", cycle.OrderBy(x=>x,StringComparer.Ordinal));
                    if (reported.Add(key))
                    {
                        if (++r.possibleCycles > MaximumCycles) { r.incomplete = true; break; }
                        Review(r, current, 0, next, "POTENTIAL_UXML_TEMPLATE_CYCLE",
                            "A used UXML template reference chain returns to an earlier document: " +
                            string.Join(" -> ", cycle) + " -> " + next + ". Native import must confirm impact.");
                    }
                }
                if (r.incomplete) break;
            }
            stack.RemoveAt(stack.Count - 1);
            state[current] = 2;
        }

        // A user-visible navigation helper: find the actual path names behind
        // direct or transitive impact counts, not just aggregate numbers.
        // Uses only already-inspected edges and never scans more source files.
        public static List<string> AffectedConsumerPaths(
            TemplateImpactReport report, string templatePath,
            bool transitive, int maximumVisible = 80)
        {
            var empty = new List<string>();
            if (report == null || string.IsNullOrEmpty(templatePath) ||
                maximumVisible < 1 || maximumVisible > 80 ||
                report.edges == null || report.edges.Count > MaximumEdges ||
                report.nodes == null || report.nodes.Count > MaximumUxml)
                return empty;
            var inverse = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
            foreach (var edge in report.edges)
            {
                if (edge == null || string.IsNullOrEmpty(edge.consumer) ||
                    string.IsNullOrEmpty(edge.template)) continue;
                if (!inverse.TryGetValue(edge.template, out var parents))
                {
                    parents = new SortedSet<string>(StringComparer.Ordinal);
                    inverse.Add(edge.template, parents);
                }
                parents.Add(edge.consumer);
            }
            if (!inverse.TryGetValue(templatePath, out var direct)) return empty;
            if (!transitive)
                return direct.Where(x => x != templatePath).Take(maximumVisible).ToList();
            var visited = new SortedSet<string>(StringComparer.Ordinal);
            var queue = new Queue<string>(direct);
            int steps = 0;
            while (queue.Count > 0)
            {
                if (++steps > MaximumTraversalSteps) return empty;
                string source = queue.Dequeue();
                if (source == templatePath || !visited.Add(source)) continue;
                if (inverse.TryGetValue(source, out var grandparents))
                    foreach (var higher in grandparents)
                        if (!visited.Contains(higher)) queue.Enqueue(higher);
            }
            return visited.Take(maximumVisible).ToList();
        }

        public static TemplateImpactReport Scan(string assetsRoot,
            Func<string, string> guidResolver = null,
            Func<int, bool> cancelAtFile = null,
            string unityVersion = "source-only")
        {
            var r = new TemplateImpactReport {
                unityVersion = unityVersion,
                scannedUtc = DateTimeOffset.UtcNow.ToString("O") };
            try
            {
                if (string.IsNullOrWhiteSpace(assetsRoot)) throw new IOException("Assets root unavailable");
                string root = Path.GetFullPath(assetsRoot).TrimEnd(Path.DirectorySeparatorChar);
                string project = Path.GetDirectoryName(root);
                if (Path.GetFileName(root) != "Assets" || !Directory.Exists(root) ||
                    UntrustedRootAncestor(root) || LinkedOrMissing(root, root))
                    throw new IOException("Assets root or one of its ancestor paths is missing or linked");
                var stack = new Stack<string>(); stack.Push(root);
                var files = new SortedSet<string>(StringComparer.Ordinal);
                while (stack.Count > 0)
                {
                    string dir = stack.Pop();
                    if (++r.directoryEntriesVisited > MaximumDirectories)
                    { r.incomplete = true; break; }
                    // Stream directory entries rather than allocating an
                    // unbounded GetFileSystemEntries array in a large project.
                    foreach (var entry in Directory.EnumerateFileSystemEntries(dir))
                    {
                        if (++r.filesystemEntriesVisited > MaximumFilesystemEntries)
                        {
                            r.incomplete = true;
                            Review(r,"(scan)",0,"(directory entries)","DIRECTORY_ENTRY_LIMIT",
                                "Too many source entries to enumerate safely; no complete dependency map can be issued.");
                            break;
                        }
                        var attrs = File.GetAttributes(entry);
                        if ((attrs & FileAttributes.ReparsePoint) != 0)
                        {
                            r.incomplete = true;
                            Review(r, "(source)", 0, entry, "UNINSPECTED_LINKED_SOURCE",
                                "Linked Assets sources are not followed. Full graph coverage is unavailable.");
                            continue;
                        }
                        if ((attrs & FileAttributes.Directory) != 0) stack.Push(entry);
                        else if (entry.EndsWith(".uxml", StringComparison.OrdinalIgnoreCase))
                        {
                            files.Add("Assets/" + entry.Substring(root.Length+1)
                                .Replace(Path.DirectorySeparatorChar,'/'));
                            if (files.Count > MaximumUxml) {r.incomplete=true;break;}
                        }
                    }
                    if (r.incomplete) break;
                }
                var documents = new SortedDictionary<string,SourceDocument>(StringComparer.Ordinal);
                long totalBytes = 0;
                foreach (string path in files)
                {
                    if (r.incomplete) break;
                    if (cancelAtFile != null && cancelAtFile(r.uxmlFilesVisited))
                    {
                        r.incomplete=true; Review(r,path,0,"(cancelled)","SCAN_CANCELLED",
                            "The user stopped inspection before all UXML documents were read.");break;
                    }
                    string full=Path.Combine(project,path.Replace('/',Path.DirectorySeparatorChar));
                    long bytes=new FileInfo(full).Length;
                    if (bytes > MaximumFileBytes || totalBytes+bytes > MaximumTotalBytes)
                    {r.incomplete=true;Review(r,path,0,"(size)","SCAN_BYTE_LIMIT",
                        "UXML data exceeded a bounded file or total scan size.");break;}
                    totalBytes+=bytes;r.uxmlFilesVisited++;
                    var info=new SourceDocument(); documents[path]=info;
                    var settings=new XmlReaderSettings {DtdProcessing=DtdProcessing.Prohibit,
                        XmlResolver=null,MaxCharactersInDocument=MaximumFileBytes,
                        IgnoreWhitespace=true,IgnoreComments=true};
                    try
                    {
                        using(var xml=XmlReader.Create(full,settings))
                        {
                            var loc=(IXmlLineInfo)xml;
                            while(xml.Read())
                            {
                                if(xml.NodeType!=XmlNodeType.Element ||
                                    (xml.NamespaceURI!="UnityEngine.UIElements" && xml.NamespaceURI!=""))
                                    continue;
                                int line=loc.HasLineInfo()?loc.LineNumber:0;
                                if(xml.LocalName=="Template")
                                {
                                    if (++r.templateDeclarationsVisited > MaximumDeclarations)
                                    {
                                        r.incomplete = true;
                                        Review(r, path, line, "(template declarations)",
                                            "TEMPLATE_DECLARATION_LIMIT",
                                            "Too many Template declarations to inspect safely. Narrow the source project before treating this result as complete.");
                                        break;
                                    }
                                    var alias=xml.GetAttribute("name");
                                    var src=xml.GetAttribute("src");
                                    var legacy=xml.GetAttribute("path");
                                    if(string.IsNullOrWhiteSpace(alias))
                                        Review(r,path,line,alias??"(name)","TEMPLATE_NAME_MISSING",
                                            "Template declaration has no unique alias name.");
                                    else if(info.declarations.ContainsKey(alias))
                                    {
                                        info.ambiguousAliases.Add(alias);
                                        Review(r,path,line,alias,"DUPLICATE_TEMPLATE_ALIAS_REVIEW",
                                            "Multiple declarations share a name; use cannot be mapped unambiguously.");
                                    }
                                    else info.declarations.Add(alias,new Declaration {
                                        alias=alias,src=src,path=legacy,line=line });
                                    if(src!=null && legacy!=null)
                                        Review(r,path,line,alias??"(name)","AMBIGUOUS_TEMPLATE_ATTRIBUTES",
                                            "Both src and legacy path set; the native import must settle precedence.");
                                }
                                else if(xml.LocalName=="Instance" || xml.LocalName=="TemplateContainer")
                                {
                                    if (++r.templateInstancesVisited > MaximumInstances)
                                    {
                                        r.incomplete = true;
                                        Review(r, path, line, "(template instances)",
                                            "TEMPLATE_INSTANCE_LIMIT",
                                            "Too many Template instances to inspect safely. No complete dependency map can be issued.");
                                        break;
                                    }
                                    var alias=xml.GetAttribute("template");
                                    if(string.IsNullOrWhiteSpace(alias))
                                        Review(r,path,line,alias??"(template)","INSTANCE_TEMPLATE_NAME_MISSING",
                                            "A template instance requires a declaration name.");
                                    else info.used.Add(new Instance {alias=alias,line=line});
                                }
                                if(r.incomplete)break;
                            }
                        }
                    }
                    catch (XmlException e)
                    {r.incomplete=true;Review(r,path,e.LineNumber,"(XML)","XML_IMPORT_INCOMPLETE",
                        "XML failed safe structural parsing; native import behavior unknown.");}
                    catch (Exception e)
                    {r.incomplete=true;Review(r,path,0,"(file)","UXML_READ_INCOMPLETE",
                        "Could not inspect this UXML source ("+e.GetType().Name+").");}
                }
                var graph = documents.Keys.ToDictionary(x=>x,
                    x=>new SortedSet<string>(StringComparer.Ordinal),StringComparer.Ordinal);
                foreach(var pair in documents)
                {
                    if(r.incomplete)break;
                    var source=pair.Key;var document=pair.Value;
                    foreach(var instance in document.used)
                    {
                        if(document.ambiguousAliases.Contains(instance.alias))
                        {
                            Review(r,source,instance.line,instance.alias,
                                "AMBIGUOUS_TEMPLATE_USE_REVIEW",
                                "An instance uses duplicate Template aliases. No arbitrary dependency edge will be chosen.");
                            continue;
                        }
                        if(!document.declarations.TryGetValue(instance.alias,out var declaration))
                        {Review(r,source,instance.line,instance.alias,
                            "INSTANCE_HAS_NO_DECLARATION_REVIEW",
                            "An instantiated template alias has no matching Template declaration in this UXML.");continue;}
                        string target=ResolveTemplate(r,source,declaration,root,project,guidResolver);
                        if(target==null)continue;
                        if(!documents.ContainsKey(target))
                        {r.incomplete=true;Review(r,source,instance.line,instance.alias,
                            "TEMPLATE_NOT_IN_SCANNED_SET",
                            "The referenced UXML exists but was not included in complete source inspection.");break;}
                        if(graph[source].Add(target))
                        {
                            if(++r.edgesValidated>MaximumEdges)
                            {r.incomplete=true;break;}
                            r.edges.Add(new TemplateImpactEdge {consumer=source,template=target,
                                templateAlias=instance.alias,line=instance.line});
                        }
                        if(r.incomplete)break;
                    }
                }
                var reverse=documents.Keys.ToDictionary(x=>x,
                    x=>new SortedSet<string>(StringComparer.Ordinal),StringComparer.Ordinal);
                foreach(var pair in graph)
                    foreach(var target in pair.Value)reverse[target].Add(pair.Key);
                int steps=0;
                var states=documents.Keys.ToDictionary(x=>x,x=>0,StringComparer.Ordinal);
                var reported=new HashSet<string>(StringComparer.Ordinal);
                foreach(var node in documents.Keys)
                {
                    if(r.incomplete)break;
                    if(states[node]==0)
                        TraverseCycle(node,graph,states,new List<string>(),r,reported,ref steps);
                }
                foreach(var key in documents.Keys)
                {
                    if(r.incomplete)break;
                    var seen=new HashSet<string>(StringComparer.Ordinal);
                    var next=new Queue<string>(reverse[key]);
                    while(next.Count>0)
                    {
                        if(++steps>MaximumTraversalSteps){r.incomplete=true;break;}
                        string item=next.Dequeue();
                        if(item==key || !seen.Add(item))continue;
                        foreach(string parent in reverse[item])next.Enqueue(parent);
                    }
                    r.nodes.Add(new TemplateImpactNode {path=key,
                        directConsumers=reverse[key].Count,
                        transitiveConsumers=seen.Count,
                        distinctTemplatesUsed=graph[key].Count});
                }
            }
            catch(Exception e)
            {
                r.incomplete=true;
                Review(r,"(scan)",0,"(source)","SCAN_INCOMPLETE",
                    "The source graph could not be collected safely ("+e.GetType().Name+").");
            }
            r.status=r.incomplete?"INCOMPLETE":
                (r.reviews>0 || r.uxmlFilesVisited==0 || r.templateInstancesVisited==0) ?
                "REVIEW_REQUIRED":"CLEAR_WITH_LIMITS";
            return r;
        }
    }
}
