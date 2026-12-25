#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HPR.ResourceKeyReview
{
    [Serializable]
    public sealed class KeyAsset
    {
        public string guid, path, key, type;
    }

    [Serializable]
    public sealed class ReviewRow
    {
        public string code, key, before, after, guid, path;
    }

    [Serializable]
    public sealed class KeyInventory
    {
        public int schema = 2, inspectedPaths, editorExcluded, streamingExcluded, unsupported;
        public bool includePackages;
        public string status = "INCOMPLETE", reason = "", project, unityVersion;
        public List<KeyAsset> assets = new List<KeyAsset>();
        public List<ReviewRow> findings = new List<ReviewRow>();
    }

    [Serializable]
    public sealed class KeyComparison
    {
        public string status = "INCOMPLETE", reason = "";
        public List<ReviewRow> changes = new List<ReviewRow>();
    }

    public static class HprResourceKeys
    {
        public const int MaxPaths = 300000, MaxAssets = 12000, MaxRows = 30000;
        const int MaxText = 2048;
        public static bool Stable =>
            !EditorApplication.isCompiling && !EditorApplication.isUpdating &&
            !EditorApplication.isPlayingOrWillChangePlaymode;

        static void CheckText(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > MaxText || text.Any(char.IsControl))
                throw new InvalidOperationException("Missing, oversized or non-printable asset identity.");
        }

        static bool ValidGuid(string guid) => guid != null && guid.Length == 32 &&
            guid != new string('0', 32) && guid.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'));

        static void Add(List<ReviewRow> rows, string code, string key, string before,
            string after, string guid = "", string path = "")
        {
            if (rows.Count >= MaxRows) throw new InvalidOperationException("Finding limit reached.");
            rows.Add(new ReviewRow { code=code, key=key, before=before, after=after, guid=guid, path=path });
        }

        // Use the entire relative path, not just the filename; remove only the final extension.
        // Unusual folder spelling or nesting is not assigned an assumed runtime key.
        public static string CandidateKey(string path, out string disposition, bool includePackages = false)
        {
            disposition = "OUTSIDE";
            if (string.IsNullOrEmpty(path)) return null;
            bool package = path.StartsWith("Packages/", StringComparison.Ordinal);
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) && !(includePackages && package)) return null;
            int first = package ? 2 : 1;
            var parts = path.Split('/');
            if (parts.Length < first+2 || parts.Any(x => x.Length == 0 || x == "." || x == "..")) return null;
            var dirs = parts.Take(parts.Length-1).ToArray();
            var resources = Enumerable.Range(first, dirs.Length-first)
                .Where(i => string.Equals(dirs[i], "Resources", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (resources.Length == 0) return null;
            if (dirs.Skip(first).Any(x => x == "Editor")) { disposition = "EDITOR_EXCLUDED"; return null; }
            if (!package && dirs.Length > 1 && dirs[1] == "StreamingAssets")
            { disposition = "STREAMING_EXCLUDED"; return null; }
            if (package && dirs.Skip(first).Any(x => x == "StreamingAssets"))
            { disposition = "PACKAGE_STREAMING_FOLDER"; return null; }
            if (resources.Length != 1) { disposition = "NESTED_RESOURCES"; return null; }
            if (dirs[resources[0]] != "Resources" || dirs.Skip(first).Any(x =>
                    (string.Equals(x, "Editor", StringComparison.OrdinalIgnoreCase) && x != "Editor") ||
                    (string.Equals(x, "StreamingAssets", StringComparison.OrdinalIgnoreCase) && x != "StreamingAssets")))
            { disposition = "UNUSUAL_SPECIAL_FOLDER_CASE"; return null; }
            string extension = Path.GetExtension(parts[parts.Length-1]);
            if (string.IsNullOrEmpty(extension) || parts[parts.Length-1].Length <= extension.Length)
            { disposition = "UNSUPPORTED_NAME"; return null; }
            var key = string.Join("/", parts.Skip(resources[0]+1));
            key = key.Substring(0, key.Length-extension.Length);
            if (key.IndexOf('\\') >= 0 || key.Any(char.IsControl))
            { disposition = "UNSUPPORTED_NAME"; return null; }
            disposition = "CANDIDATE";
            return key;
        }

        static Dictionary<string,string> RegisteredPackages()
        {
            var packages = PackageInfo.GetAllRegisteredPackages();
            if (packages == null) throw new InvalidOperationException("Registered package inventory unavailable.");
            var result = new Dictionary<string,string>(StringComparer.Ordinal);
            foreach (var p in packages)
            {
                if (p == null || string.IsNullOrEmpty(p.name) || string.IsNullOrEmpty(p.version) ||
                    p.assetPath != "Packages/" + p.name || p.name.Contains("/"))
                    throw new InvalidOperationException("Unverified registered package identity.");
                result.Add(p.assetPath,p.version + "|" + p.source);
            }
            return result;
        }

        public static KeyInventory Scan(Func<int,int,bool> cancel = null, bool includePackages = false)
        {
            var result = new KeyInventory { project=Application.dataPath, unityVersion=Application.unityVersion, includePackages=includePackages };
            try
            {
                if (!Stable) throw new InvalidOperationException("Wait for stable Edit Mode.");
                var packages = includePackages ? RegisteredPackages() : null;
                var paths = AssetDatabase.GetAllAssetPaths();
                if (paths.Length > MaxPaths) throw new InvalidOperationException("Project path limit reached.");
                var seen = new HashSet<string>(StringComparer.Ordinal);
                int done=0;
                foreach (string path in paths.OrderBy(x => x, StringComparer.Ordinal))
                {
                    if ((done++ & 127)==0 && cancel != null && cancel(done, paths.Length))
                        throw new OperationCanceledException("Scan canceled.");
                    bool package = path.StartsWith("Packages/",StringComparison.Ordinal);
                    if ((!path.StartsWith("Assets/",StringComparison.Ordinal) && !(includePackages && package)) ||
                        path.IndexOf("/Resources/",StringComparison.OrdinalIgnoreCase)<0 || AssetDatabase.IsValidFolder(path)) continue;
                    string kind;
                    string key = CandidateKey(path,out kind,includePackages);
                    if (kind == "OUTSIDE") continue;
                    result.inspectedPaths++;
                    if (package)
                    {
                        string root = "Packages/" + path.Split('/')[1];
                        if (!packages.ContainsKey(root))
                        {
                            CheckText(path);
                            result.unsupported++;
                            Add(result.findings,"UNVERIFIED_PACKAGE","", "",path,"",path);
                            continue;
                        }
                    }
                    if (kind=="EDITOR_EXCLUDED") { result.editorExcluded++; continue; }
                    if (kind=="STREAMING_EXCLUDED") { result.streamingExcluded++; continue; }
                    CheckText(path);
                    if (key==null)
                    {
                        result.unsupported++;
                        Add(result.findings,kind,"","",path,"",path);
                        continue;
                    }
                    CheckText(key);
                    var t=AssetDatabase.GetMainAssetTypeAtPath(path);
                    if (t==null || t==typeof(DefaultAsset) || t==typeof(SceneAsset) ||
                        t==typeof(MonoScript) || (t.FullName??"").StartsWith("UnityEditor.",StringComparison.Ordinal))
                    {
                        result.unsupported++;
                        Add(result.findings,"UNSUPPORTED_MAIN_ASSET",key,"",path,"",path);
                        continue;
                    }
                    string guid=AssetDatabase.AssetPathToGUID(path);
                    if (!ValidGuid(guid) || !seen.Add(guid) || AssetDatabase.GUIDToAssetPath(guid)!=path)
                        throw new InvalidOperationException("Missing, repeated or inconsistent native asset identity.");
                    if (result.assets.Count>=MaxAssets) throw new InvalidOperationException("Resource candidate limit reached.");
                    CheckText(t.FullName);
                    result.assets.Add(new KeyAsset { guid=guid,path=path,key=key,type=t.FullName });
                }
                foreach (var group in result.assets.GroupBy(x=>x.key,StringComparer.OrdinalIgnoreCase)
                             .OrderBy(x=>x.Key,StringComparer.OrdinalIgnoreCase))
                {
                    var members=group.OrderBy(x=>x.path,StringComparer.Ordinal).ToArray();
                    if (members.Length<2) continue;
                    foreach (var member in members)
                        Add(result.findings,"KEY_COLLISION",member.key,
                            members.Length+" saved file candidates share this key",member.type,member.guid,member.path);
                }
                if (!Stable) throw new InvalidOperationException("Editor changed state during inspection.");
                if (includePackages)
                {
                    var current = RegisteredPackages();
                    if (current.Count != packages.Count || packages.Any(p => !current.TryGetValue(p.Key,out var value) || value != p.Value))
                        throw new InvalidOperationException("Registered packages changed during inspection.");
                }
                result.status=result.assets.Count==0 || result.findings.Count>0 ? "REVIEW" : "CLEAR_WITH_LIMITS";
                result.reason=result.assets.Count==0 ? "No supported file candidates found." :
                    (includePackages ? "Saved Assets and registered package file-level candidates; not a Player result." :
                        "Saved Assets file-level candidates only; package folders excluded; not a Player result.");
            }
            catch (Exception e)
            {
                result.status="INCOMPLETE"; result.reason=e.Message;
            }
            return result;
        }

        // A baseline is session-only. Refuse corrupted, partial, foreign or over-limit data.
        public static bool Usable(KeyInventory x)
        {
            if (x==null || x.schema!=2 || x.project!=Application.dataPath ||
                x.unityVersion!=Application.unityVersion || (x.status!="REVIEW" && x.status!="CLEAR_WITH_LIMITS") ||
                x.assets==null || x.findings==null || x.assets.Count>MaxAssets || x.findings.Count>MaxRows) return false;
            var guids=new HashSet<string>(StringComparer.Ordinal);
            var paths=new HashSet<string>(StringComparer.Ordinal);
            foreach (var a in x.assets)
            {
                if (a==null || !ValidGuid(a.guid) || !guids.Add(a.guid) || string.IsNullOrEmpty(a.path) ||
                    !paths.Add(a.path) ||
                    string.IsNullOrEmpty(a.key) || string.IsNullOrEmpty(a.type) ||
                    a.path.Length>MaxText || a.key.Length>MaxText || a.type.Length>MaxText ||
                    a.path.Any(char.IsControl) || a.key.Any(char.IsControl) || a.type.Any(char.IsControl)) return false;
                string disposition;
                if (CandidateKey(a.path,out disposition,x.includePackages)!=a.key || disposition!="CANDIDATE") return false;
            }
            return true;
        }

        public static KeyComparison Compare(KeyInventory before, KeyInventory after)
        {
            var result=new KeyComparison();
            if (!Usable(before) || !Usable(after)) { result.reason="Both complete inventories from this Editor session are required."; return result; }
            if (before.includePackages != after.includePackages)
            { result.reason="Capture and compare with the same inspection scope."; return result; }
            try
            {
                var old=before.assets.ToDictionary(a=>a.guid,StringComparer.Ordinal);
                var now=after.assets.ToDictionary(a=>a.guid,StringComparer.Ordinal);
                foreach(var a in before.assets.OrderBy(x=>x.path,StringComparer.Ordinal))
                {
                    if(!now.TryGetValue(a.guid,out var b))
                        Add(result.changes,"REMOVED_OR_OUT_OF_SCOPE",a.key,a.path,"",a.guid);
                    else
                    {
                        if(!string.Equals(a.key,b.key,StringComparison.OrdinalIgnoreCase))
                            Add(result.changes,"KEY_CHANGED",b.key,a.key,b.key,b.guid,b.path);
                        else if(a.key!=b.key)
                            Add(result.changes,"KEY_SPELLING_CHANGED",b.key,a.key,b.key,b.guid,b.path);
                        else if(a.path!=b.path)
                            Add(result.changes,"PATH_MOVED_KEY_STABLE",b.key,a.path,b.path,b.guid,b.path);
                        if(a.type!=b.type) Add(result.changes,"MAIN_TYPE_CHANGED",b.key,a.type,b.type,b.guid,b.path);
                    }
                }
                foreach(var b in after.assets.OrderBy(x=>x.path,StringComparer.Ordinal))
                    if(!old.ContainsKey(b.guid)) Add(result.changes,"ADDED_CANDIDATE",b.key,"",b.path,b.guid,b.path);
                var oldKeys=before.assets.GroupBy(x=>x.key,StringComparer.OrdinalIgnoreCase)
                    .Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.Single(),StringComparer.OrdinalIgnoreCase);
                foreach(var g in after.assets.GroupBy(x=>x.key,StringComparer.OrdinalIgnoreCase))
                    if(g.Count()==1 && oldKeys.TryGetValue(g.Key,out var a))
                    {
                        var b=g.Single();
                        if(a.guid!=b.guid) Add(result.changes,"KEY_REASSIGNED",b.key,a.path+" ["+a.guid+"]",b.path+" ["+b.guid+"]",b.guid,b.path);
                    }
                result.status=result.changes.Count>0 || before.status=="REVIEW" || after.status=="REVIEW" ? "REVIEW":"CLEAR_WITH_LIMITS";
                result.reason="File-level identity changes only; a removed candidate might be moved outside the supported scope.";
            }
            catch(Exception e) { result.status="INCOMPLETE";result.reason=e.Message; }
            return result;
        }
    }

    public sealed class HprResourceKeyReviewWindow : EditorWindow
    {
        const string ScopeKey="HPR.ResourceKeyReview.scope.v2";
        string BaselineKey => "HPR.ResourceKeyReview.baseline.v2." + (includePackages ? "packages" : "assets");
        const int MaxBaselineChars=2000000, PageSize=80;
        KeyInventory baseline,current;
        KeyComparison comparison;
        string search="", message="";
        bool stale=true, showAll=false, includePackages=false;
        int page;
        Vector2 scroll;

        [MenuItem("Tools/HPR/Resource Key Review")]
        public static HprResourceKeyReviewWindow Open() => GetWindow<HprResourceKeyReviewWindow>("Resource Key Review");

        void OnEnable()
        {
            includePackages=SessionState.GetBool(ScopeKey,false);
            current=null;comparison=null;stale=true;
            LoadBaseline();
            UnityEditor.PackageManager.Events.registeringPackages-=OnPackageChange;
            UnityEditor.PackageManager.Events.registeringPackages+=OnPackageChange;
            UnityEditor.PackageManager.Events.registeredPackages-=OnPackageChange;
            UnityEditor.PackageManager.Events.registeredPackages+=OnPackageChange;
            EditorApplication.projectChanged-=Invalidate;
            EditorApplication.projectChanged+=Invalidate;
            EditorApplication.playModeStateChanged-=OnPlayChange;
            EditorApplication.playModeStateChanged+=OnPlayChange;
        }
        void OnDisable()
        {
            UnityEditor.PackageManager.Events.registeringPackages-=OnPackageChange;
            UnityEditor.PackageManager.Events.registeredPackages-=OnPackageChange;
            EditorApplication.projectChanged-=Invalidate;
            EditorApplication.playModeStateChanged-=OnPlayChange;
        }
        void OnPlayChange(PlayModeStateChange state) => Invalidate();
        void OnPackageChange(PackageRegistrationEventArgs args) => Invalidate();

        void SetScope(bool packages)
        {
            if (includePackages == packages) return;
            includePackages=packages;
            SessionState.SetBool(ScopeKey,packages);
            current=null;comparison=null;stale=true;page=0;scroll=Vector2.zero;
            message="Scope changed. Scan again; each scope has its own session baseline.";
            LoadBaseline();
        }
        void Invalidate() { stale=true; Repaint(); }

        void LoadBaseline()
        {
            baseline=null;
            string saved=SessionState.GetString(BaselineKey,"");
            if (saved.Length==0) return;
            try
            {
                if(saved.Length>MaxBaselineChars) throw new InvalidOperationException("Baseline size exceeds limit.");
                var parsed=JsonUtility.FromJson<KeyInventory>(saved);
                if(!HprResourceKeys.Usable(parsed) || parsed.includePackages!=includePackages) throw new InvalidOperationException("Session baseline is invalid or belongs to a different project/version/scope.");
                baseline=parsed;
            }
            catch(Exception e) { message=e.Message; }
        }

        KeyInventory Fresh()
        {
            try { return HprResourceKeys.Scan((a,b)=>EditorUtility.DisplayCancelableProgressBar(
                "Resource Key Review","Inspecting saved asset paths",b==0?0f:(float)a/b),includePackages); }
            finally { EditorUtility.ClearProgressBar(); }
        }

        void Capture()
        {
            current=Fresh();comparison=null;stale=false;page=0;
            if(!HprResourceKeys.Usable(current)) { message="Baseline not replaced: "+current.reason; return; }
            string data=JsonUtility.ToJson(current);
            if(data.Length>MaxBaselineChars) { message="Baseline exceeds session storage limit; previous baseline retained."; return; }
            SessionState.SetString(BaselineKey,data);
            LoadBaseline();
            message=baseline==null ? "Baseline could not be verified." : "Baseline captured for this Editor session, including assembly reloads. Not a saved project asset.";
        }

        void Refresh()
        {
            current=Fresh();stale=false;page=0;
            comparison=baseline==null?null:HprResourceKeys.Compare(baseline,current);
            message=current.reason;
        }

        bool Match(params string[] values) => string.IsNullOrWhiteSpace(search) ||
            values.Any(s=>!string.IsNullOrEmpty(s)&&s.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0);

        void Ping(string guid,string path)
        {
            if(stale||!HprResourceKeys.Stable||string.IsNullOrEmpty(guid)||
                AssetDatabase.GUIDToAssetPath(guid)!=path) { message="Asset identity changed. Scan again.";return; }
            var obj=AssetDatabase.LoadMainAssetAtPath(path);
            if(obj==null) { message="Asset could not be loaded.";return; }
            EditorGUIUtility.PingObject(obj);
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("HPR RESOURCE KEY REVIEW",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Find saved Resources lookup-key collisions and compare asset identities before and after an update. File-level candidates only; no runtime loading, edits or repairs.",MessageType.Info);
            using(new EditorGUI.DisabledScope(!HprResourceKeys.Stable))
            {
                SetScope(EditorGUILayout.ToggleLeft("Include registered package assets (same lookup namespace)",includePackages));
                using(new EditorGUILayout.HorizontalScope())
                {
                    if(GUILayout.Button(baseline==null?"Capture baseline":"Replace session baseline",GUILayout.Height(30))) Capture();
                    if(GUILayout.Button("Scan current / compare",GUILayout.Height(30))) Refresh();
                    using(new EditorGUI.DisabledScope(baseline==null))
                        if(GUILayout.Button("Clear baseline",GUILayout.Width(110),GUILayout.Height(30)))
                        { SessionState.EraseString(BaselineKey);baseline=null;comparison=null;message="Session baseline cleared."; }
                }
            }
            EditorGUILayout.LabelField(includePackages?"Scope: Assets + registered package assets":"Scope: Assets only — package lookup conflicts are not inspected.",EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField(baseline==null?"No baseline — scan current or capture first.":("Session baseline: "+baseline.assets.Count+" candidates; "+baseline.status));
            if(!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message,MessageType.None);
            if(current==null) return;
            if(stale) EditorGUILayout.HelpBox("Historical results — project or Play Mode state changed. Scan again before relying on them.",MessageType.Warning);
            int groups=current.findings.Where(r=>r.code=="KEY_COLLISION").Select(r=>r.key).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            EditorGUILayout.LabelField("Current: "+current.status+" | "+current.assets.Count+" candidates | "+groups+" collision keys | "+current.findings.Count+" review rows",EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Package candidates: "+current.assets.Count(a=>a.path.StartsWith("Packages/",StringComparison.Ordinal)),EditorStyles.miniLabel);
            EditorGUILayout.LabelField("Excluded: "+current.editorExcluded+" Editor, "+current.streamingExcluded+" StreamingAssets | "+current.unsupported+" uncertain/unsupported",EditorStyles.miniLabel);
            if(comparison!=null) EditorGUILayout.LabelField("Comparison: "+comparison.status+" | "+comparison.changes.Count+" change rows");
            EditorGUI.BeginChangeCheck();
            search=EditorGUILayout.TextField("Filter key, path or finding",search);
            showAll=EditorGUILayout.ToggleLeft("Include all candidate assets",showAll);
            if(EditorGUI.EndChangeCheck()) {page=0;scroll=Vector2.zero;}
            var rows=new List<ReviewRow>();
            rows.AddRange(current.findings);
            if(comparison!=null) rows.AddRange(comparison.changes);
            if(showAll) rows.AddRange(current.assets.Select(a=>new ReviewRow{code="CANDIDATE",key=a.key,after=a.type,guid=a.guid,path=a.path}));
            var filtered=rows.Where(a=>Match(a.code,a.key,a.path,a.before,a.after)).ToList();
            int pages=Math.Max(1,(filtered.Count+PageSize-1)/PageSize);
            page=Math.Max(0,Math.Min(page,pages-1));
            using(new EditorGUILayout.HorizontalScope())
            {
                using(new EditorGUI.DisabledScope(page==0)) if(GUILayout.Button("Previous",GUILayout.Width(90))){page--;scroll=Vector2.zero;}
                GUILayout.Label("Page "+(page+1)+" / "+pages+" — "+filtered.Count+" rows");
                using(new EditorGUI.DisabledScope(page+1>=pages)) if(GUILayout.Button("Next",GUILayout.Width(90))){page++;scroll=Vector2.zero;}
            }
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var row in filtered.Skip(page*PageSize).Take(PageSize))
            {
                using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    EditorGUILayout.LabelField(row.code+"  |  "+row.key,EditorStyles.wordWrappedLabel);
                    if(!string.IsNullOrEmpty(row.path)) EditorGUILayout.LabelField(row.path,EditorStyles.wordWrappedMiniLabel);
                    if(!string.IsNullOrEmpty(row.before)) EditorGUILayout.LabelField("Before / context: "+row.before,EditorStyles.wordWrappedMiniLabel);
                    if(!string.IsNullOrEmpty(row.after)) EditorGUILayout.LabelField("After / type: "+row.after,EditorStyles.wordWrappedMiniLabel);
                    using(new EditorGUI.DisabledScope(stale||!HprResourceKeys.Stable||string.IsNullOrEmpty(row.guid)||string.IsNullOrEmpty(row.path)))
                        if(GUILayout.Button("Locate current asset",GUILayout.Width(150))) Ping(row.guid,row.path);
                }
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
