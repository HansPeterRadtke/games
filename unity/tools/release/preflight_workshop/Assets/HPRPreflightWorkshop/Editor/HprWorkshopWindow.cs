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
        int reviewGeneration;
        static bool Stable=>!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&!EditorApplication.isPlayingOrWillChangePlaymode;
        [MenuItem("Tools/HPR/Project Preflight Workshop")]
        public static void Open()
        {
            var window=GetWindow<HprWorkshopWindow>("Preflight Workshop");
            window.minSize=new Vector2(740,520);window.Show();
        }
        void OnEnable()
        {
            last=null;busy=false;stale=false;reviewGeneration++;
            EditorApplication.projectChanged-=MarkStale;EditorApplication.projectChanged+=MarkStale;
            Undo.undoRedoPerformed-=MarkStale;Undo.undoRedoPerformed+=MarkStale;
            EditorApplication.playModeStateChanged-=PlayModeChanged;EditorApplication.playModeStateChanged+=PlayModeChanged;
        }
        void OnDisable()
        {
            reviewGeneration++;busy=false;
            EditorApplication.projectChanged-=MarkStale;Undo.undoRedoPerformed-=MarkStale;
            EditorApplication.playModeStateChanged-=PlayModeChanged;
        }
        void PlayModeChanged(PlayModeStateChange state)=>MarkStale();
        void MarkStale()
        {
            reviewGeneration++;busy=false;
            if(last!=null){stale=true;Repaint();}
        }
        void BeginReview()
        {
            if(busy||!Stable)return;
            var selected=suffix;int generation=++reviewGeneration;busy=true;last=null;stale=false;
            EditorApplication.delayCall+=()=>{
                try
                {
                    if(this==null||generation!=reviewGeneration||selected!=suffix||!Stable)return;
                    var reviewed=HprWorkshop.Review(selected);
                    if(generation!=reviewGeneration||selected!=suffix)return;
                    last=reviewed;notice=reviewed.incomplete?"Review incomplete. Check the saved examples.":"Saved examples reviewed. Open the source assets to see the differences.";
                }
                finally {if(generation==reviewGeneration)busy=false;if(this!=null)Repaint();}
            };
        }
        void CreateExamples()
        {
            if(busy||!Stable)return;
            try
            {
                string root=HprWorkshop.Folder(suffix);
                if(!EditorUtility.DisplayDialog("Create intentional teaching examples?",
                    "Use a disposable project. This creates a new folder "+root+" containing two controllers and two materials. The Problem copies intentionally trigger audit findings. No existing asset, scene or settings will be edited. The tool will not delete the examples.", "Create new examples","Cancel"))return;
                notice="Created "+HprWorkshop.Create(suffix)+". Review after import completes.";last=null;stale=false;
            }
            catch(Exception e){MarkStale();notice="Creation stopped: "+e.Message+". Any partial new folder is retained; choose a different name for another attempt."; }
        }
        void Select(string variant,string file)
        {
            if(stale||busy||!Stable||last==null||last.incomplete)return;
            try{HprWorkshop.SelectReviewedExample(last,suffix,variant,file);}
            catch(Exception e){MarkStale();notice="Cannot select reviewed example: "+e.Message;}
        }
        void OnGUI()
        {
            GUILayout.Space(10);
            var heading=new GUIStyle(EditorStyles.boldLabel){fontSize=22,wordWrap=true};
            var section=new GUIStyle(EditorStyles.boldLabel){fontSize=15,wordWrap=true};
            var body=new GUIStyle(EditorStyles.wordWrappedLabel){fontSize=13,wordWrap=true};
            GUILayout.Label("Project Preflight Workshop",heading);
            EditorGUILayout.LabelField("Learn two saved-asset checks, then practice the repairs and review your saved changes.",body);
            EditorGUILayout.HelpBox("Use a disposable project. Creating examples intentionally adds flagged assets; nothing is generated automatically. No scene, existing asset or project setting is changed.",MessageType.Info);
            EditorGUI.BeginDisabledGroup(busy||!Stable);
            EditorGUI.BeginChangeCheck();suffix=EditorGUILayout.TextField("Example folder name",suffix);
            if(EditorGUI.EndChangeCheck()){reviewGeneration++;last=null;stale=false;}
            string folder="";
            try{folder=HprWorkshop.Folder(suffix);}catch(ArgumentException){}
            EditorGUILayout.LabelField(string.IsNullOrEmpty(folder)?"Enter a valid new example name.":folder,body);
            EditorGUI.BeginDisabledGroup(string.IsNullOrEmpty(folder));
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Create new examples",GUILayout.Height(32)))CreateExamples();
            if(GUILayout.Button("Review saved examples",GUILayout.Height(32)))BeginReview();
            EditorGUILayout.EndHorizontal();EditorGUI.EndDisabledGroup();EditorGUI.EndDisabledGroup();
            EditorGUILayout.LabelField(notice,body);
            if(stale||!Stable)EditorGUILayout.HelpBox("The displayed review is historical or the Editor is busy. Return to stable Edit Mode and run a fresh review.",MessageType.Warning);
            if(last==null)return;
            var r=last;
            if(!r.incomplete&&!stale&&Stable&&r.practiceCompleted)
                EditorGUILayout.HelpBox(r.practiceReason,MessageType.Info);
            else
            {
                EditorGUILayout.HelpBox(r.reason,r.incomplete?MessageType.Error:r.expectedCasesObserved?MessageType.Info:MessageType.Warning);
                if(!r.incomplete&&!stale&&Stable)
                    EditorGUILayout.HelpBox(r.practiceReason??"Practice check unavailable.",MessageType.None);
            }
            scroll=EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Label("Lesson 1 — Animator transition conditions",section);
            EditorGUILayout.LabelField("Unity combines conditions on one transition with AND. The problem requires Ready to be both true and false; the reference uses only Ready=true.",body);
            Row("Problem",r.animationProblem==null?"Not inspected":r.animationProblem.definiteFindings+" definite findings",HprWorkshop.Problem,"Training.controller");
            Row("Reference",r.animationReference==null?"Not inspected":r.animationReference.definiteFindings+" definite findings",HprWorkshop.Reference,"Training.controller");
            if(!r.incomplete&&!stale&&Stable&&r.practiceAvailable)
            {
                EditorGUILayout.LabelField("Practice: "+PracticeLabel(r.animationPractice),body);
                EditorGUILayout.LabelField("In the generated Problem controller, select Waiting to Ready, remove the Ready=false condition and keep Ready=true. Save the controller; do not remove the transition.",body);
            }
            GUILayout.Space(12);
            GUILayout.Label("Lesson 2 — Material shader reference",section);
            EditorGUILayout.LabelField("The problem uses Unity's error shader deliberately. The reference uses an existing shader for the active teaching pipeline. This demonstrates saved reference inspection, not GPU rendering or shader conversion.",body);
            Row("Problem",r.renderingProblem==null?"Not inspected":r.renderingProblem.definiteFailures+" broken-shader findings",HprWorkshop.Problem,"Training.mat");
            Row("Reference",r.renderingReference==null?"Not inspected":r.renderingReference.definiteFailures+" broken-shader findings",HprWorkshop.Reference,"Training.mat");
            if(!r.incomplete&&!stale&&Stable&&r.practiceAvailable)
            {
                EditorGUILayout.LabelField("Practice: "+PracticeLabel(r.materialPractice),body);
                EditorGUILayout.LabelField("In the generated Problem material, choose the same shader as the Reference material ("+(r.pipeline=="URP"?"Universal Render Pipeline/Unlit":"Standard")+"). Save the material. Click Review saved examples again.",body);
            }
            GUILayout.Space(10);
            EditorGUILayout.HelpBox("Next: open Project Preflight Bundle and inspect its project-wide Animator findings. Choose the problem or reference subfolder for Rendering. Open the separate Input Lesson for the optional New-only source exercise. Other project findings are not hidden by these local examples.",MessageType.Info);
            if(GUILayout.Button("Open Project Preflight Bundle"))HPR.ProjectPreflight.HprProjectPreflightWindow.Open();
            if(GUILayout.Button("Open optional Input Lesson"))HprWorkshopInputLessonWindow.Open();
            EditorGUILayout.EndScrollView();
        }
        static string PracticeLabel(string status)
        {
            if(status=="PASS")return "Repair matches";
            if(status=="REPAIR_REQUIRED")return "Original problem remains";
            if(status=="NOT_MATCHED")return "Does not match the intended repair";
            return "Not checked";
        }
        void Row(string label,string result,string variant,string file)
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.helpBox);
            EditorGUILayout.LabelField(label+" — "+result,EditorStyles.wordWrappedLabel);
            using(new EditorGUI.DisabledScope(stale||busy||!Stable||last==null||last.incomplete))
                if(GUILayout.Button("Select asset",GUILayout.Width(125)))Select(variant,file);
            EditorGUILayout.EndHorizontal();
        }
    }

    // Separate opt-in exercise; the existing two-asset-pair lesson is unchanged.
    public sealed class HprWorkshopInputLessonWindow:EditorWindow
    {
        [SerializeField] string suffix="FirstInputLesson";
        InputLessonResult last;
        string notice="Use a disposable project already configured for New Input System only.";
        bool busy,stale;
        int generation;
        Vector2 scroll;
        static bool Stable=>!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&!EditorApplication.isPlayingOrWillChangePlaymode;
        [MenuItem("Tools/HPR/Project Preflight Workshop - Input Lesson")]
        public static void Open()
        {
            var w=GetWindow<HprWorkshopInputLessonWindow>("Preflight Input Lesson");
            w.minSize=new Vector2(740,500);w.Show();
        }
        void OnEnable()
        {
            generation++;last=null;busy=false;stale=false;
            EditorApplication.projectChanged-=MarkHistorical;EditorApplication.projectChanged+=MarkHistorical;
            Undo.undoRedoPerformed-=MarkHistorical;Undo.undoRedoPerformed+=MarkHistorical;
            EditorApplication.playModeStateChanged-=PlayChanged;EditorApplication.playModeStateChanged+=PlayChanged;
        }
        void OnDisable()
        {
            generation++;busy=false;
            EditorApplication.projectChanged-=MarkHistorical;
            Undo.undoRedoPerformed-=MarkHistorical;
            EditorApplication.playModeStateChanged-=PlayChanged;
        }
        void PlayChanged(PlayModeStateChange state)=>MarkHistorical();
        void MarkHistorical(){generation++;busy=false;if(last!=null)stale=true;Repaint();}
        void Create()
        {
            if(busy||!Stable)return;
            try
            {
                string root=HprWorkshop.InputFolder(suffix);
                if(!EditorUtility.DisplayDialog("Create optional input teaching source?",
                    "Use a disposable New-only project. This creates two new C# source files in "+root+
                    ". Unity will compile them. Their private methods are never called; one deliberately contains an unsafe legacy input call if executed. No input setting, package, scene or existing asset is changed.",
                    "Create paired scripts","Cancel"))return;
                notice="Created "+HprWorkshop.CreateInputLesson(suffix)+". After compilation, review the same name.";
                last=null;stale=false;
            }
            catch(Exception e){MarkHistorical();notice="Creation stopped: "+e.Message+". Any partial new folder is retained.";}
        }
        void BeginReview()
        {
            if(busy||!Stable)return;
            string selected=suffix;int g=++generation;busy=true;last=null;stale=false;
            EditorApplication.delayCall+=()=>{
                try
                {
                    if(this==null||g!=generation||selected!=suffix||!Stable)return;
                    var r=HprWorkshop.ReviewInputLesson(selected);
                    if(g==generation&&selected==suffix){last=r;notice=r.incomplete?"Review incomplete.":"Saved source comparison reviewed.";}
                }
                finally{if(g==generation)busy=false;if(this!=null)Repaint();}
            };
        }
        void SelectSource(string file)
        {
            if(stale||busy||!Stable||last==null||last.incomplete||!last.expectedCasesObserved)return;
            try{HprWorkshop.SelectReviewedInputSource(last,suffix,file);}
            catch(Exception e){MarkHistorical();notice=e.Message;}
        }
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Space(10);
            GUILayout.Label("Lesson 3 - Input compatibility",new GUIStyle(EditorStyles.boldLabel){fontSize=22,wordWrap=true});
            var body=new GUIStyle(EditorStyles.wordWrappedLabel){fontSize=13,wordWrap=true};
            EditorGUILayout.HelpBox("Separate optional source lesson. Requires an already configured New-only disposable project and the resolved Input System package. Never run the teaching methods. No settings or packages are changed.",MessageType.Info);
            EditorGUI.BeginDisabledGroup(!Stable||busy);
            EditorGUI.BeginChangeCheck();suffix=EditorGUILayout.TextField("Input example name",suffix);
            if(EditorGUI.EndChangeCheck()){generation++;last=null;stale=false;}
            string root="";try{root=HprWorkshop.InputFolder(suffix);}catch(ArgumentException){}
            EditorGUILayout.LabelField(string.IsNullOrEmpty(root)?"Enter a valid example name.":root,body);
            EditorGUI.BeginDisabledGroup(string.IsNullOrEmpty(root));
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Create paired scripts",GUILayout.Height(32)))Create();
            if(GUILayout.Button("Review input lesson",GUILayout.Height(32)))BeginReview();
            EditorGUILayout.EndHorizontal();EditorGUI.EndDisabledGroup();EditorGUI.EndDisabledGroup();
            EditorGUILayout.LabelField(notice,body);
            if(stale||!Stable)EditorGUILayout.HelpBox("Review is historical or the Editor is busy. Review again in stable Edit Mode.",MessageType.Warning);
            if(last!=null)
            {
                EditorGUILayout.HelpBox(last.reason,last.incomplete?MessageType.Error:last.expectedCasesObserved?MessageType.Info:MessageType.Warning);
                if(last.report!=null)
                {
                    EditorGUILayout.LabelField("Mode: "+last.report.inputHandling+" | Resolved Input System: "+last.resolvedPackageVersion,body);
                    EditorGUILayout.LabelField("Unguarded source: "+last.unguardedFindings+" findings. Guarded source: "+last.guardedFindings+" findings.",body);
                    EditorGUILayout.LabelField("Full project audit: "+last.report.result+"; "+last.report.definiteRisks+" risks, "+last.report.uncertainRisks+" reviews. Other project findings are not hidden.",body);
                }
                using(new EditorGUI.DisabledScope(stale||busy||!Stable||last.incomplete||!last.expectedCasesObserved))
                {
                    if(GUILayout.Button("Select unguarded source"))SelectSource("Unguarded.cs");
                    if(GUILayout.Button("Select guarded source"))SelectSource("Guarded.cs");
                }
            }
            EditorGUILayout.LabelField("The legacy call is found in Player-source text; a disabled preprocessor branch is excluded. This does not prove runtime input compatibility or repair the project.",body);
            if(GUILayout.Button("Open full Input Compatibility Audit"))HPR.InputReadiness.HprInputReadinessAudit.Open();
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
