// Copyright (c) Multiverse. Original private evaluation, Editor only.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;
using UnityEngine.Events;
using Object = UnityEngine.Object;

namespace HPR.InputActionContracts
{
    [Serializable] public sealed class Finding
    {
        public string severity, code, path, location, message;
        // Exact saved asset identity; a path alone is not sufficient for imported subassets.
        public string sourceGuid, sourceKind;
        public long sourceLocalId;
    }
    [Serializable] public sealed class Report
    {
        public string schema="hpr-input-action-contracts-v1", unityVersion, inputSystemPackageVersion, folder, status="INCOMPLETE";
        public int inputAssetsInspected, referencesInspected, prefabsInspected, playersInspected;
        public int playersUsingUnityEvents, actionEventRoutesInspected, persistentListenerEntriesInspected;
        public int connectedCallbackEntriesInspected;
        // Opt-in scope is explicit in the report, including zero coverage.
        public bool consumerFieldsRequested;
        public int consumerComponentsInspected,consumerFieldsInspected,consumerFieldMetadataVisited;
        public int consumerNullIdentityUnavailable;
        public int errors,reviews,unverified;
        public List<Finding> findings=new List<Finding>();
    }
    public static class Scanner
    {
        public const int MaxPaths=2500, MaxObjects=8000, MaxFindings=4000;
        public const int MaxReportBytes=4*1024*1024;
        public const int MaxEventRoutes=8000, MaxListenerEntries=16000;
        public const int MaxConsumerComponents=8000, MaxConsumerFields=16000, MaxConsumerFieldMetadata=64000;
        static readonly string AssemblyName="Unity.InputSystem";
        sealed class Api
        {
            public Type asset,reference,player;
            public MethodInfo findAction,findMap,findScheme,findActionByNameOrId;
            public Type actionEvent;
            public PropertyInfo notifications,eventRoutes,eventId,eventName;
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
            // The inspected installed Input System versions use these PUBLIC
            // accessors without initializing actions or invoking callbacks.
            api.findActionByNameOrId=api.asset.GetMethod("FindAction",new[]{typeof(string),typeof(bool)});
            api.actionEvent=api.player.GetNestedType("ActionEvent",BindingFlags.Public);
            api.notifications=api.player.GetProperty("notificationBehavior");
            api.eventRoutes=api.player.GetProperty("actionEvents");
            if(api.actionEvent!=null)
            {
                api.eventId=api.actionEvent.GetProperty("actionId");
                api.eventName=api.actionEvent.GetProperty("actionName");
            }
            return api;
        }
        // A missing/unparseable package version is unknown, not proof that
        // the installed package contains a historical fix.
        public static string InputSystemVersionRisk(string version)
        {
            if(string.IsNullOrEmpty(version)) return "UNKNOWN";
            var parts=version.Split('.');
            if(parts.Length<2||!int.TryParse(parts[0],out var major)||
                !int.TryParse(parts[1],out var minor)||major<0||minor<0) return "UNKNOWN";
            return major>1||(major==1&&minor>=18)?"CURRENT":"OLDER";
        }
        static void Add(Report r,string severity,string code,string path,string loc,string msg,
            Object source=null,string kind=null)
        {
            if(r.findings.Count>=MaxFindings-1 && code!="SCAN_INCOMPLETE")throw new InvalidOperationException("Finding limit reached. Select a narrower folder.");
            var finding=new Finding{severity=severity,code=code,path=path,location=loc,message=msg};
            if(source!=null)
            {
                if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source,out string guid,out long id)||
                    string.IsNullOrEmpty(guid)||id==0||AssetDatabase.AssetPathToGUID(path)!=guid)
                    throw new InvalidOperationException("Saved source identity unavailable: "+path);
                finding.sourceGuid=guid;finding.sourceLocalId=id;finding.sourceKind=kind;
            }
            r.findings.Add(finding);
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
        static string Hierarchy(Component c,string label="PlayerInput")
        {
            var chain=new List<string>();
            for(var t=c.transform;t!=null;t=t.parent)chain.Add(t.name+"["+t.GetSiblingIndex()+"]");
            chain.Reverse();return string.Join("/",chain.ToArray())+" / "+label;
        }
        static string RefIdentity(Object obj)
        {
            if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj,out string guid,out long localId))
                throw new InvalidOperationException("Saved reference identity unavailable");
            return obj.name+" (local ID "+localId+")";
        }
        static void Reference(Report r,Api api,Object obj,string path)
        {
            ReferenceContract(r,api,obj,path,RefIdentity(obj),obj,"reference","");
        }
        // The same saved reference contract applies to an indexed reference
        // asset and to a typed prefab field pointing at one outside the scope.
        // Consumer findings navigate to the prefab, not an unrelated subasset.
        static void ReferenceContract(Report r,Api api,Object obj,string path,string loc,
            Object source,string kind,string prefix)
        {
            using(var s=new SerializedObject(obj))
            {
                var a=ObjectField(s,"m_Asset");var id=StringField(s,"m_ActionId");
                if(a==null)
                {
                    Add(r,string.IsNullOrEmpty(id)?"REVIEW":"ERROR",prefix+"REFERENCE_WITHOUT_ACTION_ASSET",path,loc,
                        "No saved action asset. An intentionally empty reference may be assigned later; inspect its consumers.",source,kind);
                    return;
                }
                if(!api.asset.IsInstanceOfType(a))throw new InvalidOperationException("Unexpected action asset type");
                if(!Guid.TryParse(id,out Guid g)||g==Guid.Empty)
                {
                    Add(r,"ERROR",prefix+"INVALID_ACTION_ID",path,loc,"Assigned asset has an absent or malformed saved action identifier.",source,kind);return;
                }
                if(api.findAction.Invoke(a,new object[]{g})==null)
                    Add(r,"ERROR",prefix+"MISSING_ACTION_ID",path,loc,"Saved action identifier "+id+" does not resolve in the assigned InputActionAsset. Inspect renamed/recreated actions and reassign deliberately.",source,kind);
            }
        }
        // A name-level check only: overload selection, signature, saved argument,
        // static target type and runtime invocation are deliberately not certified.
        // Look through declared methods at every inheritance level, without
        // invoking methods, constructing components or loading an assembly.
        static void Callback(Report r,UnityEventBase evt,int index,string method,
            string path,string location,GameObject prefab)
        {
            var target=evt.GetPersistentTarget(index);
            var loc=location+" / Listener ["+index+"]";
            r.connectedCallbackEntriesInspected++;
            if(target==null)
            {
                Add(r,"REVIEW","EVENT_CALLBACK_TARGET_UNRESOLVED",path,loc,
                    "The saved listener '"+method+"' has no live target object. Review the saved target or static callback; method availability cannot be determined.",
                    prefab,"prefab");
                return;
            }
            var type=target.GetType();
            for(var current=type;current!=null;current=current.BaseType)
            {
                if(current.GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|
                    BindingFlags.Static|BindingFlags.DeclaredOnly).Any(m=>m.Name==method))return;
            }
            Add(r,"ERROR","MISSING_EVENT_CALLBACK_METHOD",path,loc,
                "No method named '"+method+"' exists on the saved target type "+type.FullName+
                " or its base types. Review renamed or removed callbacks. This checks method names, not signatures.",
                prefab,"prefab");
        }
        // A saved enabled listener is evidence of an intended event route, not
        // proof that its target method is callable. Do not execute UnityEvents.
        static void ActionEventRoutes(Report r,Api api,Component player,Object asset,
            string path,string location,GameObject prefab)
        {
            if(api.notifications==null||!api.notifications.PropertyType.IsEnum)
                throw new InvalidOperationException("Unsupported PlayerInput notification behavior API.");
            string mode=api.notifications.GetValue(player)?.ToString();
            if(mode=="SendMessages"||mode=="BroadcastMessages"||mode=="InvokeCSharpEvents")return;
            if(mode!="InvokeUnityEvents")
                throw new InvalidOperationException("Unknown PlayerInput notification behavior: "+mode);
            r.playersUsingUnityEvents++;
            if(api.actionEvent==null||!typeof(UnityEventBase).IsAssignableFrom(api.actionEvent)||
                api.eventId==null||api.eventId.PropertyType!=typeof(string)||
                api.eventName==null||api.eventName.PropertyType!=typeof(string)||
                api.eventRoutes==null||api.findActionByNameOrId==null)
                throw new InvalidOperationException("Unsupported saved PlayerInput action-event API.");
            // With no saved action asset, resolution is intentionally
            // unverified (runtime assignment may be legitimate).
            if(asset==null)return;
            var routes=api.eventRoutes.GetValue(player) as IEnumerable;
            if(routes==null)throw new InvalidOperationException("Saved action-event collection unavailable.");
            int index=0;
            var configuredIds=new HashSet<Guid>();
            foreach(var route in routes)
            {
                if(r.actionEventRoutesInspected>=MaxEventRoutes)
                    throw new InvalidOperationException("Action-event route cap reached. Select a narrower folder.");
                if(route==null||!api.actionEvent.IsInstanceOfType(route)||!(route is UnityEventBase evt))
                    throw new InvalidOperationException("Unreadable saved action event.");
                string id=(string)api.eventId.GetValue(route)??"";
                string label=(string)api.eventName.GetValue(route)??"";
                string loc=location+" / Action event ["+index+++"]"+(label.Length==0?"":" "+label);
                int listeners=evt.GetPersistentEventCount();
                if(listeners<0||listeners>MaxListenerEntries-r.persistentListenerEntriesInspected)
                    throw new InvalidOperationException("Persistent listener cap reached. Select a narrower folder.");
                var configured=new List<KeyValuePair<int,string>>();
                for(int i=0;i<listeners;i++)
                {
                    var state=evt.GetPersistentListenerState(i);
                    if(state!=UnityEventCallState.Off&&state!=UnityEventCallState.RuntimeOnly&&
                        state!=UnityEventCallState.EditorAndRuntime)
                        throw new InvalidOperationException("Unknown persistent listener state.");
                    string method=evt.GetPersistentMethodName(i);
                    if(state!=UnityEventCallState.Off&&!string.IsNullOrEmpty(method))
                        configured.Add(new KeyValuePair<int,string>(i,method));
                    r.persistentListenerEntriesInspected++;
                }
                r.actionEventRoutesInspected++;
                // PlayerInput.InitializeActions uses FindAction(string), not
                // FindAction(Guid). A name-based identifier can resolve, and
                // must not be falsely diagnosed as disconnected.
                object resolved=null;
                bool malformed=false;
                if(id.Length!=0)
                {
                    try{resolved=api.findActionByNameOrId.Invoke(asset,new object[]{id,false});}
                    catch(TargetInvocationException ex) when(ex.InnerException is ArgumentException){malformed=true;}
                }
                if(resolved==null)
                {
                    string severity=configured.Count>0?"ERROR":"REVIEW";
                    string code=id.Length==0?"EVENT_ACTION_ID_UNSET":malformed?"INVALID_EVENT_ACTION":"MISSING_EVENT_ACTION";
                    Add(r,severity,code,path,loc,(id.Length==0?"The saved route has no action identifier.":
                        malformed?"The saved action path is malformed.":"The saved action identifier '"+id+"' does not resolve in the assigned action asset.")+
                        " Enabled saved listener entries: "+configured.Count+". Callback names on disconnected routes are not checked.",
                        prefab,"prefab");
                    continue;
                }
                if(!Guid.TryParse(id,out Guid stableId)||stableId==Guid.Empty||
                    !ReferenceEquals(api.findAction.Invoke(asset,new object[]{stableId}),resolved))
                    Add(r,"REVIEW","EVENT_ACTION_NAME_LOOKUP",path,loc,
                        "The saved identifier resolves by a name or path rather than a stable action GUID. Review renames or ambiguous names.",
                        prefab,"prefab");
                else if(configured.Count>0&&!configuredIds.Add(stableId))
                    Add(r,"REVIEW","DUPLICATE_CONFIGURED_EVENT_ROUTE",path,loc,
                        "More than one saved event row with enabled listener entries refers to this action GUID. Confirm that multiple callbacks are intentional.",
                        prefab,"prefab");
                foreach(var listener in configured)
                    Callback(r,evt,listener.Key,listener.Value,path,loc,prefab);
            }
        }
        static void Player(Report r,Api api,Component c,string path,GameObject prefab)
        {
            string loc=Hierarchy(c);
            using(var s=new SerializedObject(c))
            {
                var a=ObjectField(s,"m_Actions");
                string map=StringField(s,"m_DefaultActionMap"),scheme=StringField(s,"m_DefaultControlScheme");
                if(a==null)
                {
                    ActionEventRoutes(r,api,c,null,path,loc,prefab);
                    Add(r,"REVIEW","PLAYER_ACTION_ASSET_UNASSIGNED",path,loc,
                        "No saved actions asset. This may be assigned by runtime code; saved action-event routes cannot be resolved without it.",prefab,"prefab");return;
                }
                if(!api.asset.IsInstanceOfType(a))throw new InvalidOperationException("Unexpected PlayerInput action asset type");
                if(string.IsNullOrEmpty(map))
                    Add(r,"REVIEW","DEFAULT_MAP_UNSET",path,loc,"No default action map is configured. This can be intentional if the game explicitly enables actions.",prefab,"prefab");
                else if(api.findMap.Invoke(a,new object[]{map,false})==null)
                    Add(r,"ERROR","MISSING_DEFAULT_MAP",path,loc,"Saved default map '"+map+"' does not resolve in the assigned action asset.",prefab,"prefab");
                if(!string.IsNullOrEmpty(scheme)&&((int)api.findScheme.Invoke(a,new object[]{scheme}))<0)
                    Add(r,"ERROR","MISSING_DEFAULT_SCHEME",path,loc,"Saved default control scheme '"+scheme+"' does not exist in the assigned action asset.",prefab,"prefab");
                ActionEventRoutes(r,api,c,a,path,loc,prefab);
            }
        }
        // Restrict the optional extra scan to direct declared fields on saved
        // prefab MonoBehaviours. No user getter, field value, attribute
        // constructor, event, component initialization or package install.
        static bool SerializedFieldCandidate(FieldInfo f)
        {
            return !f.IsStatic&&!f.IsLiteral&&!f.IsInitOnly&&
                !f.IsDefined(typeof(NonSerializedAttribute),false)&&
                (f.IsPublic||f.IsDefined(typeof(SerializeField),false));
        }
        static int? OptionalSavedObjectIdentity(SerializedProperty p)
        {
            // The public legacy instance-ID accessor is version-dependent
            // (deprecated in newer editors). Do not require or compile against
            // it. Null is not proof of corruption, even when the ID is known.
            try
            {
                var accessor=typeof(SerializedProperty).GetProperty("objectReferenceInstanceIDValue",
                    BindingFlags.Instance|BindingFlags.Public);
                if(accessor==null||accessor.PropertyType!=typeof(int)||!accessor.CanRead)return null;
                return (int)accessor.GetValue(p,null);
            }
            catch(Exception){return null;}
        }
        static Object ReferenceAsset(Api api,Object reference)
        {
            if(reference==null||!api.reference.IsInstanceOfType(reference))return null;
            using(var s=new SerializedObject(reference))return ObjectField(s,"m_Asset");
        }
        static Object PlayerInputAsset(Api api,Component player)
        {
            if(player==null||!api.player.IsInstanceOfType(player))return null;
            using(var s=new SerializedObject(player))return ObjectField(s,"m_Actions");
        }
        static void ConsumerFields(Report r,Api api,GameObject prefab,string path,Action checkCancel)
        {
            var components=prefab.GetComponentsInChildren(typeof(MonoBehaviour),true);
            if(components==null)throw new InvalidOperationException("Saved prefab component enumeration unavailable.");
            var playerAssets=components.Where(c=>c!=null&&api.player.IsInstanceOfType(c))
                .Select(c=>PlayerInputAsset(api,c)).Where(a=>a!=null).Distinct().ToArray();
            int index=0;
            foreach(var c in components)
            {
                checkCancel();
                if(r.consumerComponentsInspected>=MaxConsumerComponents)
                    throw new InvalidOperationException("Prefab consumer component limit reached. Select a narrower folder.");
                if(c==null)throw new InvalidOperationException("A saved prefab script component is unavailable; direct input field coverage cannot be established: "+path);
                r.consumerComponentsInspected++;
                string loc=Hierarchy(c,"Script ["+(index++)+"] "+c.GetType().FullName);
                var fields=new List<FieldInfo>();
                for(var t=c.GetType();t!=null&&t!=typeof(MonoBehaviour);t=t.BaseType)
                {
                    foreach(var f in t.GetFields(BindingFlags.Instance|BindingFlags.Public|
                        BindingFlags.NonPublic|BindingFlags.DeclaredOnly))
                    {
                        if(r.consumerFieldMetadataVisited>=MaxConsumerFieldMetadata)
                            throw new InvalidOperationException("Prefab consumer field metadata limit reached. Select a narrower folder.");
                        r.consumerFieldMetadataVisited++;
                        if(SerializedFieldCandidate(f))fields.Add(f);
                    }
                }
                var direct=fields.Where(f=>f.FieldType==api.reference)
                    .OrderBy(f=>f.Name,StringComparer.Ordinal).ToArray();
                if(direct.Length==0)continue;
                using(var serialized=new SerializedObject(c))
                {
                    foreach(var f in direct)
                    {
                        checkCancel();
                        if(r.consumerFieldsInspected>=MaxConsumerFields)
                            throw new InvalidOperationException("Direct prefab input field limit reached. Select a narrower folder.");
                        if(fields.Count(x=>x.Name==f.Name)!=1)
                            throw new InvalidOperationException("Ambiguous serialized direct input field name: "+loc+" / "+f.Name);
                        string fieldLoc=loc+" / "+f.Name;
                        var property=serialized.FindProperty(f.Name);
                        if(property==null||property.propertyType!=SerializedPropertyType.ObjectReference)
                            throw new InvalidOperationException("Declared direct input field has no supported saved object property: "+path+" / "+fieldLoc);
                        r.consumerFieldsInspected++;
                        var target=property.objectReferenceValue;
                        if(target==null)
                        {
                            int? id=OptionalSavedObjectIdentity(property);
                            if(!id.HasValue)r.consumerNullIdentityUnavailable++;
                            bool unresolved=id.HasValue&&id.Value!=0;
                            Add(r,"REVIEW",unresolved?"CONSUMER_REFERENCE_UNRESOLVED":"CONSUMER_REFERENCE_NULL",
                                path,fieldLoc,unresolved?
                                "The saved direct field has a nonzero object identity but no resolvable object in this editor. Review its original assignment; runtime behavior is not established.":
                                "No resolvable saved InputActionReference. This can be intentional or an assignment may have been lost. "+
                                (!id.HasValue?"The public saved object identity accessor was unavailable. ":"")+"Check whether this field is needed.",
                                prefab,"prefab");
                            continue;
                        }
                        if(!api.reference.IsInstanceOfType(target))
                            throw new InvalidOperationException("Unexpected direct input field object type: "+path+" / "+fieldLoc);
                        var referenceAsset=ReferenceAsset(api,target);
                        if(playerAssets.Length>0 && referenceAsset!=null && !playerAssets.Contains(referenceAsset))
                            Add(r,"REVIEW","CONSUMER_REFERENCE_ASSET_MISMATCH",path,fieldLoc,
                                "This direct InputActionReference resolves from a different InputActionAsset than every saved PlayerInput on this prefab. Review the intended asset relationship; PlayerInput may use its own asset instance at runtime.",
                                prefab,"prefab");
                        ReferenceContract(r,api,target,path,fieldLoc,prefab,"prefab","CONSUMER_");
                    }
                }
            }
        }
        // Never fall back to another object at the same path. A stale report
        // is navigable only when its saved GUID and local identifier agree.
        public static Object ResolveSource(Finding f)
        {
            if(f==null||string.IsNullOrEmpty(f.path)||!f.path.StartsWith("Assets/",StringComparison.Ordinal)||
                f.path.Contains("\\")||f.path.Split('/').Any(v=>v==""||v=="."||v=="..")||
                string.IsNullOrEmpty(f.sourceGuid)||f.sourceLocalId==0||
                (f.sourceKind!="reference"&&f.sourceKind!="prefab")||
                AssetDatabase.AssetPathToGUID(f.path)!=f.sourceGuid)return null;
            var objects=f.sourceKind=="reference"?AssetDatabase.LoadAllAssetsAtPath(f.path):
                new[]{AssetDatabase.LoadMainAssetAtPath(f.path)};
            Object found=null;
            foreach(var obj in objects??Array.Empty<Object>())
            {
                if(obj==null||!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj,out string guid,out long id)||
                    guid!=f.sourceGuid||id!=f.sourceLocalId)continue;
                if(found!=null)return null;
                found=obj;
            }
            return found;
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
            => Scan(folder,stop,false);
        public static Report Scan(string folder,Func<int,int,bool> stop,bool inspectConsumerFields)
        {
            var r=new Report{unityVersion=Application.unityVersion,folder=folder,
                consumerFieldsRequested=inspectConsumerFields};
            try
            {
                var asm=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a=>a.GetName().Name==AssemblyName);
                var pkg=asm!=null?PackageInfo.FindForAssembly(asm):null;
                r.inputSystemPackageVersion=pkg!=null?pkg.version:"";
            }
            catch { r.inputSystemPackageVersion=""; }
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
                        if(api.asset.IsInstanceOfType(obj)){if(r.inputAssetsInspected+r.referencesInspected+r.playersInspected>=MaxObjects)throw new InvalidOperationException("Combined object cap reached.");r.inputAssetsInspected++;seen=true;}
                        else if(api.reference.IsInstanceOfType(obj))
                        {
                            if(r.inputAssetsInspected+r.referencesInspected+r.playersInspected>=MaxObjects)throw new InvalidOperationException("Combined object cap reached.");
                            r.referencesInspected++;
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
                        if(r.inputAssetsInspected+r.referencesInspected+r.playersInspected>=MaxObjects)throw new InvalidOperationException("Combined object cap reached.");
                        r.playersInspected++;
                        Player(r,api,c,path,prefab);
                    }
                    if(inspectConsumerFields)
                        ConsumerFields(r,api,prefab,path,()=>Tick(stop,done-1,total));
                }
                // This is a package-level historical review, not a per-prefab
                // defect. Emit it once only when a direct reference consumer
                // field was actually observed in the requested scan scope.
                if(inspectConsumerFields&&r.consumerFieldsInspected>0)
                {
                    var risk=InputSystemVersionRisk(r.inputSystemPackageVersion);
                    if(risk=="OLDER")
                        Add(r,"REVIEW","INPUT_ACTION_REFERENCE_PACKAGE_RISK",folder,"InputActionReference consumer fields",
                            "Installed Input System "+r.inputSystemPackageVersion+" predates Unity's 1.18.0 fix for saved InputActionReference assignments. Verify the inspected prefab fields after editing; this does not prove a lost assignment.");
                    else if(risk=="UNKNOWN")
                        Add(r,"REVIEW","INPUT_SYSTEM_PACKAGE_VERSION_UNKNOWN",folder,"InputActionReference consumer fields",
                            "Installed Input System package version could not be established; the historical 1.18.0 persistence-fix status is unverified.");
                }
                if(r.inputAssetsInspected+r.referencesInspected+r.playersInspected+r.consumerFieldsInspected==0)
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
        int page,severityFilter;Vector2 scroll;
        bool inspectConsumerFields;
        public static AuditWindow Open()
        {
            var w=GetWindow<AuditWindow>("Input Action Contracts");w.minSize=new Vector2(680,440);w.Show();return w;
        }
        [MenuItem("Tools/HPR/Input Action Contracts")] static void Menu()=>Open();
        internal static string TitleFor(string code)
        {
            switch(code)
            {
                case "REFERENCE_WITHOUT_ACTION_ASSET":return "Action asset missing";
                case "INVALID_ACTION_ID":return "Invalid action identifier";
                case "MISSING_ACTION_ID":return "Missing action reference";
                case "PLAYER_ACTION_ASSET_UNASSIGNED":return "Player actions asset not assigned";
                case "DEFAULT_MAP_UNSET":return "Default action map not set";
                case "MISSING_DEFAULT_MAP":return "Missing default action map";
                case "MISSING_DEFAULT_SCHEME":return "Missing default control scheme";
                case "NO_INPUT_CONFIGURATION_IN_SCOPE":return "No saved input configuration inspected";
                case "EVENT_ACTION_ID_UNSET":return "Action event has no action identifier";
                case "INVALID_EVENT_ACTION":return "Action event lookup is malformed";
                case "MISSING_EVENT_ACTION":return "Action event points to a missing action";
                case "EVENT_ACTION_NAME_LOOKUP":return "Action event uses a name or path";
                case "DUPLICATE_CONFIGURED_EVENT_ROUTE":return "Multiple configured events for one action";
                case "MISSING_EVENT_CALLBACK_METHOD":return "Saved callback method name missing";
                case "EVENT_CALLBACK_TARGET_UNRESOLVED":return "Saved callback target unresolved";
                case "CONSUMER_REFERENCE_NULL":return "Direct prefab input field not assigned or unresolved";
                case "CONSUMER_REFERENCE_UNRESOLVED":return "Direct prefab input object unresolved";
                case "CONSUMER_REFERENCE_WITHOUT_ACTION_ASSET":return "Prefab field reference has no action asset";
                case "CONSUMER_INVALID_ACTION_ID":return "Prefab field has invalid action identifier";
                case "CONSUMER_MISSING_ACTION_ID":return "Prefab field points to missing action";
                case "SCAN_INCOMPLETE":return "Scan coverage incomplete";
                default:return "Unrecognized diagnostic";
            }
        }
        static string StatusTitle(string status)
        {
            switch(status)
            {
                case "ISSUES_FOUND":return "Saved configuration issues found";
                case "REVIEW_REQUIRED":return "Review needed";
                case "CLEAR_WITH_LIMITS":return "No issues in checked configuration";
                default:return "Scan incomplete";
            }
        }
        internal static List<Finding> FilterFindings(Report r,string query,int severity)
        {
            string q=query??"";
            return (r?.findings??new List<Finding>()).Where(f=>f!=null&&
                (severity==0||severity==1&&f.severity=="ERROR"||severity==2&&f.severity=="REVIEW"||
                 severity==3&&f.severity!="ERROR"&&f.severity!="REVIEW")&&
                (TitleFor(f.code)+" "+f.code+" "+f.path+" "+f.location+" "+f.message)
                  .IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).ToList();
        }
        void ClearFilters()
        {
            GUI.FocusControl(null);GUIUtility.keyboardControl=0;EditorGUIUtility.editingTextField=false;
            search="";page=severityFilter=0;
        }
        void OnGUI()
        {
            GUILayout.Label("Input Action Contracts",EditorStyles.largeLabel);
            EditorGUILayout.HelpBox("Read-only saved Input System references, prefab PlayerInput defaults, action-event routes and connected callback names. No signature, runtime or device certification.",MessageType.Info);
            folder=(DefaultAsset)EditorGUILayout.ObjectField("Assets folder (optional)",folder,typeof(DefaultAsset),false);
            string scope=folder==null?"Assets":AssetDatabase.GetAssetPath(folder);
            // Use a full-row checkbox rather than the default fixed-width label column.
            inspectConsumerFields=EditorGUILayout.ToggleLeft("Inspect direct prefab input fields",inspectConsumerFields);
            EditorGUILayout.HelpBox("Optional: inspect direct serialized InputActionReference fields on prefab scripts, including inactive components. Unassigned fields require review, not automatic repair. Arrays, nested objects and scenes are outside this scope.",MessageType.Info);
            bool busy=EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode;
            if(busy)EditorGUILayout.HelpBox("Scan is available in stable Edit Mode only. Existing findings are from the previous scan.",MessageType.Info);
            EditorGUI.BeginDisabledGroup(busy);
            bool scan=GUILayout.Button("Scan saved input configuration",GUILayout.Height(32));
            EditorGUI.EndDisabledGroup();
            if(scan&&!busy)
            {
                try{report=Scanner.Scan(scope,(n,total)=>EditorUtility.DisplayCancelableProgressBar(
                    "Input Action Contracts","Inspecting saved assets",total==0?0f:(float)n/total),inspectConsumerFields);ClearFilters();message="Scan finished.";}
                finally{EditorUtility.ClearProgressBar();}
            }
            EditorGUILayout.LabelField(message,EditorStyles.wordWrappedLabel);
            if(report==null)return;
            EditorGUILayout.LabelField("Scanned folder: "+report.folder,EditorStyles.wordWrappedLabel);
            if(!string.Equals(scope,report.folder,StringComparison.Ordinal))
                EditorGUILayout.HelpBox("Selected folder "+scope+" differs from the previous scan. Scan again to inspect the new folder.",MessageType.Warning);
            EditorGUILayout.HelpBox(StatusTitle(report.status)+" | "+report.errors+" errors, "+report.reviews+" reviews, "+report.unverified+" incomplete",
                report.status=="INCOMPLETE"?MessageType.Error:report.errors>0?MessageType.Warning:MessageType.Info);
            EditorGUILayout.LabelField("References "+report.referencesInspected+" | PlayerInput "+report.playersInspected+" | Prefabs "+report.prefabsInspected);
            EditorGUILayout.LabelField("Unity event players "+report.playersUsingUnityEvents+
                " | Action event rows "+report.actionEventRoutesInspected+
                " | Saved listener entries "+report.persistentListenerEntriesInspected);
            EditorGUILayout.LabelField("Connected callback names/targets inspected "+report.connectedCallbackEntriesInspected);
            EditorGUILayout.LabelField(report.consumerFieldsRequested?
                "Direct prefab fields inspected "+report.consumerFieldsInspected+" | Script components inspected "+report.consumerComponentsInspected:
                "Direct prefab field scan was not requested.");
            if(report.consumerNullIdentityUnavailable>0)
                EditorGUILayout.LabelField("Null fields with unavailable object identity "+report.consumerNullIdentityUnavailable);
            if(inspectConsumerFields!=report.consumerFieldsRequested)
                EditorGUILayout.HelpBox("The direct prefab field setting differs from the previous scan. Scan again for the selected coverage.",MessageType.Warning);
            var next=EditorGUILayout.TextField("Search findings",search);
            if(next!=search){search=next;page=0;}
            int nextSeverity=EditorGUILayout.Popup("Severity",severityFilter,new[]{"All findings","Errors","Reviews","Incomplete"});
            if(nextSeverity!=severityFilter){severityFilter=nextSeverity;page=0;}
            if(GUILayout.Button("Clear filters"))ClearFilters();
            var visible=FilterFindings(report,search,severityFilter);
            EditorGUILayout.LabelField(visible.Count+" matching records of "+report.findings.Count);
            if(visible.Count==0)EditorGUILayout.HelpBox("No matching records. The original scan result above is unchanged.",MessageType.Info);
            int pages=Math.Max(1,(visible.Count+7)/8);page=Math.Min(page,pages-1);
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Previous")&&page>0)page--;
            EditorGUILayout.LabelField("Page "+(page+1)+" of "+pages);
            if(GUILayout.Button("Next")&&page<pages-1)page++;
            EditorGUILayout.EndHorizontal();
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var f in visible.Skip(page*8).Take(8))
            {
                string severity=f.severity=="ERROR"?"Error":f.severity=="REVIEW"?"Review":"Incomplete";
                GUILayout.Label(severity+" — "+TitleFor(f.code),EditorStyles.boldLabel);
                EditorGUILayout.LabelField(f.path+" | "+f.location,EditorStyles.wordWrappedLabel);
                EditorGUILayout.LabelField(f.message,EditorStyles.wordWrappedLabel);
                if((f.sourceKind=="reference"||f.sourceKind=="prefab")&&
                    GUILayout.Button(f.sourceKind=="reference"?"Select exact reference":"Select source prefab"))
                {
                    try
                    {
                        var o=Scanner.ResolveSource(f);
                        if(o!=null){Selection.activeObject=o;EditorGUIUtility.PingObject(o);message="Saved source selected.";}
                        else message="Saved source identity has changed; rescan before selecting it.";
                    }
                    catch(Exception ex){message="Source selection failed; rescan. "+ex.GetBaseException().Message;}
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
