#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
namespace HPR.EventWiringImpact
{
    public sealed class EventWiringWindow:EditorWindow
    {
        [SerializeField] int scope;
        [SerializeField] Object target;
        [SerializeField] string query="";
        [SerializeField] int filter;
        ScanReport report;
        bool pending,painted;
        string message="Choose a scan scope.";
        Vector2 scroll;
        Object[] roots;
        string capturedScope="";
        int offset;
        const int PageSize=50;
        static readonly string[] Scopes={"Selected roots / assets","Loaded scenes"};
        static readonly string[] Filters={"All calls","Needs attention","Compatible","Disabled / empty"};
        [MenuItem("Tools/HPR/Event Wiring Impact")]
        public static void OpenMenu()=>Open();
        public static EventWiringWindow Open(){var w=GetWindow<EventWiringWindow>("Event Wiring Impact");w.minSize=new Vector2(560,480);w.Show();return w;}
        void OnEnable(){EditorApplication.hierarchyChanged+=Invalidate;EditorApplication.projectChanged+=Invalidate;Undo.undoRedoPerformed+=Invalidate;EditorApplication.playModeStateChanged+=PlayChanged;Selection.selectionChanged+=SelectionChanged;ObjectChangeEvents.changesPublished+=ObjectChanged;}
        void OnDisable(){EditorApplication.hierarchyChanged-=Invalidate;EditorApplication.projectChanged-=Invalidate;Undo.undoRedoPerformed-=Invalidate;EditorApplication.playModeStateChanged-=PlayChanged;Selection.selectionChanged-=SelectionChanged;ObjectChangeEvents.changesPublished-=ObjectChanged;EditorApplication.update-=Run;pending=false;}
        void ObjectChanged(ref ObjectChangeEventStream stream){if(report!=null)Invalidate();}
        void SelectionChanged(){if(pending&&scope==0)Invalidate();Repaint();}
        static bool SameSelection(Object[] a,Object[] b)=>a!=null&&b!=null&&new HashSet<Object>(a).SetEquals(b);
        static string SelectionScope(Object[] selected)
        {
            if(selected==null||selected.Length==0)return "Nothing selected";
            var names=new List<string>();
            foreach(var obj in selected)
            {
                if(obj==null)continue;
                string path=AssetDatabase.GetAssetPath(obj);
                var go=obj as GameObject;
                if(obj is Component c)go=c.gameObject;
                if(go!=null&&!EditorUtility.IsPersistent(go))
                {
                    var parts=new List<string>();
                    for(var t=go.transform;t!=null&&parts.Count<96;t=t.parent)parts.Add(t.name+" ["+t.GetSiblingIndex()+"]");
                    parts.Reverse();path=go.scene.name+" / "+string.Join("/",parts);
                }
                if(AssetDatabase.IsSubAsset(obj))
                {
                    if(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj,out string guid,out long localId))
                        path+=" / "+obj.name+" ("+obj.GetType().Name+", asset object "+localId+")";
                    else path+=" / "+obj.name+" ("+obj.GetType().Name+")";
                }
                names.Add(string.IsNullOrEmpty(path)?obj.name:path);
                if(names.Count==3)break;
            }
            return selected.Length+" selected: "+string.Join("; ",names)+(selected.Length>3?" …":"");
        }
        void PlayChanged(PlayModeStateChange s)=>Invalidate();
        void Invalidate(){EditorApplication.update-=Run;pending=painted=false;report=null;offset=0;message="Scene, assets or scope changed. Scan again.";Repaint();}
        void Queue()
        {
            if(pending)return;
            roots=Selection.objects;capturedScope=scope==0?SelectionScope(roots):"All loaded non-preview scenes";report=null;offset=0;pending=true;painted=false;message="Scanning saved event fields…";
            EditorApplication.update+=Run;Repaint();
        }
        void Run()
        {
            if(!pending||!painted)return;
            EditorApplication.update-=Run;pending=painted=false;
            try
            {
                if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)
                {message="Wait for a stable Edit Mode and scan again.";return;}
                if(scope==0&&(roots==null||roots.Length==0)){message="Select a scene object, prefab or ScriptableObject, then scan.";return;}
                report=scope==0?EventWiringScan.Selected(roots):EventWiringScan.LoadedScenes();
                message=report.Partial?"Partial snapshot — review the coverage limits.":"Snapshot measured. Rescan after changes.";
            }
            catch(Exception){report=null;message="Scan failed; no coverage claim.";}
            finally{Repaint();}
        }
        bool Includes(WireRow row)
        {
            if(!EventWiringScan.Targets(row,target))return false;
            if(filter==1&&!row.Attention||filter==2&&row.state!=WireState.Compatible||filter==3&&row.state!=WireState.Disabled&&row.state!=WireState.Empty)return false;
            if(string.IsNullOrWhiteSpace(query))return true;
            return (row.sourceName+" "+row.field+" "+row.method+" "+row.targetName+" "+row.detail).IndexOf(query.Trim(),StringComparison.OrdinalIgnoreCase)>=0;
        }
        static string Clean(string s)=>(s??"").Replace("\r"," ").Replace("\n"," ").Replace("\t"," ");
        static string Status(WireState s)
        {
            switch(s)
            {
                case WireState.Compatible:return "Signature compatible";
                case WireState.MissingMethod:return "Missing method";
                case WireState.SignatureMismatch:return "Signature mismatch";
                case WireState.ArgumentMismatch:return "Object argument issue";
                case WireState.Unresolved:return "Unresolved";
                case WireState.Disabled:return "Disabled";
                default:return "Empty slot";
            }
        }
        void Copy(List<WireRow> rows)
        {
            var b=new StringBuilder("Event wiring snapshot — "+report.scope+"\n");
            foreach(var r in rows)b.AppendLine(Status(r.state)+" | "+Clean(r.sourceName)+" | "+Clean(r.field)+" #"+(r.slot+1)+" | "+Clean(r.targetName)+" | "+Clean(r.method)+" | "+Clean(r.detail));
            EditorGUIUtility.systemCopyBuffer=b.ToString();message="Copied "+rows.Count+" visible calls to clipboard.";
        }
        void OnGUI()
        {
            GUILayout.Label("Event Wiring Impact",EditorStyles.largeLabel);
            EditorGUILayout.HelpBox("Find saved callbacks before renaming a method. Signature checks only; no callbacks run and no changes are applied. Runtime listeners and unopened scenes are outside scope.",MessageType.Info);
            EditorGUI.BeginChangeCheck();scope=EditorGUILayout.Popup("Scan scope",Mathf.Clamp(scope,0,1),Scopes);if(EditorGUI.EndChangeCheck())Invalidate();
            if(scope==0)GUILayout.Label("Current selection: "+SelectionScope(Selection.objects),EditorStyles.wordWrappedLabel);
            using(new EditorGUI.DisabledScope(pending||(scope==0&&Selection.objects.Length==0)||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating))
                if(GUILayout.Button("Scan event wiring"))Queue();
            if(pending&&GUILayout.Button("Cancel queued scan")){Invalidate();message="Scan cancelled before starting.";}
            EditorGUILayout.HelpBox(message,report!=null&&report.Partial?MessageType.Warning:MessageType.None);
            if(report!=null)
            {
                EditorGUILayout.LabelField(report.scope,EditorStyles.boldLabel);
                GUILayout.Label("Scanned scope: "+capturedScope,EditorStyles.wordWrappedLabel);
                if(scope==0&&!SameSelection(roots,Selection.objects))
                    EditorGUILayout.HelpBox("Selection changed after scan. Results still describe the captured scope above.",MessageType.Info);
                EditorGUILayout.LabelField(report.objects+" inspected objects; "+report.events+" events; "+report.rows.Count+" saved calls",EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(report.gaps+" inspection gaps"+(report.limited?"; scan limit reached":""),EditorStyles.wordWrappedLabel);
                EditorGUI.BeginChangeCheck();
                target=EditorGUILayout.ObjectField("Target impact filter",target,typeof(Object),true);
                filter=EditorGUILayout.Popup("Show",Mathf.Clamp(filter,0,3),Filters);query=EditorGUILayout.TextField("Search",query);
                if(EditorGUI.EndChangeCheck())offset=0;
                var rows=new List<WireRow>();foreach(var row in report.rows)if(Includes(row))rows.Add(row);
                EditorGUILayout.LabelField(rows.Count+" matching calls — select a source or target to locate it.",EditorStyles.wordWrappedLabel);
                using(new EditorGUI.DisabledScope(rows.Count==0))if(GUILayout.Button("Copy matching calls"))Copy(rows);
                offset=Mathf.Clamp(offset,0,Math.Max(0,rows.Count-1)/PageSize*PageSize);
                EditorGUILayout.BeginHorizontal();
                using(new EditorGUI.DisabledScope(offset==0))if(GUILayout.Button("Previous"))offset=Math.Max(0,offset-PageSize);
                GUILayout.Label(rows.Count==0?"No rows":(offset+1)+"–"+Math.Min(rows.Count,offset+PageSize));
                using(new EditorGUI.DisabledScope(offset+PageSize>=rows.Count))if(GUILayout.Button("Next"))offset+=PageSize;
                EditorGUILayout.EndHorizontal();
                scroll=EditorGUILayout.BeginScrollView(scroll);
                for(int i=offset;i<Math.Min(rows.Count,offset+PageSize);i++)
                {
                    var r=rows[i];
                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    GUILayout.Label(Status(r.state)+" — "+r.method,new GUIStyle(EditorStyles.boldLabel){wordWrap=true});
                    GUILayout.Label("Source: "+r.sourceName+"\n"+r.field+" / call "+(r.slot+1),EditorStyles.wordWrappedLabel);
                    GUILayout.Label("Target: "+r.targetName+"\n"+r.mode+" — "+r.detail,EditorStyles.wordWrappedLabel);
                    EditorGUILayout.BeginHorizontal();
                    using(new EditorGUI.DisabledScope(r.source==null))if(GUILayout.Button("Locate source")){Selection.activeObject=r.source;EditorGUIUtility.PingObject(r.source);}
                    using(new EditorGUI.DisabledScope(r.target==null))if(GUILayout.Button("Locate target")){Selection.activeObject=r.target;EditorGUIUtility.PingObject(r.target);}
                    EditorGUILayout.EndHorizontal();EditorGUILayout.EndVertical();
                }
                EditorGUILayout.EndScrollView();
            }
            if(pending&&Event.current.type==EventType.Repaint)painted=true;
        }
    }
}
#endif
