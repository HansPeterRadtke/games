#if UNITY_EDITOR
using System;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HPR.SkinBindingDelta
{
    public sealed class SkinBindingWindow:EditorWindow
    {
        [SerializeField] SkinnedMeshRenderer target;
        [NonSerialized] Capture baseline,current;
        [SerializeField] bool changesOnly;
        Vector2 scroll;
        [MenuItem("Tools/HPR/Skin Binding Delta")]
        public static void OpenMenu()=>Open();
        public static SkinBindingWindow Open()
        {var w=GetWindow<SkinBindingWindow>("Skin Binding Delta");w.minSize=new Vector2(680,480);w.Show();return w;}
        void OnEnable(){Clear();EditorApplication.playModeStateChanged+=PlayChanged;}
        void OnDisable(){EditorApplication.playModeStateChanged-=PlayChanged;Clear();}
        void PlayChanged(PlayModeStateChange _){Clear();Repaint();}
        void Clear(){baseline=null;current=null;scroll=Vector2.zero;}
        void CaptureBase(){baseline=SkinBindingProbe.Read(target);current=null;}
        void CaptureCurrent(){current=SkinBindingProbe.Read(target);}
        static string Summary(Capture c)
        {
            if(c==null)return "Not captured";
            return (c.label??"No renderer")+" | "+(c.meshName??"No mesh")+"\n"+c.reason+
                "\nVertices "+c.vertices+", influences "+c.weights+", bind poses "+c.poseCount+", bone slots "+c.boneCount+
                ", weighted slots observed "+c.used.Count+", out-of-range influences "+c.invalidInfluences+
                ", unweighted vertices "+c.unweightedVertices+"\nRoot: "+(c.rootLabel??"Not observed");
        }
        static string Desc(Slot s)=>s==null?"(not resolved)":
            "Slot "+s.index+" — "+s.State+" — "+s.label+"\n"+s.vertices+" affected vertices, "+s.influences+" influences";
        void Copy()
        {
            var text=new StringBuilder("Skin Binding Delta — observed assignments, not deformation proof\n");
            text.AppendLine("Baseline: "+Summary(baseline));text.AppendLine("Current: "+Summary(current));
            if(current!=null)
            {
                var d=SkinBindingProbe.Compare(baseline,current);text.AppendLine(d.reason);text.AppendLine("Root: "+d.rootState);
                foreach(var row in d.rows)text.AppendLine(row.state+"\nBefore: "+Desc(row.before)+"\nAfter: "+Desc(row.after));
            }
            else if(baseline!=null)foreach(var row in baseline.used)text.AppendLine(Desc(row));
            EditorGUIUtility.systemCopyBuffer=text.ToString();
        }
        void OnGUI()
        {
            GUILayout.Label("Weighted bone binding comparison",EditorStyles.largeLabel);
            EditorGUILayout.HelpBox("Capture a Skinned Mesh Renderer before and after a developer-controlled bone reassignment. The tool compares actual weighted indices and live Transform references; it never remaps or modifies a rig.",MessageType.Info);
            target=(SkinnedMeshRenderer)EditorGUILayout.ObjectField("Renderer",target,typeof(SkinnedMeshRenderer),true);
            using(new EditorGUI.DisabledScope(target==null||EditorApplication.isCompiling||EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if(GUILayout.Button("Capture baseline",GUILayout.Height(30)))CaptureBase();
                using(new EditorGUI.DisabledScope(baseline==null))
                    if(GUILayout.Button("Capture current and compare",GUILayout.Height(30)))CaptureCurrent();
            }
            EditorGUILayout.HelpBox("Same live mesh and identical observed bind pose/weight stream required. Captures reset on Play transitions, script reload or window close. No proof of correct deformation.",MessageType.None);
            using(new EditorGUI.DisabledScope(baseline==null))
            {
                EditorGUILayout.BeginHorizontal();
                if(GUILayout.Button("Copy observations"))Copy();
                if(GUILayout.Button("Clear captures"))Clear();
                EditorGUILayout.EndHorizontal();
            }
            changesOnly=EditorGUILayout.ToggleLeft("Hide same live weighted references",changesOnly);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Label("Baseline: "+Summary(baseline),EditorStyles.wordWrappedLabel);
            if(current!=null)
            {
                GUILayout.Label("Current: "+Summary(current),EditorStyles.wordWrappedLabel);
                var d=SkinBindingProbe.Compare(baseline,current);
                EditorGUILayout.HelpBox(d.reason+" Root: "+(d.rootState??"Not compared"),d.comparable?MessageType.Info:MessageType.Warning);
                var visible=d.rows.Where(x=>!changesOnly||x.state!="Same live reference").ToList();
                GUILayout.Label(visible.Count+" shown / "+d.rows.Count+" weighted-slot comparisons",EditorStyles.wordWrappedLabel);
                foreach(var row in visible)
                {
                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    GUILayout.Label(row.state,EditorStyles.boldLabel);
                    GUILayout.Label("Before: "+Desc(row.before),EditorStyles.wordWrappedLabel);
                    GUILayout.Label("After: "+Desc(row.after),EditorStyles.wordWrappedLabel);
                    EditorGUILayout.EndVertical();
                }
            }
            else if(baseline!=null)foreach(var row in baseline.used)
                GUILayout.Label(Desc(row),EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
