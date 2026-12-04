#if UNITY_EDITOR
using System;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HPR.LightmapBindingCompare
{
    public sealed class LightmapBindingWindow:EditorWindow
    {
        // A captured observation belongs to this live window only. Unity's
        // editor layout serializer can otherwise restore an old snapshot or
        // instantiate a default inline class for a null serialized reference.
        [NonSerialized] Snapshot baseline,current;
        [SerializeField] bool changesOnly;
        Vector2 scroll;
        const string InitialNotice="Select saved scene renderers. Captures reset when the window or scripts reload.";
        string notice=InitialNotice;
        void OnEnable(){baseline=null;current=null;notice=InitialNotice;scroll=Vector2.zero;}
        [MenuItem("Tools/HPR/Lightmap Binding Compare")]
        public static void OpenMenu()=>Open();
        public static LightmapBindingWindow Open()
        {var w=GetWindow<LightmapBindingWindow>("Lightmap Binding Compare");w.minSize=new Vector2(640,460);w.Show();return w;}
        static Snapshot Take()
        {
            var selected=Selection.gameObjects.Where(g=>g!=null&&!EditorUtility.IsPersistent(g)).ToArray();
            // Direct selected objects only; no recursive project-wide scan.
            return LightmapBindingProbe.Capture(selected.SelectMany(g=>g.GetComponents<Renderer>()),
                selected.Length+" selected scene object(s), direct Renderer components");
        }
        void CaptureBase()
        {baseline=Take();current=null;notice=baseline.rows.Count==0?"No scene renderers selected. Select saved scene objects and capture again.":"Baseline captured. Select the corresponding saved objects and capture again.";}
        void CaptureCurrent()
        {current=Take();notice=current.rows.Count==0?"No scene renderers selected. Comparison unavailable.":"Comparison captured; results describe these two instants, not live changes.";}
        static string State(Snapshot s)
            =>s==null?"Not captured":s.rows.Count+" renderer(s) | "+(s.playing?"Play Mode":"Edit Mode")+" | "+s.capturedUtc+(s.partial?" | PARTIAL":"");
        static string Desc(Binding b)
        {
            if(b==null)return "(not captured)";
            return b.state+" | index "+b.index+" | "+b.scene+"\nColor: "+b.color+"\nDirection: "+b.direction+
                   "\nMask: "+b.mask+"\nAtlas transform: "+b.scaleOffset.ToString("G9")+" | "+b.mode+"\n"+b.detail;
        }
        void Copy()
        {
            var b=new StringBuilder("Lightmap Binding Compare — captured loaded bindings, not rendered pixels\n");
            b.AppendLine("Baseline: "+State(baseline));b.AppendLine("Current: "+State(current));
            if(current!=null)
                foreach(var d in LightmapBindingProbe.Compare(baseline,current))
                {b.AppendLine(d.state+" | "+(d.after??d.before)?.label);b.AppendLine("Before: "+Desc(d.before));b.AppendLine("After: "+Desc(d.after));b.AppendLine(d.explanation);}
            else if(baseline!=null)foreach(var a in baseline.rows)b.AppendLine(a.label+"\n"+Desc(a));
            EditorGUIUtility.systemCopyBuffer=b.ToString();notice="Copied the captured observations.";
        }
        void OnGUI()
        {
            GUILayout.Label("Lightmap binding comparison",EditorStyles.largeLabel);
            EditorGUILayout.HelpBox("Compare the baked-texture assignments of selected saved scene renderers. Capture before and after a lighting or scene-loading change. No baking, scene modification, or automatic repair.",MessageType.Info);
            EditorGUILayout.HelpBox("Use saved, unchanged scenes with unique loaded scene identity. Transient textures and missing identities remain unresolved; the tool never certifies visual lighting.",MessageType.None);
            using(new EditorGUI.DisabledScope(EditorApplication.isCompiling||EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isPlaying))
            {
                if(GUILayout.Button("Capture baseline",GUILayout.Height(30)))CaptureBase();
                using(new EditorGUI.DisabledScope(baseline==null))
                    if(GUILayout.Button("Capture current selection and compare",GUILayout.Height(30)))CaptureCurrent();
            }
            GUILayout.Label("Baseline: "+State(baseline),EditorStyles.wordWrappedLabel);
            GUILayout.Label("Current: "+State(current),EditorStyles.wordWrappedLabel);
            EditorGUILayout.HelpBox(notice,MessageType.None);
            using(new EditorGUI.DisabledScope(baseline==null))
            {
                EditorGUILayout.BeginHorizontal();
                if(GUILayout.Button("Copy observations"))Copy();
                if(GUILayout.Button("Clear captures")){baseline=null;current=null;notice="Captures cleared.";}
                EditorGUILayout.EndHorizontal();
            }
            changesOnly=EditorGUILayout.ToggleLeft("Hide unchanged binding and assignment state",changesOnly);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            if(baseline!=null&&current==null)
                foreach(var a in baseline.rows)
                {
                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    GUILayout.Label(a.label,EditorStyles.boldLabel);GUILayout.Label(Desc(a),EditorStyles.wordWrappedLabel);
                    EditorGUILayout.EndVertical();
                }
            if(baseline!=null&&current!=null)
            {
                var diff=LightmapBindingProbe.Compare(baseline,current);
                var visible=diff.Where(x=>!changesOnly||(x.state!="Same binding"&&x.state!="Same assignment state")).ToList();
                GUILayout.Label(visible.Count+" shown / "+diff.Count+" comparison observations",EditorStyles.wordWrappedLabel);
                foreach(var d in visible)
                {
                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    GUILayout.Label(d.state+" — "+(d.after??d.before)?.label,EditorStyles.boldLabel);
                    GUILayout.Label(d.explanation,EditorStyles.wordWrappedLabel);
                    GUILayout.Label("Before: "+Desc(d.before),EditorStyles.wordWrappedLabel);
                    GUILayout.Label("After: "+Desc(d.after),EditorStyles.wordWrappedLabel);
                    EditorGUILayout.EndVertical();
                }
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
