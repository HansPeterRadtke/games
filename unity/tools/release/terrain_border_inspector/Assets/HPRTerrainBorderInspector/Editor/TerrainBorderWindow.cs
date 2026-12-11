// Copyright (c) Multiverse. Original private evaluation implementation.
#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

namespace HPR.TerrainBorders
{
    public sealed class TerrainBorderWindow:EditorWindow
    {
        Terrain a,b;
        Facing direction=Facing.PositiveX;
        double horizontal=.01,vertical=.01;
        TerrainBorderReport report;
        string error;
        Vector2 scroll;
        static readonly string[] Directions={"A +X / B -X","A -X / B +X","A +Z / B -Z","A -Z / B +Z"};
        static string Num(double n)=>n.ToString("0.#####",System.Globalization.CultureInfo.InvariantCulture);
        static string Yes(bool b)=>b?"Yes":"No";

        [MenuItem("Tools/HPR/Terrain Border Inspector")]
        public static void Open()
        {
            var w=GetWindow<TerrainBorderWindow>();w.titleContent=new GUIContent("Terrain Border Inspector");
            w.minSize=new Vector2(510,450);w.Show();
        }

        void Clear(){report=null;error=null;}

        void FromSelection()
        {
            // An explicit selection attempt replaces the prior inputs and snapshot, even if invalid.
            Clear();a=null;b=null;
            var objects=Selection.gameObjects;var active=Selection.activeGameObject;
            if(objects.Length!=2||active==null||Array.IndexOf(objects,active)<0)
            {error="Select exactly two terrain GameObjects; the active one becomes A.";return;}
            var first=active.GetComponent<Terrain>();Terrain second=null;
            foreach(var obj in objects)if(obj!=active)second=obj.GetComponent<Terrain>();
            if(first==null||second==null||first==second)
            {error="Select two distinct GameObjects with Terrain components.";return;}
            a=first;b=second;Clear();
        }

        void Inspect()
        {
            try{report=TerrainBorderScene.Inspect(a,b,direction,horizontal,vertical);error=null;}
            catch(Exception e){report=null;error=e.Message;}
        }

        static void Tile(string label,TileSnapshot t)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(label+": "+t.name,EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Footprint X, Z",Num(t.footprint.x)+", "+Num(t.footprint.z));
            EditorGUILayout.LabelField("Width × length",Num(t.footprint.width)+" × "+Num(t.footprint.length));
            EditorGUILayout.LabelField("World Y range",Num(t.baseY)+" to "+Num(t.baseY+t.heightRange));
            EditorGUILayout.LabelField("Height grid / border holes",t.resolution+" / "+t.borderHoleCells);
            EditorGUILayout.LabelField("Group / auto-connect",t.groupId+" / "+Yes(t.autoConnect));
            EditorGUILayout.LabelField("Draw heightmap",Yes(t.drawHeightmap));
            EditorGUILayout.LabelField(t.dataPath,EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndVertical();
        }

        static void Graph(BorderHeights h)
        {
            Rect r=GUILayoutUtility.GetRect(200,190,GUILayout.ExpandWidth(true));
            if(Event.current.type!=EventType.Repaint||h.knots==null||h.knots.Length<2)return;
            EditorGUI.DrawRect(r,new Color(.09f,.13f,.19f));
            var area=new Rect(r.x+12,r.y+12,r.width-24,r.height-24);
            if(area.width<=0||area.height<=0)return;
            double lo=double.PositiveInfinity,hi=double.NegativeInfinity;
            foreach(var k in h.knots){lo=Math.Min(lo,Math.Min(k.a,k.b));hi=Math.Max(hi,Math.Max(k.a,k.b));}
            double pad=Math.Max(.001,(hi-lo)*.08);lo-=pad;hi+=pad;
            // Plot every actual breakpoint, at most 8194; no numerical metrics are downsampled.
            var pa=new Vector3[h.knots.Length];var pb=new Vector3[h.knots.Length];
            for(int i=0;i<h.knots.Length;i++)
            {
                var k=h.knots[i];float x=area.x+(float)((k.coordinate-h.start)/(h.end-h.start))*area.width;
                pa[i]=new Vector3(x,area.yMax-(float)((k.a-lo)/(hi-lo))*area.height);
                pb[i]=new Vector3(x,area.yMax-(float)((k.b-lo)/(hi-lo))*area.height);
            }
            Handles.BeginGUI();
            var old=Handles.color;
            try
            {
                Handles.color=new Color(.20f,.83f,.75f);Handles.DrawAAPolyLine(2f,pa);
                Handles.color=new Color(1f,.59f,.24f);Handles.DrawAAPolyLine(2f,pb);
                float mx=area.x+(float)((h.maxAt-h.start)/(h.end-h.start))*area.width;
                Handles.color=new Color(.85f,.85f,.85f,.65f);
                Handles.DrawLine(new Vector3(mx,area.y),new Vector3(mx,area.yMax));
            }
            finally{Handles.color=old;Handles.EndGUI();}
        }

        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Label("Terrain Border Inspector",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Compare two saved terrain tiles before changing them. Horizontal placement, CPU edge heights, neighbor links and holes are separate observations. Nothing is repaired or saved automatically.",MessageType.Info);
            EditorGUI.BeginChangeCheck();
            a=(Terrain)EditorGUILayout.ObjectField("Terrain A",a,typeof(Terrain),true);
            b=(Terrain)EditorGUILayout.ObjectField("Terrain B",b,typeof(Terrain),true);
            if(EditorGUI.EndChangeCheck())Clear();
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Use two selected (active = A)"))FromSelection();
            if(GUILayout.Button("Swap A / B")){var t=a;a=b;b=t;direction=TerrainBorderMath.Opposite(direction);Clear();}
            EditorGUILayout.EndHorizontal();
            EditorGUI.BeginChangeCheck();
            direction=(Facing)EditorGUILayout.Popup("Facing sides",(int)direction,Directions);
            horizontal=EditorGUILayout.DoubleField("Horizontal tolerance (units)",horizontal);
            vertical=EditorGUILayout.DoubleField("Height tolerance (units)",vertical);
            if(EditorGUI.EndChangeCheck())Clear();
            using(new EditorGUI.DisabledScope(a==null||b==null||a==b))
                if(GUILayout.Button("Inspect saved borders"))Inspect();
            if(!string.IsNullOrEmpty(error))EditorGUILayout.HelpBox(error,MessageType.Warning);
            if(report!=null)
            {
                var r=report;var g=r.geometry;
                EditorGUILayout.HelpBox("Snapshot only. Finish any painting or GPU heightmap updates, save and inspect again after changes. These are CPU profile measurements, not rendered seam certification.",MessageType.Info);
                EditorGUILayout.LabelField("Horizontal geometry: "+g.status,EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Separation (+ gap / - overlap)",Num(g.separation)+" units");
                EditorGUILayout.LabelField("Common "+g.axis+" span",g.hasCommonSpan?Num(g.commonStart)+" to "+Num(g.commonEnd):"None");
                EditorGUILayout.LabelField("Full span / within tolerance",Yes(g.fullSpan)+" / "+Yes(g.horizontalWithinTolerance));
                EditorGUILayout.LabelField("A → B / B → A neighbor links",Yes(r.reciprocalA)+" / "+Yes(r.reciprocalB));
                EditorGUILayout.LabelField("Same group / shared data",Yes(r.groupIdsMatch)+" / "+Yes(r.sharedTerrainData));
                if(r.mixedResolution)EditorGUILayout.HelpBox("Different height grids: every breakpoint of both profiles is included.",MessageType.Warning);
                if(r.sharedTerrainData)EditorGUILayout.HelpBox("Both tiles reference the same TerrainData asset. Editing it can affect both.",MessageType.Warning);
                if(r.a.borderHoleCells>0||r.b.borderHoleCells>0)EditorGUILayout.HelpBox("Holes occur on one or both facing edges. Height samples alone cannot prove surface continuity.",MessageType.Warning);
                if(r.heights!=null)
                {
                    var h=r.heights;
                    EditorGUILayout.LabelField("CPU height profile: "+(h.withinTolerance?"within threshold":"above threshold"),EditorStyles.boldLabel);
                    EditorGUILayout.LabelField("Maximum |B - A|",Num(h.maxAbsolute)+" units at "+g.axis+" "+Num(h.maxAt));
                    EditorGUILayout.LabelField("Signed B - A / RMS",Num(h.signedAtMax)+" / "+Num(h.rms));
                    EditorGUILayout.LabelField("Compared breakpoints",h.knotCount.ToString());
                    EditorGUILayout.LabelField("Teal = A    Orange = B    Grey = maximum difference",EditorStyles.miniLabel);
                    Graph(h);
                }
                else EditorGUILayout.HelpBox("No profile compared: choose the correct sides with a positive common span.",MessageType.Warning);
                if(GUILayout.Button("Copy snapshot JSON"))EditorGUIUtility.systemCopyBuffer=JsonUtility.ToJson(r,true);
                Tile("A",r.a);Tile("B",r.b);
            }
            EditorGUILayout.HelpBox("Scope: two saved enabled root Terrain objects, identity rotation and unit scale, active ordinary scene. No runtime, material, texture, normal, collider, LOD or GPU synchronization claim. Border hole counts cover entire facing edges, not only their common span. Read-only; no changes to terrain data, links or project.",MessageType.None);
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
