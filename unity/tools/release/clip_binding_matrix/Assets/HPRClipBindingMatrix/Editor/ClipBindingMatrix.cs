// Copyright (c) Multiverse. Original private evaluation tool.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
namespace HPR.ClipBindingMatrix
{
    [Serializable] public sealed class Cell
    {
        public string code, detail;
        public bool Resolved => code == "RESOLVED";
        public Cell(string c,string d){code=c;detail=d;}
    }
    [Serializable] public sealed class CurveRow
    {
        public string path, component, property, kind, typeAssembly, typeName;
        public int bindingFlags;
        public List<Cell> cells=new List<Cell>();
    }
    [Serializable] public sealed class MatrixReport
    {
        public string status="INCOMPLETE", reason, clip;
        public List<string> roots=new List<string>();
        public List<CurveRow> rows=new List<CurveRow>();
        public int resolved, review, missing;
        public string snapshotError;
        internal BindingSnapshot snapshot;
    }
    public static class ClipMatrix
    {
        public const int MaxRoots=6, MaxBindings=256, MaxTransforms=8192, MaxPathLength=512;
        static Cell R(string c,string d)=>new Cell(c,d);
        static SnapshotAsset Identity(Object asset)
        {
            string guid;long localId;
            if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset,out guid,out localId))
                throw new FormatException("Unity did not supply an exact saved asset identity.");
            return new SnapshotAsset(guid,localId,AssetDatabase.GetAssetPath(asset),asset.name);
        }
        static void CaptureSnapshot(MatrixReport r,AnimationClip clip,GameObject[] roots)
        {
            try
            {
                r.snapshot=BindingSnapshots.Create(Application.unityVersion,Identity(clip),roots.Select(Identity),
                    r.rows.Select(row=>new SnapshotCurve(row.path,row.typeAssembly,row.typeName,row.property,
                        row.kind,row.bindingFlags,row.cells.Select(c=>c.code))));
            }
            catch(Exception e)
            {
                r.snapshot=null;r.snapshotError=e.Message;
            }
        }
        static bool SavedRoot(GameObject g)=>g!=null && EditorUtility.IsPersistent(g) &&
            AssetDatabase.GetAssetPath(g).StartsWith("Assets/",StringComparison.Ordinal) &&
            AssetDatabase.GetAssetPath(g).EndsWith(".prefab",StringComparison.OrdinalIgnoreCase) &&
            AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(g))==g;
        sealed class Context
        {
            public GameObject root; public string hold;
            public VisiblePathIndex<Transform> paths;
            public Context(GameObject g,AnimationClip clip)
            {
                root=g;
                var a=g.GetComponent<Animator>();
                if(a==null){hold="Select a saved prefab with Animator on its root.";return;}
                if(clip.humanMotion || (a.avatar!=null && a.avatar.isHuman) || !a.hasTransformHierarchy)
                {hold="Humanoid or internal skeleton binding is not qualified by this visible hierarchy audit.";return;}
                paths=new VisiblePathIndex<Transform>(g.transform,t=>t.childCount,(t,i)=>t.GetChild(i),t=>t.name,MaxTransforms,MaxPathLength);
                hold=paths.HoldReason;
            }
        }
        static Cell Observe(Context c,EditorCurveBinding b)
        {
            if(c.hold!=null)return R("SCOPE_REVIEW",c.hold);
            if(b.type==null || string.IsNullOrEmpty(b.propertyName))
                return R("BINDING_REVIEW","Unknown binding type or property.");
            if(b.isSerializeReferenceCurve)
                return R("BINDING_REVIEW","A managed-reference field requires separate qualification; this visible component audit does not certify it.");
            Transform t;
            switch(c.paths.Resolve(b.path,out t))
            {
                case PathResolution.Missing:return R("PATH_MISSING","No child matches a saved path segment.");
                case PathResolution.Ambiguous:return R("AMBIGUOUS_PATH","Multiple children match a path segment.");
                case PathResolution.Invalid:return R("BINDING_REVIEW","Invalid or oversized path.");
                case PathResolution.ScopeReview:return R("SCOPE_REVIEW",c.paths.HoldReason);
                case PathResolution.Resolved:break;
                default:return R("BINDING_REVIEW","Unknown visible-path result.");
            }
            Object expected=t.gameObject;
            if(typeof(Component).IsAssignableFrom(b.type))
            {
                var components=t.GetComponents(b.type).Where(x=>x!=null).ToArray();
                if(components.Length==0)return R("COMPONENT_MISSING","Target exists but the typed component is absent.");
                if(components.Length>1)return R("AMBIGUOUS_COMPONENT","More than one matching component; intended receiver is unknown.");
                expected=components[0];
            }
            else if(b.type!=typeof(GameObject))
                return R("BINDING_REVIEW","Non-GameObject/component binding type not qualified.");
            try
            {
                var target=AnimationUtility.GetAnimatedObject(c.root,b);
                var valueType=AnimationUtility.GetEditorCurveValueType(c.root,b);
                if(target==null || valueType==null)
                    return R("NATIVE_UNRESOLVED","Unity's editor did not resolve the target and property together.");
                if(target!=expected)
                    return R("NATIVE_TARGET_REVIEW","Unity's resolved object differs from the unique visible path target.");
                return R("RESOLVED","Unity resolved the visible target and property ("+valueType.Name+").");
            }
            catch(Exception e){return R("NATIVE_REVIEW","Editor lookup refused: "+e.GetType().Name);}
        }
        public static MatrixReport Inspect(AnimationClip clip,IEnumerable<GameObject> inputs)
        {
            var r=new MatrixReport();
            try
            {
                if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Run in stable Edit Mode.");
                if(clip==null||!EditorUtility.IsPersistent(clip)||!AssetDatabase.GetAssetPath(clip).StartsWith("Assets/",StringComparison.Ordinal))
                    throw new InvalidOperationException("Select an exact saved clip under Assets.");
                var roots=(inputs??Enumerable.Empty<GameObject>()).Where(g=>g!=null).Take(MaxRoots+1).ToArray();
                if(roots.Length<2||roots.Length>MaxRoots||roots.Distinct().Count()!=roots.Length||roots.Any(g=>!SavedRoot(g)))
                    throw new InvalidOperationException("Choose two to six distinct saved prefab assets under Assets.");
                r.clip=AssetDatabase.GetAssetPath(clip)+" / "+clip.name;
                var floats=AnimationUtility.GetCurveBindings(clip);
                var refs=AnimationUtility.GetObjectReferenceCurveBindings(clip);
                if(floats==null||refs==null||floats.Length+refs.Length>MaxBindings)
                    throw new InvalidOperationException("Curve data unavailable or binding count exceeds the supported limit.");
                var contexts=roots.Select(g=>new Context(g,clip)).ToArray();
                r.roots.AddRange(roots.Select(g=>AssetDatabase.GetAssetPath(g)));
                var pairs=floats.Select(x=>new KeyValuePair<EditorCurveBinding,string>(x,"Numeric"))
                    .Concat(refs.Select(x=>new KeyValuePair<EditorCurveBinding,string>(x,"Object reference")))
                    .OrderBy(x=>x.Key.path,StringComparer.Ordinal).ThenBy(x=>x.Key.type?.FullName,StringComparer.Ordinal)
                    .ThenBy(x=>x.Key.propertyName,StringComparer.Ordinal).ThenBy(x=>x.Value,StringComparer.Ordinal);
                foreach(var pair in pairs)
                {
                    var b=pair.Key;
                    var row=new CurveRow{path=b.path,component=b.type?.Name??"(unknown)",property=b.propertyName,kind=pair.Value,
                        typeAssembly=b.type?.Assembly.GetName().Name,typeName=b.type?.FullName,
                        bindingFlags=(b.isPPtrCurve?1:0)|(b.isDiscreteCurve?2:0)|(b.isSerializeReferenceCurve?4:0)};
                    foreach(var ctx in contexts)
                    {
                        var cell=Observe(ctx,b);row.cells.Add(cell);
                        if(cell.Resolved)r.resolved++;
                        else if(cell.code=="PATH_MISSING"||cell.code=="COMPONENT_MISSING")r.missing++;
                        else r.review++;
                    }
                    r.rows.Add(row);
                }
                r.status=r.rows.Count==0?"NO_CURVES":r.missing>0?"DIFFERENCES":r.review>0?"REVIEW":"RESOLVED_WITH_LIMITS";
                CaptureSnapshot(r,clip,roots);
            }
            catch(Exception e){r.status="INCOMPLETE";r.reason=e.Message;r.rows.Clear();r.resolved=r.missing=r.review=0;}
            return r;
        }
    }
    public sealed class ClipBindingMatrixWindow:EditorWindow
    {
        AnimationClip clip;
        List<GameObject> prefabs=new List<GameObject>{null,null};
        MatrixReport report;
        Vector2 scroll;bool issuesOnly=true;int page;
        BindingSnapshot baseline;
        BindingComparison comparison;
        bool baselinePanel,showComparison;
        string baselineNotice;
        void ResetView(){page=0;scroll=Vector2.zero;}
        void InvalidateReport(){report=null;comparison=null;ResetView();}
        void RefreshComparison()
        {
            comparison=baseline==null?null:BindingSnapshots.Compare(baseline,report?.snapshot);
            ResetView();
        }
        void BaselineControls()
        {
            baselinePanel=EditorGUILayout.Foldout(baselinePanel,"Before / after binding observations",true);
            if(!baselinePanel)return;
            EditorGUILayout.HelpBox("Save your intended asset changes and inspect before and after. Compare only the same clip and selected prefab identities in the same Editor version. A copied baseline contains project asset names and paths; share it only intentionally.",MessageType.Info);
            EditorGUILayout.BeginHorizontal();
            using(new EditorGUI.DisabledScope(report==null||report.snapshot==null))
            if(GUILayout.Button("Capture current as baseline"))
            {baseline=report.snapshot;baselineNotice="Baseline captured from the last inspection.";RefreshComparison();}
            using(new EditorGUI.DisabledScope(baseline==null))
            if(GUILayout.Button("Copy baseline text"))
            {
                try{EditorGUIUtility.systemCopyBuffer=BindingSnapshots.Write(baseline);baselineNotice="Baseline copied locally.";}
                catch(Exception e){baselineNotice="Copy refused: "+e.Message;}
            }
            if(GUILayout.Button("Paste baseline text"))
            {
                try
                {
                    var pasted=BindingSnapshots.Read(EditorGUIUtility.systemCopyBuffer);
                    baseline=pasted;baselineNotice="Baseline loaded from local clipboard.";RefreshComparison();
                }
                catch(Exception e){baselineNotice="Paste refused; existing baseline retained. "+e.Message;}
            }
            using(new EditorGUI.DisabledScope(baseline==null))
            if(GUILayout.Button("Clear baseline")){baseline=null;comparison=null;baselineNotice="Baseline cleared.";ResetView();}
            EditorGUILayout.EndHorizontal();
            if(baseline!=null)EditorGUILayout.LabelField("Baseline: "+baseline.Clip.Label+" · "+baseline.RootCount+" prefabs · "+baseline.Editor,EditorStyles.wordWrappedLabel);
            if(report!=null&&report.snapshot==null&&!string.IsNullOrEmpty(report.snapshotError))
                EditorGUILayout.HelpBox("Comparison unavailable: "+report.snapshotError,MessageType.Warning);
            if(!string.IsNullOrEmpty(baselineNotice))EditorGUILayout.LabelField(baselineNotice,EditorStyles.wordWrappedLabel);
            if(comparison==null)return;
            if(!comparison.Comparable){EditorGUILayout.HelpBox(comparison.Error,MessageType.Warning);return;}
            string summary=comparison.Count+" changed cells · "+comparison.Unchanged+" unchanged · "+comparison.UnchangedNonResolved+" unchanged missing or review. "+
                comparison.CountChange("RESOLUTION_LOST")+" lost · "+comparison.CountChange("RESOLUTION_UNCERTAIN")+" uncertain · "+
                comparison.CountChange("NOW_RESOLVED")+" now resolved · "+comparison.CountChange("MISSING_CHANGED")+" missing changed · "+
                comparison.CountChange("REVIEW_CHANGED")+" review changed · "+comparison.CountChange("CURVE_ADDED")+" added · "+comparison.CountChange("CURVE_REMOVED")+" removed.";
            EditorGUILayout.HelpBox(summary,comparison.Count>0||comparison.UnchangedNonResolved>0?MessageType.Warning:MessageType.Info);
            bool show=EditorGUILayout.ToggleLeft("Show changed binding / prefab cells instead of current matrix",showComparison);
            if(show!=showComparison){showComparison=show;ResetView();}
        }
        void DrawComparison()
        {
            const int perPage=20;
            int pages=Math.Max(1,(comparison.Count+perPage-1)/perPage);
            page=Mathf.Clamp(page,0,pages-1);
            EditorGUILayout.BeginHorizontal();
            using(new EditorGUI.DisabledScope(page==0))if(GUILayout.Button("Previous",GUILayout.Width(90))){page--;scroll=Vector2.zero;}
            GUILayout.Label("Page "+(page+1)+" of "+pages+" ("+comparison.Count+" changed cells)");
            using(new EditorGUI.DisabledScope(page+1==pages))if(GUILayout.Button("Next",GUILayout.Width(90))){page++;scroll=Vector2.zero;}
            EditorGUILayout.EndHorizontal();
            scroll=EditorGUILayout.BeginScrollView(scroll);
            for(int i=page*perPage;i<Math.Min(comparison.Count,(page+1)*perPage);i++)
            {
                var c=comparison.At(i);
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField(c.Root.Path+" · "+c.Change,EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(c.Curve.Description,EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.LabelField((c.Before==""?"(not present)":c.Before)+" → "+(c.After==""?"(not present)":c.After),EditorStyles.wordWrappedLabel);
                EditorGUILayout.EndVertical();
            }
            if(comparison.Count==0)EditorGUILayout.LabelField("No observed binding-status changes.");
            EditorGUILayout.EndScrollView();
            EditorGUILayout.HelpBox("A comparison is not a byte diff, rename mapping, playback test or proof of intended targets. Removed and added curves are separate observations.",MessageType.None);
        }
        [MenuItem("Tools/HPR/Clip Binding Matrix")]
        public static ClipBindingMatrixWindow Open()
        {
            var w=GetWindow<ClipBindingMatrixWindow>("Clip Binding Matrix");w.minSize=new Vector2(740,480);w.Show();return w;
        }
        void OnGUI()
        {
            EditorGUILayout.LabelField("HPR CLIP BINDING MATRIX",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Compare one exact saved clip against multiple saved prefab Animator roots. Read-only; no repairs or runtime certification.",MessageType.Info);
            EditorGUI.BeginChangeCheck();
            clip=(AnimationClip)EditorGUILayout.ObjectField("Shared clip",clip,typeof(AnimationClip),false);
            for(int i=0;i<prefabs.Count;i++)prefabs[i]=(GameObject)EditorGUILayout.ObjectField("Prefab "+(i+1),prefabs[i],typeof(GameObject),false);
            if(EditorGUI.EndChangeCheck())InvalidateReport();
            EditorGUILayout.BeginHorizontal();
            using(new EditorGUI.DisabledScope(prefabs.Count>=ClipMatrix.MaxRoots))
                if(GUILayout.Button("Add prefab")){prefabs.Add(null);InvalidateReport();}
            using(new EditorGUI.DisabledScope(prefabs.Count<=2))
                if(GUILayout.Button("Remove last")){prefabs.RemoveAt(prefabs.Count-1);InvalidateReport();}
            EditorGUILayout.EndHorizontal();
            if(GUILayout.Button("Inspect clip against prefab roots",GUILayout.Height(29)))
            {report=ClipMatrix.Inspect(clip,prefabs);RefreshComparison();}
            BaselineControls();
            if(report==null)return;
            if(report.status=="INCOMPLETE"){EditorGUILayout.HelpBox(report.reason,MessageType.Warning);return;}
            EditorGUILayout.LabelField(report.clip,EditorStyles.wordWrappedLabel);
            EditorGUILayout.HelpBox(report.status+"  |  "+report.rows.Count+" curves  |  "+report.resolved+" resolved  |  "+report.missing+" missing  |  "+report.review+" review",report.missing>0||report.review>0||report.status=="NO_CURVES"?MessageType.Warning:MessageType.Info);
            if(baselinePanel&&showComparison&&comparison!=null&&comparison.Comparable){DrawComparison();return;}
            if(report.status=="NO_CURVES"){EditorGUILayout.HelpBox("Unity returned no inspectable curve bindings. This is not a compatibility pass.",MessageType.Warning);return;}
            var filter=EditorGUILayout.ToggleLeft("Show only curves with missing or review cells",issuesOnly);
            if(filter!=issuesOnly){issuesOnly=filter;page=0;}
            var rows=report.rows.Where(r=>!issuesOnly||r.cells.Any(c=>!c.Resolved)).ToArray();
            const int perPage=20;int pages=Math.Max(1,(rows.Length+perPage-1)/perPage);
            page=Mathf.Clamp(page,0,pages-1);
            EditorGUILayout.BeginHorizontal();
            using(new EditorGUI.DisabledScope(page==0))if(GUILayout.Button("Previous",GUILayout.Width(90))){page--;scroll=Vector2.zero;}
            GUILayout.Label("Page "+(page+1)+" of "+pages+" ("+rows.Length+" curves)");
            using(new EditorGUI.DisabledScope(page+1==pages))if(GUILayout.Button("Next",GUILayout.Width(90))){page++;scroll=Vector2.zero;}
            EditorGUILayout.EndHorizontal();
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var row in rows.Skip(page*perPage).Take(perPage))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField((string.IsNullOrEmpty(row.path)?"(root)":row.path)+" · "+row.component+" · "+row.property,EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(row.kind,EditorStyles.miniLabel);
                for(int i=0;i<row.cells.Count;i++)
                {
                    var c=row.cells[i];
                    EditorGUILayout.LabelField(report.roots[i]+"  |  "+c.code,EditorStyles.wordWrappedLabel);
                    EditorGUILayout.LabelField(c.detail,EditorStyles.wordWrappedMiniLabel);
                }
                EditorGUILayout.EndVertical();
            }
            if(rows.Length==0)EditorGUILayout.LabelField("No missing or review curves under this filter.");
            EditorGUILayout.EndScrollView();
            EditorGUILayout.HelpBox("Captured Edit Mode observation. This does not certify key values, controller use, runtime playback, hidden bones or intended targets. Inspect again after changes.",MessageType.None);
        }
    }
}
#endif
