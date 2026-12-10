// Copyright (c) Multiverse. Original private evaluation source.
#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HPR.CameraFrameLab
{
    public sealed class HprCameraFrameWindow:EditorWindow
    {
        Camera camera;
        CameraFrameSnapshot captured;
        FrameReport report;
        double margin=.05,customAspect=4d/3;
        bool teachingOrtho;
        string error,notice;
        Vector2 scroll;
        [MenuItem("Tools/HPR/Camera Frame Lab")]
        public static void Open()
        {var w=GetWindow<HprCameraFrameWindow>();w.titleContent=new GUIContent("Camera Frame Lab");w.minSize=new Vector2(510,450);w.Show();}
        void OnEnable(){Refresh();Selection.selectionChanged+=Repaint;Undo.undoRedoPerformed+=OnUndo;}
        void OnDisable(){Selection.selectionChanged-=Repaint;Undo.undoRedoPerformed-=OnUndo;}
        void OnUndo(){notice=null;Repaint();}
        void Refresh()
        {
            try{report=captured==null?FrameMath.Solve(FrameMath.TeachingPoints(),teachingOrtho,teachingOrtho?3:40,.3,100,margin,16d/9,customAspect):captured.Preview(margin,customAspect);error=null;}
            catch(Exception e){report=null;error=e.Message;}
        }
        MeshRenderer[] Selected()
        {
            var selected=Selection.gameObjects;
            if(selected.Length==0||selected.Length>64)throw new InvalidOperationException("Select one to sixty-four mesh GameObjects, not a hierarchy root.");
            var r=selected.Select(g=>g.GetComponent<MeshRenderer>()).ToArray();
            if(r.Any(x=>x==null))throw new InvalidOperationException("Every selected object must have a MeshRenderer.");
            return r;
        }
        bool SameSelection()
        {try{return captured!=null&&camera==captured.camera&&CameraFrameScene.SameTargets(captured,Selected());}catch{return false;}}
        void Capture()
        {
            try{captured=CameraFrameScene.Capture(camera,Selected());notice="Captured fixed-pose scene bounds without editing.";Refresh();}
            catch(Exception e){captured=null;report=null;error=e.Message;notice=null;}
        }
        void Apply()
        {
            if(!SameSelection())return;
            if(!EditorUtility.DisplayDialog("Change camera lens?","Only the captured camera's "+(report.orthographic?"orthographic size":"vertical field of view")+" will change. The camera will not move. This is Undoable and does not save the scene.","Apply lens","Cancel"))return;
            try{if(!SameSelection())throw new InvalidOperationException("Selection changed.");captured=CameraFrameScene.Apply(captured,margin,customAspect);notice="Native lens and modeled margins verified. Save the scene only when you choose.";Refresh();}
            catch(Exception e){error=e.Message;}
        }
        static string Num(double v)=>v.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture);
        static void Box(Rect r,FrameRect b,Color color)
        {
            double l=Math.Max(0,Math.Min(1,b.left)),rr=Math.Max(0,Math.Min(1,b.right));
            double lo=Math.Max(0,Math.Min(1,b.bottom)),hi=Math.Max(0,Math.Min(1,b.top));
            if(rr<=l||hi<=lo)return;
            var q=new Rect(r.x+(float)l*r.width,r.y+(float)(1-hi)*r.height,(float)(rr-l)*r.width,(float)(hi-lo)*r.height);
            EditorGUI.DrawRect(q,color);
        }
        static void Diagram(Rect area,double aspect,double margin,FrameRect b,bool fits)
        {
            float w=Math.Min(area.width-12,(area.height-12)*(float)aspect),h=w/(float)aspect;
            var r=new Rect(area.center.x-w*.5f,area.center.y-h*.5f,w,h);
            EditorGUI.DrawRect(r,new Color(.13f,.19f,.26f));
            var safe=new Rect(r.x+(float)margin*w,r.y+(float)margin*h,w*(float)(1-2*margin),h*(float)(1-2*margin));
            EditorGUI.DrawRect(safe,new Color(.22f,.30f,.39f));
            Box(r,b,fits?new Color(.14f,.72f,.60f):new Color(.93f,.52f,.18f));
        }
        void Case(FrameCase c)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(c.name+"  ("+Num(c.aspect)+":1)",EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Minimum lens for this case: "+Num(c.requiredLens));
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.BeginVertical();EditorGUILayout.LabelField("Current — "+(c.currentFits?"Fits margin":"Outside margin"));
            Diagram(GUILayoutUtility.GetRect(100,136,GUILayout.ExpandWidth(true)),c.aspect,margin,c.current,c.currentFits);
            EditorGUILayout.EndVertical();EditorGUILayout.BeginVertical();
            EditorGUILayout.LabelField("Proposed — "+(c.proposedFits?"Fits margin":"Outside margin"));
            Diagram(GUILayoutUtility.GetRect(100,136,GUILayout.ExpandWidth(true)),c.aspect,margin,c.proposed,c.proposedFits);
            EditorGUILayout.EndVertical();EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField("Viewport bounds current: "+Num(c.current.left)+", "+Num(c.current.bottom)+" → "+Num(c.current.right)+", "+Num(c.current.top),EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();
        }
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Label("Camera Frame Lab",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Compare static mesh bounds at one fixed camera pose. Teal fits the inner margin; orange exceeds it. These are geometric diagrams, not camera renders or device previews.",MessageType.Info);
            EditorGUI.BeginChangeCheck();camera=(Camera)EditorGUILayout.ObjectField("Root scene camera",camera,typeof(Camera),true);
            if(EditorGUI.EndChangeCheck()){captured=null;notice=null;Refresh();}
            if(GUILayout.Button("Capture selected static meshes"))Capture();
            EditorGUILayout.BeginHorizontal();
            if(GUILayout.Button("Perspective teaching case")){captured=null;teachingOrtho=false;notice=null;Refresh();}
            if(GUILayout.Button("Orthographic teaching case")){captured=null;teachingOrtho=true;notice=null;Refresh();}
            EditorGUILayout.EndHorizontal();
            EditorGUI.BeginChangeCheck();
            margin=EditorGUILayout.DoubleField("Edge margin (0–0.4)",margin);
            customAspect=EditorGUILayout.DoubleField("Custom width / height",customAspect);
            if(EditorGUI.EndChangeCheck())Refresh();
            if(captured!=null)EditorGUILayout.LabelField("Captured meshes",captured.renderers.Length.ToString());
            else EditorGUILayout.LabelField("Teaching case — no scene edit available",EditorStyles.miniLabel);
            if(!string.IsNullOrEmpty(error))EditorGUILayout.HelpBox(error,MessageType.Warning);
            if(!string.IsNullOrEmpty(notice))EditorGUILayout.HelpBox(notice,MessageType.Info);
            if(report!=null)
            {
                EditorGUILayout.LabelField(report.orthographic?"Orthographic half-height":"Vertical field of view (degrees)",EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Current "+Num(report.currentLens)+"   →   Proposed "+Num(report.proposedLens));
                EditorGUILayout.LabelField("Depth "+Num(report.nearest)+" to "+Num(report.farthest)+"; clip "+Num(report.nearClip)+" to "+Num(report.farClip));
                EditorGUILayout.HelpBox(report.reason,report.canFit?MessageType.Info:MessageType.Warning);
                bool fresh=captured!=null&&SameSelection()&&CameraFrameScene.IsCurrent(captured,out _);
                if(captured!=null&&!fresh)EditorGUILayout.HelpBox("Selection or captured camera/mesh state changed. Capture again before Apply.",MessageType.Warning);
                using(new EditorGUI.DisabledScope(!fresh||!report.canFit||report.proposedLens<=report.currentLens))
                    if(GUILayout.Button("Apply wider lens (Undoable)"))Apply();
                if(GUILayout.Button("Copy geometric comparison JSON"))EditorGUIUtility.systemCopyBuffer=JsonUtility.ToJson(report,true);
                foreach(var c in report.cases)Case(c);
            }
            EditorGUILayout.HelpBox("Supported: plain root cameras and active URP Base cameras with empty stack, no screen override or temporal jitter. Excluded: physical/custom/stereo cameras, partial viewport, other camera scripts/components, prefab contexts, skinned meshes and runtime framing. Mesh bounds do not guarantee visible pixels, clipping by other geometry, shader deformation, device or gameplay coverage.",MessageType.None);
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
