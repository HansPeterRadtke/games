#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HPR.LodGroupReview
{
    [Serializable] public sealed class LodLevelRow
    {
        public int index,slots,resolved,distinctRenderers;
        public float transitionHeight,fadeWidth;
    }
    [Serializable] public sealed class LodGroupRow
    {
        public string id,label,fadeMode;
        public bool enabled,active,animateFade;
        public float size;
        public List<LodLevelRow> levels=new List<LodLevelRow>();
    }
    [Serializable] public sealed class LodFinding
    {
        public string code,groupId,groupLabel,rendererId,rendererLabel,detail;
        public int level=-1,slot=-1;
    }
    [Serializable] public sealed class LodReport
    {
        public int schemaVersion=1,transforms,groups,renderers,levels,slots,assignedInside,unassignedNearest,
            sharedAcrossGroups,reusedAcrossLevels,duplicateSlots,missingSlots,outsideRootSlots,outsideGroupSlots;
        public bool incomplete=true;
        public string unityVersion,rootLabel,rootAsset,reason,qualityName;
        public int qualityLevel,maximumLodLevel;
        public float lodBias;
        public List<LodGroupRow> groupRows=new List<LodGroupRow>();
        public List<LodFinding> findings=new List<LodFinding>();
    }
    public static class HprLodGroupReview
    {
        public const int MaxTransforms=4096,MaxComponents=16384,MaxGroups=512,MaxLevels=4096,MaxSlots=16384,MaxFindings=25000,MaxText=1024;
        sealed class Item
        {
            public Transform transform;public string path,label;public bool active;
            public LODGroup nearest;
        }
        sealed class RendererItem
        {
            public Renderer obj;public string id,label;public bool active;public LODGroup nearest;
        }
        sealed class GroupItem
        {
            public LODGroup obj;public LodGroupRow row;public Transform transform;
        }
        static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        static void Stable(){if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Review only in stable Edit Mode.");}
        static string CheckedText(string s)
        {if(s==null||s.Length>MaxText||s.IndexOf('\0')>=0)throw new InvalidOperationException("Hierarchy label or identity limit reached.");return s;}
        static bool Descendant(Transform target,Transform parent)=>target==parent||target.IsChildOf(parent);
        static bool HasId(SerializedProperty p)
        {
#if UNITY_6000_6_OR_NEWER
            return !p.objectReferenceEntityIdValue.Equals(EntityId.None);
#else
            return p.objectReferenceInstanceIDValue!=0;
#endif
        }
        static SerializedProperty Field(SerializedObject so,string name)
        {return so.FindProperty(name)??throw new InvalidOperationException("Unsupported serialized LOD layout: "+name);}
        public static LodReport Scan(GameObject root,Func<bool> cancel=null)
        {
            var r=new LodReport{unityVersion=Application.unityVersion};
            try
            {
                Stable();if(root==null)throw new ArgumentException("Select one exact scene or prefab hierarchy.");
                r.rootLabel=CheckedText(root.name);r.rootAsset=AssetDatabase.GetAssetPath(root);
                if(string.IsNullOrEmpty(r.rootAsset))r.rootAsset=root.scene.path;
                r.qualityLevel=QualitySettings.GetQualityLevel();
                r.qualityName=QualitySettings.names.ElementAtOrDefault(r.qualityLevel)??"(unknown)";
                r.lodBias=QualitySettings.lodBias;r.maximumLodLevel=QualitySettings.maximumLODLevel;
                void Check(){if(cancel!=null&&cancel())throw new OperationCanceledException();}
                var groups=new Dictionary<LODGroup,GroupItem>();var renderers=new Dictionary<Renderer,RendererItem>();
                var groupOrder=new List<GroupItem>();var rendererOrder=new List<RendererItem>();
                var owner=new Dictionary<Renderer,Dictionary<LODGroup,HashSet<int>>>();
                void Finding(string code,GroupItem g,RendererItem rr,string detail,int level=-1,int slot=-1)
                {
                    if(r.findings.Count>=MaxFindings)throw new InvalidOperationException("Finding limit reached.");
                    r.findings.Add(new LodFinding{code=code,groupId=g?.row.id??"",groupLabel=g?.row.label??"",
                        rendererId=rr?.id??"",rendererLabel=rr?.label??"",detail=CheckedText(detail),level=level,slot=slot});
                }
                bool rootActive=true;int parents=0;
                for(var t=root.transform.parent;t!=null;t=t.parent)
                {Check();if(++parents>256)throw new InvalidOperationException("Ancestor limit.");rootActive&=t.gameObject.activeSelf;}
                var stack=new Stack<Item>();stack.Push(new Item{transform=root.transform,path="0",label=root.name,active=rootActive});
                int components=0;
                while(stack.Count>0)
                {
                    Check();var n=stack.Pop();if(++r.transforms>MaxTransforms)throw new InvalidOperationException("Hierarchy limit.");
                    CheckedText(n.path);CheckedText(n.label);
                    bool active=n.active&&n.transform.gameObject.activeSelf;
                    var cs=n.transform.GetComponents<Component>();components+=cs.Length;
                    if(components>MaxComponents||cs.Any(x=>x==null))throw new InvalidOperationException("Missing script or component limit; review incomplete.");
                    int groupSlot=0,renderSlot=0;var nearest=n.nearest;var local=new List<GroupItem>();
                    foreach(var c in cs)
                    {
                        if(!(c is LODGroup g))continue;
                        if(groups.Count>=MaxGroups)throw new InvalidOperationException("Group limit.");
                        var row=new LodGroupRow{id=CheckedText(n.path+":g"+groupSlot),label=CheckedText(n.label+" [LODGroup "+groupSlot+"]"),
                            enabled=g.enabled,active=active,fadeMode=g.fadeMode.ToString(),animateFade=g.animateCrossFading,size=g.size};
                        var gi=new GroupItem{obj=g,row=row,transform=n.transform};groups.Add(g,gi);groupOrder.Add(gi);r.groupRows.Add(row);groupSlot++;
                        local.Add(gi);
                    }
                    if(local.Count==1)nearest=local[0].obj;
                    else if(local.Count>1){nearest=null;foreach(var g in local)Finding("MULTIPLE_GROUPS_ON_OBJECT",g,null,"Nearest ownership is ambiguous on this object.");}
                    foreach(var c in cs)
                    {
                        if(!(c is Renderer rr))continue;
                        var item=new RendererItem{obj=rr,id=CheckedText(n.path+":r"+renderSlot),label=CheckedText(n.label+" ["+rr.GetType().Name+" "+renderSlot+"]"),active=active,nearest=nearest};
                        renderers.Add(rr,item);rendererOrder.Add(item);renderSlot++;
                    }
                    int count=n.transform.childCount;
                    if(count>MaxTransforms-r.transforms-stack.Count)throw new InvalidOperationException("Hierarchy limit.");
                    for(int i=count-1;i>=0;i--)
                    {
                        var child=n.transform.GetChild(i);
                        stack.Push(new Item{transform=child,path=n.path+"/"+i,label=n.label+"/"+child.name+" ["+i+"]",active=active,nearest=nearest});
                    }
                }
                r.groups=groups.Count;r.renderers=renderers.Count;
                foreach(var gi in groupOrder)
                {
                    Check();var g=gi.obj;var row=gi.row;
                    if(!row.enabled||!row.active)Finding("GROUP_LOCALLY_INACTIVE",gi,null,"Current enabled/active flags; not a runtime visibility verdict.");
                    if(!Finite(row.size)||row.size<=0)Finding("NONPOSITIVE_OR_INVALID_SIZE",gi,null,"Review configured local size; no bounds recalculation.");
                    var native=g.GetLODs();
                    if(native==null||native.Length>MaxLevels-r.levels)throw new InvalidOperationException("LOD level limit.");
                    using(var so=new SerializedObject(g))
                    {
                        var saved=Field(so,"m_LODs");
                        if(!saved.isArray||saved.arraySize!=native.Length)throw new InvalidOperationException("LOD native/serialized level count differs.");
                        if(native.Length==0)Finding("NO_LEVELS",gi,null,"No configured levels.");
                        float previous=1f;
                        for(int i=0;i<native.Length;i++)
                        {
                            Check();r.levels++;var lod=native[i];var element=saved.GetArrayElementAtIndex(i);
                            var slots=element.FindPropertyRelative("renderers");
                            if(slots==null||!slots.isArray||lod.renderers==null||slots.arraySize!=lod.renderers.Length||slots.arraySize>MaxSlots-r.slots)
                                throw new InvalidOperationException("Unsupported or oversized renderer slot layout.");
                            var level=new LodLevelRow{index=i,slots=slots.arraySize,transitionHeight=lod.screenRelativeTransitionHeight,fadeWidth=lod.fadeTransitionWidth};row.levels.Add(level);
                            if(!Finite(level.transitionHeight)||level.transitionHeight<0||level.transitionHeight>1||
                                (i>0&&level.transitionHeight>=previous))
                                Finding("REVIEW_TRANSITION_ORDER",gi,null,"Threshold is outside expected range or not strictly decreasing.",i);
                            previous=level.transitionHeight;
                            if(!Finite(level.fadeWidth)||level.fadeWidth<0||level.fadeWidth>1)
                                Finding("REVIEW_FADE_WIDTH",gi,null,"Fade width outside documented range.",i);
                            var seen=new HashSet<Renderer>();
                            if(slots.arraySize==0)Finding("EMPTY_LEVEL",gi,null,"An empty level may be intentional culling; inspect configuration.",i);
                            for(int j=0;j<slots.arraySize;j++)
                            {
                                Check();r.slots++;
                                var prop=slots.GetArrayElementAtIndex(j).FindPropertyRelative("renderer");
                                if(prop==null||prop.propertyType!=SerializedPropertyType.ObjectReference)throw new InvalidOperationException("Unsupported renderer reference layout.");
                                var obj=prop.objectReferenceValue as Renderer;
                                if(obj!=lod.renderers[j])throw new InvalidOperationException("Native and serialized renderer references disagree.");
                                if(obj==null){r.missingSlots++;Finding(HasId(prop)?"UNRESOLVED_RENDERER_REFERENCE":"UNASSIGNED_RENDERER_SLOT",gi,null,"No resolved renderer in this slot.",i,j);continue;}
                                level.resolved++;
                                bool known=renderers.TryGetValue(obj,out var rr);
                                if(!known)rr=new RendererItem{obj=obj,id="",label=CheckedText(obj.name+" ["+obj.GetType().Name+"]")};
                                if(!seen.Add(obj)){r.duplicateSlots++;Finding("DUPLICATE_RENDERER_SLOT",gi,rr,"Same exact renderer appears more than once in this level.",i,j);}
                                if(!known){r.outsideRootSlots++;Finding("OUTSIDE_SELECTED_ROOT",gi,rr,"Resolved renderer not within the selected hierarchy; other groups not inspected.",i,j);}
                                if(!Descendant(obj.transform,gi.transform)){r.outsideGroupSlots++;Finding("OUTSIDE_GROUP_HIERARCHY",gi,rr,"Resolved renderer is outside this group's own hierarchy.",i,j);}
                                if(known&&(!rr.active||!obj.enabled))Finding("RENDERER_LOCALLY_INACTIVE",gi,rr,"Current local active/enabled flags; not a rendering verdict.",i,j);
                                if(!owner.TryGetValue(obj,out var membership)){membership=new Dictionary<LODGroup,HashSet<int>>();owner.Add(obj,membership);}
                                if(!membership.TryGetValue(g,out var levs)){levs=new HashSet<int>();membership.Add(g,levs);}
                                levs.Add(i);
                            }
                            level.distinctRenderers=seen.Count;
                        }
                    }
                }
                foreach(var pair in owner)
                {
                    Check();bool known=renderers.TryGetValue(pair.Key,out var rr);
                    if(!known)rr=new RendererItem{obj=pair.Key,id="",label=CheckedText(pair.Key.name+" ["+pair.Key.GetType().Name+"]")};
                    if(known)r.assignedInside++;
                    if(pair.Value.Count>1)
                    {
                        r.sharedAcrossGroups++;
                        foreach(var gi in groupOrder.Where(x=>pair.Value.ContainsKey(x.obj)))
                            Finding("SHARED_ACROSS_GROUPS",gi,rr,"Exact renderer is assigned to "+pair.Value.Count+" inspected groups. Review shared registration.");
                    }
                    foreach(var gi in groupOrder.Where(x=>pair.Value.TryGetValue(x.obj,out var levels)&&levels.Count>1))
                    {r.reusedAcrossLevels++;Finding("REUSED_ACROSS_LEVELS",gi,rr,"Same renderer used at several levels of one group; may be intentional.");}
                }
                foreach(var rr in rendererOrder)
                {
                    Check();if(rr.nearest==null)continue;
                    var g=groups[rr.nearest];
                    if(!owner.TryGetValue(rr.obj,out var m)){r.unassignedNearest++;Finding("NOT_ASSIGNED_IN_INSPECTED_GROUPS",g,rr,"Renderer is below the nearest group but no inspected group assigns it. May be intentionally independent.");}
                    else if(!m.ContainsKey(rr.nearest))Finding("ASSIGNED_TO_OTHER_GROUP",g,rr,"Renderer is assigned elsewhere, not to the nearest inspected group.");
                }
                r.incomplete=false;r.reason="Current native LODGroup assignments in the selected hierarchy only. No camera, shader, performance or runtime visibility proof.";
            }
            catch(OperationCanceledException){r.reason="Canceled; incomplete review.";}
            catch(Exception e){r.reason=e.Message;}
            return r;
        }
        public static void ExportNew(LodReport r,GameObject currentRoot,string destination)
        {
            if(r==null||r.incomplete||currentRoot==null||string.IsNullOrEmpty(destination)||!Path.IsPathRooted(destination))throw new ArgumentException("Complete current review and a new absolute destination required.");
            var fresh=Scan(currentRoot);
            string json=JsonUtility.ToJson(r,true);
            if(fresh.incomplete||JsonUtility.ToJson(fresh,true)!=json)throw new InvalidOperationException("Hierarchy or assignments changed. Run a fresh review.");
            string project=Directory.GetParent(Application.dataPath).FullName.TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            string full=Path.GetFullPath(destination);
            if(full.Equals(project,StringComparison.OrdinalIgnoreCase)||full.StartsWith(project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Report must be outside the Unity project.");
            foreach(var path in new[]{project,Path.GetDirectoryName(full)})
                for(var p=new DirectoryInfo(path);p!=null;p=p.Parent)
                    if(!p.Exists||(p.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Use existing ordinary directories, not a link.");
            if(Encoding.UTF8.GetByteCount(json)>32*1024*1024)throw new IOException("Report output limit.");
            using(var f=new FileStream(full,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var w=new StreamWriter(f,new UTF8Encoding(false)))w.Write(json);
        }
    }
}
#endif
