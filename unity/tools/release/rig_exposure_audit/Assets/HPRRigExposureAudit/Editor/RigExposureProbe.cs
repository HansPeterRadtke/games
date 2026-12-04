#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HPR.RigExposureAudit
{
    internal sealed class ExposureRow
    {
        internal string requested,matchKind,state;
        internal bool configured;
        internal int sourceCandidates,linkedInstances,namedInstances;
        internal readonly List<string> linkedPaths=new List<string>();
    }
    internal sealed class RigObservation
    {
        internal string reason="",modelPath="",animatorName="",sourceLink="",avatarState="";
        internal bool complete,optimized,sourceHierarchy,instanceHierarchy,comparableFlags,flagMismatch,originalAnimator;
        internal int sourceTransforms,instanceTransforms;
        internal readonly List<ExposureRow> rows=new List<ExposureRow>();
    }
    internal static class RigExposureProbe
    {
        const int MaxTransforms=8192,MaxRequests=256,MaxPath=512;
        static List<Transform> Walk(Transform root)
        {
            var list=new List<Transform>();var todo=new Stack<Transform>();todo.Push(root);
            while(todo.Count>0)
            {
                var t=todo.Pop();if(t==null)throw new InvalidOperationException("Hierarchy changed");
                list.Add(t);if(list.Count>MaxTransforms)throw new InvalidOperationException("Hierarchy exceeds inspection limit");
                for(int i=t.childCount-1;i>=0;i--)
                {if(todo.Count+list.Count>=MaxTransforms)throw new InvalidOperationException("Hierarchy exceeds inspection limit");todo.Push(t.GetChild(i));}
            }
            return list;
        }
        static string PathOf(Transform t,Transform root)=>AnimationUtility.CalculateTransformPath(t,root);
        static bool ValidPath(string s)=>!string.IsNullOrEmpty(s)&&s.Length<=MaxPath&&
            !s.Split('/').Any(p=>string.IsNullOrEmpty(p)||p=="."||p==".."||p.Any(char.IsControl));
        internal static RigObservation Read(Animator selected,string requested)
        {
            var o=new RigObservation();
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)
            {o.reason="Inspect in stable Edit Mode only.";return o;}
            if(selected==null){o.reason="Select an Animator on an imported model instance.";return o;}
            if(EditorUtility.IsPersistent(selected)||!selected.gameObject.scene.IsValid()||!selected.gameObject.scene.isLoaded)
            {o.reason="Select an Animator in a loaded scene or prefab stage, not a project asset.";return o;}
            o.animatorName=selected.name;o.instanceHierarchy=selected.hasTransformHierarchy;
            try
            {
                // Use exact original model object identity, never match a
                // rig using an Avatar name or an equally named object.
                var source=PrefabUtility.GetCorrespondingObjectFromOriginalSource(selected.gameObject);
                if(source==null){o.reason="No original model prefab link is observable. Unpacked or manually assembled rigs are not evaluated.";return o;}
                o.modelPath=AssetDatabase.GetAssetPath(source);
                var importer=AssetImporter.GetAtPath(o.modelPath) as ModelImporter;
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(o.modelPath);
                if(importer==null||model==null||model!=source)
                {o.reason="Original object is not the root of a directly identifiable imported model.";return o;}
                var original=source.GetComponent<Animator>();
                if(original==null){o.reason="No source Animator on the original model root.";return o;}
                o.optimized=importer.optimizeGameObjects;o.sourceHierarchy=original.hasTransformHierarchy;
                o.originalAnimator=PrefabUtility.GetCorrespondingObjectFromOriginalSource(selected)==original;
                o.sourceLink=o.originalAnimator?"Original model Animator component":"Animator is not the original model component";
                bool sameAvatar=selected.avatar!=null&&original.avatar!=null&&selected.avatar==original.avatar;
                o.comparableFlags=sameAvatar&&selected.avatar.isValid;
                o.avatarState=selected.avatar==null?"No current Avatar":sameAvatar?(o.comparableFlags?"Same valid Avatar":"Same Avatar, invalid"):"Different Avatar";
                o.flagMismatch=o.comparableFlags&&o.sourceHierarchy!=o.instanceHierarchy;
                var configured=importer.extraExposedTransformPaths??Array.Empty<string>();
                if(configured.Length>MaxRequests||configured.Any(x=>!ValidPath(x)))
                {o.reason="Configured exposure paths exceed the supported scope or contain invalid path text.";return o;}
                if(!string.IsNullOrWhiteSpace(requested)&&!ValidPath(requested.Trim()))
                {o.reason="Enter one exact original transform path (up to 512 characters).";return o;}
                var wanted=new SortedSet<string>(configured,StringComparer.Ordinal);
                if(!string.IsNullOrWhiteSpace(requested))wanted.Add(requested.Trim());
                if(wanted.Count>MaxRequests){o.reason="Too many requested paths.";return o;}
                var sourceNodes=Walk(source.transform);var sceneNodes=Walk(selected.transform);
                o.sourceTransforms=sourceNodes.Count;o.instanceTransforms=sceneNodes.Count;
                var sourcePaths=sourceNodes.ToDictionary(t=>t,t=>PathOf(t,source.transform));
                var scenePaths=sceneNodes.ToDictionary(t=>t,t=>PathOf(t,selected.transform));
                var origins=sceneNodes.ToDictionary(t=>t,t=>PrefabUtility.GetCorrespondingObjectFromOriginalSource(t));
                var settings=new HashSet<string>(configured,StringComparer.Ordinal);
                foreach(var path in wanted)
                {
                    string leaf=path.Substring(path.LastIndexOf('/')+1);
                    var candidates=sourceNodes.Where(t=>sourcePaths[t]==path).ToList();
                    string kind=candidates.Count>0?"Exact imported path":"Leaf-name candidates only (flattened or changed path)";
                    if(candidates.Count==0)candidates=sourceNodes.Where(t=>t!=source.transform&&t.name==leaf).ToList();
                    var set=new HashSet<Transform>(candidates);
                    var linked=sceneNodes.Where(t=>origins[t]!=null&&set.Contains(origins[t])).ToList();
                    int named=sceneNodes.Count(t=>t!=selected.transform&&t.name==leaf);
                    var row=new ExposureRow{requested=path,configured=settings.Contains(path),matchKind=kind,
                        sourceCandidates=candidates.Count,linkedInstances=linked.Count,namedInstances=named};
                    foreach(var t in linked.Take(12))row.linkedPaths.Add(scenePaths[t]);
                    row.state=candidates.Count==0?"No imported candidate observed":
                        candidates.Count>1?"Ambiguous imported candidates":
                        linked.Count!=1?"No unique source-linked instance":
                        named>1?"Multiple same-name instance objects; exact source link shown":
                        kind.StartsWith("Exact",StringComparison.Ordinal)?"Exact path, one source-linked instance":"One source-linked name candidate; original bone identity not proven";
                    o.rows.Add(row);
                }
                o.complete=true;
                o.reason="Observed model import settings, actual Animator flags and source-linked Transform candidates. Not a rig validity, attachment deformation or rendered visibility certificate.";
            }
            catch(Exception e){o.complete=false;o.rows.Clear();o.reason="Observation unavailable: "+e.GetType().Name+". No source changed.";}
            return o;
        }
    }
}
#endif
