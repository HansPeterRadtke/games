#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HPR.AvatarMaskPathReview
{
    public sealed class HprAvatarMaskWindow : EditorWindow
    {
        AvatarMask mask;GameObject rigRoot;AnimationClip clip;
        MaskPathReport report;
        string notice="Choose a mask asset and the exact rig root used by the animation.",filter="";
        bool busy,stale,showExact;
        int tab;
        Vector2 scroll;
        [MenuItem("Tools/HPR/Avatar Mask Path Review")]
        public static void Open()
        {
            var w=GetWindow<HprAvatarMaskWindow>("Avatar Mask Paths");w.minSize=new Vector2(700,450);w.Show();
        }
        void OnEnable(){EditorApplication.projectChanged+=MarkStale;EditorApplication.hierarchyChanged+=MarkStale;Undo.undoRedoPerformed+=MarkStale;}
        void OnDisable(){EditorApplication.projectChanged-=MarkStale;EditorApplication.hierarchyChanged-=MarkStale;Undo.undoRedoPerformed-=MarkStale;}
        void MarkStale(){if(report!=null){stale=true;Repaint();}}
        void Clear(){report=null;stale=false;tab=0;scroll=Vector2.zero;notice="Inputs changed. Run a new review.";}
        void BeginReview()
        {
            if(busy||mask==null||rigRoot==null)return;
            var m=mask;var root=rigRoot;var c=clip;busy=true;report=null;stale=false;scroll=Vector2.zero;
            notice="Reviewing visible rig paths.";
            EditorApplication.delayCall+=()=>{
                try{
                    if(this==null)return;
                    report=HprAvatarMaskReview.Scan(m,root,c,()=>EditorUtility.DisplayCancelableProgressBar(
                        "Avatar Mask Paths","Comparing exact transform paths",0.5f));
                    notice=report.incomplete?"Review incomplete.":"Review completed; inspect paths before changing a mask.";
                }finally{EditorUtility.ClearProgressBar();busy=false;if(this!=null)Repaint();}
            };
        }
        void OnGUI()
        {
            GUILayout.Space(8);GUILayout.Label("Avatar Mask Path Review",new GUIStyle(EditorStyles.boldLabel){fontSize=18});
            EditorGUILayout.LabelField("Compare the mask's listed transforms with one explicitly selected rig root and optional saved clip.",EditorStyles.wordWrappedLabel);
            EditorGUI.BeginDisabledGroup(busy);
            EditorGUI.BeginChangeCheck();
            mask=(AvatarMask)EditorGUILayout.ObjectField("Avatar Mask",mask,typeof(AvatarMask),false);
            rigRoot=(GameObject)EditorGUILayout.ObjectField("Exact rig root",rigRoot,typeof(GameObject),true);
            clip=(AnimationClip)EditorGUILayout.ObjectField("Optional clip",clip,typeof(AnimationClip),false);
            if(EditorGUI.EndChangeCheck())Clear();
            EditorGUI.BeginDisabledGroup(mask==null||rigRoot==null);
            if(GUILayout.Button("Review exact paths",GUILayout.Height(30)))BeginReview();
            EditorGUI.EndDisabledGroup();EditorGUI.EndDisabledGroup();
            if(report==null){EditorGUILayout.HelpBox(notice,MessageType.Info);return;}
            var r=report;
            GUILayout.Space(6);
            int review=r.missingActive+r.missingInactive+r.ambiguousPaths+r.duplicateMaskPaths;
            string headline=r.incomplete?"Incomplete review":review==0?"No listed mask-path discrepancy observed":
                review+(review==1?" listed mask path needs review":" listed mask paths need review");
            GUILayout.Label(headline,new GUIStyle(EditorStyles.boldLabel){fontSize=16,wordWrap=true});
            EditorGUILayout.LabelField(r.hierarchyTransforms+" visible transforms | "+r.maskRows+" mask rows | "+r.exactActive+" exact active | "+r.exactInactive+" exact inactive",EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField("Missing active: "+r.missingActive+"  |  Missing inactive: "+r.missingInactive+"  |  Ambiguous: "+r.ambiguousPaths+"  |  Duplicate mask paths: "+r.duplicateMaskPaths,EditorStyles.wordWrappedLabel);
            if(r.clipRequested)EditorGUILayout.LabelField("Clip transform bindings: "+r.transformCurveBindings+"  |  Unlisted paths: "+r.clipUnlisted+"  |  Unresolved: "+r.clipUnresolved+"  |  Other bindings excluded: "+r.excludedCurveBindings,EditorStyles.wordWrappedLabel);
            EditorGUILayout.HelpBox(r.reason,r.incomplete?MessageType.Error:review>0?MessageType.Warning:MessageType.Info);
            EditorGUILayout.HelpBox("Visible hierarchy only. Hidden optimized bones, humanoid body-part rules, importer mask effects, inherited masking, retargeting and runtime layer blending are not evaluated. Unlisted is not a blocked-curve prediction. No assets are modified.",MessageType.Info);
            if(r.humanoidClip)EditorGUILayout.HelpBox("Humanoid clip: muscle/body-part curves are outside this review.",MessageType.Warning);
            if(stale)EditorGUILayout.HelpBox("Project or hierarchy changed; run a fresh review before exporting.",MessageType.Warning);
            EditorGUI.BeginDisabledGroup(stale);
            if(GUILayout.Button("Export to a new JSON file"))
            {
                string p=EditorUtility.SaveFilePanel("Save review outside project","","avatar-mask-path-review.json","json");
                if(!string.IsNullOrEmpty(p))try{HprAvatarMaskReview.ExportNew(r,p,Directory.GetParent(Application.dataPath).FullName);notice="New report saved.";}
                    catch(Exception ex){notice="Report not written: "+ex.Message;}
            }
            EditorGUI.EndDisabledGroup();EditorGUILayout.LabelField(notice,EditorStyles.wordWrappedLabel);
            int t=GUILayout.Toolbar(tab,r.clipRequested?new[]{"Mask paths","Clip transform paths"}:new[]{"Mask paths"});
            if(t!=tab){tab=t;scroll=Vector2.zero;}if(!r.clipRequested)tab=0;
            filter=EditorGUILayout.TextField("Filter paths / status",filter);
            showExact=EditorGUILayout.ToggleLeft("Show exact matched rows too",showExact);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            var rows=tab==0?r.maskFindings:r.clipFindings;
            foreach(var row in rows.Where(x=>(showExact||!x.status.StartsWith(tab==0?"EXACT_":"CLIP_EXACT_",StringComparison.Ordinal))&&
                (string.IsNullOrEmpty(filter)||x.path.IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0||x.status.IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0)).Take(150))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label(row.status.Replace('_',' '),EditorStyles.boldLabel);
                EditorGUILayout.LabelField(row.path.Length==0?"(selected root)":row.path,EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField("Visible matches "+row.hierarchyMatches+" | Mask entries "+row.maskEntries+" | Active "+row.activeEntries+" | Clip bindings "+row.clipBindings,EditorStyles.wordWrappedLabel);
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.LabelField("First 150 matching rows shown; exported report preserves the bounded full results.",EditorStyles.miniLabel);
        }
    }
}
#endif
