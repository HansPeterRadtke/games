#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace HPR.MaterialAssignmentCompare
{
    [Serializable] public sealed class AssetReference
    {
        public string state="",guid="",localId="",label="",path="";
    }
    [Serializable] public sealed class SubmeshObservation
    {
        public string topology;public long indexCount;
    }
    [Serializable] public sealed class RendererObservation
    {
        public string key,label,kind;
        public bool enabled,localActive;
        public int vertices;
        public AssetReference mesh;
        public List<SubmeshObservation> submeshes=new List<SubmeshObservation>();
        public List<AssetReference> materials=new List<AssetReference>();
    }
    [Serializable] public sealed class HierarchyObservation
    {
        public string label,path,rootIdentity="",identityStatus="unverified";
        public int transforms,excludedRendererTypes;
        public List<RendererObservation> renderers=new List<RendererObservation>();
    }
    [Serializable] public sealed class Difference
    {
        public string code,renderer,detail,before,after;
        public int slot=-1;
    }
    [Serializable] public sealed class Comparison
    {
        public int schemaVersion=2,matched,unchanged,changed,added,removed,materialChanges,meshChanges;
        public bool incomplete=true,exportable;
        public string unityVersion,reason;
        public HierarchyObservation baseline=new HierarchyObservation(),candidate=new HierarchyObservation();
        public List<Difference> changes=new List<Difference>(),candidateObservations=new List<Difference>();
    }
    public static class HprMaterialCompare
    {
        public const int MaxTransforms=4096,MaxComponents=16384,MaxRenderers=2048,MaxSlots=16384,MaxText=1024,MaxRows=25000;
        const string Scope="Current persistent mesh/material references and submesh metadata only; not full geometry, UV, rig, animation or visual equality.";
        sealed class Pending
        {
            public Transform t; public string key,label;public bool active;
        }
        static void Stable()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Review only in stable Edit Mode.");
        }
        static string Checked(string s)
        {
            if(s==null||s.Length>MaxText||s.IndexOf('\0')>=0)throw new InvalidOperationException("Hierarchy or asset label limit reached.");
            return s;
        }
        static bool HasId(SerializedProperty p)
        {
#if UNITY_6000_6_OR_NEWER
            return !p.objectReferenceEntityIdValue.Equals(EntityId.None);
#else
            return p.objectReferenceInstanceIDValue!=0;
#endif
        }
        static AssetReference ReadRef(SerializedProperty p,Object observed)
        {
            if(p==null||p.propertyType!=SerializedPropertyType.ObjectReference||p.objectReferenceValue!=observed)
                throw new InvalidOperationException("Native and serialized reference disagree or layout is unsupported.");
            if(observed==null)return new AssetReference{state=HasId(p)?"unresolved":"empty"};
            if(!EditorUtility.IsPersistent(observed)||!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(observed,out string guid,out long id)||
                string.IsNullOrEmpty(guid)||id==0)
                throw new InvalidOperationException("Nonpersistent or unidentified mesh/material; comparison incomplete. Save independent asset references first.");
            return new AssetReference{state="asset",guid=Checked(guid),localId=id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                label=Checked(observed.name),path=Checked(AssetDatabase.GetAssetPath(observed))};
        }
        static bool Equal(AssetReference a,AssetReference b)
        {
            if(a.state=="unresolved"||b.state=="unresolved")return false;
            return a.state==b.state&&a.guid==b.guid&&a.localId==b.localId;
        }
        static string Describe(AssetReference a)=>a.state=="asset"?a.label+" ("+a.guid+":"+a.localId+")":a.state;
        static void Add(List<Difference> rows,string code,string label,string detail,string a="",string b="",int slot=-1)
        {
            if(rows.Count>=MaxRows)throw new InvalidOperationException("Comparison row limit.");
            rows.Add(new Difference{code=code,renderer=label,detail=detail,before=a,after=b,slot=slot});
        }
        // The relative renderer keys describe correspondence, not the identity
        // of the selected root. Persist the native root identity separately.
        static void ObserveRootIdentity(GameObject root,HierarchyObservation h)
        {
            bool asset=EditorUtility.IsPersistent(root);
            if(!asset&&(!root.scene.IsValid()||!root.scene.isLoaded||root.scene.isDirty||
                !h.path.EndsWith(".unity",StringComparison.OrdinalIgnoreCase)))
            {h.identityStatus="scene-not-saved-or-dirty";return;}
            if(string.IsNullOrEmpty(h.path)){h.identityStatus="missing-asset-path";return;}
            var id=GlobalObjectId.GetGlobalObjectIdSlow(root);
            string guid=id.assetGUID.ToString();
            if(id.targetObjectId==0||guid=="00000000000000000000000000000000"||
                !string.Equals(guid,AssetDatabase.AssetPathToGUID(h.path),StringComparison.OrdinalIgnoreCase)||
                (asset?(id.identifierType!=1&&id.identifierType!=3):id.identifierType!=2)||
                GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id)!=root)
            {h.identityStatus="unresolved-native-root";return;}
            h.rootIdentity=Checked(id.ToString());
            h.identityStatus=asset?"persistent-asset":"saved-scene-object";
        }
        static void ReadHierarchy(GameObject root,HierarchyObservation h,Func<bool> cancel)
        {
            h.label=Checked(root.name);h.path=Checked(AssetDatabase.GetAssetPath(root));
            if(string.IsNullOrEmpty(h.path))h.path=Checked(root.scene.path);
            ObserveRootIdentity(root,h);
            void Check(){if(cancel!=null&&cancel())throw new OperationCanceledException();}
            var queue=new Stack<Pending>();int components=0,slots=0,parents=0;bool parentActive=true;
            for(var p=root.transform.parent;p!=null;p=p.parent)
            {Check();if(++parents>256)throw new InvalidOperationException("Ancestor limit.");parentActive&=p.gameObject.activeSelf;}
            queue.Push(new Pending{t=root.transform,key="",label="(root)",active=parentActive});
            while(queue.Count>0)
            {
                Check();var n=queue.Pop();if(++h.transforms>MaxTransforms)throw new InvalidOperationException("Transform limit.");
                var cs=n.t.GetComponents<Component>();components+=cs.Length;
                if(components>MaxComponents||cs.Any(x=>x==null))throw new InvalidOperationException("Missing script or component limit; review incomplete.");
                bool active=n.active&&n.t.gameObject.activeSelf;
                var renderers=cs.OfType<Renderer>().ToArray();
                var supported=renderers.Where(r=>r is MeshRenderer||r is SkinnedMeshRenderer).ToArray();
                h.excludedRendererTypes+=renderers.Length-supported.Length;
                if(supported.GroupBy(x=>x.GetType()).Any(x=>x.Count()>1))
                    throw new InvalidOperationException("Ambiguous same-type renderers on one object.");
                foreach(var r in supported)
                {
                    Check();if(h.renderers.Count>=MaxRenderers)throw new InvalidOperationException("Renderer limit.");
                    var kind=r is MeshRenderer?"MeshRenderer":"SkinnedMeshRenderer";
                    var v=new RendererObservation{key=Checked(n.key+"|"+kind),label=Checked(n.label+" ["+kind+"]"),kind=kind,enabled=r.enabled,localActive=active};
                    Mesh mesh=null;
                    if(r is MeshRenderer)
                    {
                        var filters=cs.OfType<MeshFilter>().ToArray();
                        if(filters.Length>1)throw new InvalidOperationException("Ambiguous multiple mesh filters.");
                        if(filters.Length==0)v.mesh=new AssetReference{state="missing-filter"};
                        else{mesh=filters[0].sharedMesh;using(var so=new SerializedObject(filters[0]))v.mesh=ReadRef(so.FindProperty("m_Mesh"),mesh);}
                    }
                    else
                    {
                        mesh=((SkinnedMeshRenderer)r).sharedMesh;
                        using(var so=new SerializedObject(r))v.mesh=ReadRef(so.FindProperty("m_Mesh"),mesh);
                    }
                    if(mesh!=null)
                    {
                        v.vertices=mesh.vertexCount;int count=mesh.subMeshCount;
                        if(count<0||count>MaxSlots-slots)throw new InvalidOperationException("Submesh limit.");
                        slots+=count;
                        for(int i=0;i<count;i++){Check();v.submeshes.Add(new SubmeshObservation{indexCount=mesh.GetIndexCount(i),topology=mesh.GetTopology(i).ToString()});}
                    }
                    using(var so=new SerializedObject(r))
                    {
                        var m=so.FindProperty("m_Materials");
                        if(m==null||!m.isArray||m.arraySize>MaxSlots-slots)throw new InvalidOperationException("Unsupported or oversized material slots.");
                        slots+=m.arraySize;
                        var shared=r.sharedMaterials;
                        if(shared.Length!=m.arraySize)throw new InvalidOperationException("Native and serialized material counts differ.");
                        for(int i=0;i<shared.Length;i++){Check();v.materials.Add(ReadRef(m.GetArrayElementAtIndex(i),shared[i]));}
                    }
                    h.renderers.Add(v);
                }
                int countChildren=n.t.childCount;
                if(countChildren>MaxTransforms-h.transforms-queue.Count)throw new InvalidOperationException("Hierarchy limit.");
                var names=new HashSet<string>(StringComparer.Ordinal);
                for(int i=countChildren-1;i>=0;i--)
                {
                    var child=n.t.GetChild(i);string name=Checked(child.name);
                    if(!names.Add(name))throw new InvalidOperationException("Duplicate sibling name at "+n.label+"; correspondence ambiguous. Use unique names before comparing.");
                    // Length-prefix segments prevent delimiter/name collisions.
                    queue.Push(new Pending{t=child,key=Checked(n.key+name.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)+":"+name),
                        label=Checked(n.label+"/"+name),active=active});
                }
            }
            h.renderers.Sort((a,b)=>StringComparer.Ordinal.Compare(a.key,b.key));
        }
        public static Comparison Compare(GameObject baseline,GameObject candidate,Func<bool> cancel=null)
        {
            var c=new Comparison{unityVersion=Application.unityVersion};
            try
            {
                Stable();if(baseline==null||candidate==null||baseline==candidate)throw new ArgumentException("Select two distinct before/after hierarchies.");
                if(baseline.transform.IsChildOf(candidate.transform)||candidate.transform.IsChildOf(baseline.transform))
                    throw new ArgumentException("Select separate, non-overlapping hierarchies.");
                ReadHierarchy(baseline,c.baseline,cancel);ReadHierarchy(candidate,c.candidate,cancel);
                if(c.baseline.renderers.Count==0&&c.candidate.renderers.Count==0)throw new InvalidOperationException("No supported mesh renderers.");
                var b=c.baseline.renderers.ToDictionary(x=>x.key,StringComparer.Ordinal);
                var a=c.candidate.renderers.ToDictionary(x=>x.key,StringComparer.Ordinal);
                foreach(var key in b.Keys.Concat(a.Keys).Distinct(StringComparer.Ordinal).OrderBy(x=>x,StringComparer.Ordinal))
                {
                    if(cancel!=null&&cancel())throw new OperationCanceledException();
                    bool before=b.TryGetValue(key,out var old),after=a.TryGetValue(key,out var current);
                    if(!before){c.added++;Add(c.changes,"RENDERER_ADDED",current.label,"No matched baseline renderer.");continue;}
                    if(!after){c.removed++;Add(c.changes,"RENDERER_REMOVED",old.label,"No matched candidate renderer.");continue;}
                    c.matched++;int initial=c.changes.Count;
                    void Delta(string code,string detail,string x="",string y="",int i=-1)=>Add(c.changes,code,current.label,detail,x,y,i);
                    if(!Equal(old.mesh,current.mesh)){c.meshChanges++;Delta("MESH_REFERENCE_DIFFERS_OR_UNRESOLVED","Persistent identity or reference state differs, or unresolved.",Describe(old.mesh),Describe(current.mesh));}
                    if(old.vertices!=current.vertices)Delta("VERTEX_COUNT_CHANGED","Metadata count, not vertex position equality.",old.vertices.ToString(),current.vertices.ToString());
                    if(old.submeshes.Count!=current.submeshes.Count)Delta("SUBMESH_COUNT_CHANGED","Actual native submesh count.",old.submeshes.Count.ToString(),current.submeshes.Count.ToString());
                    for(int i=0;i<Math.Min(old.submeshes.Count,current.submeshes.Count);i++)
                    {
                        var x=old.submeshes[i];var y=current.submeshes[i];
                        if(x.topology!=y.topology||x.indexCount!=y.indexCount)Delta("SUBMESH_METADATA_CHANGED","Topology or index count differs.",x.topology+" / "+x.indexCount,y.topology+" / "+y.indexCount,i);
                    }
                    if(old.materials.Count!=current.materials.Count)Delta("MATERIAL_SLOT_COUNT_CHANGED","Actual serialized material list length.",old.materials.Count.ToString(),current.materials.Count.ToString());
                    for(int i=0;i<Math.Max(old.materials.Count,current.materials.Count);i++)
                    {
                        var x=i<old.materials.Count?old.materials[i]:new AssetReference{state="absent-slot"};
                        var y=i<current.materials.Count?current.materials[i]:new AssetReference{state="absent-slot"};
                        if(!Equal(x,y)){c.materialChanges++;Delta("MATERIAL_SLOT_DIFFERS_OR_UNRESOLVED","Compare slot by index and persistent reference.",Describe(x),Describe(y),i);}
                    }
                    if(old.enabled!=current.enabled||old.localActive!=current.localActive)
                        Delta("RENDERER_FLAGS_CHANGED","Current enabled/active flags, not actual visibility.",old.enabled+"/"+old.localActive,current.enabled+"/"+current.localActive);
                    if(c.changes.Count==initial)c.unchanged++;else c.changed++;
                }
                foreach(var v in c.candidate.renderers)
                {
                    if(cancel!=null&&cancel())throw new OperationCanceledException();
                    if(v.mesh.state!="asset")Add(c.candidateObservations,"MESH_REFERENCE_NOT_RESOLVED",v.label,"Mesh reference state: "+v.mesh.state);
                    else
                    {
                        if(v.materials.Count>v.submeshes.Count)Add(c.candidateObservations,"EXTRA_MATERIAL_SLOTS",v.label,"Extra slots may be intentional layered rendering; inspect rather than delete.");
                        if(v.materials.Count<v.submeshes.Count)Add(c.candidateObservations,"FEWER_MATERIAL_SLOTS",v.label,"Material list shorter than native submesh list.");
                        if(v.submeshes.Count==0)Add(c.candidateObservations,"NO_SUBMESHES",v.label,"No native submeshes.");
                        for(int i=0;i<v.submeshes.Count;i++)
                            if(v.submeshes[i].indexCount==0)Add(c.candidateObservations,"EMPTY_SUBMESH",v.label,"Zero indices; may be intentional.",slot:i);
                    }
                    for(int i=0;i<v.materials.Count;i++)
                        if(v.materials[i].state!="asset")Add(c.candidateObservations,"MATERIAL_REFERENCE_NOT_RESOLVED",v.label,"Slot reference state: "+v.materials[i].state,slot:i);
                }
                c.incomplete=false;
                c.exportable=!string.IsNullOrEmpty(c.baseline.rootIdentity)&&!string.IsNullOrEmpty(c.candidate.rootIdentity)&&
                    !string.Equals(c.baseline.rootIdentity,c.candidate.rootIdentity,StringComparison.Ordinal);
                c.reason=Scope+" Other renderer types excluded: "+c.baseline.excludedRendererTypes+" before / "+c.candidate.excludedRendererTypes+" after.";
                if(!c.exportable)c.reason+=" Preview only: both selected roots need distinct, resolvable saved object identities. Save the scene and compare again.";
            }
            catch(OperationCanceledException){c.reason="Canceled; incomplete comparison.";}
            catch(Exception e){c.reason=e.Message;}
            return c;
        }
        public static void ExportNew(Comparison report,GameObject baseline,GameObject candidate,string destination)
        {
            if(report==null||report.schemaVersion!=2||report.incomplete||!report.exportable||string.IsNullOrEmpty(destination)||!Path.IsPathRooted(destination))throw new ArgumentException("Complete current comparison with verified saved root identities and new absolute destination required.");
            var fresh=Compare(baseline,candidate);string json=JsonUtility.ToJson(report,true);
            if(fresh.incomplete||!fresh.exportable||JsonUtility.ToJson(fresh,true)!=json)throw new InvalidOperationException("Selected root identity or current observations changed. Run a fresh comparison.");
            string project=Directory.GetParent(Application.dataPath).FullName.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            string full=Path.GetFullPath(destination);
            if(full.Equals(project,StringComparison.OrdinalIgnoreCase)||full.StartsWith(project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("Report must be outside the Unity project.");
            foreach(var path in new[]{project,Path.GetDirectoryName(full)})
                for(var p=new DirectoryInfo(path);p!=null;p=p.Parent)
                    if(!p.Exists||(p.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Use existing ordinary directories, not a link.");
            if(Encoding.UTF8.GetByteCount(json)>32*1024*1024)throw new IOException("Report output limit.");
            using(var f=new FileStream(full,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var w=new StreamWriter(f,new UTF8Encoding(false)))w.Write(json);
        }
    }
}
#endif
