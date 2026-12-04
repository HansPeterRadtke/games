// First-party offline editor UI. No automatic import, network, or project edits.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
namespace HPR.PackageLockReview
{
    public sealed class PackageLockReviewWindow:EditorWindow
    {
        SavedPair current,baseline;
        List<Finding> observations,changes;
        string notice="";bool showChanges;int page;Vector2 scroll;
        [MenuItem("Tools/HPR/Package Lock Review")]
        public static void Open()
        {var w=GetWindow<PackageLockReviewWindow>("Package Lock Review");w.minSize=new Vector2(640,420);w.Show();}
        void ResetView(){page=0;scroll=Vector2.zero;}
        void Scan(string packages,bool asBaseline)
        {
            try
            {
                if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException();
                Dictionary<string,string> embedded;
                var pair=SavedPackageFiles.Read(packages,out embedded);
                if(asBaseline){baseline=pair;}
                else {current=pair;observations=LockReview.Inspect(pair,embedded);}
                changes=current!=null&&baseline!=null?LockReview.Compare(baseline,current):null;
                notice=asBaseline?"Baseline loaded from saved package files.":"Current saved package files captured.";
                ResetView();
            }
            catch(Exception)
            {
                // Refuse to show a stale comparison as a fresh result.
                if(asBaseline)baseline=null;else{current=null;observations=null;}
                changes=null;notice="Capture refused: missing, changing, linked, malformed or unsupported input, or unstable Editor state.";
                ResetView();
            }
        }
        void OnGUI()
        {
            EditorGUILayout.LabelField("HPR PACKAGE LOCK REVIEW",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Review saved package requests and recorded resolution. No package fetch, repair, security or import certification. Raw registry addresses, request strings and hashes are not displayed.",MessageType.Info);
            if(GUILayout.Button("Inspect current project's Packages",GUILayout.Height(30)))
                Scan(Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Packages"),false);
            if(GUILayout.Button("Load a saved baseline Packages folder"))
            {
                string p=EditorUtility.OpenFolderPanel("Select saved Packages folder","","");
                if(!string.IsNullOrEmpty(p))Scan(p,true);
            }
            if(baseline!=null)EditorGUILayout.LabelField("Baseline captured: "+baseline.DirectCount+" direct / "+baseline.LockCount+" locked");
            if(!string.IsNullOrEmpty(notice))EditorGUILayout.HelpBox(notice,MessageType.None);
            if(current==null)return;
            EditorGUILayout.LabelField("Current: "+current.DirectCount+" direct / "+current.LockCount+" locked");
            bool mode=EditorGUILayout.ToggleLeft("Show baseline differences",showChanges);
            if(mode!=showChanges){showChanges=mode;ResetView();}
            if(showChanges&&changes==null){EditorGUILayout.HelpBox("Capture a baseline and current pair first.",MessageType.Warning);return;}
            var rows=showChanges?changes:observations;
            if(GUILayout.Button("Copy redacted local summary"))
                EditorGUIUtility.systemCopyBuffer=LockReview.Summary(current,rows,showChanges?"Saved lock comparison":"Saved lock review");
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
            EditorGUILayout.HelpBox("A saved lock may be stale. Re-inspect after changes. Identical recorded fields do not prove package bytes, successful resolution or working content.",MessageType.Info);
        }
    }
}
#endif
