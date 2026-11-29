// PRIVATE source-only Unity editor API doubles. Not buyer material.
using System;
using System.Collections.Generic;
using System.Text.Json;
namespace UnityEngine
{
    public class Object { public string name; }
    public struct Vector2 { public Vector2(float x,float y){} }
    public class GUILayoutOption {}
    public static class Application
    {
        public static string dataPath="/private/fake-unity-project/Assets";
        public static string unityVersion="private-simulated-unity-editor";
    }
    public static class JsonUtility
    {
        public static string ToJson(object value,bool pretty) =>
            JsonSerializer.Serialize(value,new JsonSerializerOptions {IncludeFields=true,WriteIndented=pretty});
    }
    public static class GUILayout
    {
        public static readonly List<string> Buttons=new List<string>();
        // Test-only simulated click used to exercise Editor-window workflows.
        public static string NextClickedLabel;
        public static void Space(int px){}
        public static void Label(string text,object style){}
        public static GUILayoutOption Height(int px)=>new GUILayoutOption();
        public static bool Button(string text,params GUILayoutOption[] o)
        {
            Buttons.Add(text);
            if (text == NextClickedLabel)
            {
                NextClickedLabel = null;
                return true;
            }
            return false;
        }
    }
}
namespace UnityEditor
{
    using UnityEngine;
    public class DefaultAsset:UnityEngine.Object{}
    [AttributeUsage(AttributeTargets.Method)]
    public class MenuItem:Attribute {public MenuItem(string text){} }
    public class EditorWindow
    {
        public Vector2 minSize;
        public static T GetWindow<T>(string title) where T:EditorWindow,new()=>new T();
        public void Show(){}
    }
    public enum MessageType {None,Info,Warning,Error}
    public static class EditorStyles
    {
        public static object boldLabel=new object();
        public static object miniLabel=new object();
        public static object wordWrappedLabel=new object();
    }
    public static class EditorGUILayout
    {
        public static readonly List<string> Labels=new List<string>();
        public static readonly List<string> HelpBoxes=new List<string>();
        public static UnityEngine.Object ObjectField(string title,UnityEngine.Object obj,Type t,bool scenes)=>obj;
        public static void LabelField(string text,object style=null){Labels.Add(text);}
        public static void HelpBox(string message,MessageType type){HelpBoxes.Add(message);}
        public static Vector2 BeginScrollView(Vector2 scroll)=>scroll;
        public static bool Foldout(bool open,string label)=>open;
        public static void EndScrollView(){}
    }
    public static class EditorGUIUtility {public static void PingObject(UnityEngine.Object obj){} }
    public static class Selection {public static UnityEngine.Object activeObject;}
    public static class AssetDatabase
    {
        public static readonly List<string> RequestedPaths=new List<string>();
        public static string GetAssetPath(DefaultAsset folder)=>"Assets";
        public static UnityEngine.Object LoadMainAssetAtPath(string path)
        { RequestedPaths.Add(path);return new DefaultAsset {name=path}; }
        public static string GUIDToAssetPath(string guid)=>"";
    }
    public static class EditorUtility
    {
        public static int progressCalls;public static int cleared;
        public static bool cancel;
        public static bool DisplayCancelableProgressBar(string title,string status,float pct)
        {progressCalls++;return cancel;}
        public static void ClearProgressBar(){cleared++;}
        public static string SaveFilePanel(string title,string directory,string name,string extension)=>"";
    }
}
