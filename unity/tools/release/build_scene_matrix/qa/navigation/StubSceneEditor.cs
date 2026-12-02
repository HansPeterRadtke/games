// Private synthetic Editor APIs. They execute the actual window handler,
// not Unity itself or the native asset database.
using System;
using System.Collections.Generic;
namespace UnityEngine
{
    public class Object {}
    public struct Vector2 { public Vector2(float x,float y){} }
    public static class GUILayout
    {
        public static string NextButton;
        public static int Disabled;
        public static readonly List<string> Offered=new List<string>();
        public static object Width(float n)=>null;
        public static object Height(float n)=>null;
        public static bool Button(string title,params object[] options)
        {
            Offered.Add(title);
            if(title!=NextButton||Disabled>0)return false;
            NextButton=null;return true;
        }
        public static void Label(string text,object style){}
        public static void FlexibleSpace(){}
    }
}
namespace UnityEditor
{
    using UnityEngine;
    public sealed class MenuItem:Attribute { public MenuItem(string path){} }
    public class EditorWindow
    {
        public Vector2 minSize;
        public static T GetWindow<T>(string title) where T:EditorWindow,new()=>new T();
    }
    public enum MessageType {None,Info,Warning,Error}
    public class SceneAsset:UnityEngine.Object {public string path;}
    public class EditorBuildSettingsScene
    {
        public string path,guid;
        public bool enabled;
    }
    public static class AssetDatabase
    {
        public static readonly Dictionary<string,string> Paths=new Dictionary<string,string>(StringComparer.Ordinal);
        public static readonly Dictionary<string,string> Guids=new Dictionary<string,string>(StringComparer.Ordinal);
        public static readonly Dictionary<string,SceneAsset> Scenes=new Dictionary<string,SceneAsset>(StringComparer.Ordinal);
        public static readonly List<string> Loaded=new List<string>();
        public static Action AfterLoad;
        public static bool ThrowLookup;
        public static void Reset(){Paths.Clear();Guids.Clear();Scenes.Clear();Loaded.Clear();AfterLoad=null;ThrowLookup=false;}
        public static string GUIDToAssetPath(string guid)
        {
            if(ThrowLookup)throw new InvalidOperationException("Synthetic unavailable asset database");
            return Paths.TryGetValue(guid,out var path)?path:"";
        }
        public static string AssetPathToGUID(string path)=>Guids.TryGetValue(path,out var guid)?guid:"";
        public static string GetAssetPath(UnityEngine.Object asset)=>(asset as SceneAsset)?.path??"";
        public static T LoadAssetAtPath<T>(string path) where T:UnityEngine.Object
        {
            Loaded.Add(path);
            Scenes.TryGetValue(path,out var scene);
            AfterLoad?.Invoke();
            return scene as T;
        }
    }
    public static class EditorGUIUtility
    {
        public static float singleLineHeight=18;
        public static UnityEngine.Object Pinged;
        public static void PingObject(UnityEngine.Object o)=>Pinged=o;
    }
    public static class EditorStyles
    {
        public static readonly object boldLabel=new object(),wordWrappedLabel=new object(),textField=new object(),
            miniLabel=new object(),helpBox=new object();
    }
    public static class EditorGUI
    {
        public sealed class DisabledScope:IDisposable
        {
            readonly bool disabled;
            public DisabledScope(bool disabled){this.disabled=disabled;if(disabled)GUILayout.Disabled++;}
            public void Dispose(){if(disabled)GUILayout.Disabled--;}
        }
    }
    public static class EditorUtility
    {
        public static string SaveFilePanel(string title,string folder,string name,string ext)=>"";
        public static string OpenFilePanel(string title,string folder,string ext)=>"";
    }
    public static class EditorGUILayout
    {
        public static readonly List<string> HelpBoxes=new List<string>();
        public static void BeginHorizontal(){}
        public static void EndHorizontal(){}
        public static void BeginVertical(object style){}
        public static void EndVertical(){}
        public static void Space(float n=0){}
        public static void LabelField(string text){}
        public static void LabelField(string text,object style){}
        public static void SelectableLabel(string text,object style,params object[] options){}
        public static void HelpBox(string text,MessageType type)=>HelpBoxes.Add(text);
        public static int Popup(string title,int selected,string[] names)=>selected;
        public static Vector2 BeginScrollView(Vector2 scroll)=>scroll;
        public static void EndScrollView(){}
        public static bool Foldout(bool value,string label,bool toggleOnLabelClick)=>value;
        public static bool ToggleLeft(string label,bool value)=>value;
        public static string TextField(string label,string value)=>value;
    }
}
