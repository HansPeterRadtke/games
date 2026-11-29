// PRIVATE synthetic minimal Unity Editor GUI fixture, never buyer Assets.
using System;
using System.Collections.Generic;
namespace UnityEngine
{
    public sealed class GUILayoutOption {}
    public static class GUILayout
    {
        public static string NextClicked;
        public static readonly List<string> Buttons=new List<string>();
        public static void Space(int px){}
        public static GUILayoutOption Height(int px)=>new GUILayoutOption();
        public static bool Button(string label,params GUILayoutOption[] options)
        {
            Buttons.Add(label);
            if(NextClicked==label){NextClicked=null;return true;}
            return false;
        }
    }
}
namespace UnityEditor
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class CustomEditor : Attribute
    {
        public CustomEditor(Type type){}
    }
    public class Editor
    {
        public UnityEngine.Object target;
        public bool InspectorWasEdited;
        public int DefaultInspectorCount;
        public virtual void OnInspectorGUI(){}
        protected bool DrawDefaultInspector()
        {
            DefaultInspectorCount++;
            bool changed=InspectorWasEdited;
            InspectorWasEdited=false;
            return changed;
        }
    }
    public enum MessageType {None,Info,Warning,Error}
    public static class EditorStyles
    {
        public static readonly object boldLabel=new object();
        public static readonly object wordWrappedLabel=new object();
    }
    public static class EditorGUILayout
    {
        public static readonly List<string> Labels=new List<string>();
        public static readonly List<string> Warnings=new List<string>();
        public static readonly List<MessageType> Levels=new List<MessageType>();
        public static float DesiredTime;
        public static float LastSliderMax;
        public static void LabelField(string label,object style=null)
        {Labels.Add(label);}
        public static void HelpBox(string value,MessageType level)
        {Warnings.Add(value);Levels.Add(level);}
        public static float Slider(string label,float value,float min,float max)
        {
            LastSliderMax=max;
            if(DesiredTime<min)return min;
            if(DesiredTime>max)return max;
            return DesiredTime;
        }
        public static void Clear()
        {
            Labels.Clear();Warnings.Clear();Levels.Clear();
            UnityEngine.GUILayout.Buttons.Clear();
            UnityEngine.GUILayout.NextClicked=null;
        }
    }
}
