// Original private Editor-only comparison of two already-saved preflight reports.
// No asset changes, builds, network requests, scan reruns or automatic fixes.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace HPR.ProjectPreflightDelta
{
    public sealed class HprPreflightDeltaWindow : EditorWindow
    {
        public const long MaximumInputJsonBytes=4L*1024*1024;
        public const int MaximumOutputJsonBytes=4*1024*1024;
        private string baselinePath,currentPath;
        private string message="Choose two saved HPR Project Preflight JSON reports to compare offline.";
        private HprPreflightDeltaReport result;
        private Vector2 scroll;
        private bool showCleared=false;
        private const int MaximumVisible=40;

        [MenuItem("Tools/HPR/Project Preflight Delta Review")]
        public static HprPreflightDeltaWindow Open()
        {
            var window=GetWindow<HprPreflightDeltaWindow>("Preflight Delta Review");
            window.minSize=new Vector2(820,500);
            window.Show();
            return window;
        }
        private static void RequireOrdinaryPath(string path,bool file)
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) ||
                !path.EndsWith(".json",StringComparison.OrdinalIgnoreCase) ||
                path.Contains(".."+Path.DirectorySeparatorChar))
                throw new IOException("Expected an existing ordinary absolute JSON path.");
            var full=Path.GetFullPath(path);
            var parent=new DirectoryInfo(Path.GetDirectoryName(full));
            while(parent!=null)
            {
                if(!parent.Exists || (parent.Attributes & FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Linked, missing or non-ordinary path component is not permitted.");
                parent=parent.Parent;
            }
            if(file)
            {
                var info=new FileInfo(full);
                if(!info.Exists || (info.Attributes & FileAttributes.ReparsePoint)!=0 ||
                    info.Length==0 || info.Length>MaximumInputJsonBytes)
                    throw new IOException("Selected JSON report is missing, linked, empty or oversized.");
            }
        }
        public static HprSavedPreflight ReadSavedPreflight(string path)
        {
            RequireOrdinaryPath(path,true);
            var original=new FileInfo(path);
            long size=original.Length;
            long modified=original.LastWriteTimeUtc.Ticks;
            // Read exactly the bounded byte count and reject files growing
            // while inspected, rather than ever allocating an unbounded file.
            var bytes=new byte[(int)size];
            using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                int offset=0;
                while(offset<bytes.Length)
                {
                    int read=input.Read(bytes,offset,bytes.Length-offset);
                    if(read==0)throw new IOException("Source snapshot changed during bounded read.");
                    offset+=read;
                }
                if(input.ReadByte()!=-1)
                    throw new IOException("Saved snapshot grew during inspection.");
            }
            original.Refresh();
            if (!original.Exists || original.Length!=size ||
                original.LastWriteTimeUtc.Ticks!=modified)
                throw new IOException("Source report changed during inspection; choose a stable saved report.");
            int start=bytes.Length>=3 && bytes[0]==0xef && bytes[1]==0xbb && bytes[2]==0xbf?3:0;
            var json=new UTF8Encoding(false,true).GetString(bytes,start,bytes.Length-start);
            if(json.Length > MaximumInputJsonBytes)
                throw new IOException("Decoded source report exceeds inspection budget.");
            var report=JsonUtility.FromJson<HprSavedPreflight>(json);
            if(report==null)
                throw new IOException("Selected input is not a supported saved preflight report.");
            using(var digest=SHA256.Create())
                report.sourceSha256=BitConverter.ToString(digest.ComputeHash(bytes))
                    .Replace("-","").ToLowerInvariant();
            return report;
        }
        private static string OrdinaryProjectRoot()
        {
            string project=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
            var d=new DirectoryInfo(project);
            while(d!=null)
            {
                if(!d.Exists || (d.Attributes & FileAttributes.ReparsePoint)!=0)
                    throw new IOException("The current Unity project root has an uninspectable linked or missing directory.");
                d=d.Parent;
            }
            return project;
        }
        public static void SaveNewResult(HprPreflightDeltaReport report,string path)
        {
            if(report==null || report.status=="NOT_COMPARED")
                throw new IOException("Compare two saved reports first.");
            RequireOrdinaryPath(path,false);
            string full=Path.GetFullPath(path);
            string project=OrdinaryProjectRoot();
            if (full.Equals(project,StringComparison.OrdinalIgnoreCase) ||
                full.StartsWith(project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Report output must be outside original Unity project.");
            byte[] bytes=new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(report,true));
            if(bytes.Length>MaximumOutputJsonBytes)
                throw new IOException("Delta result exceeds bounded JSON output size.");
            using(var file=new FileStream(full,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                file.Write(bytes,0,bytes.Length);
        }
        private void CompareNow()
        {
            result=null;
            try
            {
                var baseline=ReadSavedPreflight(baselinePath);
                var current=ReadSavedPreflight(currentPath);
                result=HprPreflightDeltaCore.Compare(baseline,current);
                message="Source report comparison: "+result.status;
            }
            catch(Exception e)
            {
                message="Comparison rejected: "+e.Message;
            }
        }
        private static bool AssetPathSafe(string path)
        {
            return !string.IsNullOrEmpty(path) &&
                path.StartsWith("Assets/",StringComparison.Ordinal) &&
                path.IndexOf('\\')<0 && path.IndexOf('\0')<0 &&
                !path.Split('/').Any(part=>part==".." || part=="." || part.Length==0);
        }
        private static void RenderFinding(HprDeltaFinding finding)
        {
            GUILayout.Label(finding.category+"  |  "+finding.severity+"  |  "+
                finding.rule+" ("+finding.occurrences+")",EditorStyles.boldLabel);
            EditorGUILayout.LabelField(finding.asset+" > "+finding.scope,
                EditorStyles.wordWrappedLabel);
            if(AssetPathSafe(finding.asset) &&
                GUILayout.Button("Locate source: "+finding.asset))
            {
                var asset=AssetDatabase.LoadMainAssetAtPath(finding.asset);
                if(asset!=null){Selection.activeObject=asset;EditorGUIUtility.PingObject(asset);}
            }
            GUILayout.Space(6);
        }
        private void OnGUI()
        {
            GUILayout.Space(8);
            GUILayout.Label("HPR PROJECT PREFLIGHT DELTA REVIEW",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Compare two previously saved Project Preflight reports without rerunning, fixing or uploading anything. A cleared finding is NOT proof of a repair if scan scope or Unity version changed.",MessageType.Info);
            if(GUILayout.Button("Choose earlier baseline JSON"))
            {
                string path=EditorUtility.OpenFilePanel("Earlier saved HPR preflight JSON","","json");
                if(!string.IsNullOrEmpty(path)){baselinePath=path;result=null;}
            }
            EditorGUILayout.LabelField("Baseline: "+(string.IsNullOrEmpty(baselinePath)?"not selected":Path.GetFileName(baselinePath)));
            if(GUILayout.Button("Choose current snapshot JSON"))
            {
                string path=EditorUtility.OpenFilePanel("Current saved HPR preflight JSON","","json");
                if(!string.IsNullOrEmpty(path)){currentPath=path;result=null;}
            }
            EditorGUILayout.LabelField("Current: "+(string.IsNullOrEmpty(currentPath)?"not selected":Path.GetFileName(currentPath)));
            if(GUILayout.Button("Compare two saved preflight reports (read only)",GUILayout.Height(32)))
                CompareNow();
            EditorGUILayout.HelpBox(message,result==null?MessageType.None:
                result.incomplete?MessageType.Error:result.status=="REGRESSIONS_FOUND"?
                MessageType.Warning:MessageType.Info);
            if(result==null)return;
            EditorGUILayout.LabelField("New findings: "+result.newFindingsCount+
                "   Cleared observations: "+result.clearedFindingsCount+
                "   Unchanged: "+result.unchangedFindingsCount,EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Baseline Unity: "+result.baselineUnityVersion+
                "   |   Current Unity: "+result.currentUnityVersion,
                EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField("Input SHA256: "+result.baselineSourceSha256+
                " | "+result.currentSourceSha256,EditorStyles.miniLabel);
            EditorGUILayout.LabelField("Input mode: "+result.baselineInputHandling+
                " > "+result.currentInputHandling+
                "   |   Pipeline: "+result.baselineRenderPipeline+
                " > "+result.currentRenderPipeline,
                EditorStyles.wordWrappedLabel);
            if(result.versionMismatch || result.configurationChanged ||
                result.sourceCoverageChanged || result.summaryStatusChanged)
                EditorGUILayout.HelpBox("Different Unity versions, source coverage, category statuses or Input/pipeline settings: manual review is required before treating disappeared findings as repairs.",MessageType.Warning);
            if(result.status=="NO_NEW_FINDINGS_WITH_LIMITS" &&
                result.currentStatus=="ISSUES_FOUND")
                EditorGUILayout.HelpBox("No NEW findings were detected, but this saved report still contains prior issues. Do not treat the delta as release clearance.",MessageType.Warning);
            if(result.incomplete)
                EditorGUILayout.HelpBox("One or both source reports were incomplete or uninspectable. No clean regression certificate is possible.",MessageType.Error);
            if(GUILayout.Button("Export NEW delta JSON outside the project"))
            {
                string path=EditorUtility.SaveFilePanel("Save new HPR preflight delta","",
                    "hpr-preflight-delta.json","json");
                if(!string.IsNullOrEmpty(path))
                    try {SaveNewResult(result,path);message="New delta JSON saved.";}
                    catch(Exception e){message="Export rejected: "+e.Message;}
            }
            scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("NEW OR INCREASED FINDINGS",EditorStyles.boldLabel);
            foreach(var item in result.newFindings.Take(MaximumVisible))RenderFinding(item);
            if(result.newFindings.Count>MaximumVisible)
                EditorGUILayout.HelpBox("Only the first "+MaximumVisible+
                    " new finding groups are visible. Export JSON for the full bounded report.",MessageType.Warning);
            showCleared=EditorGUILayout.Foldout(showCleared,"Show cleared observations (not necessarily fixed)");
            if(showCleared)
            {
                foreach(var item in result.clearedFindings.Take(MaximumVisible))RenderFinding(item);
                if(result.clearedFindings.Count>MaximumVisible)
                    EditorGUILayout.HelpBox("Only the first "+MaximumVisible+
                        " cleared groups are shown; export JSON for all.",MessageType.Warning);
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
