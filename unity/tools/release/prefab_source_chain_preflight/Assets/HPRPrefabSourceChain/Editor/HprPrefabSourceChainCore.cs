// Original first-party, private read-only Unity prefab YAML source-chain preflight.
// Does not load prefabs or claim a successful Unity importer / build result.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace HPR.PrefabSourceChain
{
    [Serializable]
    public sealed class PrefabSourceFinding
    {
        public string prefab;
        public int line;
        public string guid;
        public string kind;
        public string detail;
    }

    [Serializable]
    public sealed class PrefabSourceEdge
    {
        public string consumer;
        public string sourcePrefab;
        public string sourceGuid;
        public string relation;
        public int line;
    }

    [Serializable]
    public sealed class PrefabSourceSceneLink
    {
        public string scene;
        public string sourceAsset;
        public string sourceGuid;
        public string kind;
        public int line;
    }

    [Serializable]
    public sealed class PrefabSourceNode
    {
        public string prefab;
        public int directDependents;
        public int transitiveDependents;
        public int referencesToPrefabs;
        public int directSceneConsumers;
        public int affectedSceneConsumers;
    }

    [Serializable]
    public sealed class PrefabSourceReport
    {
        public string schema = "hpr-prefab-source-chain-v1";
        public string scannedUtc;
        public string unityVersion;
        public string scope = "ForceText YAML PrefabInstance m_SourcePrefab references under Assets";
        public string status = "NOT_RUN";
        public string selectedAssetsFolder = "Assets";
        public string limitations = "Read-only bounded ForceText YAML prefab and OPTIONAL saved scene PrefabInstance source GUID preflight under the selected Assets folder. Scene consumers outside that folder are not scanned; no Unity importer, GameObject state, overrides, scripts, FBX subasset, binary serialization, package contents, scene runtime behavior, pipeline, Player or UI acceptance. Unresolved source GUID means REVIEW, not proof of corruption.";
        public bool incomplete;
        public int filesystemEntriesVisited;
        public int metadataFilesVisited;
        public int prefabFilesVisited;
        public int sceneFilesVisited;
        public int sceneSourceInstancesVisited;
        public bool scannedScenes;
        public int sourceInstancesVisited;
        public int variantsObserved;
        public int nestedInstancesObserved;
        public int importedSourceAssets;
        public int edgesValidated;
        public int possibleCycles;
        public int reviews;
        public List<PrefabSourceFinding> findings = new List<PrefabSourceFinding>();
        public List<PrefabSourceEdge> edges = new List<PrefabSourceEdge>();
        public List<PrefabSourceNode> nodes = new List<PrefabSourceNode>();
        public List<PrefabSourceSceneLink> sceneLinks = new List<PrefabSourceSceneLink>();
    }

    public static class PrefabSourceScanner
    {
        public const int MaximumPrefabFiles = 2500;
        public const int MaximumSceneFiles = 1500;
        public const int MaximumSceneInstances = 15000;
        public const long MaximumSceneFileBytes = 6 * 1024 * 1024;
        public const long MaximumTotalSceneBytes = 80 * 1024 * 1024;
        public const int MaximumMetadataFiles = 40000;
        public const int MaximumFilesystemEntries = 80000;
        public const int MaximumInstances = 20000;
        public const int MaximumLines = 1200000;
        public const int MaximumFindings = 2000;
        public const int MaximumCycleFindings = 150;
        public const int MaximumTraversalSteps = 1500000;
        public const long MaximumMetaBytes = 64 * 1024;
        public const long MaximumPrefabBytes = 6 * 1024 * 1024;
        public const long MaximumTotalPrefabBytes = 120 * 1024 * 1024;

        private static readonly Regex Header = new Regex(
            @"^--- !u!([0-9]+) &", RegexOptions.CultureInvariant);
        private static readonly Regex Source = new Regex(
            @"^\s*m_SourcePrefab:\s*\{\s*fileID:\s*([0-9]+)\s*,\s*guid:\s*([0-9a-fA-F]{32})\s*,\s*type:\s*([0-9]+)\s*\}",
            RegexOptions.CultureInvariant);
        private static readonly Regex Parent = new Regex(
            @"^\s*m_TransformParent:\s*\{\s*fileID:\s*(-?[0-9]+)\s*\}",
            RegexOptions.CultureInvariant);
        private static readonly Regex MetaGuid = new Regex(
            @"^guid:\s*([0-9a-fA-F]{32})\s*$", RegexOptions.CultureInvariant);

        private sealed class Instance
        {
            public string guid;
            public long fileId;
            public int type;
            public long parentFileId;
            public bool sawParent;
            public bool sawSource;
            public bool invalidSource;
            public int line;
        }

        private static void Review(PrefabSourceReport report, string file,
            int line, string guid, string kind, string detail)
        {
            if (report.findings.Count >= MaximumFindings)
            {
                report.incomplete = true;
                return;
            }
            report.reviews++;
            report.findings.Add(new PrefabSourceFinding {
                prefab = file, line = line, guid = guid, kind = kind, detail = detail
            });
        }

        private static bool Inside(string root, string path) =>
            path.Equals(root, StringComparison.Ordinal) ||
            path.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal);

        private static bool LinkedOrMissingAncestor(string path)
        {
            var d = new DirectoryInfo(path);
            while (d != null)
            {
                if (!d.Exists || (d.Attributes & FileAttributes.ReparsePoint) != 0)
                    return true;
                d = d.Parent;
            }
            return false;
        }

        private static string AssetPath(string root, string full) =>
            "Assets/" + full.Substring(root.Length + 1)
                .Replace(Path.DirectorySeparatorChar, '/');

        private static string ReadMetaGuid(string path)
        {
            // Unity FBX model importer metadata can legitimately be large.
            // GUID identity is stored near its beginning; inspect a bounded
            // prefix instead of rejecting an otherwise valid large .fbx.meta.
            var buffer = new byte[(int)MaximumMetaBytes];
            int bytes;
            using (var stream = File.OpenRead(path))
                bytes = stream.Read(buffer, 0, buffer.Length);
            var start = new UTF8Encoding(false, true).GetString(buffer, 0, bytes);
            int i = 0;
            foreach (var line in start.Split('\n'))
            {
                if (++i > 64 || line.Length > 4096) break;
                var m = MetaGuid.Match(line.TrimEnd('\r'));
                if (m.Success) return m.Groups[1].Value.ToLowerInvariant();
            }
            return null;
        }

        private static void ResolveInstance(PrefabSourceReport report,
            string path, Instance instance, Dictionary<string, string> guids,
            Func<string, string> externalGuidResolver,
            Dictionary<string, SortedSet<string>> graph)
        {
            if (instance == null) return;
            if (instance.invalidSource || !instance.sawSource)
            {
                report.incomplete = true;
                Review(report, path, instance.line, instance.guid ?? "",
                    "UNREADABLE_SOURCE_PREFAB_RECORD",
                    "A PrefabInstance has no supported m_SourcePrefab record; importer dependencies cannot be certified.");
                return;
            }
            if (++report.sourceInstancesVisited > MaximumInstances)
            {
                report.incomplete = true;
                Review(report, path, instance.line, instance.guid,
                    "SOURCE_INSTANCE_LIMIT", "Too many prefab source instances; scan stopped.");
                return;
            }
            if (instance.fileId != 100100000 || instance.type != 3)
            {
                report.incomplete = true;
                Review(report, path, instance.line, instance.guid,
                    "UNEXPECTED_SOURCE_HANDLE_REVIEW",
                    "Source handle format differs from documented Unity prefab serialization.");
                return;
            }
            if (instance.sawParent && instance.parentFileId == 0)
                report.variantsObserved++;
            else if (instance.sawParent)
                report.nestedInstancesObserved++;
            else
                Review(report, path, instance.line, instance.guid, "UNKNOWN_INSTANCE_PARENT_REVIEW",
                    "Prefab instance parent could not be classified as variant root or nested child.");
            if (instance.guid == new string('0', 32))
            {
                Review(report, path, instance.line, instance.guid,
                    "ZERO_SOURCE_GUID_REVIEW", "Prefab source GUID is zero. Verify the actual imported source.");
                return;
            }
            if (!guids.TryGetValue(instance.guid, out var target))
            {
                string external = externalGuidResolver == null ? null : externalGuidResolver(instance.guid);
                Review(report, path, instance.line, instance.guid,
                    string.IsNullOrWhiteSpace(external) ?
                        "UNRESOLVED_SOURCE_GUID_REVIEW" : "SOURCE_OUTSIDE_LOCAL_INDEX_REVIEW",
                    string.IsNullOrWhiteSpace(external) ?
                        "The source prefab GUID is absent from the scanned Assets metadata. It may be from an installed package or a missing asset." :
                        "The GUID resolves through Unity to " + external +
                        ", not to a unique scanned local asset; confirm actual importer behavior.");
                return;
            }
            if (!target.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            {
                report.importedSourceAssets++;
                Review(report, path, instance.line, instance.guid,
                    "IMPORTED_SOURCE_ASSET_REVIEW",
                    "The source asset is " + target +
                    ", not a directly serialized prefab; imported model/FBX subobjects require native Unity inspection.");
                return;
            }
            if (!graph.ContainsKey(target))
            {
                report.incomplete = true;
                Review(report, path, instance.line, instance.guid,
                    "SOURCE_NOT_SCANNED", "A referenced prefab exists outside the selected scan scope or was not fully inspected; widen the Assets folder for a complete source chain.");
                return;
            }
            if (graph[path].Add(target))
            {
                report.edgesValidated++;
                report.edges.Add(new PrefabSourceEdge {consumer=path,
                    sourcePrefab=target,sourceGuid=instance.guid,
                    relation=instance.sawParent && instance.parentFileId==0 ? "VARIANT_SOURCE" :
                        instance.sawParent ? "NESTED_SOURCE" : "UNCLASSIFIED_SOURCE",
                    line=instance.line});
            }
        }

        // An original saved Unity Scene can instantiate a prefab variant or
        // model source while its importer is currently broken. These source
        // references are a distinct graph layer: never claim scene runtime or
        // scene object correctness from serialized GUIDs alone.
        private static void ResolveSceneInstance(PrefabSourceReport report,
            string scene, Instance instance, Dictionary<string,string> guids,
            Func<string,string> externalGuidResolver,
            Dictionary<string,SortedSet<string>> prefabGraph)
        {
            if (instance == null) return;
            if (instance.invalidSource || !instance.sawSource)
            {
                report.incomplete=true;
                Review(report,scene,instance.line,instance.guid ?? "",
                    "SCENE_SOURCE_RECORD_UNREADABLE",
                    "A saved scene PrefabInstance has no supported source link.");
                return;
            }
            if (++report.sceneSourceInstancesVisited > MaximumSceneInstances)
            {
                report.incomplete=true;
                Review(report,scene,instance.line,instance.guid,
                    "SCENE_SOURCE_INSTANCE_LIMIT",
                    "The bounded number of saved scene PrefabInstances was exceeded.");
                return;
            }
            if (instance.fileId != 100100000 || instance.type != 3)
            {
                report.incomplete=true;
                Review(report,scene,instance.line,instance.guid,
                    "SCENE_UNSUPPORTED_PREFAB_HANDLE",
                    "Scene source link does not match documented prefab source serialization.");
                return;
            }
            if (instance.guid == new string('0',32))
            {
                Review(report,scene,instance.line,instance.guid,
                    "SCENE_ZERO_SOURCE_GUID_REVIEW",
                    "A scene PrefabInstance source GUID is zero; verify in Unity.");
                return;
            }
            if (!guids.TryGetValue(instance.guid,out var sourceAsset))
            {
                string resolved=externalGuidResolver==null?null:
                    externalGuidResolver(instance.guid);
                Review(report,scene,instance.line,instance.guid,
                    string.IsNullOrWhiteSpace(resolved)?
                    "SCENE_UNRESOLVED_SOURCE_REVIEW":"SCENE_EXTERNAL_PACKAGE_SOURCE_REVIEW",
                    string.IsNullOrWhiteSpace(resolved)?
                    "This scene source GUID is not in the inspected local Assets metadata. It may be a missing asset or an installed package.":
                    "Unity resolves source outside the local Assets metadata to "+
                    resolved+". Confirm its actual imported behavior.");
                return;
            }
            bool isPrefab=sourceAsset.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase);
            if (isPrefab && !prefabGraph.ContainsKey(sourceAsset))
            {
                report.incomplete=true;
                Review(report,scene,instance.line,instance.guid,
                    "SCENE_SOURCE_OUTSIDE_SELECTED_SCOPE",
                    "The scene references "+sourceAsset+
                    " outside the selected prefab source scope. Widen the scan to verify its chain.");
                return;
            }
            report.sceneLinks.Add(new PrefabSourceSceneLink {
                scene=scene,sourceAsset=sourceAsset,sourceGuid=instance.guid,
                kind=isPrefab?"PREFAB_SOURCE":"IMPORTED_MODEL_SOURCE",
                line=instance.line});
            if (!isPrefab)
                Review(report,scene,instance.line,instance.guid,
                    "SCENE_IMPORTED_MODEL_SOURCE_REVIEW",
                    "The scene uses imported model source "+sourceAsset+
                    "; native Unity importer/subasset inspection is still required.");
        }

        // Derives real scene locations from the saved graph only. This never
        // reads or opens scenes after initial scanning, and intentionally
        // bounds result size for responsive Editor UI.
        public static List<string> AffectedScenePaths(PrefabSourceReport report,
            string prefabPath, int maxPaths=80)
        {
            var answer=new List<string>();
            if (report==null || !report.scannedScenes || report.incomplete ||
                string.IsNullOrEmpty(prefabPath) || maxPaths<1 ||
                report.nodes==null || !report.nodes.Any(n=>n.prefab==prefabPath))
                return answer;
            var reversed=new Dictionary<string,SortedSet<string>>(StringComparer.Ordinal);
            foreach(var node in report.nodes)
                reversed[node.prefab]=new SortedSet<string>(StringComparer.Ordinal);
            foreach(var edge in report.edges)
                if (reversed.ContainsKey(edge.sourcePrefab) &&
                    reversed.ContainsKey(edge.consumer))
                    reversed[edge.sourcePrefab].Add(edge.consumer);
            var sources=new HashSet<string>(StringComparer.Ordinal) {prefabPath};
            var queue=new Queue<string>();
            queue.Enqueue(prefabPath);
            int visited=0;
            while(queue.Count>0)
            {
                if(++visited>MaximumTraversalSteps) return new List<string>();
                foreach(var consumer in reversed[queue.Dequeue()])
                    if(sources.Add(consumer))queue.Enqueue(consumer);
            }
            return report.sceneLinks
                .Where(link=>sources.Contains(link.sourceAsset))
                .Select(link=>link.scene)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(x=>x,StringComparer.Ordinal)
                .Take(maxPaths)
                .ToList();
        }

        private sealed class Frame
        {
            public string node;
            public IEnumerator<string> edges;
        }

        private static void FindCycles(Dictionary<string, SortedSet<string>> graph,
            PrefabSourceReport report, ref int steps)
        {
            var state = graph.Keys.ToDictionary(x => x, x => 0, StringComparer.Ordinal);
            var emitted = new HashSet<string>(StringComparer.Ordinal);
            foreach (var start in graph.Keys.OrderBy(x=>x,StringComparer.Ordinal))
            {
                if (report.incomplete || state[start] != 0) continue;
                var chain = new List<string>();
                var stack = new Stack<Frame>();
                state[start] = 1;chain.Add(start);
                stack.Push(new Frame {node=start,edges=graph[start].GetEnumerator()});
                try
                {
                    while (stack.Count > 0 && !report.incomplete)
                    {
                        if (++steps > MaximumTraversalSteps)
                        {report.incomplete=true;break;}
                        var frame=stack.Peek();
                        if (!frame.edges.MoveNext())
                        {
                            state[frame.node] = 2;
                            frame.edges.Dispose();
                            stack.Pop();
                            chain.RemoveAt(chain.Count-1);
                            continue;
                        }
                        string next=frame.edges.Current;
                        if (state[next]==0)
                        {
                            state[next]=1;chain.Add(next);
                            stack.Push(new Frame {node=next,edges=graph[next].GetEnumerator()});
                        }
                        else if (state[next]==1)
                        {
                            int index=chain.IndexOf(next);
                            if (index<0)continue;
                            string key=string.Join("|",chain.Skip(index)
                                .OrderBy(x=>x,StringComparer.Ordinal));
                            if (emitted.Add(key))
                            {
                                if (++report.possibleCycles > MaximumCycleFindings)
                                {report.incomplete=true;break;}
                                Review(report,frame.node,0,"",
                                    "POTENTIAL_PREFAB_SOURCE_CYCLE",
                                    "A source-prefab link returns to an ancestor in the YAML graph. Unity normally prevents nested/variant cycles; verify these files are not corrupted in the native Editor.");
                            }
                        }
                    }
                }
                finally
                {
                    while(stack.Count>0)stack.Pop().edges.Dispose();
                }
            }
        }

        public static PrefabSourceReport Scan(string assetsRoot,
            Func<string,string> externalGuidResolver = null,
            Func<int,bool> cancelAtPrefab = null,
            string unityVersion = "source-only",
            string selectedAssetsFolder = "Assets",
            bool includeSavedScenes = false)
        {
            var result=new PrefabSourceReport {
                unityVersion=unityVersion,
                scannedUtc=DateTimeOffset.UtcNow.ToString("O"),
                selectedAssetsFolder=selectedAssetsFolder,
                scannedScenes=includeSavedScenes
            };
            try
            {
                if (string.IsNullOrWhiteSpace(assetsRoot))
                    throw new IOException("Assets root not supplied.");
                string root=Path.GetFullPath(assetsRoot).TrimEnd(Path.DirectorySeparatorChar);
                if (Path.GetFileName(root) != "Assets" || LinkedOrMissingAncestor(root))
                    throw new IOException("Expected an ordinary, unlinked Assets root.");
                // Narrow a very large project without pretending all source
                // parents are present. Read global .meta identity but only
                // scan prefabs in the selected Assets subfolder.
                if (string.IsNullOrWhiteSpace(selectedAssetsFolder) ||
                    (selectedAssetsFolder != "Assets" &&
                     !selectedAssetsFolder.StartsWith("Assets/", StringComparison.Ordinal)) ||
                    selectedAssetsFolder.Contains("..") ||
                    selectedAssetsFolder.IndexOf('\\') >= 0)
                    throw new IOException("Select an Assets folder without traversal or alternate path separators.");
                string selected = selectedAssetsFolder == "Assets" ? root :
                    Path.GetFullPath(Path.Combine(root,
                        selectedAssetsFolder.Substring(7).Replace('/', Path.DirectorySeparatorChar)));
                if (!Inside(root, selected) || !Directory.Exists(selected) ||
                    LinkedOrMissingAncestor(selected))
                    throw new IOException("The selected Assets folder is missing or linked.");
                var dirs=new Stack<string>();dirs.Push(root);
                var prefabFiles=new List<string>();
                var sceneFiles=new List<string>();
                var metas=new List<string>();
                while(dirs.Count>0)
                {
                    string dir=dirs.Pop();
                    foreach(var entry in Directory.EnumerateFileSystemEntries(dir))
                    {
                        if (++result.filesystemEntriesVisited > MaximumFilesystemEntries)
                        {result.incomplete=true;break;}
                        var attr=File.GetAttributes(entry);
                        if ((attr & FileAttributes.ReparsePoint)!=0)
                        {
                            result.incomplete=true;
                            Review(result,"(Assets)",0,"","LINKED_SOURCE_UNINSPECTED",
                                "A symlink or reparse point was not followed; no complete source graph is available.");
                            continue;
                        }
                        if ((attr & FileAttributes.Directory)!=0) dirs.Push(entry);
                        else if (entry.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase) &&
                                 Inside(selected, Path.GetFullPath(entry)))
                        {
                            prefabFiles.Add(entry);
                            if (prefabFiles.Count>MaximumPrefabFiles)result.incomplete=true;
                        }
                        else if (includeSavedScenes &&
                                 entry.EndsWith(".unity",StringComparison.OrdinalIgnoreCase) &&
                                 Inside(selected,Path.GetFullPath(entry)))
                        {
                            sceneFiles.Add(entry);
                            if (sceneFiles.Count>MaximumSceneFiles)result.incomplete=true;
                        }
                        else if (entry.EndsWith(".meta",StringComparison.OrdinalIgnoreCase))
                        {
                            metas.Add(entry);
                            if (metas.Count>MaximumMetadataFiles)result.incomplete=true;
                        }
                        if (result.incomplete)break;
                    }
                    if (result.incomplete)break;
                }
                var guids=new Dictionary<string,string>(StringComparer.Ordinal);
                foreach(var meta in metas.OrderBy(x=>x,StringComparer.Ordinal))
                {
                    if (result.incomplete)break;
                    result.metadataFilesVisited++;
                    string guid;
                    try {guid=ReadMetaGuid(meta);}
                    catch(Exception e)
                    {
                        result.incomplete=true;
                        Review(result,AssetPath(root,meta),0,"","META_UNREADABLE",
                            "Metadata could not be inspected ("+e.GetType().Name+").");
                        break;
                    }
                    if (string.IsNullOrEmpty(guid))
                    {
                        result.incomplete=true;
                        Review(result, AssetPath(root,meta), 0, "", "META_GUID_UNREADABLE",
                            "A local .meta file has no GUID within the inspected bounded prefix. Do not trust a complete local source graph.");
                        break;
                    }
                    string source=AssetPath(root,meta.Substring(0,meta.Length-5));
                    if (guids.TryGetValue(guid,out var other) && other != source)
                    {
                        result.incomplete=true;
                        Review(result,source,0,guid,"DUPLICATE_META_GUID",
                            "Two local assets share one GUID; cannot choose a source link safely.");
                        break;
                    }
                    guids[guid]=source;
                }
                var paths=prefabFiles.Select(x=>AssetPath(root,x))
                    .OrderBy(x=>x,StringComparer.Ordinal).ToArray();
                var graph=paths.ToDictionary(x=>x,
                    x=>new SortedSet<string>(StringComparer.Ordinal),StringComparer.Ordinal);
                string project=Path.GetDirectoryName(root);
                long total=0; int allLines=0;
                foreach(var path in paths)
                {
                    if(result.incomplete) break;
                    if (cancelAtPrefab!=null && cancelAtPrefab(result.prefabFilesVisited))
                    {
                        result.incomplete=true;
                        Review(result,path,0,"","SCAN_CANCELLED",
                            "Canceled before all prefabs were inspected.");
                        break;
                    }
                    string absolute=Path.Combine(project,path.Replace('/',Path.DirectorySeparatorChar));
                    var info=new FileInfo(absolute);
                    if(!File.Exists(absolute + ".meta"))
                        Review(result,path,0,"","PREFAB_META_MISSING_REVIEW",
                            "A serialized prefab has no original .meta GUID identity. Unity may regenerate that GUID on import, invalidating other references.");
                    if(info.Length>MaximumPrefabBytes || total+info.Length>MaximumTotalPrefabBytes)
                    {
                        result.incomplete=true;
                        Review(result,path,0,"","PREFAB_SOURCE_SIZE_LIMIT",
                            "An individual or total prefab source size limit was reached.");
                        break;
                    }
                    total+=info.Length;
                    long originalLength=info.Length;
                    long originalWrite=info.LastWriteTimeUtc.Ticks;
                    result.prefabFilesVisited++;
                    try
                    {
                        bool yaml=false; int lineNumber=0;
                        Instance current=null;
                        foreach(var line in File.ReadLines(absolute,new UTF8Encoding(false,true)))
                        {
                            if(++allLines>MaximumLines || line.Length>65536)
                            {
                                result.incomplete=true;
                                Review(result,path,lineNumber,"","YAML_LINE_LIMIT",
                                    "Too many source lines or one line too large; this prefab is not certified.");
                                break;
                            }
                            lineNumber++;
                            if (lineNumber==1) yaml=line.StartsWith("%YAML",StringComparison.Ordinal);
                            var h=Header.Match(line);
                            if (h.Success)
                            {
                                ResolveInstance(result,path,current,guids,externalGuidResolver,graph);
                                current=h.Groups[1].Value=="1001" ? new Instance {line=lineNumber}:null;
                            }
                            else if (current!=null)
                            {
                                if (line.TrimStart().StartsWith("m_SourcePrefab:",StringComparison.Ordinal))
                                {
                                    if (current.sawSource) current.invalidSource=true;
                                    current.sawSource=true;
                                    // Point to the actual YAML source reference,
                                    // not just the object header dozens of lines earlier.
                                    current.line=lineNumber;
                                    var m=Source.Match(line);
                                    if(!m.Success)current.invalidSource=true;
                                    else
                                    {
                                        if (!long.TryParse(m.Groups[1].Value, out current.fileId) ||
                                            !int.TryParse(m.Groups[3].Value, out current.type))
                                            current.invalidSource=true;
                                        current.guid=m.Groups[2].Value.ToLowerInvariant();
                                    }
                                }
                                else if(line.TrimStart().StartsWith("m_TransformParent:",StringComparison.Ordinal))
                                {
                                    var m=Parent.Match(line);
                                    current.sawParent=true;
                                    if(!m.Success ||
                                        !long.TryParse(m.Groups[1].Value, out current.parentFileId))
                                        current.invalidSource=true;
                                }
                            }
                            if(result.incomplete)break;
                        }
                        if(!result.incomplete)ResolveInstance(result,path,current,guids,externalGuidResolver,graph);
                        if(!yaml)
                        {
                            result.incomplete=true;
                            Review(result,path,1,"","NOT_UNITY_YAML_SOURCE",
                                "This prefab is not recognizable ForceText Unity YAML; check its actual Editor importer.");
                        }
                    }
                    catch(Exception e)
                    {
                        result.incomplete=true;
                        Review(result,path,0,"","SOURCE_READ_INCOMPLETE",
                            "Unable to read the serialized prefab source ("+e.GetType().Name+").");
                    }
                    info.Refresh();
                    if(info.Exists && (info.Length!=originalLength ||
                        info.LastWriteTimeUtc.Ticks!=originalWrite))
                    {
                        result.incomplete=true;
                        Review(result,path,0,"","SOURCE_CHANGED_DURING_SCAN",
                            "Prefab source changed during this read; rerun on a stable revision.");
                    }
                }
                // Optional additional source layer: saved scenes which
                // instantiate local prefabs/models, never scene runtime state.
                long totalSceneBytes=0;
                if (includeSavedScenes && !result.incomplete && sceneFiles.Count==0)
                    Review(result,"(Assets)",0,"","SCENE_SCOPE_EMPTY_REVIEW",
                        "No saved .unity scenes were found in the selected folder. No scene impact can be verified.");
                if (includeSavedScenes)
                    foreach(var full in sceneFiles.OrderBy(x=>x,StringComparer.Ordinal))
                    {
                        if(result.incomplete) break;
                        string scene=AssetPath(root,full);
                        var info=new FileInfo(full);
                        if(!info.Exists || info.Length>MaximumSceneFileBytes ||
                            totalSceneBytes+info.Length>MaximumTotalSceneBytes)
                        {
                            result.incomplete=true;
                            Review(result,scene,0,"","SCENE_SOURCE_SIZE_LIMIT",
                                "Saved scene is missing or its serialized source exceeds the bounded scan size.");
                            break;
                        }
                        totalSceneBytes+=info.Length;
                        long originalLength=info.Length;
                        long originalWrite=info.LastWriteTimeUtc.Ticks;
                        result.sceneFilesVisited++;
                        if(!File.Exists(full+".meta"))
                            Review(result,scene,0,"","SCENE_META_MISSING_REVIEW",
                                "An original saved scene has no .meta identity; references may be unstable on import.");
                        try
                        {
                            bool yaml=false;int lineNumber=0;
                            Instance current=null;
                            foreach(var line in File.ReadLines(full,new UTF8Encoding(false,true)))
                            {
                                if(++allLines>MaximumLines || line.Length>65536)
                                {
                                    result.incomplete=true;
                                    Review(result,scene,lineNumber,"","SCENE_YAML_LINE_LIMIT",
                                        "The combined source line budget was reached or a line was oversized.");
                                    break;
                                }
                                lineNumber++;
                                if(lineNumber==1)
                                    yaml=line.StartsWith("%YAML",StringComparison.Ordinal);
                                var header=Header.Match(line);
                                if(header.Success)
                                {
                                    ResolveSceneInstance(result,scene,current,guids,
                                        externalGuidResolver,graph);
                                    current=header.Groups[1].Value=="1001"?
                                        new Instance{line=lineNumber}:null;
                                }
                                else if(current!=null &&
                                    line.TrimStart().StartsWith("m_SourcePrefab:",StringComparison.Ordinal))
                                {
                                    if(current.sawSource)current.invalidSource=true;
                                    current.sawSource=true;
                                    current.line=lineNumber;
                                    var m=Source.Match(line);
                                    if(!m.Success)current.invalidSource=true;
                                    else
                                    {
                                        if(!long.TryParse(m.Groups[1].Value,out current.fileId) ||
                                            !int.TryParse(m.Groups[3].Value,out current.type))
                                            current.invalidSource=true;
                                        current.guid=m.Groups[2].Value.ToLowerInvariant();
                                    }
                                }
                                if(result.incomplete)break;
                            }
                            if(!result.incomplete)
                                ResolveSceneInstance(result,scene,current,guids,
                                    externalGuidResolver,graph);
                            if(!yaml)
                            {
                                result.incomplete=true;
                                Review(result,scene,1,"","SCENE_NOT_UNITY_YAML",
                                    "Saved scene is not recognized ForceText Unity YAML.");
                            }
                        }
                        catch(Exception e)
                        {
                            result.incomplete=true;
                            Review(result,scene,0,"","SCENE_SOURCE_READ_INCOMPLETE",
                                "A saved scene source could not be read ("+e.GetType().Name+").");
                        }
                        info.Refresh();
                        if(!info.Exists || info.Length!=originalLength ||
                            info.LastWriteTimeUtc.Ticks!=originalWrite)
                        {
                            result.incomplete=true;
                            Review(result,scene,0,"","SCENE_CHANGED_DURING_SCAN",
                                "The saved scene source was changed while reading; rerun on a stable project.");
                        }
                    }
                int steps=0;
                if (!result.incomplete) FindCycles(graph,result,ref steps);
                var reverse=graph.Keys.ToDictionary(x=>x,
                    x=>new SortedSet<string>(StringComparer.Ordinal),StringComparer.Ordinal);
                foreach(var pair in graph)
                    foreach(var source in pair.Value)
                        reverse[source].Add(pair.Key);
                var directSceneUsers=graph.Keys.ToDictionary(x=>x,
                    x=>new SortedSet<string>(StringComparer.Ordinal),StringComparer.Ordinal);
                foreach(var link in result.sceneLinks)
                    if(directSceneUsers.ContainsKey(link.sourceAsset))
                        directSceneUsers[link.sourceAsset].Add(link.scene);
                foreach(var path in graph.Keys.OrderBy(x=>x,StringComparer.Ordinal))
                {
                    if(result.incomplete)break;
                    var queue=new Queue<string>(reverse[path]);
                    var seen=new HashSet<string>(StringComparer.Ordinal);
                    while(queue.Count>0)
                    {
                        if(++steps>MaximumTraversalSteps){result.incomplete=true;break;}
                        string consumer=queue.Dequeue();
                        if(consumer==path || !seen.Add(consumer))continue;
                        foreach(var next in reverse[consumer])queue.Enqueue(next);
                    }
                    var impactedScenes=new SortedSet<string>(directSceneUsers[path],
                        StringComparer.Ordinal);
                    foreach(var dependent in seen)
                        impactedScenes.UnionWith(directSceneUsers[dependent]);
                    result.nodes.Add(new PrefabSourceNode {prefab=path,
                        directDependents=reverse[path].Count,
                        transitiveDependents=seen.Count,
                        referencesToPrefabs=graph[path].Count,
                        directSceneConsumers=directSceneUsers[path].Count,
                        affectedSceneConsumers=impactedScenes.Count});
                }
            }
            catch(Exception e)
            {
                result.incomplete=true;
                Review(result,"(scan)",0,"","SCAN_INCOMPLETE",
                    "Could not inspect all prefab YAML sources ("+e.GetType().Name+").");
            }
            result.status=result.incomplete ? "INCOMPLETE" :
                result.reviews>0 || result.sourceInstancesVisited==0 ?
                "REVIEW_REQUIRED" : "CLEAR_WITH_LIMITS";
            return result;
        }
    }
}
