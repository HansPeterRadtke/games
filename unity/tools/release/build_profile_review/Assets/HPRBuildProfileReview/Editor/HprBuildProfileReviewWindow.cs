// Original integrated Build Profile review, private evaluation. No project mutation.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using HPR.BuildSceneMatrix;
using HPR.DefineMatrix;
using UnityEditor;
using UnityEngine;
#if UNITY_6000_1_OR_NEWER
using UnityEditor.Build.Profile;
#endif
namespace HPR.BuildProfileReview
{
#if UNITY_6000_1_OR_NEWER
    public static class ProfileReview
    {
        public const int MaxScenes = 2048;
        public const int MaxReportChars = 2000000;
        public static bool Stable => !EditorApplication.isCompiling && !EditorApplication.isUpdating &&
            !EditorApplication.isPlayingOrWillChangePlaymode;
        public sealed class Profile
        {
            public HprSceneProfile Scenes;
            public DefineProfile Defines;
            public BuildTarget Target;
            internal string Identity;
        }
        public sealed class Result
        {
            public Profile Reference, Compared;
            public List<HprSceneDifference> SceneRows;
            public HprDeclaredListDelta Declared;
            public List<DefineDifference> DefineRows;
            public string Report;
            public BuildTarget ActiveTarget;
            public int SceneChanges => SceneRows.Count(r => r.Different);
            public int SceneWarnings => SceneRows.Count(r => r.Warning);
            public int SymbolChanges => DefineRows.Count(r => r.Left != r.Right);
            public bool ActiveMismatch => Reference.Scenes.Active != Compared.Scenes.Active;
            public bool ReferenceActiveTargetMismatch => ActiveTarget != BuildTarget.NoTarget && Reference.Target != ActiveTarget;
            public bool ComparedActiveTargetMismatch => ActiveTarget != BuildTarget.NoTarget && Compared.Target != ActiveTarget;
        }
        static void Require(bool okay, string message)
        { if (!okay) throw new InvalidOperationException(message); }
        static string Stamp(Profile p)
        {
            var b = new StringBuilder();
            Action<string> add = v => { v = v ?? ""; b.Append(v.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(v); };
            var s=p.Scenes;var d=p.Defines;
            add(s.Id);add(s.AssetPath);add(s.Title);add(s.Source);add(s.Active?"1":"0");
            add(s.Rows.Count.ToString(CultureInfo.InvariantCulture));
            foreach(var r in s.Rows){add(r.Guid);add(r.Path);add(r.Name);add(r.Enabled?"1":"0");add(r.Missing?"1":"0");add(r.BuildIndex.ToString(CultureInfo.InvariantCulture));}
            add(d.Symbols.Count.ToString(CultureInfo.InvariantCulture));foreach(var v in d.Symbols)add(v);
            add(d.Warnings.Count.ToString(CultureInfo.InvariantCulture));foreach(var v in d.Warnings)add(v);
            add(p.Target.ToString());
            return b.ToString();
        }
        static Profile Read(BuildProfile asset)
        {
            Require(Stable && asset != null && !EditorUtility.IsDirty(asset),
                "Choose a saved, unchanged Build Profile in stable Edit Mode.");
            string path=AssetDatabase.GetAssetPath(asset),guid=AssetDatabase.AssetPathToGUID(path);
            Require(!string.IsNullOrEmpty(path) && path.StartsWith("Assets/",StringComparison.Ordinal) &&
                path.EndsWith(".asset",StringComparison.OrdinalIgnoreCase) && guid.Length==32 &&
                guid!="00000000000000000000000000000000" &&
                AssetDatabase.GUIDToAssetPath(guid)==path && AssetDatabase.LoadAssetAtPath<BuildProfile>(path)==asset,
                "The selected profile must be an ordinary persistent project asset.");
            string source=asset.overrideGlobalScenes?"Overrides global scenes":"Inherits global scenes";
            if(!asset.overrideGlobalScenes&&asset.scenes!=null&&asset.scenes.Length>0)
                source += " — saved profile scene list ignored ("+asset.scenes.Length.ToString(CultureInfo.InvariantCulture)+" entries)";
            var s=new HprSceneProfile{Id=guid,AssetPath=path,Title=asset.name,Active=BuildProfile.GetActiveBuildProfile()==asset,Source=source};
            var d=new DefineProfile{Id=guid,Path=path,Name=asset.name,IsActive=s.Active};
            var scenes=asset.GetScenesForBuild();
            Require(scenes!=null && scenes.Length<=MaxScenes,"Scene list unavailable or exceeds the supported bound.");
            int enabled=0;
            for(int i=0;i<scenes.Length;i++)
            {
                var row=scenes[i];
                if(row==null){s.Rows.Add(new HprSceneRow{Path="(null scene entry)",Guid="",Name="",Missing=true,ListIndex=i,BuildIndex=-1});continue;}
                string rp=row.path??"",rg=row.guid.ToString();
                bool missing=string.IsNullOrEmpty(rp)||AssetDatabase.GUIDToAssetPath(rg)!=rp||
                    AssetDatabase.LoadAssetAtPath<SceneAsset>(rp)==null;
                s.Rows.Add(new HprSceneRow{Path=rp,Guid=rg,Name=Path.GetFileNameWithoutExtension(rp),Enabled=row.enabled,
                    Missing=missing,ListIndex=i,BuildIndex=row.enabled?enabled++:-1});
            }
            HprDefineMatrix.ParseDeclared(d,asset.scriptingDefines);
            if(!d.IsActive && d.Symbols.Count>0) d.Warnings.Add("Saved scripting defines are inactive because this Build Profile is not the active profile; they apply only when the profile is active.");
            if(d.IsActive && d.Symbols.Count>0)
            {
                var activeDefines=new HashSet<string>(EditorUserBuildSettings.activeScriptCompilationDefines??Array.Empty<string>(),StringComparer.Ordinal);
                foreach(var symbol in d.Symbols)
                    if(!activeDefines.Contains(symbol))
                        d.Warnings.Add("ACTIVE_PROFILE_DEFINE_DRIFT: saved profile define "+symbol+" is not present in the Editor's current activeScriptCompilationDefines; rescan after confirming the intended active build profile and target.");
            }
            Require(Stable&&!EditorUtility.IsDirty(asset)&&AssetDatabase.GetAssetPath(asset)==path&&
                AssetDatabase.AssetPathToGUID(path)==guid,"Profile changed during review.");
            var p=new Profile{Scenes=s,Defines=d,Target=asset.buildTarget};p.Identity=Stamp(p);
            Require(p.Identity.Length<=MaxReportChars,"Observed profile exceeds the report bound.");
            return p;
        }
        static string Text(Result r)
        {
            var b=new StringBuilder("HPR Build Profile Review — saved configuration observation\n");
            void Line(string x)=>b.AppendLine(x);
            Line("Reference: "+r.Reference.Scenes.Title+" | "+r.Reference.Scenes.AssetPath);
            Line("Compared: "+r.Compared.Scenes.Title+" | "+r.Compared.Scenes.AssetPath);
            if(r.Reference.Scenes.Active!=r.Compared.Scenes.Active)
                Line("ACTIVE PROFILE REVIEW | Reference active="+r.Reference.Scenes.Active.ToString()+" / Compared active="+r.Compared.Scenes.Active.ToString()+" | Comparing profiles does not activate either profile.");
            Line("Build target: "+r.Reference.Target+" / "+r.Compared.Target);
            Line("Active Editor build target: "+r.ActiveTarget);
            if(r.ReferenceActiveTargetMismatch) Line("ACTIVE BUILD TARGET DRIFT | Reference="+r.Reference.Target+" / Active="+r.ActiveTarget+" | Current Editor target differs from the reference profile target.");
            if(r.ComparedActiveTargetMismatch) Line("ACTIVE BUILD TARGET DRIFT | Compared="+r.Compared.Target+" / Active="+r.ActiveTarget+" | Current Editor target differs from the compared profile target.");
            if(r.Reference.Target!=r.Compared.Target)
                Line("BUILD TARGET DRIFT | Reference="+r.Reference.Target+" / Compared="+r.Compared.Target+" | Profiles target different platforms.");
            Line("Scene sources: "+r.Reference.Scenes.Source+" / "+r.Compared.Scenes.Source);
            Line("Enabled scenes: "+r.Reference.Scenes.EnabledCount+" / "+r.Compared.Scenes.EnabledCount);
            Line("First enabled: "+r.Reference.Scenes.First+" / "+r.Compared.Scenes.First);
            Line("Scene changes: "+r.SceneChanges+" | Scene warning rows: "+r.SceneWarnings+" | Changed declared positions: "+r.Declared.Positions.Count);
            Line("Explicit profile symbol changes: "+r.SymbolChanges);
            foreach(var x in r.SceneRows.Where(x=>x.Different||x.Warning))
                Line("SCENE | "+x.Path+" | "+x.A+" -> "+x.B+" | "+x.Issue);
            foreach(var x in r.Declared.Positions)
                Line("DECLARED POSITION "+(x.Index+1)+" | "+x.Reference+" -> "+x.Compared);
            foreach(var x in r.DefineRows.Where(x=>x.Left!=x.Right))
                Line("SYMBOL | "+x.Symbol+" | "+x.Status);
            foreach(var x in r.Reference.Defines.Warnings)Line("REFERENCE SYMBOL REVIEW | "+x);
            foreach(var x in r.Compared.Defines.Warnings)Line("COMPARED SYMBOL REVIEW | "+x);
            Line("These are observed scene lists and explicit Build Profile symbols only. Differences may be intentional. Not effective compiler defines, actual Player contents, or build certification.");
            Require(b.Length<=MaxReportChars,"Combined report exceeds supported bound.");
            return b.ToString();
        }
        public static Result Compare(BuildProfile left,BuildProfile right)
        {
            var activeTarget=EditorUserBuildSettings.activeBuildTarget;
            var a=Read(left);var b=Read(right);
            Require(a.Scenes.Id!=b.Scenes.Id,"Choose two distinct saved Build Profiles.");
            // Recheck both observations; never claim an atomic cross-file transaction.
            Require(Read(left).Identity==a.Identity&&Read(right).Identity==b.Identity&&
                EditorUserBuildSettings.activeBuildTarget==activeTarget,
                "Observed profiles or active Editor build target changed while comparing; rescan.");
            var r=new Result{Reference=a,Compared=b,ActiveTarget=activeTarget,SceneRows=HprSceneMatrix.Compare(a.Scenes,b.Scenes),
                Declared=HprSceneMatrix.CompareDeclaredLists(a.Scenes,b.Scenes),DefineRows=HprDefineMatrix.Compare(a.Defines,b.Defines)};
            r.Report=Text(r);return r;
        }
        public static bool Same(Result a,Result b)=>a!=null&&b!=null&&
            a.Reference.Identity==b.Reference.Identity&&a.Compared.Identity==b.Compared.Identity&&
            a.ActiveTarget==b.ActiveTarget;
    }
#endif
    public sealed class HprBuildProfileReviewWindow:EditorWindow
    {
#if UNITY_6000_1_OR_NEWER
        BuildProfile left,right;
        ProfileReview.Result last;
        string notice="Select two saved profiles, then compare.";
        Vector2 scroll;
        void OnEnable(){minSize=new Vector2(640,450);EditorApplication.projectChanged+=Invalidate;Undo.undoRedoPerformed+=Invalidate;EditorApplication.playModeStateChanged+=PlayChanged;}
        void OnDisable(){EditorApplication.projectChanged-=Invalidate;Undo.undoRedoPerformed-=Invalidate;EditorApplication.playModeStateChanged-=PlayChanged;last=null;}
        void PlayChanged(PlayModeStateChange ignored)=>Invalidate();
        void Invalidate(){if(last!=null){last=null;notice="Configuration may have changed. Compare again.";Repaint();}}
        void Scan(){last=null;try{last=ProfileReview.Compare(left,right);notice="Compared both observed profile configurations.";}catch(Exception e){notice=e.Message;}scroll=Vector2.zero;}
        bool Copy()
        {
            if(last==null||!ProfileReview.Stable)return false;
            try
            {
                var fresh=ProfileReview.Compare(left,right);
                if(!ProfileReview.Same(last,fresh)){Invalidate();return false;}
                EditorGUIUtility.systemCopyBuffer=last.Report;notice="Copied current combined report. Review project paths before sharing.";return true;
            }
            catch(Exception e){last=null;notice="Copy refused: "+e.Message;return false;}
        }
#endif
        [MenuItem("Tools/HPR/Build Profile Review")]
        public static HprBuildProfileReviewWindow Open(){var w=GetWindow<HprBuildProfileReviewWindow>("Build Profile Review");w.minSize=new Vector2(640,450);w.Show();return w;}
        void OnGUI()
        {
            GUILayout.Space(10);
            GUILayout.Label("Build Profile Review",new GUIStyle(EditorStyles.boldLabel){fontSize=22});
            EditorGUILayout.HelpBox("Compare two saved Build Profiles: scene lists, launch order and explicit profile scripting symbols. No profile activation, edits or build. Unity 6.1+ API required.",MessageType.Info);
#if UNITY_6000_1_OR_NEWER
            using(new EditorGUI.DisabledScope(!ProfileReview.Stable))
            {
                EditorGUI.BeginChangeCheck();
                left=(BuildProfile)EditorGUILayout.ObjectField("Reference profile",left,typeof(BuildProfile),false);
                right=(BuildProfile)EditorGUILayout.ObjectField("Compared profile",right,typeof(BuildProfile),false);
                if(EditorGUI.EndChangeCheck()){Invalidate();notice="Compare the selected profiles.";}
                if(GUILayout.Button("Compare scene lists and defines",GUILayout.Height(32)))Scan();
                using(new EditorGUI.DisabledScope(last==null))
                    if(GUILayout.Button("Copy combined local report"))Copy();
            }
            EditorGUILayout.HelpBox(notice,MessageType.None);
            if(last==null)return;
            var r=last;
            scroll=EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Label("Scene configuration",EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Reference: "+r.Reference.Scenes.Source+" | "+HprSceneMatrix.Summary(r.Reference.Scenes),EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField("Compared: "+r.Compared.Scenes.Source+" | "+HprSceneMatrix.Summary(r.Compared.Scenes),EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField("First enabled (reference / compared): "+r.Reference.Scenes.First+" / "+r.Compared.Scenes.First,EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField(r.SceneChanges+" changed scene rows · "+r.SceneWarnings+" warning rows · "+r.Declared.Positions.Count+" changed declared positions",EditorStyles.wordWrappedLabel);
            foreach(var x in r.SceneRows.Where(x=>x.Different||x.Warning).Take(40))
                EditorGUILayout.LabelField(x.Path+" | "+x.A+" → "+x.B+" "+x.Issue,EditorStyles.wordWrappedLabel);
            foreach(var x in r.Declared.Positions.Take(20))
                EditorGUILayout.LabelField("Position "+(x.Index+1)+": "+x.Reference+" → "+x.Compared,EditorStyles.wordWrappedLabel);
            GUILayout.Space(10);
            GUILayout.Label("Explicit scripting defines",EditorStyles.boldLabel);
            EditorGUILayout.LabelField(r.Reference.Defines.Symbols.Count+" reference / "+r.Compared.Defines.Symbols.Count+" compared · "+r.SymbolChanges+" changes",EditorStyles.wordWrappedLabel);
            foreach(var x in r.DefineRows.Where(x=>x.Left!=x.Right).Take(40))
                EditorGUILayout.LabelField(x.Symbol+" | "+x.Status,EditorStyles.wordWrappedLabel);
            foreach(var x in r.Reference.Defines.Warnings.Concat(r.Compared.Defines.Warnings).Take(20))
                EditorGUILayout.LabelField("Review: "+x,EditorStyles.wordWrappedLabel);
            EditorGUILayout.HelpBox("The screen shows bounded first rows. Copy contains every observed change and warning. These are configuration differences, not effective compiler symbols or Player certification. Project paths are included.",MessageType.Info);
            EditorGUILayout.EndScrollView();
#else
            EditorGUILayout.HelpBox("This Unity version cannot read Build Profiles with the required public API.",MessageType.Warning);
#endif
        }
    }
}
#endif
