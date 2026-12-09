#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace HPR.MaterialAssignmentCompare
{
    public sealed class HprMaterialCompareWindow:EditorWindow
    {
        GameObject baseline,candidate;Comparison report;bool busy,stale;
        string notice="Select separate before/after hierarchies.",filter="";
        Vector2 scroll;int tab,page;
        [MenuItem("Tools/HPR/Material Assignment Compare")]
        public static void Open(){var w=GetWindow<HprMaterialCompareWindow>("Material Compare");w.minSize=new Vector2(740,480);w.Show();}
        void OnEnable(){EditorApplication.projectChanged+=Mark;EditorApplication.hierarchyChanged+=Mark;Undo.undoRedoPerformed+=Mark;}
        void OnDisable(){EditorApplication.projectChanged-=Mark;EditorApplication.hierarchyChanged-=Mark;Undo.undoRedoPerformed-=Mark;}
        void Mark(){if(report!=null){stale=true;Repaint();}}
        void BeginReview()
        {
            if(busy||baseline==null||candidate==null)return;
            var a=baseline;var b=candidate;busy=true;report=null;stale=false;page=0;tab=0;
            EditorApplication.delayCall+=()=>{try{if(this==null)return;int n=0;report=HprMaterialCompare.Compare(a,b,()=>++n%64==0&&EditorUtility.DisplayCancelableProgressBar("Material comparison","Reading selected native renderer references",0.5f));notice=report.incomplete?"Incomplete comparison.":"Comparison complete; inspect actual model appearance separately.";}finally{EditorUtility.ClearProgressBar();busy=false;if(this!=null)Repaint();}};
        }
        void OnGUI()
        {
            GUILayout.Space(8);GUILayout.Label("Material Assignment Compare",new GUIStyle(EditorStyles.boldLabel){fontSize=19});
            EditorGUILayout.LabelField("Compare persistent material slots and mesh identities in before/after hierarchies. Does not modify assets.",EditorStyles.wordWrappedLabel);
            EditorGUI.BeginDisabledGroup(busy);
            EditorGUI.BeginChangeCheck();baseline=(GameObject)EditorGUILayout.ObjectField("Before",baseline,typeof(GameObject),true);candidate=(GameObject)EditorGUILayout.ObjectField("After",candidate,typeof(GameObject),true);
            if(EditorGUI.EndChangeCheck()){report=null;stale=false;page=0;}
            EditorGUI.BeginDisabledGroup(baseline==null||candidate==null||baseline==candidate);
            if(GUILayout.Button("Compare assignments",GUILayout.Height(32)))BeginReview();
            EditorGUI.EndDisabledGroup();EditorGUI.EndDisabledGroup();
            EditorGUILayout.LabelField(notice,EditorStyles.wordWrappedLabel);
            if(report==null)return;var r=report;
            EditorGUILayout.HelpBox(r.reason,r.incomplete?MessageType.Error:MessageType.Info);
            EditorGUILayout.LabelField(r.matched+" matched | "+r.unchanged+" same observed | "+r.changed+" changed | "+r.added+" added | "+r.removed+" removed",EditorStyles.boldLabel);
            EditorGUILayout.LabelField(r.meshChanges+" mesh reference differences | "+r.materialChanges+" slot differences | "+r.candidateObservations.Count+" candidate observations",EditorStyles.wordWrappedLabel);
            if(stale)EditorGUILayout.HelpBox("Project/hierarchy changed. Run a fresh comparison.",MessageType.Warning);
            if(!r.incomplete&&!r.exportable)
                EditorGUILayout.HelpBox("Preview only. Save both selected roots in ordinary scenes or prefab assets, then compare again to export.",MessageType.Warning);
            EditorGUI.BeginDisabledGroup(stale||r.incomplete||!r.exportable||busy);
            if(GUILayout.Button("Export fresh matching report outside project"))
            {
                string p=EditorUtility.SaveFilePanel("New comparison","","material-assignment-compare.json","json");
                if(!string.IsNullOrEmpty(p))try{HprMaterialCompare.ExportNew(r,baseline,candidate,p);notice="Report saved.";}
                catch(InvalidOperationException e){stale=true;notice="Report not saved: "+e.Message;}
                catch(Exception e){notice="Report not saved: "+e.Message;}
            }
            EditorGUI.EndDisabledGroup();
            int t=GUILayout.Toolbar(tab,new[]{"Assignment differences","Candidate observations"});
            if(t!=tab){tab=t;page=0;scroll=Vector2.zero;}
            EditorGUI.BeginChangeCheck();filter=EditorGUILayout.TextField("Filter",filter);
            if(EditorGUI.EndChangeCheck()){page=0;scroll=Vector2.zero;}
            bool Match(string s)=>string.IsNullOrEmpty(filter)||(s??"").IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0;
            var rows=(tab==0?r.changes:r.candidateObservations).Where(x=>Match(x.code)||Match(x.renderer)||Match(x.detail)||Match(x.before)||Match(x.after)).ToArray();
            int total=rows.Length;page=Math.Max(0,Math.Min(page,Math.Max(0,(total-1)/50)));
            EditorGUILayout.BeginHorizontal();EditorGUI.BeginDisabledGroup(page==0);if(GUILayout.Button("Previous")){page--;scroll=Vector2.zero;}EditorGUI.EndDisabledGroup();
            GUILayout.Label(total+" matches | Page "+(page+1)+" of "+Math.Max(1,(total+49)/50));
            EditorGUI.BeginDisabledGroup((page+1)*50>=total);if(GUILayout.Button("Next")){page++;scroll=Vector2.zero;}EditorGUI.EndDisabledGroup();EditorGUILayout.EndHorizontal();
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var x in rows.Skip(page*50).Take(50))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label(x.code.Replace('_',' ')+(x.slot>=0?" — slot "+x.slot:""),EditorStyles.boldLabel);
                EditorGUILayout.LabelField(x.renderer,EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(x.detail,EditorStyles.wordWrappedLabel);
                if(!string.IsNullOrEmpty(x.before)||!string.IsNullOrEmpty(x.after)){EditorGUILayout.LabelField("Before: "+x.before,EditorStyles.wordWrappedLabel);EditorGUILayout.LabelField("After: "+x.after,EditorStyles.wordWrappedLabel);}
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
