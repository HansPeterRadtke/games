#if UNITY_EDITOR
using System;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HPR.RigExposureAudit
{
    public sealed class RigExposureWindow:EditorWindow
    {
        [SerializeField] Animator target;
        [SerializeField] string requested="";
        [NonSerialized] RigObservation result;
        Vector2 scroll;
        [MenuItem("Tools/HPR/Rig Exposure Audit")]
        public static void OpenMenu()=>Open();
        public static RigExposureWindow Open()
        {var w=GetWindow<RigExposureWindow>("Rig Exposure Audit");w.minSize=new Vector2(700,490);w.Show();return w;}
        void OnEnable(){result=null;EditorApplication.playModeStateChanged+=ClearOnMode;}
        void OnDisable(){EditorApplication.playModeStateChanged-=ClearOnMode;result=null;}
        void ClearOnMode(PlayModeStateChange _){result=null;Repaint();}
        void Inspect(){result=RigExposureProbe.Read(target,requested);}
        static string Header(RigObservation r)
        {
            if(r==null)return "No captured rig.";
            if(!r.complete)return r.reason;
            return r.animatorName+" | "+r.modelPath+"\n"+r.sourceLink+" | "+r.avatarState+
                "\nModel Optimize Game Objects: "+(r.optimized?"on":"off")+
                " | Source Animator hierarchy: "+(r.sourceHierarchy?"Transforms":"Internal")+
                " | Instance: "+(r.instanceHierarchy?"Transforms":"Internal")+
                "\n"+(r.comparableFlags?(r.flagMismatch?"Animator hierarchy flags differ from source":"Observed Animator hierarchy flags agree"):"Animator flags not comparable with source Avatar")+
                "\nSource Transforms: "+r.sourceTransforms+" | Instance Transforms: "+r.instanceTransforms+
                "\n"+r.reason;
        }
        static string Details(ExposureRow r)=>"Configured exposure: "+(r.configured?"yes":"no")+" | "+r.matchKind+
            "\nImported candidates: "+r.sourceCandidates+" | Source-linked instance objects: "+r.linkedInstances+
            " | Same-name instance objects: "+r.namedInstances+
            "\n"+r.state+(r.linkedPaths.Count==0?"":"\nLinked paths: "+string.Join("; ",r.linkedPaths));
        static string Report(RigObservation r)
        {
            var text=new StringBuilder("Rig Exposure Audit — observations only\n"+Header(r));
            if(r!=null)foreach(var row in r.rows)text.AppendLine("\n"+row.requested+"\n"+Details(row));
            return text.ToString();
        }
        void OnGUI()
        {
            GUILayout.Label("Imported rig exposure and Animator hierarchy",EditorStyles.largeLabel);
            EditorGUILayout.HelpBox("Inspect the original model link, configured exposed paths and actual scene Transform candidates. No reimport or repair.",MessageType.Info);
            EditorGUI.BeginChangeCheck();
            target=(Animator)EditorGUILayout.ObjectField("Animator",target,typeof(Animator),true);
            requested=EditorGUILayout.TextField("Optional original path",requested??"");
            if(EditorGUI.EndChangeCheck())result=null;
            using(new EditorGUI.DisabledScope(target==null||EditorApplication.isCompiling||EditorApplication.isPlayingOrWillChangePlaymode))
                if(GUILayout.Button("Inspect rig exposure",GUILayout.Height(30)))Inspect();
            using(new EditorGUI.DisabledScope(result==null))
            {
                EditorGUILayout.BeginHorizontal();
                if(GUILayout.Button("Copy observation"))EditorGUIUtility.systemCopyBuffer=Report(result);
                if(GUILayout.Button("Clear observation"))result=null;
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.HelpBox("Results describe a captured scene instance. Flattened paths may provide only name candidates; a linked attachment does not prove a driving bone. Inspect again after changes.",MessageType.None);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            if(result!=null)
            {
                EditorGUILayout.HelpBox(Header(result),!result.complete||!result.comparableFlags||result.flagMismatch?MessageType.Warning:MessageType.Info);
                foreach(var row in result.rows)
                {
                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    GUILayout.Label(row.requested,EditorStyles.boldLabel);
                    GUILayout.Label(Details(row),EditorStyles.wordWrappedLabel);
                    EditorGUILayout.EndVertical();
                }
            }
            else GUILayout.Label("No captured rig.",EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndScrollView();
        }
    }
}
#endif
