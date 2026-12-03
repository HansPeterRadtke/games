#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
namespace HPR.NavMeshRouteCompare
{
    public sealed class RouteCompareWindow:EditorWindow
    {
        [SerializeField] Transform startObject,targetObject;
        [SerializeField] NavMeshAgent agent;
        [SerializeField] Vector3 startPosition=new Vector3(-4,0,0),targetPosition=new Vector3(4,0,0);
        [SerializeField] int typeId,area=2,change=0;
        [SerializeField] float radius=0.5f,cost=10f;
        [SerializeField] bool manualMask;
        [SerializeField] int mask=NavMesh.AllAreas;
        Vector2 scroll;
        RouteResult baseline,candidate;
        bool pending,stale,pendingPainted;
        double measured;
        string note="Choose endpoints and compare.";
        Vector3 capturedFrom,capturedTo;
        string capturedSettings="";
        static readonly string[] Changes={"Exclude this area","Include this area","Change this area cost"};
        static readonly Color Blue=new Color(.30f,.75f,1f),Orange=new Color(1f,.66f,.30f);
        [MenuItem("Tools/HPR/NavMesh Route Compare")]
        public static void OpenMenu()=>Open();
        public static RouteCompareWindow Open(){var w=GetWindow<RouteCompareWindow>("NavMesh Route Compare");w.minSize=new Vector2(560,480);w.Show();return w;}
        void OnEnable(){EditorApplication.hierarchyChanged+=Invalidate;EditorApplication.projectChanged+=Invalidate;Undo.undoRedoPerformed+=Invalidate;EditorApplication.playModeStateChanged+=PlayChanged;}
        void OnDisable(){EditorApplication.hierarchyChanged-=Invalidate;EditorApplication.projectChanged-=Invalidate;Undo.undoRedoPerformed-=Invalidate;EditorApplication.playModeStateChanged-=PlayChanged;EditorApplication.update-=RunPending;pending=false;}
        void PlayChanged(PlayModeStateChange s)=>Invalidate();
        void Invalidate(){EditorApplication.update-=RunPending;pending=false;pendingPainted=false;stale=stale||baseline!=null;baseline=candidate=null;note="Inputs or scene changed. Compare again.";Repaint();}
        void OnInspectorUpdate()
        {
            if(baseline!=null&&(!Positions(out var a,out var b)||a!=capturedFrom||b!=capturedTo||SettingsSignature()!=capturedSettings))
                Invalidate();
            Repaint();
        }
        bool Positions(out Vector3 a,out Vector3 b)
        {
            a=startObject==null?startPosition:startObject.position;
            b=targetObject==null?targetPosition:targetObject.position;
            return (startObject==null||!EditorUtility.IsPersistent(startObject)&&startObject.gameObject.scene.IsValid()&&startObject.gameObject.scene.isLoaded)
                &&(targetObject==null||!EditorUtility.IsPersistent(targetObject)&&targetObject.gameObject.scene.IsValid()&&targetObject.gameObject.scene.isLoaded);
        }
        bool Stable=>!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&EditorApplication.isPlaying==EditorApplication.isPlayingOrWillChangePlaymode;
        bool AgentValid=>agent==null||!EditorUtility.IsPersistent(agent)&&agent.gameObject.scene.IsValid()&&agent.gameObject.scene.isLoaded;
        int CurrentType=>agent==null?typeId:agent.agentTypeID;
        int CurrentMask=>manualMask?mask:agent==null?NavMesh.AllAreas:agent.areaMask;
        string SettingsSignature()
        {
            try
            {
                var c=RouteQuery.ReadGlobalCosts();
                return CurrentType+":"+CurrentMask+":"+string.Join(",",Array.ConvertAll(c,x=>x.ToString("R",System.Globalization.CultureInfo.InvariantCulture)));
            }
            catch(Exception){return "unknown";}
        }
        void Queue()
        {
            if(pending)return;
            baseline=candidate=null;stale=false;pending=true;pendingPainted=false;note="Calculating two typed routes…";
            Repaint();EditorApplication.update+=RunPending;
        }
        void Cancel(){EditorApplication.update-=RunPending;pending=false;pendingPainted=false;note="Comparison cancelled before query.";Repaint();}
        void RunPending()
        {
            if(!pending||!pendingPainted)return;
            EditorApplication.update-=RunPending;pending=false;pendingPainted=false;
            try
            {
                if(!Stable||!AgentValid||!Positions(out var a,out var b)){note="Scene or editor is not ready. Choose loaded scene objects and compare again.";return;}
                int type=CurrentType,m=CurrentMask;
                float[] c=RouteQuery.ReadGlobalCosts();
                int alternate=change==0?RouteQuery.ChangeMask(m,area,false):change==1?RouteQuery.ChangeMask(m,area,true):m;
                float[] costs=change==2?RouteQuery.ChangeCost(c,area,cost):c;
                baseline=RouteQuery.Measure(a,b,type,m,c,radius);
                candidate=RouteQuery.Measure(a,b,type,alternate,costs,radius);
                capturedFrom=a;capturedTo=b;capturedSettings=SettingsSignature();measured=EditorApplication.timeSinceStartup;
                note="Measured snapshot — compare again after rebaking or changing navigation.";
            }
            catch(Exception){baseline=candidate=null;note="Comparison failed. Check the type, area and cost inputs.";}
            finally{Repaint();}
        }
        void TypePicker()
        {
            var names=new List<string>();var values=new List<int>();
            for(int i=0;i<NavMesh.GetSettingsCount();i++)
            {
                int id=NavMesh.GetSettingsByIndex(i).agentTypeID;
                names.Add(NavMesh.GetSettingsNameFromID(id)+" ("+id+")");values.Add(id);
            }
            if(values.Count==0){EditorGUILayout.HelpBox("No registered navigation agent types.",MessageType.Warning);return;}
            using(new EditorGUI.DisabledScope(agent!=null))
            {
                int k=values.IndexOf(typeId);
                if(k<0){names.Insert(0,"Choose a registered type");values.Insert(0,typeId);k=0;}
                int next=EditorGUILayout.Popup("Agent type",k,names.ToArray());typeId=values[next];
            }
            if(agent!=null)EditorGUILayout.LabelField("Agent type from selected component: "+NavMesh.GetSettingsNameFromID(agent.agentTypeID),EditorStyles.wordWrappedLabel);
        }
        static string AreaName(int i)
        {
#if UNITY_6000_6_OR_NEWER
            var names=NavMesh.GetAreaNames();
#else
            var names=GameObjectUtility.GetNavMeshAreaNames();
#endif
            foreach(var name in names)if(NavMesh.GetAreaFromName(name)==i)return name;
            return "Area "+i+" (unnamed)";
        }
        void MaskPicker()
        {
            manualMask=EditorGUILayout.ToggleLeft("Use explicit baseline area mask",manualMask);
            if(!manualMask){EditorGUILayout.LabelField(agent==null?"Baseline permits all areas.":"Baseline copies the selected agent's area mask.",EditorStyles.wordWrappedLabel);return;}
            var names=new string[32];for(int i=0;i<32;i++)names[i]=AreaName(i);
            mask=EditorGUILayout.MaskField("Baseline areas",mask,names);
        }
        static string State(RouteResult r)
        {
            switch(r.state)
            {
                case RouteState.Complete:return "Complete";
                case RouteState.Partial:return "Partial — destination not reached";
                case RouteState.Invalid:return "No route";
                case RouteState.StartUnavailable:return "Start unavailable";
                case RouteState.TargetUnavailable:return "Destination unavailable";
                case RouteState.InvalidInput:return "Invalid input";
                case RouteState.Limit:return "Route too large";
                default:return "Query error";
            }
        }
        static void Result(string title,RouteResult r)
        {
            EditorGUILayout.LabelField(title,EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(State(r)+" — "+r.detail,r.state==RouteState.Complete?MessageType.Info:MessageType.Warning);
            EditorGUILayout.LabelField("Start snap: "+(r.startFound?r.StartSnap.ToString("F2")+" units":"not found")+"; target snap: "+(r.targetFound?r.TargetSnap.ToString("F2")+" units":"not found"),EditorStyles.wordWrappedLabel);
            if(r.HasPath)EditorGUILayout.LabelField((r.state==RouteState.Partial?"Partial":"Route")+" length: "+r.length.ToString("F2")+" units",EditorStyles.wordWrappedLabel);
        }
        void Diagram(RouteResult a,RouteResult b)
        {
            EditorGUILayout.LabelField("Top-down X/Z route schematic (not a mesh or height map)",EditorStyles.wordWrappedLabel);
            EditorGUILayout.LabelField("Blue: baseline   Orange: what-if   White: request   Outlined: snapped",EditorStyles.wordWrappedLabel);
            var rect=GUILayoutUtility.GetRect(200,150,GUILayout.ExpandWidth(true));
            if(Event.current.type!=EventType.Repaint)return;
            EditorGUI.DrawRect(rect,new Color(.13f,.13f,.13f,1));
            var points=new List<Vector3>{a.requestedStart,a.requestedTarget};
            foreach(var r in new[]{a,b}){if(r.startFound)points.Add(r.start);if(r.targetFound)points.Add(r.target);points.AddRange(r.corners);}
            float minX=points[0].x,maxX=minX,minZ=points[0].z,maxZ=minZ;
            foreach(var p in points){if(!RouteQuery.Finite(p.x)||!RouteQuery.Finite(p.z))return;minX=Mathf.Min(minX,p.x);maxX=Mathf.Max(maxX,p.x);minZ=Mathf.Min(minZ,p.z);maxZ=Mathf.Max(maxZ,p.z);}
            float scale=Mathf.Min((rect.width-28)/Mathf.Max(.01f,maxX-minX),(rect.height-28)/Mathf.Max(.01f,maxZ-minZ));
            Vector3 Map(Vector3 p)=>new Vector3(rect.center.x+(p.x-(minX+maxX)*.5f)*scale,rect.center.y-(p.z-(minZ+maxZ)*.5f)*scale,0);
            var old=Handles.color;Handles.BeginGUI();
            try
            {
                void Draw(RouteResult r,Color color,float width)
                {
                    Handles.color=color;
                    if(r.corners.Length>=2){var v=Array.ConvertAll(r.corners,Map);Handles.DrawAAPolyLine(width,v);}
                    foreach(var p in r.corners){var v=Map(p);EditorGUI.DrawRect(new Rect(v.x-2,v.y-2,4,4),color);}
                    void Marker(Vector3 point)
                    {
                        var v=Map(point);var box=new Rect(v.x-5,v.y-5,10,10);
                        Handles.DrawSolidRectangleWithOutline(box,new Color(0,0,0,0),color);
                    }
                    if(r.startFound)Marker(r.start);
                    if(r.targetFound)Marker(r.target);
                }
                Draw(a,Blue,5);Draw(b,Orange,2);
                foreach(var p in new[]{a.requestedStart,a.requestedTarget}){var v=Map(p);EditorGUI.DrawRect(new Rect(v.x-4,v.y-4,8,8),Color.white);}
            }
            finally{Handles.color=old;Handles.EndGUI();}
        }
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Label("NavMesh Route Compare",EditorStyles.largeLabel);
            EditorGUILayout.HelpBox("Compare two typed routes on currently registered navigation meshes. Nothing is baked, moved, or edited. Snapping may choose another floor; overlapping meshes of the same type remain ambiguous.",MessageType.Info);
            EditorGUI.BeginChangeCheck();
            startObject=(Transform)EditorGUILayout.ObjectField("Start object",startObject,typeof(Transform),true);
            if(startObject==null)startPosition=EditorGUILayout.Vector3Field("Start position",startPosition);
            targetObject=(Transform)EditorGUILayout.ObjectField("Destination object",targetObject,typeof(Transform),true);
            if(targetObject==null)targetPosition=EditorGUILayout.Vector3Field("Destination position",targetPosition);
            agent=(NavMeshAgent)EditorGUILayout.ObjectField("Agent settings",agent,typeof(NavMeshAgent),true);
            TypePicker();MaskPicker();
            EditorGUILayout.LabelField("Costs use project-wide settings, not runtime overrides on an agent.",EditorStyles.wordWrappedLabel);
            radius=EditorGUILayout.FloatField("Max snap (units)",radius);
            GUILayout.Label("What-if (never applied)",EditorStyles.boldLabel);
            var names=new string[32];for(int i=0;i<32;i++)names[i]=AreaName(i);
            area=EditorGUILayout.Popup("Area",Mathf.Clamp(area,0,31),names);
            change=EditorGUILayout.Popup("Change",Mathf.Clamp(change,0,2),Changes);
            if(change==2)cost=EditorGUILayout.FloatField("Cost multiplier",cost);
            if(EditorGUI.EndChangeCheck())Invalidate();
            using(new EditorGUI.DisabledScope(pending||!Stable||!AgentValid))
                if(GUILayout.Button("Compare routes"))Queue();
            if(pending&&GUILayout.Button("Cancel queued query"))Cancel();
            EditorGUILayout.HelpBox(note,pending?MessageType.Info:stale?MessageType.Warning:MessageType.None);
            if(baseline!=null&&candidate!=null)
            {
                EditorGUILayout.LabelField("Snapshot age: "+Math.Max(0,EditorApplication.timeSinceStartup-measured).ToString("F0")+" seconds",EditorStyles.wordWrappedLabel);
                Result("Baseline",baseline);Result("What-if",candidate);
                if(!RouteQuery.SameEndpoints(baseline,candidate))EditorGUILayout.HelpBox("The sampled endpoints differ or are unavailable. Route lengths are not directly comparable.",MessageType.Warning);
                Diagram(baseline,candidate);
                EditorGUILayout.LabelField("Lengths are geometric corner distances, not travel time or weighted navigation cost.",EditorStyles.wordWrappedLabel);
            }
            if(pending&&Event.current.type==EventType.Repaint)pendingPainted=true;
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
