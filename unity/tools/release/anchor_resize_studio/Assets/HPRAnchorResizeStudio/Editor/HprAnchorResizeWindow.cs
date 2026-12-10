// Copyright (c) Multiverse. Original private evaluation source.
#if UNITY_EDITOR
using System;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace HPR.AnchorResizeStudio
{
    public sealed class HprAnchorResizeWindow:EditorWindow
    {
        enum Preset { TopRightFixed,CenterFixed,BottomLeftFixed,HorizontalStretch,VerticalStretch,FullStretch,MatchReferenceRectangle,Custom }
        AnchorState original;
        Pair reference,compact,wide,min,max;
        Preset preset;
        SceneSnapshot captured;
        bool initialized;
        Vector2 scroll;
        string notice,error;
        AnchorComparison report;
        static readonly Color ParentFill=new Color(.18f,.21f,.25f);
        static readonly Color ParentEdge=new Color(.65f,.70f,.76f);
        static readonly Color Good=new Color(.18f,.70f,.72f,.8f);
        static readonly Color Bad=new Color(.94f,.52f,.22f,.85f);

        [MenuItem("Tools/HPR/Anchor Resize Studio")]
        public static void Open()=>GetWindow<HprAnchorResizeWindow>("Anchor Resize Studio");
        void OnEnable(){minSize=new Vector2(660,500);if(!initialized)LoadExample();}
        static Vector2 V(Pair p)=>new Vector2((float)p.x,(float)p.y);
        static Pair P(Vector2 p)=>new Pair(p.x,p.y);
        static string Num(double n)=>n.ToString("0.##",CultureInfo.InvariantCulture);
        static string Size(Pair p)=>Num(p.x)+" × "+Num(p.y);
        static string Point(Pair p)=>"("+Num(p.x)+", "+Num(p.y)+")";
        void SetSizes()
        {
            compact=new Pair(Math.Max(1,Math.Round(reference.x*.60)),Math.Max(1,Math.Round(reference.y*.85)));
            wide=new Pair(Math.Min(AnchorMath.MaxDimension,Math.Round(reference.x*1.50)),Math.Min(AnchorMath.MaxDimension,Math.Round(reference.y*.90)));
        }
        void LoadExample()
        {
            original=AnchorMath.Example();reference=new Pair(1000,600);captured=null;initialized=true;
            SetSizes();preset=Preset.TopRightFixed;ChoosePreset();error=null;notice="Teaching example. No scene object is changed.";
        }
        void CaptureSelection()
        {
            try
            {
                if(Selection.objects.Length!=1)throw new InvalidOperationException("Select exactly one scene object.");
                var c=AnchorScene.Capture(Selection.activeTransform as RectTransform);
                captured=c;original=c.state;reference=c.parentSize;initialized=true;SetSizes();
                preset=Preset.TopRightFixed;ChoosePreset();error=null;notice="Captured "+c.target.name+". Preview does not modify the scene.";
            }
            catch(Exception ex){error=ex.Message;}
        }
        void ChoosePreset()
        {
            switch(preset)
            {
                case Preset.TopRightFixed:min=max=new Pair(1,1);break;
                case Preset.CenterFixed:min=max=new Pair(.5,.5);break;
                case Preset.BottomLeftFixed:min=max=new Pair(0,0);break;
                case Preset.HorizontalStretch:min=new Pair(0,.5);max=new Pair(1,.5);break;
                case Preset.VerticalStretch:min=new Pair(.5,0);max=new Pair(.5,1);break;
                case Preset.FullStretch:min=new Pair(0,0);max=new Pair(1,1);break;
                case Preset.MatchReferenceRectangle:
                    var b=AnchorMath.At(original,reference);
                    min=Pair.Div(b.min,reference);max=Pair.Div(b.max,reference);break;
            }
        }
        void Apply()
        {
            try
            {
                if(report==null)throw new InvalidOperationException("Choose a valid preview first.");
                if(captured==null||Selection.objects.Length!=1||Selection.activeTransform!=captured.target)
                    throw new InvalidOperationException("Select the originally captured object.");
                if(!AnchorScene.IsCurrent(captured,out string why))throw new InvalidOperationException(why);
                if(!EditorUtility.DisplayDialog("Apply proposed anchors?",
                    "Change only "+captured.target.name+"'s anchor and offset representation, preserving its current parent-local rectangle. This is an Undoable edit, not a scene save. Hypothetical previews are not device tests.","Apply anchors","Cancel"))
                {notice="Cancelled. No changes applied.";return;}
                captured=AnchorScene.Apply(captured,min,max);original=captured.state;
                error=null;notice="Applied and verified reference geometry. Use Unity Undo to revert. Recapture after undo or other edits.";
            }
            catch(Exception ex){error=ex.Message;}
        }
        static void Border(Rect r,Color c)
        {
            EditorGUI.DrawRect(new Rect(r.x,r.y,r.width,1),c);EditorGUI.DrawRect(new Rect(r.x,r.yMax-1,r.width,1),c);
            EditorGUI.DrawRect(new Rect(r.x,r.y,1,r.height),c);EditorGUI.DrawRect(new Rect(r.xMax-1,r.y,1,r.height),c);
        }
        static Rect Pixel(Rect panel,Bounds2 box,Pair origin,double scale)
        {
            return new Rect(panel.x+(float)((box.min.x-origin.x)*scale),
                panel.yMax-(float)((box.max.y-origin.y)*scale),(float)(box.Size.x*scale),(float)(box.Size.y*scale));
        }
        static void Diagram(Rect area,Pair parent,Bounds2 child,Pair low,Pair high,double scale,string status)
        {
            // Same extents and scale for the before/after diagrams. Positive
            // model Y points upward; GUI Y points downward.
            var extent=high-low;
            var content=new Rect(area.x+(area.width-(float)(extent.x*scale))/2,
                area.y+(area.height-(float)(extent.y*scale))/2,(float)(extent.x*scale),(float)(extent.y*scale));
            var p=Pixel(content,new Bounds2(new Pair(0,0),parent),low,scale);
            EditorGUI.DrawRect(p,ParentFill);Border(p,ParentEdge);
            if(child.HasArea)
            {
                var c=Pixel(content,child,low,scale);EditorGUI.DrawRect(c,status=="Within parent"?Good:Bad);Border(c,Color.white);
            }
        }
        static void Card(ResizeCase c)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.Label(c.name+"  |  Parent "+Size(c.parentSize),EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Current anchors",EditorStyles.boldLabel,GUILayout.ExpandWidth(true));
            GUILayout.Label("Proposed anchors",EditorStyles.boldLabel,GUILayout.ExpandWidth(true));
            EditorGUILayout.EndHorizontal();
            Rect row=GUILayoutUtility.GetRect(200,114,GUILayout.ExpandWidth(true),GUILayout.Height(114));
            if(Event.current.type==EventType.Repaint)
            {
                var a=c.before;var b=c.proposed;
                Pair low=new Pair(Math.Min(0,Math.Min(Math.Min(a.min.x,a.max.x),Math.Min(b.min.x,b.max.x))),
                    Math.Min(0,Math.Min(Math.Min(a.min.y,a.max.y),Math.Min(b.min.y,b.max.y))));
                Pair high=new Pair(Math.Max(c.parentSize.x,Math.Max(Math.Max(a.min.x,a.max.x),Math.Max(b.min.x,b.max.x))),
                    Math.Max(c.parentSize.y,Math.Max(Math.Max(a.min.y,a.max.y),Math.Max(b.min.y,b.max.y))));
                double w=(row.width-24)/2,scale=Math.Min(w/(high.x-low.x),(row.height-8)/(high.y-low.y));
                Diagram(new Rect(row.x+4,row.y+4,(float)w,row.height-8),c.parentSize,a,low,high,scale,c.beforeStatus);
                Diagram(new Rect(row.x+row.width/2+8,row.y+4,(float)w,row.height-8),c.parentSize,b,low,high,scale,c.proposedStatus);
            }
            EditorGUILayout.LabelField("Current: "+c.beforeStatus,Size(c.before.Size)+"  from "+Point(c.before.min));
            EditorGUILayout.LabelField("Proposed: "+c.proposedStatus,Size(c.proposed.Size)+"  from "+Point(c.proposed.min));
            EditorGUILayout.EndVertical();
        }
        void OnGUI()
        {
            if(!initialized)LoadExample();
            float old=EditorGUIUtility.labelWidth;EditorGUIUtility.labelWidth=Mathf.Clamp(position.width*.40f,230,300);
            try{Draw();}finally{EditorGUIUtility.labelWidth=old;}
        }
        void Draw()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Label("Anchor Resize Studio",new GUIStyle(EditorStyles.boldLabel){fontSize=22});
            EditorGUILayout.HelpBox("Compare a manual UI rectangle before and after changing anchors. Parent-local units only: not screen pixels, device simulation, text layout or safe-area testing.",MessageType.Info);
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Load teaching example"))LoadExample();
            if(GUILayout.Button("Capture selected RectTransform"))CaptureSelection();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField("Source",captured==null?"Teaching example":(captured.target==null?"Destroyed object":captured.target.name));
            EditorGUILayout.LabelField("Reference parent",Size(reference));
            EditorGUILayout.LabelField("Original anchors",Point(original.anchorMin)+" to "+Point(original.anchorMax));
            var selected=(Preset)EditorGUILayout.EnumPopup("Proposed anchor preset",preset);
            if(selected!=preset){preset=selected;ChoosePreset();error=null;}
            using(new EditorGUI.DisabledScope(preset!=Preset.Custom))
            {min=P(EditorGUILayout.Vector2Field("Anchor min",V(min)));max=P(EditorGUILayout.Vector2Field("Anchor max",V(max)));}
            compact=P(EditorGUILayout.Vector2Field("Compact parent",V(compact)));
            wide=P(EditorGUILayout.Vector2Field("Wide parent",V(wide)));
            report=null;
            string invalid=null;
            try{report=AnchorMath.Compare(original,reference,min,max,compact,wide);}
            catch(Exception ex){invalid=ex.Message;}
            string stale=null;bool eligible=captured!=null&&AnchorScene.IsCurrent(captured,out stale)&&
                Selection.objects.Length==1&&Selection.activeTransform==captured.target;
            if(captured!=null&&!eligible)EditorGUILayout.HelpBox(stale??"Select the originally captured object.",MessageType.Warning);
            using(new EditorGUI.DisabledScope(report==null||!eligible))
                if(GUILayout.Button("Apply proposed anchors (Undoable)"))Apply();
            using(new EditorGUI.DisabledScope(report==null))
                if(GUILayout.Button("Copy complete comparison JSON"))
                {EditorGUIUtility.systemCopyBuffer=JsonUtility.ToJson(report,true);notice="Comparison JSON copied; no file written.";}
            if(!string.IsNullOrEmpty(notice))EditorGUILayout.HelpBox(notice,MessageType.Info);
            if(!string.IsNullOrEmpty(error))EditorGUILayout.HelpBox(error,MessageType.Error);
            if(invalid!=null)EditorGUILayout.HelpBox(invalid,MessageType.Error);
            if(report!=null)
            {
                EditorGUILayout.LabelField("Proposed sizeDelta",Point(report.proposed.SizeDelta));
                EditorGUILayout.LabelField("Proposed anchoredPosition",Point(report.proposed.AnchoredPosition));
                EditorGUILayout.HelpBox("Gray outline: parent. Teal: within parent. Orange: outside. Collapsed or inverted rectangles are reported numerically. Reference geometry stays fixed; the other sizes are hypothetical.",MessageType.Info);
                foreach(var c in report.cases)Card(c);
            }
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
