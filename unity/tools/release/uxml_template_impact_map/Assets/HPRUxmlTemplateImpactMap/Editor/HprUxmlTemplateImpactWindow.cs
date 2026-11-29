// Original private, Editor-only UXML actual-use dependency and impact viewer.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HPR.UxmlTemplateImpact
{
    public sealed class TemplateImpactWindow : EditorWindow
    {
        private TemplateImpactReport report;
        private Vector2 scroll;
        private bool showWarnings = true;
        private bool showImpact = true;
        private string selectedTemplatePath;
        private string info = "No scan yet. Inspect used UXML templates without repairs.";

        [MenuItem("Tools/HPR/UI Toolkit Template Dependency Impact")]
        public static TemplateImpactWindow Open()
        {
            var window=GetWindow<TemplateImpactWindow>("UXML Template Impact");
            window.minSize=new Vector2(820,500);
            window.Show();
            return window;
        }
        private static void RequireUnlinkedFolder(string folder)
        {
            var d=new DirectoryInfo(folder);
            while(d!=null)
            {
                if(!d.Exists || (d.Attributes & FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Reports must be placed in an existing ordinary unlinked directory.");
                d=d.Parent;
            }
        }
        public static void ExportFreshJson(string file,TemplateImpactReport result)
        {
            if(result==null || result.status=="NOT_RUN" ||
                string.IsNullOrWhiteSpace(file) || !Path.IsPathRooted(file) ||
                !file.EndsWith(".json",StringComparison.OrdinalIgnoreCase))
                throw new IOException("Run a scan and select a new absolute JSON output filename.");
            string dest=Path.GetFullPath(file);
            string project=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
            RequireUnlinkedFolder(project);
            RequireUnlinkedFolder(Path.GetDirectoryName(dest));
            if(dest.Equals(project,StringComparison.OrdinalIgnoreCase) ||
                dest.StartsWith(project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Reports must be outside the Unity project and not linked back into it.");
            byte[] body=new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(result,true));
            if(body.Length>4*1024*1024) throw new IOException("Report exceeds four-megabyte bound.");
            using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                output.Write(body,0,body.Length);
        }
        private void ScanNow()
        {
            try
            {
                report=TemplateImpactScanner.Scan(Application.dataPath,
                    guid=>AssetDatabase.GUIDToAssetPath(guid),
                    count=>EditorUtility.DisplayCancelableProgressBar(
                        "HPR UXML Template Impact", "Inspecting saved UXML documents: "+count,
                        (float)count/Math.Max(1,TemplateImpactScanner.MaximumUxml)),
                    Application.unityVersion);
                selectedTemplatePath = null;
                info="Scan result: "+report.status;
            }
            catch(Exception e)
            {
                report=new TemplateImpactReport {status="INCOMPLETE",incomplete=true,
                    unityVersion=Application.unityVersion};
                info="Scan failed: "+e.GetType().Name;
            }
            finally {EditorUtility.ClearProgressBar();}
        }
        private void OnGUI()
        {
            GUILayout.Space(8);
            GUILayout.Label("HPR UXML TEMPLATE DEPENDENCY IMPACT",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Read-only map of actual template instances: find documents affected by changes to shared templates and possible cycles. Declared but unused templates are not graph edges. No repairs, no native importer certification.",
                MessageType.Info);
            if(GUILayout.Button("Scan used UXML templates (read-only)",GUILayout.Height(32)))
                ScanNow();
            if(report==null) {EditorGUILayout.HelpBox(info,MessageType.None);return;}
            EditorGUILayout.HelpBox(info,report.incomplete?MessageType.Error:
                report.status=="REVIEW_REQUIRED"?MessageType.Warning:MessageType.Info);
            EditorGUILayout.LabelField("Documents: "+report.uxmlFilesVisited+
                "   Template instances: "+report.templateInstancesVisited+
                "   Valid edges: "+report.edgesValidated+
                "   Possible cycles: "+report.possibleCycles+
                "   Reviews: "+report.reviews);
            if(GUILayout.Button("Export NEW JSON impact report outside project"))
            {
                string path=EditorUtility.SaveFilePanel("New private UXML impact report",
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "hpr-uxml-template-impact", "json");
                if(!string.IsNullOrEmpty(path))
                    try {ExportFreshJson(path,report);info="New impact report saved.";}
                    catch(Exception e){info="Export rejected: "+e.Message;}
            }
            showImpact=EditorGUILayout.Foldout(showImpact,"Most shared UXML templates");
            if(showImpact)
            {
                var ranked=report.nodes.OrderByDescending(n=>n.transitiveConsumers)
                    .ThenBy(n=>n.path,StringComparer.Ordinal).Take(30);
                foreach(var item in ranked)
                {
                    EditorGUILayout.LabelField(item.path+" | Direct users: "+item.directConsumers+
                        " | Affected via chains: "+item.transitiveConsumers,
                        EditorStyles.wordWrappedLabel);
                    if(GUILayout.Button("Select UXML: "+item.path))
                    {
                        var asset=AssetDatabase.LoadMainAssetAtPath(item.path);
                        if(asset!=null){Selection.activeObject=asset;EditorGUIUtility.PingObject(asset);}
                    }
                    if(GUILayout.Button("Show affected consumers: "+item.path))
                        selectedTemplatePath = item.path;
                }
            }
            if (!string.IsNullOrEmpty(selectedTemplatePath))
            {
                var node = report.nodes.FirstOrDefault(n=>n.path==selectedTemplatePath);
                if (node == null)
                    selectedTemplatePath = null;
                else
                {
                    EditorGUILayout.LabelField("Consumers of "+selectedTemplatePath+
                        " | direct: "+node.directConsumers+
                        " | indirect included: "+node.transitiveConsumers,
                        EditorStyles.boldLabel);
                    if (report.incomplete)
                        EditorGUILayout.HelpBox("This scan was incomplete. The consumers shown here are only those observed; the full project impact is unknown.", MessageType.Warning);
                    var affected = TemplateImpactScanner.AffectedConsumerPaths(
                        report, selectedTemplatePath, true, 80);
                    foreach (var path in affected)
                    {
                        if (GUILayout.Button("Select consumer: "+path))
                        {
                            var asset=AssetDatabase.LoadMainAssetAtPath(path);
                            if (asset!=null)
                            {
                                Selection.activeObject=asset;
                                EditorGUIUtility.PingObject(asset);
                            }
                        }
                    }
                    if (node.transitiveConsumers > affected.Count)
                        EditorGUILayout.HelpBox("Only the first "+affected.Count+
                            " consumers are displayed. Use JSON for the complete bounded graph.",
                            MessageType.Warning);
                }
            }
            showWarnings=EditorGUILayout.Foldout(showWarnings,"Template reference reviews and potential cycles");
            const int VisibleReviews=80;
            if(report.findings.Count>VisibleReviews)
                EditorGUILayout.HelpBox("Showing the first "+VisibleReviews+" of "+
                    report.findings.Count+" findings; export JSON for full data.",MessageType.Warning);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            if(showWarnings)
                foreach(var group in report.findings.Take(VisibleReviews)
                    .GroupBy(f=>f.document,StringComparer.Ordinal))
                {
                    EditorGUILayout.LabelField(group.Key+" ("+group.Count()+" reviews)",
                        EditorStyles.boldLabel);
                    foreach(var f in group)
                    {
                        EditorGUILayout.LabelField(f.kind+" | line "+f.line,EditorStyles.miniLabel);
                        EditorGUILayout.LabelField(f.detail,EditorStyles.wordWrappedLabel);
                        GUILayout.Space(4);
                    }
                    GUILayout.Space(9);
                }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
