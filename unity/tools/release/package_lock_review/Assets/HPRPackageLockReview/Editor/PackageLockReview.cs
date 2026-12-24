// Original read-only saved manifest/lock inspection; does not resolve packages.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
namespace HPR.PackageLockReview
{
    internal sealed class Finding
    {
        public readonly string Name,Code,Detail;
        public Finding(string n,string c,string d){Name=n;Code=c;Detail=d;}
    }
    internal sealed class LockedPackage
    {
        public readonly string Version,Source,Hash,Url;
        public readonly int Depth;
        public readonly Dictionary<string,string> Dependencies;
        public LockedPackage(string v,string s,string h,string u,int d,Dictionary<string,string> deps)
        {Version=v;Source=s;Hash=h;Url=u;Depth=d;Dependencies=deps;}
    }
    internal sealed class EmbeddedDescriptor
    {
        internal readonly string Name,Version;
        internal readonly bool Conventional;
        internal readonly Dictionary<string,string> Dependencies;
        internal EmbeddedDescriptor(string n,string v,bool c,Dictionary<string,string> deps)
        {Name=n;Version=v;Conventional=c;Dependencies=deps;}
    }
    internal sealed class EmbeddedInventory
    {
        internal readonly Dictionary<string,EmbeddedDescriptor> Unique=new Dictionary<string,EmbeddedDescriptor>(StringComparer.Ordinal);
        internal readonly HashSet<string> Ambiguous=new HashSet<string>(StringComparer.Ordinal);
        internal int Unreadable;
        internal bool Complete=>Unreadable==0&&Ambiguous.Count==0;
        internal void Add(EmbeddedDescriptor item)
        {
            if(Ambiguous.Contains(item.Name))return;
            if(Unique.ContainsKey(item.Name)){Unique.Remove(item.Name);Ambiguous.Add(item.Name);}
            else Unique.Add(item.Name,item);
        }
    }
    internal sealed class SavedPair
    {
        internal readonly Dictionary<string,string> Requested;
        internal readonly Dictionary<string,LockedPackage> Locked;
        internal readonly bool LockEnabled;
        internal EmbeddedInventory Embedded;
        internal string CaptureIdentity;
        internal readonly string Strategy,Registry,ScopedRegistryFingerprint;
        internal SavedPair(Dictionary<string,string> r,Dictionary<string,LockedPackage> l,bool e,string s,string registry,string scoped)
        {Requested=r;Locked=l;LockEnabled=e;Strategy=s;Registry=registry;ScopedRegistryFingerprint=scoped;}
        public int DirectCount=>Requested.Count;
        public int LockCount=>Locked.Count;
    }
    internal static class LockReview
    {
        const int MaxPackages=512,MaxEdges=8192;
        static readonly Regex PackageName=new Regex("^[a-z0-9][a-z0-9._-]{0,213}\\z",RegexOptions.CultureInvariant);
        static readonly Regex Commit=new Regex("^[a-fA-F0-9]{40}([a-fA-F0-9]{24})?\\z",RegexOptions.CultureInvariant);
        static FormatException Bad()=>new FormatException("Saved package schema is incomplete or exceeds supported bounds.");
        static Dictionary<string,object> Obj(object v)=>v as Dictionary<string,object>??throw Bad();
        static Dictionary<string,object> Map(Dictionary<string,object> d,string key)
        {object v;if(!d.TryGetValue(key,out v))throw Bad();return Obj(v);}
        static string Str(Dictionary<string,object> d,string key,bool optional=false)
        {
            object v;
            if(!d.TryGetValue(key,out v)){if(optional)return "";throw Bad();}
            var s=v as string;
            if(string.IsNullOrEmpty(s)||s.Length>8192||s.Any(char.IsControl))throw Bad();
            return s;
        }
        static void Name(string s){if(s==null||!PackageName.IsMatch(s))throw Bad();}
        static Dictionary<string,string> Requests(Dictionary<string,object> d)
        {
            if(d.Count>MaxPackages)throw Bad();
            var r=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(var k in d.Keys){Name(k);r.Add(k,Str(d,k));}
            return r;
        }
        static string Scoped(Dictionary<string,object> m)
        {
            object v;if(!m.TryGetValue("scopedRegistries",out v))return "";
            var a=v as List<object>;if(a==null||a.Count>128)throw Bad();
            // Compare only the recognized saved routing fields. No addresses shown.
            // Length framing makes distinct boundaries unambiguous. Preserve list order.
            var b=new System.Text.StringBuilder();
            Action<string> add=s=>b.Append(s.Length).Append(':').Append(s);
            foreach(var e in a)
            {
                var d=Obj(e);add(Str(d,"name"));add(Str(d,"url"));
                object scopes;if(!d.TryGetValue("scopes",out scopes))throw Bad();
                var ss=scopes as List<object>;if(ss==null||ss.Count>512)throw Bad();
                add(ss.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
                foreach(var x in ss){var s=x as string;if(string.IsNullOrEmpty(s)||s.Length>512||s.Any(char.IsControl))throw Bad();add(s);}
            }
            using(var h=System.Security.Cryptography.SHA256.Create())
                return Convert.ToBase64String(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(b.ToString())));
        }
        public static SavedPair Parse(string manifest,string lockText)
        {
            var m=LockJson.Parse(manifest);var l=LockJson.Parse(lockText);
            var requests=Requests(Map(m,"dependencies"));
            var raw=Map(l,"dependencies");if(raw.Count>MaxPackages)throw Bad();
            var locked=new Dictionary<string,LockedPackage>(StringComparer.Ordinal);int total=0;
            foreach(var k in raw.Keys)
            {
                Name(k);var row=Obj(raw[k]);object d;
                if(!row.TryGetValue("depth",out d)||!(d is long)||(long)d<0||(long)d>MaxPackages)throw Bad();
                var deps=Requests(Map(row,"dependencies"));total+=deps.Count;if(total>MaxEdges)throw Bad();
                locked.Add(k,new LockedPackage(Str(row,"version"),Str(row,"source"),Str(row,"hash",true),Str(row,"url",true),(int)(long)d,deps));
            }
            object enabled;bool e=true;
            if(m.TryGetValue("enableLockFile",out enabled))
            {if(!(enabled is bool))throw Bad();e=(bool)enabled;}
            return new SavedPair(requests,locked,e,Str(m,"resolutionStrategy",true),Str(m,"registry",true),Scoped(m));
        }
        internal static EmbeddedDescriptor ParseEmbeddedManifest(string json,string folder)
        {
            var obj=LockJson.Parse(json);
            string name=Str(obj,"name");Name(name);
            object deps;
            return new EmbeddedDescriptor(name,Str(obj,"version"),name==folder,
                obj.TryGetValue("dependencies",out deps)?Requests(Obj(deps)):new Dictionary<string,string>(StringComparer.Ordinal));
        }
        static IEnumerable<string> Sorted(IEnumerable<string> a)=>a.OrderBy(x=>x,StringComparer.Ordinal);
        static bool Same(Dictionary<string,string> a,Dictionary<string,string> b)
            =>a.Count==b.Count&&a.All(x=>b.TryGetValue(x.Key,out var v)&&v==x.Value);
        public static List<Finding> Inspect(SavedPair p,IDictionary<string,string> conventionalEmbedded=null)
        {
            var result=new List<Finding>();
            Action<string,string,string> add=(n,c,d)=>result.Add(new Finding(n,c,d));
            if(!p.LockEnabled)add("(project)","LOCK_DISABLED","Manifest disables lock generation; saved lock may be stale.");
            foreach(var k in Sorted(p.Requested.Keys))
            {
                LockedPackage l;
                if(!p.Locked.TryGetValue(k,out l)){add(k,"DIRECT_NOT_IN_LOCK","Direct request absent from saved lock.");continue;}
                if(p.Requested[k]!=l.Version)add(k,"REQUEST_DIFFERS","Requested and recorded resolved values differ; may be intentional.");
                if(l.Depth!=0)add(k,"DIRECT_DEPTH_REVIEW","Direct request has recorded nonzero depth.");
            }
            foreach(var k in Sorted(p.Locked.Keys))
            {
                var l=p.Locked[k];
                if(l.Source=="git")
                {
                    if(!Commit.IsMatch(l.Hash))add(k,"GIT_HASH_REVIEW","No full hexadecimal commit hash observed in lock.");
                }
                else if(l.Source=="local"||l.Source=="embedded"||l.Source=="local-tarball")
                {
                    add(k,"MUTABLE_OR_LOCAL_SOURCE","Recorded local source; lock text does not establish content identity.");
                    if(l.Source=="embedded"&&conventionalEmbedded!=null)
                    {
                        string state;
                        conventionalEmbedded.TryGetValue(k,out state);
                        // A verified identity under another ordinary folder takes
                        // precedence over a conventional-path absence observation.
                        if(p.Embedded!=null&&p.Embedded.Unique.TryGetValue(k,out var actual))
                        {
                            if(!actual.Conventional)
                                add(k,"EMBEDDED_ALTERNATE_DIRECTORY","Matching declared identity observed under another ordinary folder.");
                        }
                        else if(state==null||state=="absent")
                            add(k,"EMBEDDED_PATH_NOT_OBSERVED","No conventional Packages/name directory observed; other directory names may be valid.");
                        else if(state!="ordinary")
                            add(k,"EMBEDDED_PATH_REVIEW","Conventional path is linked, non-directory or unverified; content not inspected.");
                        else if(p.Embedded!=null&&!p.Embedded.Ambiguous.Contains(k))
                            add(k,"EMBEDDED_MANIFEST_NOT_OBSERVED","No unique matching manifest identity was observed at an ordinary conventional path.");
                    }
                }
                else if(l.Source!="registry"&&l.Source!="builtin")
                    add(k,"SOURCE_REVIEW","Unrecognized recorded source type.");
                foreach(var n in Sorted(l.Dependencies.Keys))
                    if(!p.Locked.ContainsKey(n))add(k,"EDGE_NOT_IN_LOCK","Referenced dependency absent from saved lock: "+n);
            }
            // The lock file is a resolved dependency graph. A cycle cannot be
            // established merely by package ordering, so surface a typed review
            // when the recorded dependency edges form one. Keep this review-only:
            // malformed/stale lock snapshots may be the cause and the tool does
            // not claim to resolve Package Manager behavior.
            var visiting=new HashSet<string>(StringComparer.Ordinal);
            var visited=new HashSet<string>(StringComparer.Ordinal);
            Action<string,string> visit=null;
            visit=(node,origin)=>
            {
                if(visiting.Contains(node)){add(node,"DEPENDENCY_CYCLE_REVIEW","Saved lock dependency graph contains a cycle involving "+origin+".");return;}
                if(visited.Contains(node)||!p.Locked.TryGetValue(node,out var locked))return;
                visiting.Add(node);
                foreach(var dep in Sorted(locked.Dependencies.Keys))visit(dep,node);
                visiting.Remove(node); visited.Add(node);
            };
            foreach(var node in Sorted(p.Locked.Keys))visit(node,node);

            if(p.Embedded!=null)
            {
                if(!p.Embedded.Complete)
                    add("(project)","EMBEDDED_INVENTORY_REVIEW","Linked, unreadable, malformed or duplicate package entries limit the inventory; no completeness claim.");
                foreach(var k in Sorted(p.Embedded.Ambiguous))
                    add(k,"EMBEDDED_IDENTITY_AMBIGUOUS","Multiple ordinary manifests declare this package identity.");
                foreach(var k in Sorted(p.Embedded.Unique.Keys))
                {
                    var item=p.Embedded.Unique[k];
                    if(!p.Locked.TryGetValue(k,out var locked))
                        add(k,"EMBEDDED_NOT_IN_LOCK","Ordinary embedded manifest identity absent from saved lock.");
                    else
                    {
                        if(locked.Source!="embedded")
                            add(k,"EMBEDDED_SOURCE_DIFFERS","Ordinary embedded identity observed but lock records another source.");
                        if(!Same(item.Dependencies,locked.Dependencies))
                            add(k,"EMBEDDED_DEPENDENCIES_CHANGED","Declared dependency map differs from saved lock; Unity may recalculate it.");
                    }
                    if(p.Requested.TryGetValue(k,out var req)&&req!=item.Version)
                        add(k,"EMBEDDED_OVERRIDES_REQUEST","Embedded declared version differs from direct request; embedded packages may override it.");
                }
            }
            return result;
        }
        public static List<Finding> Compare(SavedPair a,SavedPair b)
        {
            var r=new List<Finding>();Action<string,string,string> add=(n,c,d)=>r.Add(new Finding(n,c,d));
            if(a.LockEnabled!=b.LockEnabled)add("(project)","LOCK_SETTING_CHANGED","Lock-generation setting differs.");
            if(a.Strategy!=b.Strategy)add("(project)","RESOLUTION_SETTING_CHANGED","Recorded resolution strategy differs.");
            if(a.Registry!=b.Registry||a.ScopedRegistryFingerprint!=b.ScopedRegistryFingerprint)
                add("(project)","REGISTRY_ROUTING_CHANGED","Recorded registry routing differs; endpoints withheld.");
            foreach(var k in Sorted(a.Requested.Keys.Union(b.Requested.Keys)))
            {
                string x,y;bool ax=a.Requested.TryGetValue(k,out x),by=b.Requested.TryGetValue(k,out y);
                if(!ax)add(k,"REQUEST_ADDED","New direct request.");
                else if(!by)add(k,"REQUEST_REMOVED","Direct request removed.");
                else if(x!=y)add(k,"REQUEST_CHANGED","Recorded direct request differs.");
            }
            foreach(var k in Sorted(a.Locked.Keys.Union(b.Locked.Keys)))
            {
                LockedPackage x,y;bool ax=a.Locked.TryGetValue(k,out x),by=b.Locked.TryGetValue(k,out y);
                if(!ax){add(k,"LOCK_ADDED","New lock entry.");continue;}
                if(!by){add(k,"LOCK_REMOVED","Lock entry removed.");continue;}
                var fields=new List<string>();
                if(x.Version!=y.Version)fields.Add("resolved value");
                if(x.Source!=y.Source)fields.Add("source");
                if(x.Hash!=y.Hash)fields.Add("recorded hash");
                if(x.Url!=y.Url)fields.Add("registry endpoint");
                if(x.Depth!=y.Depth)fields.Add("depth");
                if(!Same(x.Dependencies,y.Dependencies))fields.Add("declared dependency map");
                if(fields.Count>0)add(k,"LOCK_CHANGED","Changed: "+string.Join(", ",fields)+".");
            }
            if(a.Embedded!=null&&b.Embedded!=null)
            {
                // Both inventory snapshots are bounded and explicitly incomplete
                // when linked/unreadable/ambiguous. Never infer absence from that.
                bool complete=a.Embedded.Complete&&b.Embedded.Complete;
                if(!complete)
                    add("(project)","EMBEDDED_COMPARISON_REVIEW","At least one embedded inventory is incomplete; addition/removal claims withheld.");
                foreach(var k in Sorted(a.Embedded.Unique.Keys.Union(b.Embedded.Unique.Keys)))
                {
                    bool ax=a.Embedded.Unique.TryGetValue(k,out var x),by=b.Embedded.Unique.TryGetValue(k,out var y);
                    if(!ax){if(complete)add(k,"EMBEDDED_MANIFEST_ADDED","New observed ordinary manifest identity.");continue;}
                    if(!by){if(complete)add(k,"EMBEDDED_MANIFEST_REMOVED","Previously observed ordinary manifest identity no longer observed.");continue;}
                    var fields=new List<string>();
                    if(x.Version!=y.Version)fields.Add("declared version");
                    if(!Same(x.Dependencies,y.Dependencies))fields.Add("declared dependency map");
                    if(x.Conventional!=y.Conventional)fields.Add("conventional directory relationship");
                    if(fields.Count>0)add(k,"EMBEDDED_MANIFEST_CHANGED","Changed: "+string.Join(", ",fields)+".");
                }
            }
            return r;
        }
        public static string Summary(SavedPair p,List<Finding> findings,string title)
        {
            // Fixed title and validated package names; raw request, registry, token and hash text never emitted.
            return title+"\nDirect requests: "+p.DirectCount+" | Lock entries: "+p.LockCount+" | Observations: "+findings.Count+"\n"+
                string.Join("\n",findings.Select(f=>f.Code+" | "+f.Name+" | "+f.Detail))+
                "\nSaved text only; not a package resolution, security, availability, import or compatibility certification.";
        }
    }
}
