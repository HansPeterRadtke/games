#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace HPR.SpriteThemeContract
{
    /// <summary>Review two imported sprite source sets without modifying either.</summary>
    public sealed class SpriteThemeContractWindow:EditorWindow
    {
        Object baseline,candidate;
        ThemeReport report;
        bool busy,stale;
        int page;
        string notice="Select two saved source folders or two master Sprite Atlases.",filter="";
        Vector2 scroll;
        [MenuItem("Tools/HPR/Sprite Theme Contract")]
        public static void Open()
        {
            var w=GetWindow<SpriteThemeContractWindow>("Sprite Theme");
            w.minSize=new Vector2(730,480);w.Show();
        }
        void OnEnable(){EditorApplication.projectChanged+=Mark;Undo.undoRedoPerformed+=Mark;EditorApplication.playModeStateChanged+=PlayChanged;}
        void OnDisable(){EditorApplication.projectChanged-=Mark;Undo.undoRedoPerformed-=Mark;EditorApplication.playModeStateChanged-=PlayChanged;}
        void Mark(){if(report!=null){stale=true;Repaint();}}
        void PlayChanged(PlayModeStateChange state){report=null;stale=false;page=0;notice="Run a fresh review in stable Edit Mode.";Repaint();}
        void BeginReview()
        {
            if(busy||baseline==null||candidate==null||EditorApplication.isPlayingOrWillChangePlaymode)return;
            var a=baseline;var b=candidate;busy=true;report=null;stale=false;page=0;scroll=Vector2.zero;
            EditorApplication.delayCall+=()=>{try
            {
                if(this==null)return;int n=0;report=SpriteThemeReview.Compare(a,b,()=>++n%64==0&&
                    EditorUtility.DisplayCancelableProgressBar("Sprite theme review","Reading selected imported source sprites",0.5f));
                notice=report.incomplete?"Incomplete review.":"Review complete; inspect each finding before changing assets.";
            }finally{EditorUtility.ClearProgressBar();busy=false;if(this!=null)Repaint();}};
        }
        static string Describe(SpriteSource s)=>s.path+" | "+s.name+" | "+s.width+" x "+s.height+" px, PPU "+s.pixelsPerUnit+
            ", pivot ("+s.pivotX+", "+s.pivotY+"), border ("+s.borderLeft+", "+s.borderBottom+", "+s.borderRight+", "+s.borderTop+")";
        void OnGUI()
        {
            GUILayout.Space(8);GUILayout.Label("Sprite Theme Contract",new GUIStyle(EditorStyles.boldLabel){fontSize=19});
            EditorGUILayout.LabelField("Check exact source names and layout before replacing sprites by name. Read-only; does not pack or edit atlases.",EditorStyles.wordWrappedLabel);
            EditorGUI.BeginDisabledGroup(busy||EditorApplication.isPlayingOrWillChangePlaymode);
            EditorGUI.BeginChangeCheck();
            baseline=EditorGUILayout.ObjectField("Baseline theme",baseline,typeof(Object),false);
            candidate=EditorGUILayout.ObjectField("Candidate theme",candidate,typeof(Object),false);
            if(EditorGUI.EndChangeCheck()){report=null;stale=false;page=0;}
            EditorGUI.BeginDisabledGroup(baseline==null||candidate==null||baseline==candidate);
            if(GUILayout.Button("Review theme contract",GUILayout.Height(32)))BeginReview();
            EditorGUI.EndDisabledGroup();EditorGUI.EndDisabledGroup();
            EditorGUILayout.LabelField(notice,EditorStyles.wordWrappedLabel);
            if(report==null)return;
            var r=report;
            EditorGUILayout.HelpBox(r.reason,r.incomplete?MessageType.Error:MessageType.Info);
            EditorGUILayout.LabelField(r.baseline.sprites.Count+" baseline sprites | "+r.candidate.sprites.Count+" candidate sprites | "+r.commonUniqueNames+" unique common names",EditorStyles.boldLabel);
            EditorGUILayout.LabelField(r.missingNames+" missing | "+r.addedNames+" added | "+r.ambiguousNames+" ambiguous | "+r.layoutDifferences+" layout differences | "+r.caseOnlyHints+" case hints",EditorStyles.wordWrappedLabel);
            if(stale)EditorGUILayout.HelpBox("Project changed. Review again before exporting.",MessageType.Warning);
            EditorGUI.BeginDisabledGroup(stale||r.incomplete||busy||EditorApplication.isPlayingOrWillChangePlaymode);
            if(GUILayout.Button("Export fresh matching report outside project"))
            {
                string p=EditorUtility.SaveFilePanel("New theme report","","sprite-theme-contract.json","json");
                if(!string.IsNullOrEmpty(p))try{SpriteThemeReview.ExportNew(r,baseline,candidate,p);notice="Report saved.";}
                catch(InvalidOperationException e){stale=true;notice=e.Message;}
                catch(Exception e){notice="Report not saved: "+e.Message;}
            }
            EditorGUI.EndDisabledGroup();
            EditorGUI.BeginChangeCheck();filter=EditorGUILayout.TextField("Filter findings",filter);
            if(EditorGUI.EndChangeCheck()){page=0;scroll=Vector2.zero;}
            bool Match(string s)=>string.IsNullOrEmpty(filter)||(s??"").IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0;
            var rows=r.findings.Where(x=>Match(x.code)||Match(x.name)||Match(x.detail)).ToArray();
            page=Math.Max(0,Math.Min(page,Math.Max(0,(rows.Length-1)/25)));
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(page==0);if(GUILayout.Button("Previous")){page--;scroll=Vector2.zero;}EditorGUI.EndDisabledGroup();
            GUILayout.Label(rows.Length+" findings | Page "+(page+1)+" of "+Math.Max(1,(rows.Length+24)/25));
            EditorGUI.BeginDisabledGroup((page+1)*25>=rows.Length);if(GUILayout.Button("Next")){page++;scroll=Vector2.zero;}EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var row in rows.Skip(page*25).Take(25))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label(row.code.Replace('_',' ')+" — "+row.name,EditorStyles.boldLabel);
                EditorGUILayout.LabelField(row.detail,EditorStyles.wordWrappedLabel);
                foreach(var s in row.baseline.Take(8))EditorGUILayout.LabelField("Before: "+Describe(s),EditorStyles.wordWrappedLabel);
                foreach(var s in row.candidate.Take(8))EditorGUILayout.LabelField("After: "+Describe(s),EditorStyles.wordWrappedLabel);
                if(row.baseline.Count>8||row.candidate.Count>8)EditorGUILayout.LabelField("Additional identities in the full exported report.");
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
