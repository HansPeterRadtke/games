// Original private Unity Editor UI. No Git writes or AssetDatabase modifications.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace HPR.GitAssetIdentity
{
    public sealed class HprGitAssetIdentityWindow:EditorWindow
    {
        private Task<HprGitIdentityReport> pending;
        private CancellationTokenSource cancel;
        private HprGitIdentityReport report;
        private string message="Run the audit against a committed local Git project.";
        private Vector2 scroll;
        private int page;
        private const int PageSize=30;

        [MenuItem("Tools/HPR/Git Asset Identity Audit")]
        public static void Open()
        {
            var window=GetWindow<HprGitAssetIdentityWindow>("Git Asset Identity");
            window.minSize=new Vector2(570,390);
            window.Show();
        }

        private void StartScan()
        {
            if(pending!=null)return;
            string root=Directory.GetParent(Application.dataPath).FullName;
            cancel=new CancellationTokenSource();
            var token=cancel.Token;
            report=null;page=0;message="Reading saved metadata and local Git identities...";
            pending=Task.Run(()=>HprGitAssetIdentityAudit.Run(root,token));
        }

        private void OnInspectorUpdate()
        {
            if(pending==null)return;
            if(pending.IsCompleted)
            {
                try{report=pending.GetAwaiter().GetResult();message=report.reason;}
                catch(Exception e){message="Scan failed: "+e.GetType().Name;report=null;}
                pending=null;cancel.Dispose();cancel=null;
            }
            Repaint();
        }

        private void OnDisable()
        {
            if(cancel==null)return;
            var old=cancel;var work=pending;
            old.Cancel();
            if(work!=null)work.ContinueWith(t=>{var ignored=t.Exception;old.Dispose();},
                TaskScheduler.Default);
            else old.Dispose();
            pending=null;cancel=null;
        }

        private static void Ordinary(string path)
        {
            for(var d=new DirectoryInfo(path);d!=null;d=d.Parent)
                if(!d.Exists||(d.Attributes&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Use an existing ordinary unlinked directory.");
        }

        public static void ExportFresh(HprGitIdentityReport value,string path,string projectRoot)
        {
            if(value==null||string.IsNullOrEmpty(path)||!Path.IsPathRooted(path)||
                !path.EndsWith(".json",StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Select a new absolute JSON filename.");
            string full=Path.GetFullPath(path);
            string root=Path.GetFullPath(projectRoot).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            Ordinary(root);Ordinary(Path.GetDirectoryName(full));
            if(full.Equals(root,StringComparison.OrdinalIgnoreCase)||
                full.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Keep the private report outside your Unity project.");
            byte[] bytes=new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(value,true));
            if(bytes.Length>8*1024*1024)throw new IOException("Report is too large.");
            using(var output=new FileStream(full,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                output.Write(bytes,0,bytes.Length);
        }

        private void OnGUI()
        {
            GUILayout.Space(6);
            GUILayout.Label("GIT ASSET IDENTITY AUDIT",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Find saved .meta identifiers that disagree with Git, missing asset partners and case collisions before sharing a project. Read-only: no Git or Unity asset changes. This is not build or reference compatibility certification.",MessageType.Info);
            EditorGUI.BeginDisabledGroup(pending!=null);
            if(GUILayout.Button("Check saved Assets against local commit and index",GUILayout.Height(32)))StartScan();
            EditorGUI.EndDisabledGroup();
            if(pending!=null&&GUILayout.Button("Cancel scan"))cancel.Cancel();
            EditorGUILayout.HelpBox(message,MessageType.None);
            if(report==null)return;
            EditorGUILayout.HelpBox(report.status+" | "+report.errors+" errors, "+report.reviews+" review items",
                report.status=="INCOMPLETE"?MessageType.Error:report.errors>0?MessageType.Warning:MessageType.Info);
            EditorGUILayout.LabelField("Saved assets: "+report.workingAssets+"  |  metadata: "+report.workingMetadata,EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField("Committed paths: "+report.headPaths+"  |  indexed paths: "+report.indexPaths,EditorStyles.wordWrappedLabel);
            if(!string.IsNullOrEmpty(report.headCommit))
                EditorGUILayout.LabelField("Compared commit: "+report.headCommit,EditorStyles.wordWrappedLabel);
            if(GUILayout.Button("Export full private JSON to a NEW file"))
            {
                string path=EditorUtility.SaveFilePanel("Save private audit", "", "hpr-git-identity.json","json");
                if(!string.IsNullOrEmpty(path))
                {
                    try{ExportFresh(report,path,Directory.GetParent(Application.dataPath).FullName);message="Saved new private report.";}
                    catch(Exception e){message="Report not written: "+e.Message;}
                }
            }
            int pages=Math.Max(1,(report.findings.Count+PageSize-1)/PageSize);
            page=Math.Max(0,Math.Min(page,pages-1));
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(page<=0);
            if(GUILayout.Button("Previous"))page--;
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.LabelField("Page "+(page+1)+" / "+pages);
            EditorGUI.BeginDisabledGroup(page>=pages-1);
            if(GUILayout.Button("Next"))page++;
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
            scroll=EditorGUILayout.BeginScrollView(scroll);
            for(int n=page*PageSize;n<Math.Min((page+1)*PageSize,report.findings.Count);n++)
            {
                var finding=report.findings[n];
                GUILayout.Label(finding.severity+" | "+finding.code,EditorStyles.boldLabel);
                EditorGUILayout.LabelField(finding.path,EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(finding.detail,EditorStyles.wordWrappedLabel);
                string target=finding.path.EndsWith(".meta",StringComparison.Ordinal)?
                    finding.path.Substring(0,finding.path.Length-5):finding.path;
                if(HprGitAssetIdentityAudit.Selectable(target)&&GUILayout.Button("Select "+target))
                {
                    var asset=AssetDatabase.LoadMainAssetAtPath(target);
                    if(asset!=null){Selection.activeObject=asset;EditorGUIUtility.PingObject(asset);}
                }
                GUILayout.Space(8);
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
