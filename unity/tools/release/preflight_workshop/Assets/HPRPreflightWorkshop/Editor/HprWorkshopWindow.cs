#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace HPR.PreflightWorkshop
{
    public sealed class HprWorkshopWindow:EditorWindow
    {
        string suffix="FirstLesson",notice="Create a new example in a disposable project, or review an existing example.";
        WorkshopResult last;
        Vector2 scroll;
        bool busy,stale;
        [MenuItem("Tools/HPR/Project Preflight Workshop")]
        public static void Open()
        {
            var window=GetWindow<HprWorkshopWindow>("Preflight Workshop");
            window.minSize=new Vector2(740,520);window.Show();
        }
        void OnEnable(){EditorApplication.projectChanged+=MarkStale;Undo.undoRedoPerformed+=MarkStale;}
        void OnDisable(){EditorApplication.projectChanged-=MarkStale;Undo.undoRedoPerformed-=MarkStale;}
        void MarkStale(){if(last!=null){stale=true;Repaint();}}
        void BeginReview()
        {
            if(busy)return;
            var selected=suffix;busy=true;last=null;stale=false;
            EditorApplication.delayCall+=()=>{
                try {if(this==null)return;last=HprWorkshop.Review(selected);notice="Saved examples reviewed. Open the source assets to see the differences.";}
                finally {busy=false;if(this!=null)Repaint();}
            };
        }
        void CreateExamples()
        {
            if(busy)return;
            try
            {
                string root=HprWorkshop.Folder(suffix);
                if(!EditorUtility.DisplayDialog("Create intentional teaching examples?",
                    "Use a disposable project. This creates a new folder "+root+" containing two controllers and two materials. The Problem copies intentionally trigger audit findings. No existing asset, scene or settings will be edited. The tool will not delete the examples.", "Create new examples","Cancel"))return;
                notice="Created "+HprWorkshop.Create(suffix)+". Review after import completes.";last=null;stale=false;
            }
            catch(Exception e){notice="Creation stopped: "+e.Message+". Any partial new folder is retained; choose a different name for another attempt.";}
        }
        void Select(string variant,string file)
        {
            try{HprWorkshop.SelectExample(suffix,variant,file);}
            catch(Exception e){notice="Cannot select saved example: "+e.Message;}
        }
        void OnGUI()
        {
            GUILayout.Space(10);
            var heading=new GUIStyle(EditorStyles.boldLabel){fontSize=22,wordWrap=true};
            var section=new GUIStyle(EditorStyles.boldLabel){fontSize=15,wordWrap=true};
            var body=new GUIStyle(EditorStyles.wordWrappedLabel){fontSize=13,wordWrap=true};
            GUILayout.Label("Project Preflight Workshop",heading);
            EditorGUILayout.LabelField("Learn two real saved-asset checks using matched problem and reference examples.",body);
            EditorGUILayout.HelpBox("Use a disposable project. Creating examples intentionally adds flagged assets; nothing is generated automatically. No scene, existing asset or project setting is changed.",MessageType.Info);
            EditorGUI.BeginDisabledGroup(busy);
            EditorGUI.BeginChangeCheck();suffix=EditorGUILayout.TextField("Example folder name",suffix);
            if(EditorGUI.EndChangeCheck()){last=null;stale=false;}
            string folder="";
            try{folder=HprWorkshop.Folder(suffix);}catch(ArgumentException){}
            EditorGUILayout.LabelField(string.IsNullOrEmpty(folder)?"Enter a valid new example name.":folder,body);
            EditorGUI.BeginDisabledGroup(string.IsNullOrEmpty(folder));
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Create new examples",GUILayout.Height(32)))CreateExamples();
            if(GUILayout.Button("Review saved examples",GUILayout.Height(32)))BeginReview();
            EditorGUILayout.EndHorizontal();EditorGUI.EndDisabledGroup();EditorGUI.EndDisabledGroup();
            EditorGUILayout.LabelField(notice,body);
            if(stale)EditorGUILayout.HelpBox("Project contents changed. Run a fresh review.",MessageType.Warning);
            if(last==null)return;
            var r=last;
            EditorGUILayout.HelpBox(r.reason,r.incomplete?MessageType.Error:r.expectedCasesObserved?MessageType.Info:MessageType.Warning);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Label("Lesson 1 — Animator transition conditions",section);
            EditorGUILayout.LabelField("Unity combines conditions on one transition with AND. The problem requires Ready to be both true and false; the reference uses only Ready=true.",body);
            Row("Problem",r.animationProblem==null?"Not inspected":r.animationProblem.definiteFindings+" definite findings",HprWorkshop.Problem,"Training.controller");
            Row("Reference",r.animationReference==null?"Not inspected":r.animationReference.definiteFindings+" definite findings",HprWorkshop.Reference,"Training.controller");
            GUILayout.Space(12);
            GUILayout.Label("Lesson 2 — Material shader reference",section);
            EditorGUILayout.LabelField("The problem uses Unity's error shader deliberately. The reference uses an existing shader for the active teaching pipeline. This demonstrates saved reference inspection, not GPU rendering or shader conversion.",body);
            Row("Problem",r.renderingProblem==null?"Not inspected":r.renderingProblem.definiteFailures+" broken-shader findings",HprWorkshop.Problem,"Training.mat");
            Row("Reference",r.renderingReference==null?"Not inspected":r.renderingReference.definiteFailures+" broken-shader findings",HprWorkshop.Reference,"Training.mat");
            GUILayout.Space(10);
            EditorGUILayout.HelpBox("Next: open Project Preflight Bundle and inspect its project-wide Animator findings. Choose the problem or reference subfolder for Rendering. The separate input lesson is in the Workshop README. Other project findings are not hidden by these local examples.",MessageType.Info);
            if(GUILayout.Button("Open Project Preflight Bundle"))HPR.ProjectPreflight.HprProjectPreflightWindow.Open();
            EditorGUILayout.EndScrollView();
        }
        void Row(string label,string result,string variant,string file)
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            EditorGUILayout.LabelField(label+" — "+result,EditorStyles.wordWrappedLabel);
            if(GUILayout.Button("Select asset",GUILayout.Width(125)))Select(variant,file);
            EditorGUILayout.EndHorizontal();
        }
    }
}
#endif
