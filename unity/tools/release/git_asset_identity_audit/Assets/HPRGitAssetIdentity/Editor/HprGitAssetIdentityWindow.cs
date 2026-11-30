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
        private int page, impactPage;
        private bool showImpact=true, showIdentity=true, showTechnical=false;
        private GUIStyle headingStyle, sectionStyle, readableStyle;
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
            report=null;page=0;impactPage=0;message="Reading saved metadata and local Git identities...";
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

        private static string StatusLabel(string status)
        {
            switch(status)
            {
                case "ISSUES_FOUND":return "Asset identity risks found";
                case "REVIEW_REQUIRED":return "Changes need review";
                case "CLEAR_WITH_LIMITS":return "No identity issue found in checked scope";
                default:return "Audit incomplete";
            }
        }

        private static string FindingTitle(string code)
        {
            switch(code)
            {
                case "WORKING_GUID_DIFFERS_FROM_HEAD":return "Saved asset ID differs from the last commit";
                case "WORKING_GUID_DIFFERS_FROM_INDEX":return "Saved asset ID differs from staged metadata";
                case "STAGED_GUID_DIFFERS_FROM_HEAD":return "Staged asset ID differs from the last commit";
                case "INVALID_META_GUID":return "Invalid or conflicted asset metadata";
                case "HEAD_ASSET_META_MISSING":return "Last commit is missing asset metadata";
                case "INDEX_ASSET_META_MISSING":return "Staged asset is missing metadata";
                case "WORKING_ASSET_META_MISSING":return "Saved asset is missing metadata";
                case "HEAD_FOLDER_META_MISSING":return "Last commit is missing folder metadata";
                case "INDEX_FOLDER_META_MISSING":return "Staged folder is missing metadata";
                case "DUPLICATE_HEAD_GUID":return "Duplicate asset ID in the last commit";
                case "DUPLICATE_INDEX_GUID":return "Duplicate asset ID in staged metadata";
                case "DUPLICATE_WORKING_GUID":return "Duplicate saved asset ID";
                case "CASE_COLLISION":return "Names may collide on another operating system";
                case "META_NOT_IN_INDEX":return "Saved metadata is not staged or tracked";
                case "META_NEW_IN_INDEX":return "New staged metadata";
                case "META_REMOVED_FROM_INDEX":return "Metadata removed from staging";
                case "META_WITHOUT_WORKING_PARTNER":return "Metadata has no saved asset or folder";
                case "INDEX_META_MISSING_LOCALLY":return "Tracked metadata is missing locally";
                case "INDEX_ASSET_MISSING_LOCALLY":return "Tracked asset is missing locally";
                case "ASSET_NOT_IN_INDEX":return "Saved asset is not staged or tracked";
                case "HEAD_ASSET_REMOVED_FROM_INDEX":return "Committed asset is no longer staged";
                case "META_SETTINGS_DIFFER":return "Importer metadata differs, asset ID is unchanged";
                case "GIT_CHANGED_DURING_SCAN":return "Git changed while the audit was running";
                case "UNSUPPORTED_GIT_ENTRY":return "Unsupported or unresolved Git entry";
                case "LINKED_WORKING_ENTRY":return "Linked asset was not inspected";
                case "EMPTY_SCOPE":return "No asset metadata to check";
                default:return code.Replace('_',' ').ToLowerInvariant();
            }
        }

        private void Styles()
        {
            if(headingStyle!=null)return;
            headingStyle=new GUIStyle(EditorStyles.boldLabel){fontSize=20,wordWrap=true};
            sectionStyle=new GUIStyle(EditorStyles.boldLabel){fontSize=15,wordWrap=true};
            readableStyle=new GUIStyle(EditorStyles.wordWrappedLabel){fontSize=13};
        }

        private void SelectPath(string target)
        {
            if(HprGitAssetIdentityAudit.Selectable(target)&&GUILayout.Button("Select in Project: "+target))
            {
                var asset=AssetDatabase.LoadMainAssetAtPath(target);
                if(asset!=null){Selection.activeObject=asset;EditorGUIUtility.PingObject(asset);}
            }
        }

        private int Pager(int current,int total)
        {
            int pages=Math.Max(1,(total+PageSize-1)/PageSize);
            current=Math.Max(0,Math.Min(current,pages-1));
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(current<=0);
            if(GUILayout.Button("Previous"))current--;
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.LabelField("Page "+(current+1)+" / "+pages);
            EditorGUI.BeginDisabledGroup(current>=pages-1);
            if(GUILayout.Button("Next"))current++;
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
            return current;
        }

        private void DrawImpact()
        {
            if(report.referenceImpactStatus=="NOT_NEEDED")
            {
                EditorGUILayout.LabelField("Reference impact: no earlier changed or removed identifiers to trace.",readableStyle);
                return;
            }
            string coverage=report.referenceImpactStatus=="INCOMPLETE"?"Partial coverage; inspect skipped files.":
                report.referenceImpactStatus=="NOT_SCANNED"?"Reference impact was not inspected.":
                report.referenceImpactStatus=="NO_SAVED_SCENE_OR_PREFAB"?"No saved scene or prefab to inspect.":
                report.referenceImpactStatus=="CANDIDATES_FOUND"?"Earlier identifier references found.":
                "No matching earlier identifiers in checked text.";
            showImpact=EditorGUILayout.Foldout(showImpact,"Saved reference impact ("+report.referenceMatches+" matching tokens)");
            EditorGUILayout.LabelField(coverage+" Checked "+report.referenceFilesInspected+
                " scene/prefab files; skipped "+report.referenceFilesSkipped+".",readableStyle);
            if(!showImpact)return;
            if(report.referenceFindings.Count>0)
            {
                EditorGUILayout.HelpBox("Review these saved source references before changing identifiers. This does not resolve live Unity objects, external packages or subassets.",MessageType.Info);
                impactPage=Pager(impactPage,report.referenceFindings.Count);
                for(int n=impactPage*PageSize;n<Math.Min((impactPage+1)*PageSize,report.referenceFindings.Count);n++)
                {
                    var f=report.referenceFindings[n];
                    GUILayout.Label(f.path+" : line "+f.line,sectionStyle);
                    EditorGUILayout.LabelField("Earlier asset: "+f.priorMetadataPath,readableStyle);
                    EditorGUILayout.LabelField(string.IsNullOrEmpty(f.savedMetadataPath)?
                        "Earlier ID not found in readable local metadata":
                        "Earlier ID currently belongs to "+f.savedMetadataPath,readableStyle);
                    if(showTechnical)EditorGUILayout.LabelField(f.guid+" — "+f.detail,readableStyle);
                    SelectPath(f.path);
                    GUILayout.Space(10);
                }
            }
        }

        private void OnGUI()
        {
            Styles();
            GUILayout.Space(8);
            GUILayout.Label("Git asset identity audit",headingStyle);
            EditorGUILayout.LabelField("Check whether your saved assets will retain their identities when shared through Git.",readableStyle);
            EditorGUILayout.HelpBox("Read-only comparison of committed, staged and saved asset metadata. No automatic repair or build certification.",MessageType.Info);
            EditorGUI.BeginDisabledGroup(pending!=null);
            if(GUILayout.Button("Check saved Assets against local commit and index",GUILayout.Height(32)))StartScan();
            EditorGUI.EndDisabledGroup();
            if(pending!=null&&GUILayout.Button("Cancel scan"))cancel.Cancel();
            EditorGUILayout.HelpBox(message,MessageType.None);
            if(report==null)return;
            GUILayout.Space(7);
            GUILayout.Label(StatusLabel(report.status),sectionStyle);
            EditorGUILayout.HelpBox(report.errors+" identity errors  |  "+report.reviews+" review items",
                report.status=="INCOMPLETE"?MessageType.Error:report.errors>0?MessageType.Warning:MessageType.Info);
            EditorGUILayout.LabelField("Saved assets: "+report.workingAssets+"  |  metadata: "+report.workingMetadata,readableStyle);
            EditorGUILayout.LabelField("Committed paths: "+report.headPaths+"  |  staged paths: "+report.indexPaths,readableStyle);
            showTechnical=EditorGUILayout.Foldout(showTechnical,"Technical details and full asset identifiers");
            if(showTechnical&&!string.IsNullOrEmpty(report.headCommit))
                EditorGUILayout.LabelField("Compared commit: "+report.headCommit,readableStyle);
            if(GUILayout.Button("Export full private JSON to a NEW file"))
            {
                string path=EditorUtility.SaveFilePanel("Save private audit", "", "hpr-git-identity.json","json");
                if(!string.IsNullOrEmpty(path))
                {
                    try{ExportFresh(report,path,Directory.GetParent(Application.dataPath).FullName);message="Saved new private report.";}
                    catch(Exception e){message="Report not written: "+e.Message;}
                }
            }
            scroll=EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Space(8);
            DrawImpact();
            GUILayout.Space(12);
            showIdentity=EditorGUILayout.Foldout(showIdentity,"Asset identity findings ("+report.findings.Count+")");
            if(showIdentity)
            {
                page=Pager(page,report.findings.Count);
                for(int n=page*PageSize;n<Math.Min((page+1)*PageSize,report.findings.Count);n++)
                {
                    var finding=report.findings[n];
                    GUILayout.Label(finding.severity+" | "+FindingTitle(finding.code),sectionStyle);
                    EditorGUILayout.LabelField(finding.path,readableStyle);
                    if(showTechnical)
                    {
                        EditorGUILayout.LabelField(finding.code,readableStyle);
                        EditorGUILayout.LabelField(finding.detail,readableStyle);
                    }
                    string target=finding.path.EndsWith(".meta",StringComparison.Ordinal)?
                        finding.path.Substring(0,finding.path.Length-5):finding.path;
                    SelectPath(target);
                    GUILayout.Space(12);
                }
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
