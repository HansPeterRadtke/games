#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace HPR.AudioPlatformContract
{
    public sealed class AudioPlatformContractWindow:EditorWindow
    {
        Object folder;
        int baseline=0,candidate=1,page;
        bool requireExplicitTarget,onlyDifferences=true,busy,stale;
        string search="",notice="Choose an audio source folder and two target platforms.";
        Vector2 scroll;
        ContractReport report;
        string[] targets=>AudioContractReview.TargetNames;
        [MenuItem("Tools/HPR/Audio Platform Contract")]
        public static void Open()
        {
            var w=GetWindow<AudioPlatformContractWindow>("Audio Platform Contract");
            w.minSize=new Vector2(740,500);w.Show();
        }
        void OnEnable(){EditorApplication.projectChanged+=Mark;Undo.undoRedoPerformed+=Mark;EditorApplication.playModeStateChanged+=PlayChanged;}
        void OnDisable(){EditorApplication.projectChanged-=Mark;Undo.undoRedoPerformed-=Mark;EditorApplication.playModeStateChanged-=PlayChanged;}
        void Mark(){if(report!=null){stale=true;Repaint();}}
        void PlayChanged(PlayModeStateChange state){report=null;stale=false;page=0;notice="Run a fresh review in stable Edit Mode.";Repaint();}
        void StartReview()
        {
            if(busy||folder==null||baseline==candidate||EditorApplication.isPlayingOrWillChangePlaymode)return;
            var f=folder;string a=targets[baseline],b=targets[candidate];bool policy=requireExplicitTarget;
            busy=true;report=null;page=0;stale=false;scroll=Vector2.zero;
            EditorApplication.delayCall+=()=>{try
            {
                if(this==null)return;int n=0;
                report=AudioContractReview.Review(f,a,b,policy,()=>++n%32==0&&
                    EditorUtility.DisplayCancelableProgressBar("Audio Platform Contract","Reading saved audio import settings",0.5f));
                notice=report.incomplete?"Incomplete review; do not infer missing issues.":"Review complete. Differences may be intentional.";
            }finally{EditorUtility.ClearProgressBar();busy=false;if(this!=null)Repaint();}};
        }
        static string Describe(TargetSettings s)
        {
            string rate=s.sampleRateSetting=="OverrideSampleRate"?s.sampleRateOverride+" Hz":s.sampleRateSetting;
            return (s.explicitOverride?"Explicit override":"Inherited / translated default")+" | "+s.loadType+" | "+s.compressionFormat+
                " | "+rate+" | quality "+s.quality.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture)+
                " | preload "+(s.preloadAudioData?"on":"off");
        }
        void OnGUI()
        {
            GUILayout.Space(8);
            GUILayout.Label("Audio Platform Contract",new GUIStyle(EditorStyles.boldLabel){fontSize=19});
            EditorGUILayout.LabelField("Compare saved source import settings for two build targets. Read-only; no target switch, reimport or performance estimate.",EditorStyles.wordWrappedLabel);
            EditorGUI.BeginDisabledGroup(busy||EditorApplication.isPlayingOrWillChangePlaymode);
            EditorGUI.BeginChangeCheck();
            folder=EditorGUILayout.ObjectField("Audio folder",folder,typeof(DefaultAsset),false);
            baseline=EditorGUILayout.Popup("Baseline platform",baseline,targets);
            candidate=EditorGUILayout.Popup("Candidate platform",candidate,targets);
            requireExplicitTarget=EditorGUILayout.ToggleLeft("Require explicit candidate override (optional team policy)",requireExplicitTarget);
            if(EditorGUI.EndChangeCheck()){report=null;stale=false;page=0;}
            EditorGUI.BeginDisabledGroup(folder==null||baseline==candidate);
            if(GUILayout.Button("Review target settings",GUILayout.Height(32)))StartReview();
            EditorGUI.EndDisabledGroup();EditorGUI.EndDisabledGroup();
            EditorGUILayout.LabelField(notice,EditorStyles.wordWrappedLabel);
            if(report==null)return;var r=report;
            EditorGUILayout.HelpBox(r.reason,r.incomplete?MessageType.Error:MessageType.Info);
            EditorGUILayout.LabelField(r.compared+" compared | "+r.settingsDiffer+" settings differ | "+r.explicitnessDiffers+" override status differs | "+r.targetOverrideMissing+" policy missing",EditorStyles.boldLabel);
            if(stale)EditorGUILayout.HelpBox("Project changed. Review again before exporting.",MessageType.Warning);
            EditorGUI.BeginDisabledGroup(stale||busy||r.incomplete||EditorApplication.isPlayingOrWillChangePlaymode);
            if(GUILayout.Button("Export fresh matching report outside project"))
            {
                var path=EditorUtility.SaveFilePanel("New audio contract report","","audio-platform-contract.json","json");
                if(!string.IsNullOrEmpty(path))try{AudioContractReview.ExportNew(r,folder,targets[baseline],targets[candidate],requireExplicitTarget,path);notice="Report saved.";}
                catch(InvalidOperationException e){stale=true;notice=e.Message;}
                catch(Exception e){notice="Report not saved: "+e.Message;}
            }
            EditorGUI.EndDisabledGroup();
            EditorGUI.BeginChangeCheck();onlyDifferences=EditorGUILayout.ToggleLeft("Show differences and optional policy findings only",onlyDifferences);
            search=EditorGUILayout.TextField("Filter paths / fields",search);
            if(EditorGUI.EndChangeCheck()){page=0;scroll=Vector2.zero;}
            var rows=r.clips.Where(x=>(!onlyDifferences||x.differences.Count>0||x.baseline.explicitOverride!=x.candidate.explicitOverride||x.targetOverrideMissing)&&
                (string.IsNullOrEmpty(search)||x.path.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0||x.differences.Any(d=>d.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0))).ToArray();
            page=Math.Max(0,Math.Min(page,Math.Max(0,(rows.Length-1)/20)));
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(page==0);if(GUILayout.Button("Previous")){page--;scroll=Vector2.zero;}EditorGUI.EndDisabledGroup();
            GUILayout.Label(rows.Length+" clips | Page "+(page+1)+" of "+Math.Max(1,(rows.Length+19)/20));
            EditorGUI.BeginDisabledGroup((page+1)*20>=rows.Length);if(GUILayout.Button("Next")){page++;scroll=Vector2.zero;}EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var row in rows.Skip(page*20).Take(20))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label(row.path,EditorStyles.boldLabel);
                EditorGUILayout.LabelField(r.baselineTarget+": "+Describe(row.baseline),EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(r.candidateTarget+": "+Describe(row.candidate),EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField("Configured differences: "+(row.differences.Count==0?"none":string.Join(", ",row.differences)),EditorStyles.wordWrappedLabel);
                if(row.baseline.explicitOverride!=row.candidate.explicitOverride)EditorGUILayout.LabelField("Override status differs; inheritance may be intentional.");
                if(row.targetOverrideMissing)EditorGUILayout.HelpBox("Candidate has no explicit override (selected team policy).",MessageType.Warning);
                EditorGUILayout.LabelField("Global: mono "+row.forceToMono+", ambisonic "+row.ambisonic+", background load "+row.loadInBackground);
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
