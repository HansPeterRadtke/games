// First-party offline editor UI. No automatic import, network, or project edits.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace HPR.PackageLockReview
{
    public sealed class PackageLockReviewWindow:EditorWindow
    {
        SavedPair current,baseline;
        List<Finding> observations,changes;
        string notice="",currentFolder,baselineFolder;
        // An optional in-memory draft, never serialized or included in copied reports.
        string baselineDraft="";
        void OnDisable(){baselineDraft="";}
        void LoadTypedBaseline()
        {
            if(!Stable)return;
            string draft=baselineDraft;
            baselineDraft="";
            // IMGUI retains its own editing buffer while the field owns keyboard
            // focus. Clear that focus as well as our value before the next draw.
            GUIUtility.keyboardControl=0;
            EditorGUIUtility.editingTextField=false;
            Repaint();
            // Do not expand variables, resolve relative paths, or automatically open
            // another project. Use exactly the explicitly supplied folder.
            if(string.IsNullOrEmpty(draft)||draft.Length>4096||draft.Any(char.IsControl)||
                !Path.IsPathFullyQualified(draft))
            {
                ClearBaseline();ResetView();
                notice="Baseline path refused: enter an absolute saved Packages folder path.";
                return;
            }
            Scan(draft,true);
        }
        bool showChanges;int page;Vector2 scroll;
        static bool Stable=>!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&!EditorApplication.isPlayingOrWillChangePlaymode;
        [MenuItem("Tools/HPR/Package Lock Review")]
        public static void Open()
        {var w=GetWindow<PackageLockReviewWindow>("Package Lock Review");w.minSize=new Vector2(640,450);w.Show();}
        void ResetView(){page=0;scroll=Vector2.zero;}
        void Recompute(){changes=current!=null&&baseline!=null?LockReview.Compare(baseline,current):null;}
        void ClearCurrent(){current=null;currentFolder=null;observations=null;changes=null;}
        void ClearBaseline(){baseline=null;baselineFolder=null;changes=null;showChanges=false;}
        void Scan(string packages,bool asBaseline)
        {
            try
            {
                if(!Stable)throw new InvalidOperationException();
                string path=Path.GetFullPath(packages);
                var pair=SavedPackageFiles.Read(path,out var embedded);
                if(!Stable)throw new InvalidOperationException();
                if(asBaseline){baseline=pair;baselineFolder=path;}
                else {current=pair;currentFolder=path;observations=LockReview.Inspect(pair,embedded);}
                Recompute();
                notice=asBaseline?"Baseline captured from saved package files.":"Current saved package files captured.";
                ResetView();
            }
            catch(Exception)
            {
                if(asBaseline)ClearBaseline();else ClearCurrent();
                notice="Capture refused: missing, changing, linked, malformed or unsupported input, or unstable Editor state.";
                ResetView();
            }
        }
        // Re-read both observed inputs before copying. A stale capture must not
        // overwrite the clipboard, even when its visible findings look identical.
        bool TryCopy()
        {
            if(!Stable||current==null||(showChanges&&(baseline==null||changes==null)))return false;
            try
            {
                if(!SavedPackageFiles.SameCapture(current,SavedPackageFiles.Read(currentFolder,out _)))
                {ClearCurrent();notice="Current saved inputs changed. Inspect again before copying.";ResetView();return false;}
            }
            catch(Exception)
            {ClearCurrent();notice="Current saved inputs are unavailable or invalid. Inspect again before copying.";ResetView();return false;}
            if(showChanges)
            {
                try
                {
                    if(!SavedPackageFiles.SameCapture(baseline,SavedPackageFiles.Read(baselineFolder,out _)))
                    {ClearBaseline();notice="Baseline saved inputs changed. Load the baseline again before copying.";ResetView();return false;}
                }
                catch(Exception)
                {ClearBaseline();notice="Baseline saved inputs are unavailable or invalid. Load again before copying.";ResetView();return false;}
            }
            if(!Stable)return false;
            var rows=showChanges?changes:observations;
            string summary=LockReview.Summary(current,rows,showChanges?"Saved lock comparison":"Saved lock review");
            // Do not truncate silently or emit a partial report.
            if(summary.Length>2000000){notice="Summary exceeds the supported copy limit.";return false;}
            EditorGUIUtility.systemCopyBuffer=summary;
            notice="Copied redacted summary after rechecking the captured saved inputs.";
            return true;
        }
        void OnGUI()
        {
            EditorGUILayout.LabelField("HPR PACKAGE LOCK REVIEW",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Review saved package requests and recorded resolution. No package fetch, repair, security or import certification. Raw registry addresses, request strings and hashes are not displayed.",MessageType.Info);
            using(new EditorGUI.DisabledScope(!Stable))
            {
                if(GUILayout.Button("Inspect current project's Packages",GUILayout.Height(30)))
                    Scan(Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Packages"),false);
                EditorGUILayout.BeginHorizontal();
                if(GUILayout.Button("Load a saved baseline Packages folder"))
                {
                    string p=EditorUtility.OpenFolderPanel("Select saved Packages folder","","");
                    if(!string.IsNullOrEmpty(p))Scan(p,true);
                }
                using(new EditorGUI.DisabledScope(baseline==null))
                    if(GUILayout.Button("Clear baseline",GUILayout.Width(125)))
                    {ClearBaseline();notice="Baseline cleared.";ResetView();}
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.LabelField("Or paste an absolute saved Packages folder path (private)",EditorStyles.wordWrappedLabel);
                EditorGUILayout.BeginHorizontal();
                baselineDraft=EditorGUILayout.TextField(baselineDraft??"");
                using(new EditorGUI.DisabledScope(string.IsNullOrEmpty(baselineDraft)))
                    if(GUILayout.Button("Capture typed path",GUILayout.Width(145)))LoadTypedBaseline();
                EditorGUILayout.EndHorizontal();
                if(!string.IsNullOrEmpty(baselineDraft))
                    EditorGUILayout.HelpBox("The typed path is a draft only; it has not changed the captured baseline.",MessageType.Info);
            }
            if(baseline!=null)EditorGUILayout.LabelField("Baseline captured: "+baseline.DirectCount+" direct / "+baseline.LockCount+" locked");
            if(!string.IsNullOrEmpty(notice))EditorGUILayout.HelpBox(notice,MessageType.None);
            if(current==null)return;
            EditorGUILayout.LabelField("Current capture: "+current.DirectCount+" direct / "+current.LockCount+" locked");
            bool mode=EditorGUILayout.ToggleLeft("Show baseline differences",showChanges);
            if(mode!=showChanges){showChanges=mode;ResetView();}
            if(showChanges&&changes==null){EditorGUILayout.HelpBox("Capture a baseline and current pair first.",MessageType.Warning);return;}
            using(new EditorGUI.DisabledScope(!Stable))
                if(GUILayout.Button("Copy redacted local summary"))TryCopy();
            // The copy action can invalidate the capture; never dereference a cleared list.
            if(current==null)return;
            var rows=showChanges?changes:observations;
            if(rows==null)return;
            EditorGUILayout.LabelField(rows.Count+" observations (not necessarily errors)");
            int pages=Math.Max(1,(rows.Count+19)/20);page=Mathf.Clamp(page,0,pages-1);
            EditorGUILayout.BeginHorizontal();
            using(new EditorGUI.DisabledScope(page==0))if(GUILayout.Button("Previous")){page--;scroll=Vector2.zero;}
            GUILayout.Label("Page "+(page+1)+" / "+pages);
            using(new EditorGUI.DisabledScope(page+1==pages))if(GUILayout.Button("Next")){page++;scroll=Vector2.zero;}
            EditorGUILayout.EndHorizontal();
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var row in rows.Skip(page*20).Take(20))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField(row.Name+" | "+row.Code,EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(row.Detail,EditorStyles.wordWrappedLabel);
                EditorGUILayout.EndVertical();
            }
            if(rows.Count==0)EditorGUILayout.LabelField("No differences in the inspected fields.");
            EditorGUILayout.EndScrollView();
            EditorGUILayout.HelpBox("These are captured saved snapshots, not a live package status. Copy rechecks the exact observed inputs; a change requires recapture. Identical recorded fields do not prove package bytes, successful resolution or working content.",MessageType.Info);
        }
    }
}
#endif
