// PRIVATE synthetic Unity API doubles for original author/Inspector interaction tests.
// Never distribute inside the buyer Assets folder.
using System;
using System.Collections.Generic;
namespace UnityEngine
{
    public class Object {public string name;}
    public class Component : Object {}
    public class MonoBehaviour : Component {}
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class DisallowMultipleComponent : Attribute {}
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class AddComponentMenu : Attribute {
        public AddComponentMenu(string item){}
    }
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeField : Attribute {}
    public struct Vector2 {}
    public sealed class GUILayoutOption {}
    public static class GUILayout
    {
        public static readonly List<string> Buttons=new List<string>();
        public static string NextClickedButton;
        public static GUILayoutOption Height(int amount)=>new GUILayoutOption();
        public static GUILayoutOption MinHeight(int amount)=>new GUILayoutOption();
        public static void Space(int amount){}
        public static bool Button(string text,params GUILayoutOption[] options)
        {
            Buttons.Add(text);
            if (text==NextClickedButton){NextClickedButton=null;return true;}
            return false;
        }
    }
}
namespace UnityEditor
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class CustomEditor : Attribute {
        public CustomEditor(Type type){}
    }
    public class Editor
    {
        public UnityEngine.Object target;
        public int DrawDefaultInspectorCalls;
        public bool NextInspectorChanged;
        public virtual void OnInspectorGUI(){}
        protected bool DrawDefaultInspector()
        {
            DrawDefaultInspectorCalls++;
            bool changed=NextInspectorChanged;
            NextInspectorChanged=false;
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
        public static readonly List<string> HelpBoxes=new List<string>();
        public static readonly List<MessageType> HelpLevels=new List<MessageType>();
        public static void LabelField(string text,object style=null){Labels.Add(text);}
        public static void HelpBox(string text,MessageType level)
        {
            HelpBoxes.Add(text);HelpLevels.Add(level);
        }
        public static UnityEngine.Vector2 BeginScrollView(UnityEngine.Vector2 scroll,
            params UnityEngine.GUILayoutOption[] options)=>scroll;
        public static void EndScrollView(){}
        public static void Clear()
        {Labels.Clear();HelpBoxes.Clear();HelpLevels.Clear();UnityEngine.GUILayout.Buttons.Clear();}
    }
}
