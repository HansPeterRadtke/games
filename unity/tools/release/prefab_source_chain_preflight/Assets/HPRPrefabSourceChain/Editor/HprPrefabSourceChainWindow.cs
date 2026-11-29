// Original first-party, private Editor-only inspector for prefab YAML sources.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HPR.PrefabSourceChain
{
    public sealed class PrefabSourceChainWindow : EditorWindow
    {
        private PrefabSourceReport report;
        private DefaultAsset selectedFolder;
        private bool includeSavedScenes;
        private string selectedPrefabForScenes;
        private Vector2 scroll;
        private bool showGraph = true;
        private bool showWarnings = true;
        private string statusText = "No scan run. Inspect serialized prefab source GUIDs read-only.";

        [MenuItem("Tools/HPR/Prefab Source Chain Preflight")]
        public static PrefabSourceChainWindow Open()
        {
            var window=GetWindow<PrefabSourceChainWindow>("Prefab Source Chain");
            window.minSize=new Vector2(825,520);
            window.Show();
            return window;
        }

        private static void RequireOrdinaryFolder(string folder)
        {
            var cursor=new DirectoryInfo(folder);
            while(cursor!=null)
            {
                if(!cursor.Exists || (cursor.Attributes & FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Choose an ordinary existing non-linked report folder.");
                cursor=cursor.Parent;
            }
        }
        public static void ExportFreshJson(string path, PrefabSourceReport value)
        {
            if(value==null || value.status=="NOT_RUN" ||
                string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) ||
                !path.EndsWith(".json",StringComparison.OrdinalIgnoreCase))
                throw new IOException("Run a scan, then choose a new absolute .json report path.");
            string output=Path.GetFullPath(path);
            string project=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
            RequireOrdinaryFolder(project);
            RequireOrdinaryFolder(Path.GetDirectoryName(output));
            if(output.Equals(project,StringComparison.OrdinalIgnoreCase) ||
                output.StartsWith(project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Reports are never written into the original Unity project.");
            byte[] content=new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(value,true));
            if(content.Length>4*1024*1024) throw new IOException("Report exceeds the four-MB output cap.");
            using(var stream=new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                stream.Write(content,0,content.Length);
        }
        private void ScanNow()
        {
            try
            {
                report=PrefabSourceScanner.Scan(Application.dataPath,
                    guid=>AssetDatabase.GUIDToAssetPath(guid),
                    visited=>EditorUtility.DisplayCancelableProgressBar(
                        "HPR Prefab Source Chain", "Inspecting serialized prefab "+visited,
                        (float)visited/Math.Max(1,PrefabSourceScanner.MaximumPrefabFiles)),
                    Application.unityVersion,
                    selectedFolder == null ? "Assets" : AssetDatabase.GetAssetPath(selectedFolder),
                    includeSavedScenes);
                selectedPrefabForScenes=null;
                statusText="Scan result: "+report.status;
            }
            catch(Exception e)
            {
                report=new PrefabSourceReport {
                    status="INCOMPLETE",incomplete=true,unityVersion=Application.unityVersion
                };
                statusText="Source scan could not complete: "+e.GetType().Name;
            }
            finally {EditorUtility.ClearProgressBar();}
        }
        private void OnGUI()
        {
            GUILayout.Space(7);
            GUILayout.Label("HPR PREFAB SOURCE CHAIN PREFLIGHT",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Read-only YAML source GUID and nested/variant prefab dependency check. Works on text without loading prefabs, but cannot certify the Unity importer, Player, scripts, imported FBX or asset state.",
                MessageType.Info);
            selectedFolder = (DefaultAsset)EditorGUILayout.ObjectField(
                "Optional Assets folder", selectedFolder, typeof(DefaultAsset), false);
            if(GUILayout.Button(includeSavedScenes?
                "Include saved scene prefab references: YES":
                "Include saved scene prefab references: NO"))
                includeSavedScenes=!includeSavedScenes;
            if(GUILayout.Button("Scan saved prefab YAML sources",GUILayout.Height(32)))
                ScanNow();
            if(report==null) {EditorGUILayout.HelpBox(statusText,MessageType.None);return;}
            EditorGUILayout.HelpBox(statusText,report.incomplete?MessageType.Error:
                report.status=="REVIEW_REQUIRED"?MessageType.Warning:MessageType.Info);
            EditorGUILayout.LabelField("Prefabs: "+report.prefabFilesVisited+
                "   Source instances: "+report.sourceInstancesVisited+
                "   Variants: "+report.variantsObserved+
                "   Nested: "+report.nestedInstancesObserved+
                "   Valid source edges: "+report.edgesValidated+
                "   Possible cycles: "+report.possibleCycles+
                "   Reviews: "+report.reviews);
            if (report.scannedScenes)
            {
                EditorGUILayout.LabelField("Saved scenes scanned: "+report.sceneFilesVisited+
                    " | scene prefab source instances: "+report.sceneSourceInstancesVisited+
                    " | resolved local scene links: "+report.sceneLinks.Count,
                    EditorStyles.boldLabel);
                EditorGUILayout.HelpBox(
                    "Saved scene impact only covers this selected Assets folder. The source graph does not prove the scene loads or runs; imported FBX/model sources require native Unity review.",
                    MessageType.Info);
            }
            if(report.prefabFilesVisited==0 || report.sourceInstancesVisited==0)
                EditorGUILayout.HelpBox("No text source chain inspected, so this is not a release clearance.",MessageType.Warning);
            if(GUILayout.Button("Export NEW private JSON outside project"))
            {
                string dest=EditorUtility.SaveFilePanel("Save new private prefab-source report",
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "hpr-prefab-source-chain", "json");
                if(!string.IsNullOrEmpty(dest))
                    try {ExportFreshJson(dest,report);statusText="New report saved.";}
                    catch(Exception e){statusText="Export rejected: "+e.Message;}
            }
            showGraph=EditorGUILayout.Foldout(showGraph,"Most referenced source prefabs");
            if(showGraph)
                foreach(var node in report.nodes
                    .OrderByDescending(n=>n.transitiveDependents)
                    .ThenBy(n=>n.prefab,StringComparer.Ordinal).Take(30))
                {
                    EditorGUILayout.LabelField(node.prefab+
                        " | direct prefab users: "+node.directDependents+
                        " | transitive prefab users: "+node.transitiveDependents+
                        (report.scannedScenes?
                            " | direct scenes: "+node.directSceneConsumers+
                            " | affected scenes: "+node.affectedSceneConsumers:""),
                        EditorStyles.wordWrappedLabel);
                    if(GUILayout.Button("Select source: "+node.prefab))
                    {
                        var target=AssetDatabase.LoadMainAssetAtPath(node.prefab);
                        if(target!=null){Selection.activeObject=target;EditorGUIUtility.PingObject(target);}
                    }
                    if(report.scannedScenes && node.affectedSceneConsumers>0 &&
                        GUILayout.Button("Show affected scenes: "+node.prefab))
                        selectedPrefabForScenes=node.prefab;
                }
            if(report.scannedScenes && !string.IsNullOrEmpty(selectedPrefabForScenes))
            {
                var scenes=PrefabSourceScanner.AffectedScenePaths(
                    report,selectedPrefabForScenes,80);
                EditorGUILayout.LabelField("Scenes affected by "+selectedPrefabForScenes,
                    EditorStyles.boldLabel);
                foreach(var scene in scenes)
                {
                    if(GUILayout.Button("Select scene: "+scene))
                    {
                        var asset=AssetDatabase.LoadMainAssetAtPath(scene);
                        if(asset!=null)
                        {
                            Selection.activeObject=asset;
                            EditorGUIUtility.PingObject(asset);
                        }
                    }
                }
                if(report.nodes.Any(n=>n.prefab==selectedPrefabForScenes &&
                    n.affectedSceneConsumers>scenes.Count))
                    EditorGUILayout.HelpBox("Only the first "+scenes.Count+
                        " affected saved scenes are displayed. Export JSON for the full bounded source graph.",
                        MessageType.Warning);
            }
            showWarnings=EditorGUILayout.Foldout(showWarnings,"Unresolved and suspicious source links");
            const int MaxVisible=80;
            if(report.findings.Count>MaxVisible)
                EditorGUILayout.HelpBox("Showing first "+MaxVisible+" of "+
                    report.findings.Count+" reviews. Export JSON to inspect the full bounded report.",
                    MessageType.Warning);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            if(showWarnings)
                foreach(var group in report.findings.Take(MaxVisible)
                    .GroupBy(f=>f.prefab,StringComparer.Ordinal))
                {
                    EditorGUILayout.LabelField(group.Key+" ("+group.Count()+" reviews)",EditorStyles.boldLabel);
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
