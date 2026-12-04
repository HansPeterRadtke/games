#if UNITY_EDITOR
using System;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace HPR.SkinPoseBounds
{
    public sealed class PoseBoundsWindow:EditorWindow
    {
        [SerializeField] SkinnedMeshRenderer target;
        [SerializeField] float tolerance=.001f;
        [NonSerialized] PoseObservation result;
        Vector2 scroll;
        [MenuItem("Tools/HPR/Skin Pose Bounds")]
        public static void OpenMenu()=>Open();
        public static PoseBoundsWindow Open()
        {var w=GetWindow<PoseBoundsWindow>("Skin Pose Bounds");w.minSize=new Vector2(620,430);w.Show();return w;}
        void OnEnable(){result=null;EditorApplication.playModeStateChanged+=ClearOnMode;}
        void OnDisable(){EditorApplication.playModeStateChanged-=ClearOnMode;result=null;}
        void ClearOnMode(PlayModeStateChange _){result=null;Repaint();}
        void Inspect(){result=PoseBoundsProbe.Read(target,tolerance);}
        static string Number(float f)=>f.ToString("G5",CultureInfo.InvariantCulture);
        static string Vec(Vector3 v)=>"("+Number(v.x)+", "+Number(v.y)+", "+Number(v.z)+")";
        static string Describe(Bounds b)=>"Min "+Vec(b.min)+" | Max "+Vec(b.max);
        static string Report(PoseObservation c)
        {
            if(c==null)return "No captured pose.";
            string s=c.label+" — "+c.State+"\n"+c.reason;
            if(!c.complete)return s;
            return s+"\nVertices outside: "+c.outside+" of "+c.vertices+
                "\nLargest axis excess: "+Number(c.largestExcess)+" world units | Tolerance: "+Number(c.tolerance)+
                "\nUpdate When Offscreen: "+(c.offscreenUpdates?"on":"off")+
                "\nReported world bounds: "+Describe(c.reportedWorldBounds)+
                "\nSampled world bounds: "+Describe(c.sampledWorldBounds);
        }
        void OnGUI()
        {
            GUILayout.Label("Current skinned pose versus rendering bounds",EditorStyles.largeLabel);
            EditorGUILayout.HelpBox("Inspect the current pose without editing bounds or animation. CPU snapshot only; not a camera visibility guarantee.",MessageType.Info);
            EditorGUI.BeginChangeCheck();
            target=(SkinnedMeshRenderer)EditorGUILayout.ObjectField("Renderer",target,typeof(SkinnedMeshRenderer),true);
            tolerance=EditorGUILayout.FloatField("Tolerance (world units)",tolerance);
            if(EditorGUI.EndChangeCheck())result=null;
            using(new EditorGUI.DisabledScope(target==null||EditorApplication.isCompiling||EditorApplication.isPlayingOrWillChangePlaymode))
                if(GUILayout.Button("Inspect current pose",GUILayout.Height(30)))Inspect();
            using(new EditorGUI.DisabledScope(result==null))
            {
                EditorGUILayout.BeginHorizontal();
                if(GUILayout.Button("Copy observation"))EditorGUIUtility.systemCopyBuffer=Report(result);
                if(GUILayout.Button("Clear observation"))result=null;
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.HelpBox("Results describe a single captured pose. Inspect again after changing a pose, transform or bounds. No animation sampling, automatic fix or runtime component.",MessageType.None);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            if(result!=null)
            {
                EditorGUILayout.HelpBox(result.State,result.complete&&result.outside==0?MessageType.Info:MessageType.Warning);
                GUILayout.Label(Report(result),EditorStyles.wordWrappedLabel);
            }
            else GUILayout.Label("No captured pose.",EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
