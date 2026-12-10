// Private synthetic GUI behavior double; not Unity native acceptance.
using System;
using System.Collections.Generic;
using System.Text.Json;
namespace UnityEngine
{
    public sealed class SerializeField : Attribute {}
    public struct Vector2 { public float x,y; public Vector2(float x,float y){this.x=x;this.y=y;} }
    public struct Rect { public float width; }
    public static class Mathf { public static int Clamp(int x,int a,int b)=>Math.Min(Math.Max(x,a),b); public static float Clamp(float x,float a,float b)=>Math.Min(Math.Max(x,a),b); }
    public static class JsonUtility
    {
        public static string ToJson(object x,bool pretty)=>JsonSerializer.Serialize(x,new JsonSerializerOptions{IncludeFields=true,WriteIndented=pretty});
        public static T FromJson<T>(string text)=>JsonSerializer.Deserialize<T>(text,new JsonSerializerOptions{IncludeFields=true});
    }
    public static class GUILayout
    {
        public static string NextButton;
        public static readonly List<string> Labels=new List<string>();
        public static void Label(string value,object style){Labels.Add(value);}
        public static bool Button(string title)
        {
            if(title!=NextButton)return false;
            NextButton=null;return true;
        }
    }
}
namespace UnityEditor
{
    using UnityEngine;
    public class EditorWindow
    {
        public Vector2 minSize;
        public Rect position=new Rect{width=1000};
        public static T GetWindow<T>(string title) where T:EditorWindow,new()=>new T();
    }
    public sealed class MenuItem : Attribute { public MenuItem(string path){} }
    public enum MessageType { None,Info,Warning,Error }
    public static class EditorStyles { public static readonly object boldLabel=new object(); }
    public static class EditorGUIUtility
    {
        public static string ClipboardText;
        public static float labelWidth=150;
        public static int ClipboardReads,ClipboardWrites;
        public static string systemCopyBuffer
        {
            get { ClipboardReads++;return ClipboardText; }
            set { ClipboardWrites++;ClipboardText=value; }
        }
    }
    public static class EditorUtility
    {
        public static bool NextDialogResult;
        public static int Dialogs;
        public static bool DisplayDialog(string title,string text,string ok,string cancel)
        { Dialogs++;return NextDialogResult; }
    }
    public static class EditorGUI
    {
        internal static bool Changed;
        public static void BeginChangeCheck(){Changed=false;}
        public static bool EndChangeCheck()=>Changed;
    }
    public static class EditorGUILayout
    {
        public static readonly List<string> Labels=new List<string>();
        public static readonly List<(string,float)> FieldWidths=new List<(string,float)>();
        public static bool FailIntField;
        public static readonly List<string> HelpBoxes=new List<string>();
        public static readonly Dictionary<string,int> IntEdits=new Dictionary<string,int>();
        public static int? NextSelection;
        public static Vector2 BeginScrollView(Vector2 scroll)=>scroll;
        public static void EndScrollView(){}
        public static void BeginVertical(string style){}
        public static void EndVertical(){}
        public static void BeginHorizontal(){}
        public static void EndHorizontal(){}
        public static void Space(){}
        public static void LabelField(string label,string value){FieldWidths.Add((label,EditorGUIUtility.labelWidth));Labels.Add(label+": "+value);}
        public static void HelpBox(string value,MessageType type){HelpBoxes.Add(type+": "+value);}
        public static string TextField(string label,string value){FieldWidths.Add((label,EditorGUIUtility.labelWidth));return value;}
        public static int IntField(string label,int value)
        {
            FieldWidths.Add((label,EditorGUIUtility.labelWidth));
            if(FailIntField)throw new InvalidOperationException("Synthetic GUI abort");
            if(!IntEdits.TryGetValue(label,out int edited))return value;
            IntEdits.Remove(label);EditorGUI.Changed|=edited!=value;return edited;
        }
        public static int Popup(string label,int selected,string[] choices)
        {
            if(!NextSelection.HasValue)return selected;
            int edited=NextSelection.Value;NextSelection=null;EditorGUI.Changed|=edited!=selected;return edited;
        }
    }
}

// Only the new window launch boundary is substituted in this old synthetic
// main-window regression. Actual timeline rendering is tested separately in Unity.
namespace HPR.ProductionFlowLab
{
    public static class HprProductionFlowTimelineWindow
    {
        public static FlowTimelineComparison Last;
        public static void Open(FlowTimelineComparison snapshot){Last=snapshot;}
    }
}
