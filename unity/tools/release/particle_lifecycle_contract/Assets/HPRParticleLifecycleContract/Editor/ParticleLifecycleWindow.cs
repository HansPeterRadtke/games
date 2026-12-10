#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HPR.ParticleLifecycleContract
{
    public sealed class ParticleLifecycleWindow:EditorWindow
    {
        GameObject prefab;
        bool naturalFinish=true,preserveObjects=true,rootCallback,onlyFlagged=true,busy,stale;
        string search="",notice="Choose a saved regular prefab and the intended lifecycle policy.";
        int page,view;Vector2 scroll;LifecycleReport report;
        [MenuItem("Tools/HPR/Particle Lifecycle Contract")]
        public static void Open()
        {var w=GetWindow<ParticleLifecycleWindow>("Particle Lifecycle Contract");w.minSize=new Vector2(740,520);w.Show();}
        void OnEnable(){EditorApplication.projectChanged+=Mark;Undo.undoRedoPerformed+=Mark;EditorApplication.playModeStateChanged+=PlayChanged;}
        void OnDisable(){EditorApplication.projectChanged-=Mark;Undo.undoRedoPerformed-=Mark;EditorApplication.playModeStateChanged-=PlayChanged;}
        void Mark(){if(report!=null){stale=true;Repaint();}}
        void PlayChanged(PlayModeStateChange state){report=null;stale=false;page=0;notice="Run a fresh review in stable Edit Mode.";Repaint();}
        void StartReview()
        {
            if(busy||prefab==null||EditorApplication.isPlayingOrWillChangePlaymode)return;
            var p=prefab;bool a=naturalFinish,b=preserveObjects,c=rootCallback;
            busy=true;report=null;page=0;stale=false;scroll=Vector2.zero;
            EditorApplication.delayCall+=()=>{try
            {
                if(this==null)return;int n=0;
                report=LifecycleReview.Review(p,a,b,c,()=>++n%32==0&&EditorUtility.DisplayCancelableProgressBar("Particle Lifecycle Contract","Reading saved prefab settings",.5f));
                notice=report.incomplete?"Incomplete review; do not infer missing issues.":"Review complete. Findings refer to selected policies and configuration.";
            }finally{EditorUtility.ClearProgressBar();busy=false;if(this!=null)Repaint();}};
        }
        bool Matches(string path,System.Collections.Generic.List<string> codes)
        {return string.IsNullOrEmpty(search)||path.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0||codes.Any(x=>x.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0);}
        void OnGUI()
        {
            GUILayout.Space(8);
            GUILayout.Label("Particle Lifecycle Contract",new GUIStyle(EditorStyles.boldLabel){fontSize=21});
            EditorGUILayout.LabelField("Review saved particle prefab configuration before integrating an effect or returning it to a pool. No simulation or asset changes.",EditorStyles.wordWrappedLabel);
            EditorGUI.BeginDisabledGroup(busy||EditorApplication.isPlayingOrWillChangePlaymode);
            EditorGUI.BeginChangeCheck();
            prefab=(GameObject)EditorGUILayout.ObjectField("Saved prefab",prefab,typeof(GameObject),false);
            naturalFinish=EditorGUILayout.ToggleLeft("Expect natural finish without an explicit Stop",naturalFinish);
            preserveObjects=EditorGUILayout.ToggleLeft("Preserve objects for reuse (no Destroy stop action)",preserveObjects);
            rootCallback=EditorGUILayout.ToggleLeft("Expect callback configured on the prefab root (not callback execution)",rootCallback);
            if(EditorGUI.EndChangeCheck()){report=null;stale=false;page=0;}
            EditorGUI.BeginDisabledGroup(prefab==null);
            if(GUILayout.Button("Review saved lifecycle",GUILayout.Height(32)))StartReview();
            EditorGUI.EndDisabledGroup();EditorGUI.EndDisabledGroup();
            EditorGUILayout.LabelField(notice,EditorStyles.wordWrappedLabel);
            if(report==null)return;var r=report;
            EditorGUILayout.HelpBox(r.reason,r.incomplete?MessageType.Error:MessageType.Info);
            EditorGUILayout.LabelField(r.emitterCount+" emitters ("+r.activeEmitters+" active hierarchy) | "+r.flaggedEmitters+" flagged | "+r.edgeCount+" sub-emitter entries | "+r.flaggedEdges+" flagged",EditorStyles.boldLabel);
            foreach(string x in r.rootFindings)EditorGUILayout.HelpBox(x.Replace('_',' '),MessageType.Warning);
            if(stale)EditorGUILayout.HelpBox("Project changed. Review again before exporting.",MessageType.Warning);
            EditorGUI.BeginDisabledGroup(stale||busy||r.incomplete||EditorApplication.isPlayingOrWillChangePlaymode);
            if(GUILayout.Button("Export fresh matching report outside project"))
            {
                var path=EditorUtility.SaveFilePanel("New particle lifecycle report","","particle-lifecycle.json","json");
                if(!string.IsNullOrEmpty(path))try{LifecycleReview.ExportNew(r,prefab,naturalFinish,preserveObjects,rootCallback,path);notice="Report saved.";}
                catch(InvalidOperationException e){stale=true;notice=e.Message;}catch(Exception e){notice="Report not saved: "+e.Message;}
            }
            EditorGUI.EndDisabledGroup();
            EditorGUI.BeginChangeCheck();
            view=GUILayout.Toolbar(view,new[]{"Emitters","Sub-emitter references"});
            onlyFlagged=EditorGUILayout.ToggleLeft("Show flagged entries only",onlyFlagged);
            search=EditorGUILayout.TextField("Filter names / findings",search);
            if(EditorGUI.EndChangeCheck()){page=0;scroll=Vector2.zero;}
            var rows=r.emitters.Where(x=>(!onlyFlagged||x.findings.Count>0)&&Matches(x.path,x.findings)).ToArray();
            var edges=r.edges.Where(x=>(!onlyFlagged||x.findings.Count>0)&&Matches(x.sourcePath+" "+x.targetPath,x.findings)).ToArray();
            int count=view==0?rows.Length:edges.Length;page=Math.Max(0,Math.Min(page,Math.Max(0,(count-1)/16)));
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(page==0);if(GUILayout.Button("Previous")){page--;scroll=Vector2.zero;}EditorGUI.EndDisabledGroup();
            GUILayout.Label(count+" entries | Page "+(page+1)+" of "+Math.Max(1,(count+15)/16));
            EditorGUI.BeginDisabledGroup((page+1)*16>=count);if(GUILayout.Button("Next")){page++;scroll=Vector2.zero;}EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
            scroll=EditorGUILayout.BeginScrollView(scroll);
            if(view==0)foreach(var x in rows.Skip(page*16).Take(16))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label(x.path,EditorStyles.boldLabel);
                EditorGUILayout.LabelField((x.enabledHierarchy?"Active hierarchy":"Inactive hierarchy")+" | Loop "+x.loop+" | Stop "+x.stopAction+" | Culling "+x.cullingMode+" | Ring "+x.ringBufferMode,EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField("Duration "+x.duration.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture)+"s | Simulation speed "+x.simulationSpeed+" | Bursts "+x.burstCount+" | Play on awake "+x.playOnAwake,EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField("Findings: "+(x.findings.Count==0?"none for selected policies":string.Join(", ",x.findings.Select(f=>f.Replace('_',' ')))),EditorStyles.wordWrappedLabel);
                EditorGUILayout.EndVertical();
            }
            else foreach(var x in edges.Skip(page*16).Take(16))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label(x.sourcePath+" / Entry "+(x.index+1),EditorStyles.boldLabel);
                EditorGUILayout.LabelField(x.eventType+" | "+x.scope+" | Module "+(x.moduleEnabled?"enabled":"disabled")+" | Probability "+x.probability,EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField("Target: "+(x.targetPath??"(none)"),EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField("Findings: "+(x.findings.Count==0?"none observed":string.Join(", ",x.findings.Select(f=>f.Replace('_',' ')))),EditorStyles.wordWrappedLabel);
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
