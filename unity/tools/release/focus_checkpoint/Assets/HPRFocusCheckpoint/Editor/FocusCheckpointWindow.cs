#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
namespace HPR.FocusCheckpoint
{
    public sealed class FocusCheckpointWindow:EditorWindow
    {
        const int MaxRows=100;
        [SerializeField] UIDocument document;
        [SerializeField] string scenario="Open menu",expected="continue";
        [SerializeField] bool none,descendants;
        [SerializeField] int delay=5;
        sealed class Row {public string label,scope,time;public Observation result;}
        readonly List<Row> rows=new List<Row>();
        Vector2 scroll;
        bool armed;
        double due;
        UIDocument pinned;
        string pinnedLabel,pinnedName,pinnedScope;
        bool pinnedNone,pinnedChildren;
        string message="Enter Play Mode, choose a UI Document and define a checkpoint.";
        [MenuItem("Tools/HPR/Focus Checkpoints")]
        public static void OpenMenu()=>Open();
        public static FocusCheckpointWindow Open()
        {var w=GetWindow<FocusCheckpointWindow>("Focus Checkpoints");w.minSize=new Vector2(560,440);w.Show();return w;}
        void OnEnable(){EditorApplication.playModeStateChanged+=Changed;}
        void OnDisable(){EditorApplication.playModeStateChanged-=Changed;EditorApplication.update-=Tick;armed=false;}
        void Changed(PlayModeStateChange change)
        {
            if(armed)Cancel("Play Mode changed; armed checkpoint cancelled.");
            if(change==PlayModeStateChange.EnteredPlayMode)
            {rows.Clear();message="New Play Mode session. Choose a document and arm a checkpoint.";}
            if(change==PlayModeStateChange.EnteredEditMode)message="Play Mode ended. Retained rows describe the prior session, not the current project.";
            Repaint();
        }
        static string Trim(string s,int max)
        {s=(s??"").Trim();return s.Length<=max?s:s.Substring(0,max);}
        static string Scope(UIDocument d)
        {
            if(d==null)return "(no document)";
            var names=new List<string>();
            for(var t=d.transform;t!=null&&names.Count<64;t=t.parent)names.Add(t.name+" ["+t.GetSiblingIndex()+"]");
            names.Reverse();return d.gameObject.scene.name+" / "+string.Join("/",names);
        }
        static bool GameViewFocused()
        {
            // Public EditorWindow focus, known native GameView type in supported editor tests.
            // Unknown or another view is deliberately not treated as game input focus.
            var w=EditorWindow.focusedWindow;
            return w!=null&&w.GetType().FullName=="UnityEditor.GameView";
        }
        void Arm()
        {
            if(armed||!EditorApplication.isPlaying||document==null||EditorUtility.IsPersistent(document)||rows.Count>=MaxRows)return;
            pinned=document;pinnedLabel=Trim(scenario,120);pinnedName=Trim(expected,256);
            pinnedScope=Scope(pinned);pinnedNone=none;pinnedChildren=descendants;
            armed=true;due=EditorApplication.timeSinceStartup+Mathf.Clamp(delay,3,15);
            message="Armed. Switch to the Game view and perform the scenario before the countdown ends.";
            EditorApplication.update+=Tick;Repaint();
        }
        void Cancel(string why)
        {EditorApplication.update-=Tick;armed=false;pinned=null;message=why;Repaint();}
        void Tick()
        {
            if(!armed)return;
            if(!EditorApplication.isPlaying||EditorApplication.isCompiling||EditorApplication.isPaused)
            {Cancel("Play Mode was paused, changed or compiling. No checkpoint recorded.");return;}
            if(EditorApplication.timeSinceStartup<due){Repaint();return;}
            EditorApplication.update-=Tick;armed=false;
            Observation result;
            if(!GameViewFocused())
                result=new Observation{verdict=Verdict.NotReady,expected=pinnedNone?"No panel focus":pinnedName,actual="(not observed)",detail="Game view was not focused at the capture deadline. No focus verdict."};
            else
                try {result=FocusCheckpointProbe.Inspect(pinned,pinnedName,pinnedNone,pinnedChildren);}
                catch(Exception){result=new Observation{verdict=Verdict.NotReady,expected=pinnedName,actual="(not observed)",detail="Panel inspection failed; no focus verdict."};}
            rows.Add(new Row{label=pinnedLabel,scope=pinnedScope,time=DateTime.UtcNow.ToString("HH:mm:ss.fff")+" UTC / frame "+Time.frameCount,result=result});
            pinned=null;message="Captured "+result.verdict+". Results are observations at a single instant.";Repaint();
        }
        static string Clean(string s)=>(s??"").Replace("\r"," ").Replace("\n"," ").Replace("\t"," ");
        void Copy()
        {
            var b=new StringBuilder("Focus checkpoints — panel-reported observations only\n");
            foreach(var r in rows)b.AppendLine(Clean(r.label)+" | "+Clean(r.scope)+" | "+r.time+" | "+r.result.verdict+" | expected "+Clean(r.result.expected)+" | observed "+Clean(r.result.actual)+" | "+Clean(r.result.detail));
            EditorGUIUtility.systemCopyBuffer=b.ToString();message="Copied "+rows.Count+" checkpoint observations.";
        }
        void OnGUI()
        {
            GUILayout.Label("Focus checkpoints",EditorStyles.largeLabel);
            EditorGUILayout.HelpBox("Check focus after opening, closing or rebuilding a game menu. This observes the selected UI Toolkit panel in Play Mode; it never sends input or changes your UI.",MessageType.Info);
            using(new EditorGUI.DisabledScope(armed))
            {
                document=(UIDocument)EditorGUILayout.ObjectField("Scene UI Document",document,typeof(UIDocument),true);
                scenario=Trim(EditorGUILayout.TextField("Checkpoint name",scenario),120);
                none=EditorGUILayout.ToggleLeft("Expect no focus anywhere in the panel",none);
                using(new EditorGUI.DisabledScope(none))
                {
                    expected=Trim(EditorGUILayout.TextField("Exact element name",expected),256);
                    descendants=EditorGUILayout.ToggleLeft("Also accept a focused descendant of this control",descendants);
                }
                delay=EditorGUILayout.IntSlider("Capture delay (seconds)",delay,3,15);
                using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying||EditorApplication.isPaused||document==null||EditorUtility.IsPersistent(document)||rows.Count>=MaxRows||string.IsNullOrWhiteSpace(scenario)||(!none&&string.IsNullOrWhiteSpace(expected))))
                    if(GUILayout.Button("Arm checkpoint — switch to Game view"))Arm();
            }
            if(armed)
            {
                GUILayout.Label("Capture in "+Math.Max(0,Math.Ceiling(due-EditorApplication.timeSinceStartup))+" seconds",EditorStyles.boldLabel);
                if(GUILayout.Button("Cancel armed checkpoint"))Cancel("Checkpoint cancelled; no observation taken.");
            }
            EditorGUILayout.HelpBox(message,MessageType.None);
            GUILayout.Label(rows.Count+" / "+MaxRows+" observations in this session",EditorStyles.wordWrappedLabel);
            using(new EditorGUI.DisabledScope(armed||rows.Count==0))
            {
                EditorGUILayout.BeginHorizontal();
                if(GUILayout.Button("Copy observations"))Copy();
                if(GUILayout.Button("Clear observations")){rows.Clear();message="Observations cleared.";}
                EditorGUILayout.EndHorizontal();
            }
            scroll=EditorGUILayout.BeginScrollView(scroll);
            for(int i=rows.Count-1;i>=0;i--)
            {
                var r=rows[i];EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label(r.result.verdict+" — "+r.label,new GUIStyle(EditorStyles.boldLabel){wordWrap=true});
                GUILayout.Label(r.scope+" / "+r.time,EditorStyles.wordWrappedLabel);
                GUILayout.Label("Expected: "+r.result.expected+"\nObserved: "+r.result.actual,EditorStyles.wordWrappedLabel);
                GUILayout.Label(r.result.detail,EditorStyles.wordWrappedLabel);EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
