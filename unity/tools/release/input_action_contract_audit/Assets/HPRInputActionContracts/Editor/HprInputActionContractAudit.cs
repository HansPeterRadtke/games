// Copyright (c) Multiverse. Original private evaluation, Editor only.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HPR.InputActionContracts
{
    [Serializable] public sealed class Finding
    {
        public string severity, code, path, location, message;
    }
    [Serializable] public sealed class Report
    {
        public string schema="hpr-input-action-contracts-v1", unityVersion, folder, status="INCOMPLETE";
        public int inputAssetsInspected, referencesInspected, prefabsInspected, playersInspected;
        public int errors,reviews,unverified;
        public List<Finding> findings=new List<Finding>();
    }
    public static class Scanner
    {
        public const int MaxPaths=2500, MaxObjects=8000, MaxFindings=4000;
        public const int MaxReportBytes=4*1024*1024;
        static readonly string AssemblyName="Unity.InputSystem";
        sealed class Api
        {
            public Type asset,reference,player;
            public MethodInfo findAction,findMap,findScheme;
        }
        static Api GetApi()
        {
            // Only the installed official assembly is inspected. No dependency
            // download, assembly loading, user callback or runtime enabling.
            var assemblies=AppDomain.CurrentDomain.GetAssemblies().Where(a=>a.GetName().Name==AssemblyName).ToArray();
            if(assemblies.Length!=1) return null;
            var a=assemblies[0];
            var api=new Api{
                asset=a.GetType("UnityEngine.InputSystem.InputActionAsset"),
                reference=a.GetType("UnityEngine.InputSystem.InputActionReference"),
                player=a.GetType("UnityEngine.InputSystem.PlayerInput")};
            if(api.asset==null||api.reference==null||api.player==null)return null;
            api.findAction=api.asset.GetMethod("FindAction",new[]{typeof(Guid)});
            api.findMap=api.asset.GetMethod("FindActionMap",new[]{typeof(string),typeof(bool)});
            api.findScheme=api.asset.GetMethod("FindControlSchemeIndex",new[]{typeof(string)});
            if(api.findAction==null||api.findMap==null||api.findScheme==null||
                api.findScheme.ReturnType!=typeof(int))return null;
            return api;
        }
        static void Add(Report r,string severity,string code,string path,string loc,string msg)
        {
            if(r.findings.Count>=MaxFindings-1 && code!="SCAN_INCOMPLETE")throw new InvalidOperationException("Finding limit reached. Select a narrower folder.");
            r.findings.Add(new Finding{severity=severity,code=code,path=path,location=loc,message=msg});
            if(severity=="ERROR")r.errors++;
            else if(severity=="REVIEW")r.reviews++;
            else if(severity=="UNKNOWN")r.unverified++;
        }
        static SerializedProperty Field(SerializedObject o,string name,SerializedPropertyType type)
        {
            var p=o.FindProperty(name);
            if(p==null||p.propertyType!=type)
                throw new InvalidOperationException("Unsupported saved Input System property: "+name);
            return p;
        }
        static Object ObjectField(SerializedObject s,string name)=>Field(s,name,SerializedPropertyType.ObjectReference).objectReferenceValue;
        static string StringField(SerializedObject s,string name)=>Field(s,name,SerializedPropertyType.String).stringValue??"";
        static string Hierarchy(Component c)
        {
            var chain=new List<string>();
            for(var t=c.transform;t!=null;t=t.parent)chain.Add(t.name+"["+t.GetSiblingIndex()+"]");
            chain.Reverse();return string.Join("/",chain.ToArray())+" / PlayerInput";
        }
        static string RefIdentity(Object obj)
        {
            if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj,out string guid,out long localId))
                throw new InvalidOperationException("Saved reference identity unavailable");
            return obj.name+" (local ID "+localId+")";
        }
        static void Reference(Report r,Api api,Object obj,string path)
        {
            var loc=RefIdentity(obj);
            using(var s=new SerializedObject(obj))
            {
                var a=ObjectField(s,"m_Asset");var id=StringField(s,"m_ActionId");
                if(a==null)
                {
                    Add(r,string.IsNullOrEmpty(id)?"REVIEW":"ERROR","REFERENCE_WITHOUT_ACTION_ASSET",path,loc,
                        "No saved action asset. An intentionally empty standalone reference may be assigned later; inspect its consumers.");
                    return;
                }
                if(!api.asset.IsInstanceOfType(a))throw new InvalidOperationException("Unexpected action asset type");
                if(!Guid.TryParse(id,out Guid g)||g==Guid.Empty)
                {
                    Add(r,"ERROR","INVALID_ACTION_ID",path,loc,"Assigned asset has an absent or malformed saved action identifier.");return;
                }
                if(api.findAction.Invoke(a,new object[]{g})==null)
                    Add(r,"ERROR","MISSING_ACTION_ID",path,loc,"Saved action identifier "+id+" does not resolve in the assigned InputActionAsset. Inspect renamed/recreated actions and reassign deliberately.");
            }
        }
        static void Player(Report r,Api api,Component c,string path)
        {
            string loc=Hierarchy(c);
            using(var s=new SerializedObject(c))
            {
                var a=ObjectField(s,"m_Actions");
                string map=StringField(s,"m_DefaultActionMap"),scheme=StringField(s,"m_DefaultControlScheme");
                if(a==null)
                {
                    Add(r,"REVIEW","PLAYER_ACTION_ASSET_UNASSIGNED",path,loc,
                        "No saved actions asset. This may be assigned by your own runtime code.");return;
                }
                if(!api.asset.IsInstanceOfType(a))throw new InvalidOperationException("Unexpected PlayerInput action asset type");
                if(string.IsNullOrEmpty(map))
                    Add(r,"REVIEW","DEFAULT_MAP_UNSET",path,loc,"No default action map is configured. This can be intentional if the game explicitly enables actions.");
                else if(api.findMap.Invoke(a,new object[]{map,false})==null)
                    Add(r,"ERROR","MISSING_DEFAULT_MAP",path,loc,"Saved default map '"+map+"' does not resolve in the assigned action asset.");
                if(!string.IsNullOrEmpty(scheme)&&((int)api.findScheme.Invoke(a,new object[]{scheme}))<0)
                    Add(r,"ERROR","MISSING_DEFAULT_SCHEME",path,loc,"Saved default control scheme '"+scheme+"' does not exist in the assigned action asset.");
            }
        }
        static bool Scope(string s)
        {
            return s!=null&&(s=="Assets"||s.StartsWith("Assets/",StringComparison.Ordinal))&&
                !s.Contains("\\")&&!s.Split('/').Any(v=>v==""||v=="."||v=="..")&&AssetDatabase.IsValidFolder(s);
        }
        static string[] Paths(string filter,string folder)
        {
            var ids=AssetDatabase.FindAssets(filter,new[]{folder});
            if(ids==null||ids.Length>MaxPaths)throw new InvalidOperationException("Path limit or unavailable asset index");
            var paths=ids.Select(AssetDatabase.GUIDToAssetPath).ToArray();
            if(paths.Any(p=>string.IsNullOrEmpty(p)||!p.StartsWith(folder+"/",StringComparison.Ordinal)))
                throw new InvalidOperationException("Asset index returned an unresolved or out-of-scope path");
            return paths.Distinct(StringComparer.Ordinal).OrderBy(p=>p,StringComparer.Ordinal).ToArray();
        }
        static void Tick(Func<int,int,bool> stop,int n,int total)
        {if(stop!=null&&stop(n,total))throw new OperationCanceledException("Scan canceled by user");}
        public static Report Scan(string folder="Assets",Func<int,int,bool> stop=null)
        {
            var r=new Report{unityVersion=Application.unityVersion,folder=folder};
            try
            {
                if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Scan saved assets in stable Edit Mode.");
                if(!Scope(folder))throw new InvalidOperationException("Select an existing Assets folder.");
                var api=GetApi();
                if(api==null)throw new InvalidOperationException("Installed Input System types or saved-contract API unavailable. Install/enable the package yourself if required.");
                var refs=Paths("t:InputActionReference",folder).Concat(Paths("t:InputActionAsset",folder))
                    .Distinct(StringComparer.Ordinal).OrderBy(p=>p,StringComparer.Ordinal).ToArray();
                var prefabs=Paths("t:Prefab",folder);
                if(refs.Length+prefabs.Length>MaxPaths)throw new InvalidOperationException("Combined path cap exceeded.");
                int done=0,total=refs.Length+prefabs.Length;
                foreach(var path in refs)
                {
                    Tick(stop,done++,total);
                    var objects=AssetDatabase.LoadAllAssetsAtPath(path);
                    if(objects==null||objects.Length==0)throw new InvalidOperationException("Could not inspect saved assets at "+path);
                    bool seen=false;
                    foreach(var obj in objects)
                    {
                        if(obj==null)continue;
                        if(api.asset.IsInstanceOfType(obj)){if(++r.inputAssetsInspected>MaxObjects)throw new InvalidOperationException("Input asset cap reached.");seen=true;}
                        else if(api.reference.IsInstanceOfType(obj))
                        {
                            if(++r.referencesInspected+r.inputAssetsInspected>MaxObjects)throw new InvalidOperationException("Input object cap reached.");
                            seen=true;Reference(r,api,obj,path);
                        }
                    }
                    if(!seen)throw new InvalidOperationException("Indexed input asset type unavailable: "+path);
                }
                foreach(var path in prefabs)
                {
                    Tick(stop,done++,total);
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if(prefab==null)throw new InvalidOperationException("Saved prefab not loadable: "+path);
                    r.prefabsInspected++;
                    foreach(var c in prefab.GetComponentsInChildren(api.player,true))
                    {
                        if(c==null)throw new InvalidOperationException("PlayerInput component unavailable");
                        if(++r.playersInspected+r.referencesInspected+r.inputAssetsInspected>MaxObjects)throw new InvalidOperationException("Combined object cap reached.");
                        Player(r,api,c,path);
                    }
                }
                if(r.inputAssetsInspected+r.referencesInspected+r.playersInspected==0)
                    Add(r,"REVIEW","NO_INPUT_CONFIGURATION_IN_SCOPE",folder,"","No indexed saved action asset, reference or PlayerInput inspected. This does not establish project input health.");
                r.status=r.errors>0?"ISSUES_FOUND":r.reviews>0?"REVIEW_REQUIRED":"CLEAR_WITH_LIMITS";
            }
            catch(Exception ex)
            {
                Add(r,"UNKNOWN","SCAN_INCOMPLETE",folder,"",ex.GetBaseException().Message);
                r.status="INCOMPLETE";
            }
            return r;
        }
        public static void Export(Report report,string path)
        {
            if(report==null||!Path.IsPathRooted(path??"")||!path.EndsWith(".json",StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Choose a new absolute JSON filename.");
            string full=Path.GetFullPath(path),project=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
            foreach(string start in new[]{Path.GetDirectoryName(full),project})
                for(var d=new DirectoryInfo(start);d!=null;d=d.Parent)
                    if(!d.Exists||(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Use an existing unlinked directory.");
            if(full.StartsWith(project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||full.Equals(project,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Choose an output outside the Unity project.");
            var bytes=new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(report,true));
            if(bytes.Length>MaxReportBytes)throw new IOException("Report exceeds four megabytes.");
            using(var f=new FileStream(full,FileMode.CreateNew,FileAccess.Write,FileShare.None))f.Write(bytes,0,bytes.Length);
        }
    }
    public sealed class AuditWindow:EditorWindow
    {
        DefaultAsset folder;Report report;string search="",message="Choose a folder or scan all Assets.";
        int page;Vector2 scroll;
        public static AuditWindow Open()
        {
            var w=GetWindow<AuditWindow>("Input Action Contracts");w.minSize=new Vector2(680,440);w.Show();return w;
        }
        [MenuItem("Tools/HPR/Input Action Contracts")] static void Menu()=>Open();
        void OnGUI()
        {
            GUILayout.Label("Input Action Contracts",EditorStyles.largeLabel);
            EditorGUILayout.HelpBox("Read-only saved Input System references and prefab PlayerInput defaults. No runtime or device certification.",MessageType.Info);
            folder=(DefaultAsset)EditorGUILayout.ObjectField("Assets folder (optional)",folder,typeof(DefaultAsset),false);
            if(GUILayout.Button("Scan saved input configuration",GUILayout.Height(32)))
            {
                string scope=folder==null?"Assets":AssetDatabase.GetAssetPath(folder);
                try{report=Scanner.Scan(scope,(n,total)=>EditorUtility.DisplayCancelableProgressBar(
                    "Input Action Contracts","Inspecting saved assets",total==0?0f:(float)n/total));page=0;message="Scan finished.";}
                finally{EditorUtility.ClearProgressBar();}
            }
            EditorGUILayout.LabelField(message,EditorStyles.wordWrappedLabel);
            if(report==null)return;
            EditorGUILayout.HelpBox(report.status+" | "+report.errors+" errors, "+report.reviews+" reviews, "+report.unverified+" incomplete",
                report.status=="INCOMPLETE"?MessageType.Error:report.errors>0?MessageType.Warning:MessageType.Info);
            EditorGUILayout.LabelField("References "+report.referencesInspected+" | PlayerInput "+report.playersInspected+" | Prefabs "+report.prefabsInspected);
            var next=EditorGUILayout.TextField("Search findings",search);
            if(next!=search){search=next;page=0;}
            if(GUILayout.Button("Clear search")){GUI.FocusControl(null);GUIUtility.keyboardControl=0;EditorGUIUtility.editingTextField=false;search="";page=0;}
            var visible=report.findings.Where(f=>(f.code+" "+f.path+" "+f.location+" "+f.message).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
            EditorGUILayout.LabelField(visible.Length+" matching records of "+report.findings.Count);
            if(visible.Length==0)EditorGUILayout.HelpBox("No matching records. The original scan result above is unchanged.",MessageType.Info);
            int pages=Math.Max(1,(visible.Length+7)/8);page=Math.Min(page,pages-1);
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Previous")&&page>0)page--;
            EditorGUILayout.LabelField("Page "+(page+1)+" of "+pages);
            if(GUILayout.Button("Next")&&page<pages-1)page++;
            EditorGUILayout.EndHorizontal();
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var f in visible.Skip(page*8).Take(8))
            {
                GUILayout.Label(f.severity+" — "+f.code,EditorStyles.boldLabel);
                EditorGUILayout.LabelField(f.path+" | "+f.location,EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(f.message,EditorStyles.wordWrappedLabel);
                if(f.path!=null&&f.path.StartsWith("Assets/",StringComparison.Ordinal)&&GUILayout.Button("Select source asset"))
                {
                    var o=AssetDatabase.LoadMainAssetAtPath(f.path);if(o!=null){Selection.activeObject=o;EditorGUIUtility.PingObject(o);}
                }
                GUILayout.Space(6);
            }
            EditorGUILayout.EndScrollView();
            if(GUILayout.Button("Export JSON to NEW external file"))
            {
                var path=EditorUtility.SaveFilePanel("Save Input Action Contracts","","input-action-contracts.json","json");
                if(!string.IsNullOrEmpty(path))
                    try{Scanner.Export(report,path);message="Report saved.";}catch(Exception ex){message="Report not written: "+ex.Message;}
            }
        }
    }
}
#endif
