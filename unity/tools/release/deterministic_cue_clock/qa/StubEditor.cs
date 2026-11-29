// PRIVATE UnityEditor API doubles for first-party static Inspector UX QA.
using System;
using System.Collections.Generic;
namespace UnityEditor
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class CustomEditor:Attribute
    {
        public CustomEditor(Type type){}
    }
    public class Editor
    {
        public UnityEngine.Object target;
        public int defaultInspectorDrawn;
        protected bool DrawDefaultInspector()
        {
            defaultInspectorDrawn++;return false;
        }
        public virtual void OnInspectorGUI(){}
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
        public static readonly List<string> Boxes=new List<string>();
        public static readonly List<MessageType> Types=new List<MessageType>();
        public static void Space(float height){}
        public static void LabelField(string label,object style=null)
        {Labels.Add(label);}
        public static void HelpBox(string text,MessageType type)
        {Boxes.Add(text);Types.Add(type);}
        public static void Clear()
        {
            Labels.Clear();Boxes.Clear();Types.Clear();
        }
    }
}
