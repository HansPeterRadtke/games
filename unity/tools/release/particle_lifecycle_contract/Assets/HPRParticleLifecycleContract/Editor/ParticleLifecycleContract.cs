#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace HPR.ParticleLifecycleContract
{
    [Serializable] public sealed class EmitterRow
    {
        public string path, localId, stopAction, cullingMode, ringBufferMode;
        public bool root, enabledHierarchy, loop, playOnAwake, useUnscaledTime, emissionEnabled, subEmittersEnabled;
        public float duration, simulationSpeed;
        public int burstCount, maxParticles;
        public List<string> findings=new List<string>();
    }
    [Serializable] public sealed class SubEmitterRow
    {
        public string sourceId, sourcePath, targetId, targetPath, eventType, properties, scope;
        public int index;
        public float probability;
        public bool moduleEnabled;
        public List<string> findings=new List<string>();
    }
    [Serializable] public sealed class LifecycleReport
    {
        public int schemaVersion=1, emitterCount, activeEmitters, flaggedEmitters, edgeCount, flaggedEdges;
        public string unityVersion, prefabPath, prefabGuid, rootId, reason;
        public bool incomplete=true, naturalFinish, preserveObjects, rootCallback;
        public List<string> rootFindings=new List<string>();
        public List<EmitterRow> emitters=new List<EmitterRow>();
        public List<SubEmitterRow> edges=new List<SubEmitterRow>();
    }
    /// <summary>Configuration observations only; never play, simulate or change buyer objects.</summary>
    public static class LifecycleReview
    {
        public const int MaxEmitters=512, MaxEdges=2048, MaxText=1024, MaxExportBytes=8*1024*1024;
        const string Limits="Saved prefab configuration only. Flags reflect selected policies or observations, not proof of actual completion, callback execution, pooling success, culling or visible particles. Inactive children are shown separately.";
        static void Stable()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run the review in stable Edit Mode.");
        }
        static string Checked(string s)
        {
            if(string.IsNullOrEmpty(s)||s.Length>MaxText||s.IndexOf('\0')>=0)
                throw new InvalidOperationException("Missing or oversized source identity.");
            return s;
        }
        static string Id(Object o,string expectedGuid)
        {
            if(o==null||!EditorUtility.IsPersistent(o)||EditorUtility.IsDirty(o)||
               !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out string guid,out long id)||
               guid!=expectedGuid||id==0)throw new InvalidOperationException("Unresolved or unsaved prefab identity.");
            return id.ToString(CultureInfo.InvariantCulture);
        }
        // Sibling indices distinguish duplicate object names. Local IDs distinguish
        // multiple components on a single object without inventing asset identity.
        static string Hierarchy(Transform t,Transform root)
        {
            var names=new List<string>();
            for(var p=t;p!=null;p=p.parent)
            {
                names.Add(p.name+"["+p.GetSiblingIndex()+"]");
                if(p==root){names.Reverse();return Checked(string.Join("/",names));}
                if(names.Count>128)break;
            }
            throw new InvalidOperationException("Invalid or oversized hierarchy.");
        }
        static bool Active(Transform t,Transform root)
        {
            for(var p=t;p!=null;p=p.parent){if(!p.gameObject.activeSelf)return false;if(p==root)return true;}
            return false;
        }
        static bool Finite(float x)=>!float.IsNaN(x)&&!float.IsInfinity(x);
        public static LifecycleReport Review(GameObject root,bool naturalFinish,bool preserveObjects,bool rootCallback,Func<bool> cancel=null)
        {
            var r=new LifecycleReport{unityVersion=Application.unityVersion,naturalFinish=naturalFinish,preserveObjects=preserveObjects,rootCallback=rootCallback};
            try
            {
                Stable();
                if(root==null||!EditorUtility.IsPersistent(root)||!PrefabUtility.IsPartOfPrefabAsset(root))
                    throw new ArgumentException("Select the saved root of a prefab in the Project window.");
                r.prefabPath=Checked(AssetDatabase.GetAssetPath(root));
                if(!r.prefabPath.StartsWith("Assets/",StringComparison.Ordinal)||!r.prefabPath.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase)||
                   AssetDatabase.LoadMainAssetAtPath(r.prefabPath)!=root||PrefabUtility.GetPrefabAssetType(root)!=PrefabAssetType.Regular)
                    throw new ArgumentException("Select a regular saved prefab root under Assets; model prefabs and variants are outside this version.");
                r.prefabGuid=Checked(AssetDatabase.AssetPathToGUID(r.prefabPath));r.rootId=Id(root,r.prefabGuid);
                var all=root.GetComponentsInChildren<ParticleSystem>(true);
                if(all.Length==0)throw new InvalidOperationException("No Particle Systems found in this prefab.");
                if(all.Length>MaxEmitters)throw new InvalidOperationException("Emitter limit reached; choose a smaller prefab.");
                var map=new Dictionary<ParticleSystem,EmitterRow>();var ids=new HashSet<string>();
                foreach(var ps in all)
                {
                    if(cancel!=null&&cancel())throw new OperationCanceledException();
                    if(ps==null||EditorUtility.IsDirty(ps.gameObject))throw new InvalidOperationException("Unsaved particle object.");
                    if(PrefabUtility.IsPartOfPrefabInstance(ps))throw new InvalidOperationException("Nested prefab instances are outside the verified initial scope.");
                    var m=ps.main;var em=ps.emission;var sub=ps.subEmitters;
                    var row=new EmitterRow{path=Hierarchy(ps.transform,root.transform),localId=Id(ps,r.prefabGuid),
                        root=ps.gameObject==root,enabledHierarchy=Active(ps.transform,root.transform),loop=m.loop,playOnAwake=m.playOnAwake,
                        useUnscaledTime=m.useUnscaledTime,stopAction=m.stopAction.ToString(),cullingMode=m.cullingMode.ToString(),
                        ringBufferMode=m.ringBufferMode.ToString(),duration=m.duration,simulationSpeed=m.simulationSpeed,
                        emissionEnabled=em.enabled,burstCount=em.burstCount,subEmittersEnabled=sub.enabled,maxParticles=m.maxParticles};
                    if(!ids.Add(row.localId)||!Finite(row.duration)||!Finite(row.simulationSpeed)||row.duration<0||
                       row.simulationSpeed<0||row.burstCount<0||row.maxParticles<0||
                       !Enum.IsDefined(typeof(ParticleSystemStopAction),m.stopAction)||
                       !Enum.IsDefined(typeof(ParticleSystemCullingMode),m.cullingMode)||
                       !Enum.IsDefined(typeof(ParticleSystemRingBufferMode),m.ringBufferMode))
                        throw new InvalidOperationException("Unexpected source setting or duplicate identity.");
                    // Policy checks concern saved configuration, not current live state.
                    // Inactive emitters are not asserted to be running.
                    if(row.enabledHierarchy)
                    {
                        if(naturalFinish&&m.loop)row.findings.Add("LOOP_REQUIRES_EXPLICIT_STOP");
                        if(naturalFinish&&m.ringBufferMode!=ParticleSystemRingBufferMode.Disabled)row.findings.Add("RETAINED_PARTICLES_REVIEW");
                        if(naturalFinish&&(m.cullingMode==ParticleSystemCullingMode.Pause||m.cullingMode==ParticleSystemCullingMode.PauseAndCatchup))
                            row.findings.Add("OFFSCREEN_PAUSE_REVIEW");
                        if(naturalFinish&&m.simulationSpeed==0)row.findings.Add("ZERO_SIMULATION_SPEED_REVIEW");
                        if(preserveObjects&&m.stopAction==ParticleSystemStopAction.Destroy)row.findings.Add("DESTROY_CONFLICTS_WITH_REUSE");
                        if(preserveObjects&&m.stopAction==ParticleSystemStopAction.Disable)row.findings.Add("DISABLE_REENABLE_REVIEW");
                        if(rootCallback&&row.root&&m.stopAction!=ParticleSystemStopAction.Callback)row.findings.Add("ROOT_CALLBACK_NOT_CONFIGURED");
                        if(rootCallback&&!row.root&&m.stopAction==ParticleSystemStopAction.Callback)row.findings.Add("CHILD_CALLBACK_SCOPE_REVIEW");
                    }
                    map.Add(ps,row);r.emitters.Add(row);
                }
                if(rootCallback&&!r.emitters.Any(x=>x.root&&x.enabledHierarchy))r.rootFindings.Add("ACTIVE_ROOT_PARTICLE_SYSTEM_ABSENT");
                foreach(var pair in map.OrderBy(x=>x.Value.path,StringComparer.Ordinal).ThenBy(x=>x.Value.localId,StringComparer.Ordinal))
                {
                    var ps=pair.Key;var row=pair.Value;var sub=ps.subEmitters;
                    int count=sub.subEmittersCount;
                    if(count<0||count>MaxEdges-r.edges.Count)throw new InvalidOperationException("Sub-emitter entry limit reached.");
                    for(int i=0;i<count;i++)
                    {
                        if(cancel!=null&&cancel())throw new OperationCanceledException();
                        var target=sub.GetSubEmitterSystem(i);var type=sub.GetSubEmitterType(i);float probability=sub.GetSubEmitterEmitProbability(i);
                        if(!Enum.IsDefined(typeof(ParticleSystemSubEmitterType),type)||!Finite(probability)||probability<0||probability>1)
                            throw new InvalidOperationException("Unrecognized sub-emitter configuration.");
                        var edge=new SubEmitterRow{sourceId=row.localId,sourcePath=row.path,index=i,eventType=type.ToString(),
                            properties=sub.GetSubEmitterProperties(i).ToString(),probability=probability,moduleEnabled=sub.enabled};
                        if(target==null){edge.scope="Empty reference";if(sub.enabled&&row.enabledHierarchy)edge.findings.Add("SUB_EMITTER_EMPTY");}
                        else if(!map.TryGetValue(target,out var to))
                        {edge.scope="Outside selected prefab";edge.targetPath=Checked(AssetDatabase.GetAssetPath(target));
                            if(sub.enabled&&row.enabledHierarchy)edge.findings.Add("SUB_EMITTER_OUTSIDE_SCOPE_REVIEW");}
                        else
                        {
                            edge.scope="Inside selected prefab";edge.targetId=to.localId;edge.targetPath=to.path;
                            if(sub.enabled&&row.enabledHierarchy)
                            {
                                if(!to.enabledHierarchy)edge.findings.Add("INACTIVE_TARGET_REVIEW");
                                if(probability==0)edge.findings.Add("ZERO_PROBABILITY_REVIEW");
                                if(type!=ParticleSystemSubEmitterType.Birth&&(!to.emissionEnabled||to.burstCount==0))
                                    edge.findings.Add("NON_BIRTH_EVENT_BURST_REVIEW");
                            }
                        }
                        r.edges.Add(edge);
                    }
                }
                r.emitters=r.emitters.OrderBy(x=>x.path,StringComparer.Ordinal).ThenBy(x=>x.localId,StringComparer.Ordinal).ToList();
                r.emitterCount=r.emitters.Count;r.activeEmitters=r.emitters.Count(x=>x.enabledHierarchy);
                r.flaggedEmitters=r.emitters.Count(x=>x.findings.Count>0);r.edgeCount=r.edges.Count;r.flaggedEdges=r.edges.Count(x=>x.findings.Count>0);
                r.incomplete=false;r.reason=Limits;
            }
            catch(OperationCanceledException){r.reason="Canceled; incomplete review.";}
            catch(Exception e){r.reason=e.Message;}
            return r;
        }
        public static void ExportNew(LifecycleReport report,GameObject root,bool naturalFinish,bool preserveObjects,bool rootCallback,string destination)
        {
            if(report==null||report.incomplete||string.IsNullOrEmpty(destination)||!Path.IsPathRooted(destination))
                throw new ArgumentException("Complete report and absolute new destination required.");
            string json=JsonUtility.ToJson(report,true);
            var fresh=Review(root,naturalFinish,preserveObjects,rootCallback);
            if(fresh.incomplete||JsonUtility.ToJson(fresh,true)!=json)throw new InvalidOperationException("Source observations changed; run a fresh review.");
            string project=Directory.GetParent(Application.dataPath).FullName.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            string full=Path.GetFullPath(destination);
            if(full.Equals(project,StringComparison.OrdinalIgnoreCase)||full.StartsWith(project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Report must be outside the Unity project.");
            foreach(var path in new[]{project,Path.GetDirectoryName(full)})
                for(var p=new DirectoryInfo(path);p!=null;p=p.Parent)
                    if(!p.Exists||(p.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Use existing ordinary directories, not a link.");
            if(Encoding.UTF8.GetByteCount(json)>MaxExportBytes)throw new IOException("Report output limit.");
            using(var f=new FileStream(full,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var w=new StreamWriter(f,new UTF8Encoding(false)))w.Write(json);
        }
    }
}
#endif
