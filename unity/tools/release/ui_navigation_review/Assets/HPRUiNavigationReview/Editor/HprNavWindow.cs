#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HPR.UiNavigationReview
{
    public sealed class HprNavWindow:EditorWindow
    {
        GameObject menuRoot;Component entry;
        NavReport report;
        string notice="Select one menu hierarchy and optionally an exact Selectable component as its entry.",filter="";
        bool busy,stale,showUnassigned,showOrdinary;
        int tab,page;
        Vector2 scroll;
        [MenuItem("Tools/HPR/UI Navigation Review")]
        public static void Open()
        {
            var w=GetWindow<HprNavWindow>("UI Navigation");w.minSize=new Vector2(740,480);w.Show();
        }
        void OnEnable(){EditorApplication.projectChanged+=MarkStale;EditorApplication.hierarchyChanged+=MarkStale;Undo.undoRedoPerformed+=MarkStale;}
        void OnDisable(){EditorApplication.projectChanged-=MarkStale;EditorApplication.hierarchyChanged-=MarkStale;Undo.undoRedoPerformed-=MarkStale;}
        void MarkStale(){if(report!=null){stale=true;Repaint();}}
        void Clear(){report=null;stale=false;page=0;tab=0;scroll=Vector2.zero;notice="Inputs changed. Run a fresh review.";}
        void BeginReview()
        {
            if(busy||menuRoot==null)return;
            var root=menuRoot;var start=entry;busy=true;report=null;stale=false;page=0;tab=0;scroll=Vector2.zero;
            notice="Reading saved/current Selectable fields.";
            EditorApplication.delayCall+=()=>{
                try{
                    if(this==null)return;
                    int count=0;report=HprNavReview.Scan(root,start,()=> (++count%64==0)&&EditorUtility.DisplayCancelableProgressBar(
                        "UI Navigation Review","Reading explicit directional fields",0.5f));
                    notice=report.incomplete?"Review incomplete.":"Review completed. Verify actual navigation in Play Mode.";
                }finally{EditorUtility.ClearProgressBar();busy=false;if(this!=null)Repaint();}
            };
        }
        void OnGUI()
        {
            GUILayout.Space(8);GUILayout.Label("UI Navigation Review",new GUIStyle(EditorStyles.boldLabel){fontSize=18});
            EditorGUILayout.LabelField("Inspect explicit links in one selected uGUI menu. No links or project settings are changed.",EditorStyles.wordWrappedLabel);
            EditorGUI.BeginDisabledGroup(busy);
            EditorGUI.BeginChangeCheck();
            menuRoot=(GameObject)EditorGUILayout.ObjectField("Menu root",menuRoot,typeof(GameObject),true);
            entry=(Component)EditorGUILayout.ObjectField("Optional entry component",entry,typeof(Component),true);
            if(EditorGUI.EndChangeCheck())Clear();
            EditorGUI.BeginDisabledGroup(menuRoot==null);
            if(GUILayout.Button("Review explicit navigation",GUILayout.Height(30)))BeginReview();
            EditorGUI.EndDisabledGroup();EditorGUI.EndDisabledGroup();
            if(report==null){EditorGUILayout.HelpBox(notice,MessageType.Info);return;}
            var r=report;
            GUILayout.Space(6);
            GUILayout.Label(r.incomplete?"Incomplete review":"Explicit link review",new GUIStyle(EditorStyles.boldLabel){fontSize=16});
            EditorGUILayout.LabelField(r.nodes+" Selectables | "+r.explicitNodes+" explicit | "+r.otherNodes+" other modes | "+r.explicitEdges+" directional fields",EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField("Outside: "+r.outsideEdges+" | Unresolved: "+r.suspectReferences+" | Inactive: "+r.inactiveEdges+" | Disabled: "+r.disabledEdges+" | Non-interactable: "+r.localNonInteractableEdges,EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField("Unassigned: "+r.emptyEdges+" | Self: "+r.selfEdges+" | Uncertain: "+r.uncertainEdges+" | Target mode None: "+r.noneTargetEdges,EditorStyles.wordWrappedLabel);
            if(r.entryRequested&&r.entryValid)
                EditorGUILayout.LabelField("Entry: "+r.reachableNodes+" explicit-path nodes | "+r.withoutExplicitPath+" without explicit path | "+(r.reachableFrontier?"Other routes unknown":"No observed automatic/outside/uncertain frontier"),EditorStyles.wordWrappedLabel);
            EditorGUILayout.HelpBox(r.reason,r.incomplete?MessageType.Error:MessageType.Info);
            if(r.hasCanvasGroups)EditorGUILayout.HelpBox("CanvasGroup context exists. These links are not assumed interactable.",MessageType.Warning);
            if(stale)EditorGUILayout.HelpBox("Project or hierarchy changed; run a fresh review before export.",MessageType.Warning);
            EditorGUI.BeginDisabledGroup(stale||busy||r.incomplete);
            if(GUILayout.Button("Export to a new JSON file"))
            {
                string p=EditorUtility.SaveFilePanel("Save review outside project","","ui-navigation-review.json","json");
                if(!string.IsNullOrEmpty(p))try{HprNavReview.ExportNew(r,menuRoot,entry,p);notice="New report saved.";}
                    catch(InvalidOperationException ex){stale=true;notice="Report not written: "+ex.Message;}
                    catch(Exception ex){notice="Report not written: "+ex.Message;}
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.LabelField(notice,EditorStyles.wordWrappedLabel);
            int next=GUILayout.Toolbar(tab,r.entryRequested?new[]{"Directional fields","Entry paths"}:new[]{"Directional fields"});
            if(next!=tab){tab=next;page=0;scroll=Vector2.zero;}
            EditorGUI.BeginChangeCheck();
            filter=EditorGUILayout.TextField("Filter",filter);
            if(tab==0)
            {
                showUnassigned=EditorGUILayout.ToggleLeft("Show unassigned fields",showUnassigned);
                showOrdinary=EditorGUILayout.ToggleLeft("Show ordinary explicit links",showOrdinary);
            }
            if(EditorGUI.EndChangeCheck()){page=0;scroll=Vector2.zero;}
            bool Match(string value)=>string.IsNullOrEmpty(filter)||(value??"").IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0;
            var fields=r.findings.Where(x=>(showUnassigned||x.status!="UNASSIGNED")&&(showOrdinary||x.status!="EXPLICIT_LINK")&&
                (Match(x.sourceLabel)||Match(x.targetLabel)||Match(x.status)||Match(x.direction))).ToArray();
            var reach=r.reachability.Where(x=>Match(x.label)||Match(x.status)).ToArray();
            int total=tab==0?fields.Length:reach.Length;
            page=Math.Max(0,Math.Min(page,Math.Max(0,(total-1)/100)));
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(page==0);if(GUILayout.Button("Previous")){page--;scroll=Vector2.zero;}EditorGUI.EndDisabledGroup();
            GUILayout.Label(total+" matching rows | Page "+(page+1)+" of "+Math.Max(1,(total+99)/100));
            EditorGUI.BeginDisabledGroup((page+1)*100>=total);if(GUILayout.Button("Next")){page++;scroll=Vector2.zero;}EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
            scroll=EditorGUILayout.BeginScrollView(scroll);
            if(tab==0)
                foreach(var row in fields.Skip(page*100).Take(100)){
                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    GUILayout.Label(row.status.Replace('_',' ')+" — "+row.direction,EditorStyles.boldLabel);
                    EditorGUILayout.LabelField(row.sourceLabel+"  →  "+(string.IsNullOrEmpty(row.targetLabel)?"(none)":row.targetLabel),EditorStyles.wordWrappedLabel);
                    EditorGUILayout.EndVertical();
                }
            else foreach(var row in reach.Skip(page*100).Take(100)){
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label(row.status.Replace('_',' '),EditorStyles.boldLabel);
                EditorGUILayout.LabelField(row.label,EditorStyles.wordWrappedLabel);
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
