// Copyright (c) Multiverse. Original private evaluation-only source.
// Read-only local Git/Unity asset metadata identity audit, not a build verifier.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace HPR.GitAssetIdentity
{
    [Serializable]
    public sealed class HprGitIdentityFinding
    {
        public string severity, code, path, detail;
    }

    [Serializable]
    public sealed class HprGitReferenceImpact
    {
        public string path, guid, priorMetadataPath, savedMetadataPath, detail;
        public int line;
    }

    [Serializable]
    public sealed class HprGitIdentityReport
    {
        public string schema="hpr-git-asset-identity-v2";
        public string referenceImpactStatus="NOT_SCANNED";
        public int referenceFilesInspected, referenceFilesSkipped, referenceMatches;
        public List<HprGitReferenceImpact> referenceFindings=new List<HprGitReferenceImpact>();
        public string status="INCOMPLETE";
        public string headCommit="", objectFormat="";
        public string reason="";
        public int headPaths, indexPaths, workingAssets, workingMetadata, blobReads;
        public bool incomplete;
        public int errors, reviews;
        public List<HprGitIdentityFinding> findings=new List<HprGitIdentityFinding>();
        public string limits="Local Git HEAD, index and saved Assets metadata only. No checkout, repair, network, build or runtime/subasset certification. Stop external edits during scan. Native plug-in folder contents are opaque. Package assets, LFS payloads and excluded folders are outside identity validation. Reference impact checks only bounded saved Unity scene/prefab YAML tokens for earlier changed or removed identifiers, not all actual object references.";
    }

    public static class HprGitAssetIdentityAudit
    {
        public const int MaxPaths=50000, MaxMetaBytes=1024*1024,
            MaxFindings=2000, MaxBlobReads=256;
        private const int MaxGitBytes=16*1024*1024;
        public const int MaxReferenceFiles=4096, MaxReferenceFileBytes=4*1024*1024,
            MaxReferenceTotalBytes=64*1024*1024, MaxReferenceMatches=2000;
        private static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
        private static readonly Regex GuidLine=new Regex(@"(?m)^guid: ([0-9a-fA-F]{32})\r?$",
            RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));

        private static readonly Regex GuidField=new Regex(@"(?m)^guid[ \t]*:",
            RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
        private static readonly Regex MergeMarker=new Regex(@"(?m)^(<<<<<<<|=======|>>>>>>>|\|\|\|\|\|\|\|)(?:[ \t\r]|$)",
            RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
        // Only ordinary Unity PPtr-style flow mappings. Matching text is
        // evidence to inspect, not a native resolution of a referenced object.
        private static readonly Regex ReferenceToken=new Regex(
            @"\{[ \t\r\n]{0,32}fileID:[ \t\r\n]{0,32}(-?\d{1,20})[ \t\r\n]{0,32},[ \t\r\n]{0,32}guid:[ \t\r\n]{0,32}([a-fA-F0-9]{32})[ \t\r\n]{0,32},[ \t\r\n]{0,32}type:[ \t\r\n]{0,32}\d{1,3}[ \t\r\n]{0,32}\}",
            RegexOptions.CultureInvariant,TimeSpan.FromSeconds(2));

        private sealed class Entry
        {
            public string oid, mode;
        }

        private sealed class Working
        {
            public bool folder;
            public string absolute;
        }

        private sealed class Scan
        {
            internal readonly HprGitIdentityReport report=new HprGitIdentityReport();
            internal readonly CancellationToken token;
            internal readonly Stopwatch elapsed=Stopwatch.StartNew();
            internal readonly Dictionary<string,byte[]> blobs=new Dictionary<string,byte[]>(StringComparer.Ordinal);
            internal readonly Dictionary<string,SortedSet<string>> earlierGuids=
                new Dictionary<string,SortedSet<string>>(StringComparer.Ordinal);
            internal readonly Dictionary<string,string> savedGuids=
                new Dictionary<string,string>(StringComparer.Ordinal);
            internal void RememberEarlier(string guid,string metadataPath)
            {
                if(guid==null)return;
                if(!earlierGuids.TryGetValue(guid,out var paths))
                    earlierGuids.Add(guid,paths=new SortedSet<string>(StringComparer.Ordinal));
                paths.Add(metadataPath);
            }
            internal string root, git;
            internal int oidLength;
            internal Scan(CancellationToken token){this.token=token;}
            internal void Check()
            {
                token.ThrowIfCancellationRequested();
                if(elapsed.ElapsedMilliseconds>60000)throw new IOException("Scan exceeded sixty seconds.");
            }
            internal void Add(string severity,string code,string path,string detail)
            {
                if(severity=="ERROR")report.errors++;
                else if(severity=="REVIEW")report.reviews++;
                else report.incomplete=true;
                if(report.findings.Count>=MaxFindings){report.incomplete=true;return;}
                report.findings.Add(new HprGitIdentityFinding{
                    severity=severity,code=code,path=path,detail=detail});
            }
        }

        private static void OrdinaryDirectory(string path)
        {
            for(var d=new DirectoryInfo(path);d!=null;d=d.Parent)
                if(!d.Exists||(d.Attributes&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("A required directory is missing or linked.");
        }

        private static bool SafeRelative(string path)
        {
            if(string.IsNullOrEmpty(path)||!path.StartsWith("Assets/",StringComparison.Ordinal)||
                path.IndexOf('\\')>=0||path.Any(c=>char.IsControl(c)))return false;
            return path.Split('/').All(s=>s.Length>0&&s!="."&&s!="..");
        }

        private static bool Excluded(string path)
        {
            return path.Split('/').Skip(1).Any(s=>s.StartsWith(".",StringComparison.Ordinal)||
                s.EndsWith("~",StringComparison.Ordinal)||s.EndsWith(".tmp",StringComparison.OrdinalIgnoreCase)||s.Equals("CVS",StringComparison.OrdinalIgnoreCase));
        }

        private static bool PluginName(string name)
        {
            return new[]{".bundle",".framework",".androidlib",".plugin"}.Any(
                suffix=>name.EndsWith(suffix,StringComparison.OrdinalIgnoreCase));
        }

        // Git does not store ordinary directories as separate index entries.
        // Collapse a native plug-in's tracked descendants to the opaque root.
        private static string PluginAncestor(string path)
        {
            var parts=path.Split('/');
            for(int n=1;n<parts.Length-1;n++)
                if(PluginName(parts[n]))return string.Join("/",parts.Take(n+1));
            return null;
        }

        private static string FindGit(string project)
        {
            string name=Path.DirectorySeparatorChar=='\\'?"git.exe":"git";
            var comparison=Path.DirectorySeparatorChar=='\\'?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal;
            foreach(string part in (Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator))
            {
                string item=part.Trim('"');
                if(string.IsNullOrWhiteSpace(item)||!Path.IsPathRooted(item))continue;
                string p=Path.GetFullPath(item);
                if(p.Equals(project,comparison)||p.StartsWith(project+Path.DirectorySeparatorChar,comparison))continue;
                string f=Path.Combine(p,name);
                if(File.Exists(f))return f;
            }
            throw new IOException("Trusted Git executable was not found on the absolute system PATH.");
        }

        private static byte[] ReadBounded(Stream stream,int max)
        {
            using(var output=new MemoryStream())
            {
                byte[] buffer=new byte[8192];
                for(int count;(count=stream.Read(buffer,0,buffer.Length))!=0;)
                {
                    if(output.Length+count>max)throw new IOException("Git output exceeded the bounded read limit.");
                    output.Write(buffer,0,count);
                }
                return output.ToArray();
            }
        }

        // Only fixed read-only Git commands and validated object IDs reach this method.
        // No shell, user-supplied command text, ref writes, optional index locks or lazy fetch.
        private static byte[] Git(Scan s,string arguments,int max=MaxGitBytes)
        {
            s.Check();
            var info=new ProcessStartInfo(s.git,"--no-replace-objects --no-optional-locks -c core.fsmonitor=false "+arguments)
            {
                WorkingDirectory=s.root,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true
            };
            foreach(string key in info.EnvironmentVariables.Keys.Cast<string>().Where(k=>k.StartsWith("GIT_",StringComparison.OrdinalIgnoreCase)).ToArray())
                info.EnvironmentVariables.Remove(key);
            info.EnvironmentVariables["GIT_OPTIONAL_LOCKS"]="0";
            info.EnvironmentVariables["GIT_TERMINAL_PROMPT"]="0";
            info.EnvironmentVariables["GIT_NO_LAZY_FETCH"]="1";
            // Deny all remote protocols, including promisor-object lazy fetch.
            info.EnvironmentVariables["GIT_ALLOW_PROTOCOL"]="";
            using(var process=Process.Start(info))
            {
                if(process==null)throw new IOException("Git failed to start.");
                process.StandardInput.Close();
                Task<byte[]> stdout=Task.Run(()=>ReadBounded(process.StandardOutput.BaseStream,max));
                Task<byte[]> stderr=Task.Run(()=>ReadBounded(process.StandardError.BaseStream,65536));
                var time=Stopwatch.StartNew();
                try
                {
                    while(!process.WaitForExit(50)||!stdout.IsCompleted||!stderr.IsCompleted)
                    {
                        s.Check();
                        if(stdout.IsFaulted||stderr.IsFaulted||time.ElapsedMilliseconds>10000)
                            throw new IOException("Git command timed out or exceeded its output limit.");
                    }
                    if(process.ExitCode!=0)throw new IOException("Local read-only Git command failed.");
                    stderr.GetAwaiter().GetResult();
                    return stdout.GetAwaiter().GetResult();
                }
                finally
                {
                    if(!process.HasExited)
                    {
                        try{process.Kill();process.WaitForExit(1000);}catch(InvalidOperationException){}
                    }
                }
            }
        }

        private static bool ValidOid(string oid,int length)=>
            oid.Length==length&&oid.All(c=>(c>='0'&&c<='9')||(c>='a'&&c<='f'));

        private static Dictionary<string,Entry> Parse(Scan s,byte[] bytes,bool index)
        {
            var result=new Dictionary<string,Entry>(StringComparer.Ordinal);
            string body=Utf8.GetString(bytes);
            if(body.Length>0&&!body.EndsWith("\0",StringComparison.Ordinal))
                throw new IOException("Incomplete NUL-delimited Git result.");
            int count=0;
            foreach(string row in body.Split('\0'))
            {
                if(row.Length==0)continue;
                s.Check();
                if(++count>MaxPaths)throw new IOException("Git path limit exceeded.");
                int tab=row.IndexOf('\t');
                if(tab<=0)throw new IOException("Malformed Git index or tree row.");
                string path=row.Substring(tab+1);
                string[] fields=row.Substring(0,tab).Split(' ');
                if(fields.Length!=3||!SafeRelative(path))
                {
                    s.Add("INCOMPLETE","UNSUPPORTED_PATH","Assets","Nonportable or malformed Git path; coverage incomplete.");
                    continue;
                }
                if(Excluded(path))continue;
                string mode=fields[0], oid=index?fields[1]:fields[2];
                if(!ValidOid(oid,s.oidLength))throw new IOException("Invalid Git object identity.");
                if(index&&fields[2]!="0")
                {
                    s.Add("INCOMPLETE","UNSUPPORTED_GIT_ENTRY",path,"Unresolved Git merge; inspect manually.");
                    continue;
                }
                string plugin=PluginAncestor(path);
                if(plugin!=null)
                {
                    if(!result.ContainsKey(plugin))
                        result.Add(plugin,new Entry{mode="container",oid=""});
                    else if(result[plugin].mode!="container")
                        s.Add("INCOMPLETE","PLUGIN_ROOT_CONFLICT",plugin,"Native plug-in directory conflicts with a non-directory Git entry.");
                    continue;
                }
                if((!index&&fields[1]!="blob")||(mode!="100644"&&mode!="100755"))
                {
                    s.Add("INCOMPLETE","UNSUPPORTED_GIT_ENTRY",path,"Linked, submodule or other nonregular Unity asset entry; inspect manually.");
                    continue;
                }
                if(result.ContainsKey(path))
                {
                    s.Add("INCOMPLETE","DUPLICATE_GIT_ENTRY",path,"Repeated Git path; coverage incomplete.");
                    continue;
                }
                result.Add(path,new Entry{mode=mode,oid=oid});
            }
            return result;
        }

        private static Dictionary<string,Working> EnumerateAssets(Scan s)
        {
            string assets=Path.Combine(s.root,"Assets");
            OrdinaryDirectory(assets);
            var stack=new Stack<string>();stack.Push(assets);
            var rows=new Dictionary<string,Working>(StringComparer.Ordinal);
            int count=0;
            while(stack.Count>0)
            {
                foreach(string entry in Directory.EnumerateFileSystemEntries(stack.Pop()))
                {
                    s.Check();
                    if(++count>MaxPaths)throw new IOException("Working Assets path limit exceeded.");
                    string path=entry.Substring(s.root.Length+1).Replace(Path.DirectorySeparatorChar,'/');
                    if(!SafeRelative(path))
                    {
                        s.Add("INCOMPLETE","UNSUPPORTED_PATH","Assets","Nonportable working path; coverage incomplete.");
                        continue;
                    }
                    if(Excluded(path))continue;
                    var flags=File.GetAttributes(entry);
                    if((flags&FileAttributes.ReparsePoint)!=0)
                    {
                        s.Add("INCOMPLETE","LINKED_WORKING_ENTRY",path,"Linked file or directory was not followed.");
                        continue;
                    }
                    bool folder=(flags&FileAttributes.Directory)!=0;
                    rows.Add(path,new Working{folder=folder,absolute=entry});
                    if(folder&&!PluginName(Path.GetFileName(entry)))stack.Push(entry);
                }
            }
            return rows;
        }

        private static string GuidOf(byte[] bytes)
        {
            if(bytes==null||bytes.Length==0)return null;
            string text=Utf8.GetString(bytes);
            text=text.TrimStart('\uFEFF');
            if(MergeMarker.IsMatch(text)||GuidField.Matches(text).Count!=1)return null;
            var matches=GuidLine.Matches(text);
            if(matches.Count!=1)return null;
            string guid=matches[0].Groups[1].Value.ToLowerInvariant();
            return guid.All(c=>c=='0')?null:guid;
        }

        private static byte[] ReadMeta(Working row)
        {
            OrdinaryDirectory(Path.GetDirectoryName(row.absolute));
            var before=new FileInfo(row.absolute);
            if(row.folder||!before.Exists||before.Length<=0||before.Length>MaxMetaBytes||
                (before.Attributes&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Metadata is not an ordinary file.");
            using(var input=new FileStream(row.absolute,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                if(input.Length<=0||input.Length>MaxMetaBytes)throw new IOException("Metadata size unsupported.");
                var data=ReadBounded(input,MaxMetaBytes);
                var after=new FileInfo(row.absolute);
                if(!after.Exists||after.Length!=before.Length||after.LastWriteTimeUtc!=before.LastWriteTimeUtc)
                    throw new IOException("Metadata changed during read.");
                return data;
            }
        }

        private static string BlobHash(Scan s,byte[] body)
        {
            byte[] header=Encoding.ASCII.GetBytes("blob "+body.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)+"\0");
            using(var hash=s.oidLength==64?(HashAlgorithm)SHA256.Create():SHA1.Create())
            {
                hash.TransformBlock(header,0,header.Length,header,0);
                hash.TransformFinalBlock(body,0,body.Length);
                return BitConverter.ToString(hash.Hash).Replace("-","").ToLowerInvariant();
            }
        }

        private static byte[] Blob(Scan s,Entry entry,byte[] current,string currentOid)
        {
            if(entry==null)return null;
            if(entry.oid==currentOid)return current;
            if(s.blobs.TryGetValue(entry.oid,out var cached))return cached;
            if(s.report.blobReads>=MaxBlobReads)throw new IOException("Changed metadata object read limit exceeded.");
            byte[] body=Git(s,"cat-file blob "+entry.oid,MaxMetaBytes);
            s.report.blobReads++;
            if(BlobHash(s,body)!=entry.oid)throw new IOException("Git blob identity readback mismatch.");
            s.blobs.Add(entry.oid,body);
            return body;
        }

        private static void CaseCollisions(Scan s,IEnumerable<string> paths,string stage)
        {
            var found=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            var reported=new HashSet<string>(StringComparer.Ordinal);
            foreach(string path in paths.OrderBy(p=>p,StringComparer.Ordinal))
            {
                s.Check();
                // Include parent directories: Assets/Foo/a and Assets/foo/b
                // can collide on a case-insensitive checkout even if files differ.
                string part=path;
                while(part.StartsWith("Assets/",StringComparison.Ordinal))
                {
                    if(found.TryGetValue(part,out var first))
                    {
                        if(first!=part&&reported.Add(part+"\0"+first))s.Add("ERROR","CASE_COLLISION",part,stage+": also "+first);
                    }
                    else found.Add(part,part);
                    int slash=part.LastIndexOf('/');
                    if(slash<0)break;
                    part=part.Substring(0,slash);
                }
            }
        }

        private static bool IsMeta(string path)=>path.EndsWith(".meta",StringComparison.Ordinal);
        private static string Pair(string meta)=>meta.Substring(0,meta.Length-5);

        private static void CompareMeta(Scan s,string path,byte[] a,byte[] b,string code,string label)
        {
            if(a==null||b==null)return;
            string g1=GuidOf(a),g2=GuidOf(b);
            if(g1==null||g2==null)
            {
                s.Add("ERROR","INVALID_META_GUID",path,label+": a metadata file has no single valid Unity GUID.");
                return;
            }
            if(g1!=g2)
            {
                s.RememberEarlier(g1,path);
                s.Add("ERROR",code,path,label+": "+g1+" -> "+g2+
                    ". References using the earlier identifier may break.");
            }
            else if(!a.SequenceEqual(b)&&Utf8.GetString(a).Replace("\r\n","\n")!=Utf8.GetString(b).Replace("\r\n","\n"))
                s.Add("REVIEW","META_SETTINGS_DIFFER",path,label+": same GUID, differing metadata bytes.");
        }

        private static void RegisterVersionGuid(Scan s,Dictionary<string,string> identities,
            byte[] body,string path,string code,string stage)
        {
            if(body==null)return;
            string guid=GuidOf(body);
            if(guid==null)
            {
                s.Add("ERROR","INVALID_META_GUID",path,stage+": no single valid GUID.");
                return;
            }
            if(identities.TryGetValue(guid,out var prior))
                s.Add("ERROR",code,path,stage+": same GUID as "+prior);
            else identities.Add(guid,path);
        }

        private static void CheckFolderMetadata(Scan s,Dictionary<string,Entry> entries,string stage)
        {
            var parents=new HashSet<string>(StringComparer.Ordinal);
            foreach(string path in entries.Keys)
            {
                s.Check();
                int slash=path.LastIndexOf('/');
                while(slash>="Assets/".Length)
                {
                    string parent=path.Substring(0,slash);
                    if(!parents.Add(parent))break;
                    if(!entries.ContainsKey(parent+".meta"))
                        s.Add("ERROR",stage+"_FOLDER_META_MISSING",parent,
                            "A tracked descendant exists, but the folder metadata is absent from "+stage+".");
                    slash=parent.LastIndexOf('/');
                }
            }
        }

        private static void Audit(Scan s,Dictionary<string,Entry> head,Dictionary<string,Entry> index,
            Dictionary<string,Working> work)
        {
            CaseCollisions(s,head.Keys,"Committed HEAD");
            CaseCollisions(s,index.Keys,"Git index");
            CaseCollisions(s,work.Keys,"Saved working tree");
            CheckFolderMetadata(s,head,"HEAD");
            CheckFolderMetadata(s,index,"INDEX");
            foreach(var pair in head)
            {
                s.Check();
                if(!IsMeta(pair.Key))
                {
                    if(!head.ContainsKey(pair.Key+".meta"))
                        s.Add("ERROR","HEAD_ASSET_META_MISSING",pair.Key,"Committed asset has no committed metadata partner.");
                    if(!index.ContainsKey(pair.Key))
                        s.Add("REVIEW","HEAD_ASSET_REMOVED_FROM_INDEX",pair.Key,"Committed asset is absent from the current Git index.");
                }
            }
            foreach(var pair in index)
            {
                s.Check();
                if(!IsMeta(pair.Key))
                {
                    if(!index.ContainsKey(pair.Key+".meta"))
                        s.Add("ERROR","INDEX_ASSET_META_MISSING",pair.Key,"Staged asset has no staged metadata partner.");
                    if(!work.TryGetValue(pair.Key,out var saved)||saved.folder!=(pair.Value.mode=="container"))
                        s.Add("ERROR","INDEX_ASSET_MISSING_LOCALLY",pair.Key,"Indexed asset has no saved local file.");
                }
            }
            foreach(var pair in work)
            {
                s.Check();
                if(IsMeta(pair.Key))continue;
                if(!work.ContainsKey(pair.Key+".meta"))
                    s.Add("ERROR","WORKING_ASSET_META_MISSING",pair.Key,"Saved asset or folder has no local metadata partner.");
                if(!pair.Value.folder&&!index.ContainsKey(pair.Key))
                    s.Add("REVIEW","ASSET_NOT_IN_INDEX",pair.Key,"Saved asset absent from Git index; it may be intentionally ignored.");
            }
            var all=new HashSet<string>(head.Keys.Where(IsMeta),StringComparer.Ordinal);
            all.UnionWith(index.Keys.Where(IsMeta));all.UnionWith(work.Keys.Where(IsMeta));
            var identities=new Dictionary<string,string>(StringComparer.Ordinal);
            var headIds=new Dictionary<string,string>(StringComparer.Ordinal);
            var indexIds=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(string path in all.OrderBy(p=>p,StringComparer.Ordinal))
            {
                s.Check();
                head.TryGetValue(path,out var h);index.TryGetValue(path,out var i);
                work.TryGetValue(path,out var w);
                if(h==null&&i!=null)
                    s.Add("REVIEW","META_NEW_IN_INDEX",path,"New staged metadata is absent from the current commit.");
                if(h!=null&&i==null)
                    s.Add("REVIEW","META_REMOVED_FROM_INDEX",path,"Committed metadata is absent from the current index.");
                if(w==null)
                {
                    if(i!=null)s.Add("ERROR","INDEX_META_MISSING_LOCALLY",path,"Indexed metadata is absent from saved working Assets.");
                    byte[] committed=Blob(s,h,null,""),staged=Blob(s,i,null,"");
                    RegisterVersionGuid(s,headIds,committed,path,"DUPLICATE_HEAD_GUID","Committed HEAD");
                    RegisterVersionGuid(s,indexIds,staged,path,"DUPLICATE_INDEX_GUID","Git index");
                    s.RememberEarlier(GuidOf(committed),path);
                    s.RememberEarlier(GuidOf(staged),path);
                    if(h!=null&&i!=null&&h.oid!=i.oid)
                        CompareMeta(s,path,committed,staged,"STAGED_GUID_DIFFERS_FROM_HEAD","HEAD versus index");
                    continue;
                }
                if(w.folder)
                {
                    s.Add("INCOMPLETE","META_IS_DIRECTORY",path,"Metadata path is a directory, not a regular file.");
                    continue;
                }
                if(!work.ContainsKey(Pair(path)))
                    s.Add("REVIEW","META_WITHOUT_WORKING_PARTNER",path,"Metadata has no saved asset/folder partner; empty folders can disappear in Git checkouts.");
                if(i==null)
                    s.Add("REVIEW","META_NOT_IN_INDEX",path,"Saved metadata is untracked, ignored or staged for removal.");
                byte[] current;
                try{current=ReadMeta(w);}
                catch(IOException){s.Add("INCOMPLETE","META_UNREADABLE",path,"Metadata changed, is unreadable or exceeds the read limit.");continue;}
                string guid;
                try{guid=GuidOf(current);}
                catch(DecoderFallbackException){guid=null;}
                if(guid==null)
                {
                    s.Add("ERROR","INVALID_META_GUID",path,"Saved metadata has no single valid Unity GUID.");
                    byte[] committed=Blob(s,h,null,""),staged=Blob(s,i,null,"");
                    RegisterVersionGuid(s,headIds,committed,path,"DUPLICATE_HEAD_GUID","Committed HEAD");
                    RegisterVersionGuid(s,indexIds,staged,path,"DUPLICATE_INDEX_GUID","Git index");
                    s.RememberEarlier(GuidOf(committed),path);
                    s.RememberEarlier(GuidOf(staged),path);
                    continue;
                }
                if(identities.TryGetValue(guid,out string other))
                    s.Add("ERROR","DUPLICATE_WORKING_GUID",path,"Same saved Unity GUID as "+other);
                else identities.Add(guid,path);
                s.savedGuids[guid]=identities[guid];
                string currentOid=BlobHash(s,current);
                byte[] headBody=Blob(s,h,current,currentOid);
                byte[] indexBody=Blob(s,i,current,currentOid);
                RegisterVersionGuid(s,headIds,headBody,path,"DUPLICATE_HEAD_GUID","Committed HEAD");
                RegisterVersionGuid(s,indexIds,indexBody,path,"DUPLICATE_INDEX_GUID","Git index");
                if(headBody!=null&&GuidOf(headBody)!=guid)s.RememberEarlier(GuidOf(headBody),path);
                if(indexBody!=null&&GuidOf(indexBody)!=guid)s.RememberEarlier(GuidOf(indexBody),path);
                if(h!=null&&i!=null&&h.oid!=i.oid)
                    CompareMeta(s,path,headBody,indexBody,"STAGED_GUID_DIFFERS_FROM_HEAD","HEAD versus index");
                if(i!=null&&i.oid!=currentOid)
                    CompareMeta(s,path,indexBody,current,"WORKING_GUID_DIFFERS_FROM_INDEX","Index versus saved metadata");
                if(h!=null&&h.oid!=currentOid)
                    CompareMeta(s,path,headBody,current,"WORKING_GUID_DIFFERS_FROM_HEAD","HEAD versus saved metadata");
                // A normal file can be tracked without the corresponding folder metadata.
                // Folder metadata absent from the index is already reported above.
            }
        }

        private static void ReferenceImpact(Scan s,Dictionary<string,Working> work)
        {
            if(s.earlierGuids.Count==0)
            {
                s.report.referenceImpactStatus="NOT_NEEDED";
                return;
            }
            s.report.referenceImpactStatus="INCOMPLETE";
            long total=0;
            var candidates=work.Where(x=>!x.Value.folder&&
                (x.Key.EndsWith(".unity",StringComparison.OrdinalIgnoreCase)||
                 x.Key.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase)))
                .OrderBy(x=>x.Key,StringComparer.Ordinal).ToArray();
            if(candidates.Length==0)
            {
                s.report.referenceImpactStatus="NO_SAVED_SCENE_OR_PREFAB";
                return;
            }
            int visited=0;
            foreach(var item in candidates)
            {
                s.Check();
                if(visited>=MaxReferenceFiles)
                {
                    s.report.referenceFilesSkipped+=candidates.Length-visited;
                    break;
                }
                visited++;
                string text;
                try
                {
                    OrdinaryDirectory(Path.GetDirectoryName(item.Value.absolute));
                    var before=new FileInfo(item.Value.absolute);
                    if(!before.Exists||(before.Attributes&FileAttributes.ReparsePoint)!=0||
                        before.Length<=0||before.Length>MaxReferenceFileBytes||
                        total+before.Length>MaxReferenceTotalBytes)
                    {
                        s.report.referenceFilesSkipped++;
                        continue;
                    }
                    long expected=before.Length;
                    DateTime stamp=before.LastWriteTimeUtc;
                    total+=expected;
                    byte[] data;
                    using(var stream=new FileStream(item.Value.absolute,FileMode.Open,FileAccess.Read,FileShare.Read))
                        data=ReadBounded(stream,MaxReferenceFileBytes);
                    var after=new FileInfo(item.Value.absolute);
                    if(!after.Exists||after.Length!=expected||after.LastWriteTimeUtc!=stamp||data.Length!=expected)
                        throw new IOException("Saved source changed while being read.");
                    text=Utf8.GetString(data).TrimStart('\uFEFF');
                    if(!text.StartsWith("%YAML ",StringComparison.Ordinal)||
                        !text.Contains("%TAG !u!")||!text.Contains("--- !u!")||MergeMarker.IsMatch(text))
                    {
                        s.report.referenceFilesSkipped++;
                        continue;
                    }
                }
                catch(Exception e) when(e is IOException||e is UnauthorizedAccessException||e is DecoderFallbackException)
                {
                    s.report.referenceFilesSkipped++;
                    continue;
                }
                int cursor=0,line=1;
                try
                {
                    foreach(Match m in ReferenceToken.Matches(text))
                    {
                        s.Check();
                        if(!long.TryParse(m.Groups[1].Value,System.Globalization.NumberStyles.AllowLeadingSign,
                            System.Globalization.CultureInfo.InvariantCulture,out long fileId)||fileId==0)continue;
                        string guid=m.Groups[2].Value.ToLowerInvariant();
                        if(!s.earlierGuids.TryGetValue(guid,out var earlier))continue;
                        if(s.report.referenceFindings.Count>=MaxReferenceMatches)
                        {
                            s.report.referenceFilesSkipped+=candidates.Length-visited+1;
                            return;
                        }
                        while(cursor<m.Index)if(text[cursor++]=='\n')line++;
                        s.savedGuids.TryGetValue(guid,out string saved);
                        s.report.referenceMatches++;
                        s.report.referenceFindings.Add(new HprGitReferenceImpact{
                            path=item.Key,line=line,guid=guid,
                            priorMetadataPath=string.Join("; ",earlier),savedMetadataPath=saved??"",
                            detail=saved==null?
                                "Saved Unity source contains an earlier GUID that is absent from readable local metadata. Check the intended asset; external packages and subassets are not resolved.":
                                "Saved Unity source contains an earlier GUID that still exists in readable local metadata. Inspect whether it now points at the intended asset."
                        });
                    }
                    s.report.referenceFilesInspected++;
                }
                catch(RegexMatchTimeoutException){s.report.referenceFilesSkipped++;}
            }
            s.report.referenceImpactStatus=s.report.referenceFilesSkipped>0||s.report.incomplete?"INCOMPLETE":
                s.report.referenceMatches>0?"CANDIDATES_FOUND":"NO_MATCHES_IN_CHECKED_TEXT";
        }

        public static HprGitIdentityReport Run(string projectRoot,CancellationToken cancellationToken=default(CancellationToken))
        {
            var s=new Scan(cancellationToken);
            try
            {
                s.root=Path.GetFullPath(projectRoot).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
                OrdinaryDirectory(s.root);
                s.git=FindGit(s.root);
                string top=Utf8.GetString(Git(s,"rev-parse --show-toplevel",8192)).TrimEnd('\r','\n');
                var comparison=Path.DirectorySeparatorChar=='\\'?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal;
                if(!Path.GetFullPath(top).Equals(s.root,comparison))
                    throw new IOException("Unity project must be the Git repository root, not a subdirectory.");
                s.report.objectFormat=Utf8.GetString(Git(s,"rev-parse --show-object-format",128)).TrimEnd('\r','\n');
                s.oidLength=s.report.objectFormat=="sha1"?40:s.report.objectFormat=="sha256"?64:0;
                if(s.oidLength==0)throw new IOException("Unsupported Git object format.");
                s.report.headCommit=Utf8.GetString(Git(s,"rev-parse --verify HEAD",128)).TrimEnd('\r','\n');
                if(!ValidOid(s.report.headCommit,s.oidLength))throw new IOException("No valid committed HEAD.");
                string headCommand="ls-tree -r -z "+s.report.headCommit+" -- Assets/";
                const string indexCommand="ls-files --stage -z -- Assets/";
                byte[] rawHead=Git(s,headCommand),rawIndex=Git(s,indexCommand);
                var head=Parse(s,rawHead,false);var index=Parse(s,rawIndex,true);
                var work=EnumerateAssets(s);
                s.report.headPaths=head.Count;s.report.indexPaths=index.Count;
                s.report.workingAssets=work.Count(x=>!IsMeta(x.Key));
                s.report.workingMetadata=work.Count(x=>IsMeta(x.Key));
                Audit(s,head,index,work);
                ReferenceImpact(s,work);
                if(s.report.workingMetadata==0&&s.report.headPaths==0&&s.report.indexPaths==0)
                    s.Add("INCOMPLETE","EMPTY_SCOPE","Assets","No saved or tracked Unity asset metadata to compare.");
                if(!rawIndex.SequenceEqual(Git(s,indexCommand))||
                    Utf8.GetString(Git(s,"rev-parse --verify HEAD",128)).TrimEnd('\r','\n')!=s.report.headCommit)
                    s.Add("INCOMPLETE","GIT_CHANGED_DURING_SCAN","Assets","HEAD or index changed; rerun after stopping concurrent edits.");
                s.report.reason="Read-only saved metadata comparison finished. No asset contents or Git state were changed by the auditor.";
            }
            catch(OperationCanceledException)
            {
                s.report.incomplete=true;s.report.reason="Cancelled. Any findings are partial.";
            }
            catch(Exception e) when(e is IOException||e is UnauthorizedAccessException||
                e is ArgumentException||e is InvalidOperationException||
                e is System.ComponentModel.Win32Exception||e is NotSupportedException||
                e is System.Security.SecurityException)
            {
                s.report.incomplete=true;
                // Do not expose raw external command output or private absolute paths.
                s.report.reason="Audit could not finish: "+e.GetType().Name+". Check Git availability, permissions, scope and limits.";
            }
            if(s.report.incomplete&&s.report.referenceImpactStatus!="NOT_SCANNED")
                s.report.referenceImpactStatus="INCOMPLETE";
            s.report.status=s.report.incomplete?"INCOMPLETE":s.report.errors>0?"ISSUES_FOUND":
                s.report.reviews>0?"REVIEW_REQUIRED":"CLEAR_WITH_LIMITS";
            return s.report;
        }

        public static bool Selectable(string path)=>SafeRelative(path)&&!Excluded(path);
    }
}
