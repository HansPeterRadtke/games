#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace HPR.LodGroupReview
{
    public sealed class HprLodGroupWindow:EditorWindow
    {
        GameObject root;LodReport report;bool busy,stale;
        string notice="Select one exact hierarchy or prefab asset.",filter="";
        Vector2 scroll;int tab,page;
        [MenuItem("Tools/HPR/LOD Group Assignment Review")]
        public static void Open(){var w=GetWindow<HprLodGroupWindow>("LOD Assignments");w.minSize=new Vector2(740,480);w.Show();}
        void OnEnable(){EditorApplication.projectChanged+=Mark;EditorApplication.hierarchyChanged+=Mark;Undo.undoRedoPerformed+=Mark;}
        void OnDisable(){EditorApplication.projectChanged-=Mark;EditorApplication.hierarchyChanged-=Mark;Undo.undoRedoPerformed-=Mark;}
        void Mark(){if(report!=null){stale=true;Repaint();}}
        void BeginReview()
        {
            if(busy||root==null)return;
            var target=root;busy=true;report=null;stale=false;page=0;tab=0;
            EditorApplication.delayCall+=()=>{try{if(this==null)return;int n=0;report=HprLodGroupReview.Scan(target,()=>++n%64==0&&EditorUtility.DisplayCancelableProgressBar("LOD assignment review","Reading selected native hierarchy",0.5f));notice=report.incomplete?"Incomplete review.":"Review complete; verify actual runtime visibility separately.";}finally{EditorUtility.ClearProgressBar();busy=false;if(this!=null)Repaint();}};
        }
        void OnGUI()
        {
            GUILayout.Space(8);GUILayout.Label("LOD Group Assignment Review",new GUIStyle(EditorStyles.boldLabel){fontSize=20});
            EditorGUILayout.LabelField("Find explicit renderer membership problems without changing meshes, LODs or project settings.",EditorStyles.wordWrappedLabel);
            EditorGUI.BeginDisabledGroup(busy);
            EditorGUI.BeginChangeCheck();root=(GameObject)EditorGUILayout.ObjectField("Selected hierarchy",root,typeof(GameObject),true);
            if(EditorGUI.EndChangeCheck()){report=null;stale=false;page=0;}
            EditorGUI.BeginDisabledGroup(root==null);
            if(GUILayout.Button("Review assignments",GUILayout.Height(32)))BeginReview();
            EditorGUI.EndDisabledGroup();EditorGUI.EndDisabledGroup();
            EditorGUILayout.LabelField(notice,EditorStyles.wordWrappedLabel);
            if(report==null)return;var r=report;
            EditorGUILayout.HelpBox(r.reason,r.incomplete?MessageType.Error:MessageType.Info);
            EditorGUILayout.LabelField(r.groups+" groups | "+r.levels+" levels | "+r.renderers+" renderers | "+r.slots+" slots",EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Shared across groups: "+r.sharedAcrossGroups+" | Unassigned near group: "+r.unassignedNearest+" | Missing slots: "+r.missingSlots+" | Outside root: "+r.outsideRootSlots,EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField("Current quality: "+r.qualityName+" | LOD Bias: "+r.lodBias.ToString("0.###")+" | Maximum LOD level: "+r.maximumLodLevel,EditorStyles.wordWrappedLabel);
            if(stale)EditorGUILayout.HelpBox("Project/hierarchy changed. Run a fresh review.",MessageType.Warning);
            EditorGUI.BeginDisabledGroup(stale||r.incomplete||busy);
            if(GUILayout.Button("Export fresh matching review outside project"))
            {
                string p=EditorUtility.SaveFilePanel("New review","","lod-assignment-review.json","json");
                if(!string.IsNullOrEmpty(p))try{HprLodGroupReview.ExportNew(r,root,p);notice="Report saved.";}
                catch(Exception e){notice="Report not saved: "+e.Message;}
            }
            EditorGUI.EndDisabledGroup();
            int t=GUILayout.Toolbar(tab,new[]{"Findings","Group levels"});
            if(t!=tab){tab=t;page=0;scroll=Vector2.zero;}
            EditorGUI.BeginChangeCheck();filter=EditorGUILayout.TextField("Filter",filter);
            if(EditorGUI.EndChangeCheck()){page=0;scroll=Vector2.zero;}
            bool Match(string s)=>string.IsNullOrEmpty(filter)||(s??"").IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0;
            var findings=r.findings.Where(x=>Match(x.code)||Match(x.groupLabel)||Match(x.rendererLabel)||Match(x.detail)).ToArray();
            var groups=r.groupRows.Where(x=>Match(x.label)||Match(x.fadeMode)).ToArray();
            int total=tab==0?findings.Length:groups.Length;
            page=Math.Max(0,Math.Min(page,Math.Max(0,(total-1)/50)));
            EditorGUILayout.BeginHorizontal();EditorGUI.BeginDisabledGroup(page==0);if(GUILayout.Button("Previous")){page--;scroll=Vector2.zero;}EditorGUI.EndDisabledGroup();
            GUILayout.Label(total+" matches | Page "+(page+1)+" of "+Math.Max(1,(total+49)/50));
            EditorGUI.BeginDisabledGroup((page+1)*50>=total);if(GUILayout.Button("Next")){page++;scroll=Vector2.zero;}EditorGUI.EndDisabledGroup();EditorGUILayout.EndHorizontal();
            scroll=EditorGUILayout.BeginScrollView(scroll);
            if(tab==0)foreach(var x in findings.Skip(page*50).Take(50))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label(x.code.Replace('_',' ')+(x.level>=0?" — LOD "+x.level:""),EditorStyles.boldLabel);
                EditorGUILayout.LabelField(x.groupLabel+(string.IsNullOrEmpty(x.rendererLabel)?"":" → "+x.rendererLabel),EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(x.detail,EditorStyles.wordWrappedLabel);EditorGUILayout.EndVertical();
            }
            else foreach(var g in groups.Skip(page*50).Take(50))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                GUILayout.Label(g.label,EditorStyles.boldLabel);EditorGUILayout.LabelField("Size "+g.size.ToString("0.###")+" | "+g.fadeMode+" | "+(g.enabled&&g.active?"Locally active":"Locally inactive"));
                foreach(var l in g.levels)EditorGUILayout.LabelField("LOD "+l.index+" | Screen threshold "+(100*l.transitionHeight).ToString("0.##")+"% | "+l.distinctRenderers+" distinct / "+l.slots+" slots | Fade "+l.fadeWidth.ToString("0.##"),EditorStyles.wordWrappedLabel);
                EditorGUILayout.EndVertical();
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
