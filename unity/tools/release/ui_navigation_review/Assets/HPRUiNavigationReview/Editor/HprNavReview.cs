#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HPR.UiNavigationReview
{
    public static class HprNavReview
    {
        static Type SelectableType()
        {
            // Do not load assemblies, call custom Selectable methods, or install packages.
            var types=AppDomain.CurrentDomain.GetAssemblies()
                .Where(a=>a.GetName().Name=="UnityEngine.UI")
                .Select(a=>a.GetType("UnityEngine.UI.Selectable",false)).Where(t=>t!=null).Distinct().ToArray();
            if(types.Length!=1||!typeof(Behaviour).IsAssignableFrom(types[0]))
                throw new InvalidOperationException("Supported installed uGUI Selectable API not found.");
            return types[0];
        }
        static SerializedProperty Field(SerializedObject so,string name,SerializedPropertyType type)
        {
            var p=so.FindProperty(name);
            if(p==null||p.propertyType!=type)throw new InvalidOperationException("Unsupported saved Selectable field: "+name);
            return p;
        }
        static bool HasReferenceId(SerializedProperty p)
        {
#if UNITY_6000_6_OR_NEWER
            return !p.objectReferenceEntityIdValue.Equals(EntityId.None);
#else
            return p.objectReferenceInstanceIDValue!=0;
#endif
        }
        public static NavReport Scan(GameObject root,Component entry=null,Func<bool> cancel=null)
        {
            var r=new NavReport{unityVersion=Application.unityVersion,entryRequested=entry!=null};
            try
            {
                if(root==null)throw new ArgumentException("Select the exact menu root.");
                if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Review only in stable Edit Mode.");
                Type type=SelectableType();
                void Check(){if(cancel!=null&&cancel())throw new OperationCanceledException();}
                bool active=true,group=false;int components=0,ancestors=0,transforms=0;
                for(var p=root.transform.parent;p!=null;p=p.parent)
                {
                    Check();if(++ancestors>256)throw new InvalidOperationException("Ancestor limit reached.");
                    active&=p.gameObject.activeSelf;
                    var cs=p.GetComponents<Component>();components+=cs.Length;
                    if(components>NavGraph.MaxComponents||cs.Any(x=>x==null))throw new InvalidOperationException("Ancestor component bound or missing script.");
                    group|=cs.Any(x=>x.GetType().FullName=="UnityEngine.CanvasGroup");
                }
                var queue=new Stack<(Transform t,string id,string label,bool active,bool group)>();
                queue.Push((root.transform,"0",root.name,active,group));
                var objects=new Dictionary<Component,NavNode>();
                while(queue.Count>0)
                {
                    Check();var item=queue.Pop();
                    if(++transforms>NavGraph.MaxTransforms||item.label.Length>NavGraph.MaxLabel)
                        throw new InvalidOperationException("Hierarchy or label limit reached.");
                    var cs=item.t.GetComponents<Component>();components+=cs.Length;
                    if(components>NavGraph.MaxComponents||cs.Any(x=>x==null))
                        throw new InvalidOperationException("Component limit or missing script; coverage incomplete.");
                    bool a=item.active&&item.t.gameObject.activeSelf;
                    bool cg=item.group||cs.Any(x=>x.GetType().FullName=="UnityEngine.CanvasGroup");
                    int slot=0;
                    foreach(var c in cs)
                    {
                        Check();if(!type.IsInstanceOfType(c))continue;
                        if(objects.Count>=NavGraph.MaxNodes)throw new InvalidOperationException("Selectable limit reached.");
                        var so=new SerializedObject(c);
                        var mode=Field(so,"m_Navigation.m_Mode",SerializedPropertyType.Enum).intValue;
                        var interact=Field(so,"m_Interactable",SerializedPropertyType.Boolean).boolValue;
                        objects.Add(c,new NavNode{id=item.id+":"+slot,label=item.label+" ["+c.GetType().Name+" #"+slot+"]",
                          mode=mode,active=a,enabled=((Behaviour)c).enabled,localInteractable=interact,groupPresent=cg});
                        slot++;
                    }
                    int count=item.t.childCount;
                    if(count>NavGraph.MaxTransforms-transforms-queue.Count)throw new InvalidOperationException("Hierarchy limit reached.");
                    for(int i=count-1;i>=0;i--)
                    {
                        var child=item.t.GetChild(i);
                        queue.Push((child,item.id+"/"+i,item.label+"/"+child.name+" ["+i+"]",a,cg));
                    }
                }
                if(entry!=null&&!objects.ContainsKey(entry))throw new ArgumentException("Entry must be an exact Selectable component inside the selected root.");
                foreach(var pair in objects)
                {
                    Check();if(pair.Value.mode!=4)continue;
                    var so=new SerializedObject(pair.Key);
                    foreach(var direction in NavGraph.Directions)
                    {
                        var p=Field(so,"m_Navigation.m_SelectOn"+direction,SerializedPropertyType.ObjectReference);
                        var obj=p.objectReferenceValue;
                        var link=new NavLink{direction=direction,targetId="",targetLabel="",referenceState="empty"};
                        if(obj==null)
                        {
                            if(HasReferenceId(p)){link.referenceState="unresolved";link.targetLabel="Nonzero unresolved object identity";}
                        }
                        else if(obj is Component c&&type.IsInstanceOfType(c))
                        {
                            if(objects.TryGetValue(c,out var target))
                            {link.referenceState="inside";link.targetId=target.id;link.targetLabel=target.label;}
                            else {link.referenceState="outside";link.targetLabel=c.gameObject.name+" ["+c.GetType().Name+"]";}
                        }
                        else throw new InvalidOperationException("Unexpected explicit target type.");
                        pair.Value.links.Add(link);
                    }
                }
                r=NavGraph.Review(objects.Values,entry==null?"":objects[entry].id,cancel);
                r.unityVersion=Application.unityVersion;r.rootLabel=root.name;
                r.rootAsset=AssetDatabase.GetAssetPath(root);
                if(string.IsNullOrEmpty(r.rootAsset))r.rootAsset=root.scene.path;
                r.transforms=transforms;
            }
            catch(OperationCanceledException){r.incomplete=true;r.reason="Canceled; review incomplete.";}
            catch(Exception e){r.incomplete=true;r.reason=e.Message;}
            return r;
        }
        // A notification can miss direct script changes to a Selectable.
        // Compare the entire represented report immediately before opening
        // a new output file. This is report equivalence, not an assertion
        // that all unobserved project state or runtime behavior is unchanged.
        public static void ExportNew(NavReport report,GameObject currentRoot,Component currentEntry,string destination)
        {
            if(report==null||report.incomplete||currentRoot==null||
                report.entryRequested!=(currentEntry!=null)||string.IsNullOrEmpty(destination)||!Path.IsPathRooted(destination))
                throw new ArgumentException("Choose a complete current review and a new absolute report path outside the project.");
            var fresh=Scan(currentRoot,currentEntry);
            string json=JsonUtility.ToJson(report,true);
            if(fresh.incomplete||JsonUtility.ToJson(fresh,true)!=json)
                throw new InvalidOperationException("The selected menu's review has changed. Run a fresh review before export.");
            string root=Directory.GetParent(Application.dataPath).FullName.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            string target=Path.GetFullPath(destination);
            if(target.Equals(root,StringComparison.OrdinalIgnoreCase)||target.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Report must be outside the Unity project.");
            foreach(string start in new[]{root,Path.GetDirectoryName(target)})
                for(DirectoryInfo d=new DirectoryInfo(start);d!=null;d=d.Parent)
                    if(!d.Exists||(d.Attributes&FileAttributes.ReparsePoint)!=0)
                        throw new IOException("Use existing ordinary directories, not a link.");
            if(Encoding.UTF8.GetByteCount(json)>32*1024*1024)throw new IOException("Report exceeds output limit.");
            using(var f=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var w=new StreamWriter(f,new UTF8Encoding(false)))w.Write(json);
        }
    }
}
#endif
