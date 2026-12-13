// PRIVATE synthetic Editor GUI doubles. Do not distribute with product.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
namespace UnityEngine
{
    public class Object {public string name;}
    public struct Vector2 {public Vector2(float x,float y){} }
    public class GUILayoutOption {}
    public class GUIStyle {public int fontSize;public bool wordWrap;public GUIStyle(object other){}}
    public static class Application
    {
        public static string dataPath="/private/project/Assets";
        public static string unityVersion="private-CSharp-editor-test";
    }
    public static class JsonUtility
    {
        public static string ToJson(object value,bool pretty) =>
            JsonSerializer.Serialize(value,new JsonSerializerOptions {
                IncludeFields=true,WriteIndented=pretty});
        public static T FromJson<T>(string text) =>
            JsonSerializer.Deserialize<T>(text,new JsonSerializerOptions {IncludeFields=true});
    }
    public static class Debug {public static void LogException(Exception e){} }
    // Model only the focused IMGUI text buffer that caused the native v5 defect.
    public static class GUIUtility {public static int keyboardControl;}
    public static class GUI
    {
        public static int FocusReleaseCount;
        public static void FocusControl(string name)
        {if(string.IsNullOrEmpty(name)){GUIUtility.keyboardControl=0;FocusReleaseCount++;}}
    }
    public static class GUILayout
    {
        public static readonly List<string> Labels=new List<string>();
        public static readonly List<string> Buttons=new List<string>();
        public static string NextClickedButton;
        public static void Space(int px){}
        public static void Label(string value,object style){Labels.Add(value);}
        public static GUILayoutOption Height(int height)=>new GUILayoutOption();
        public static bool Button(string title,params GUILayoutOption[] options)
        {
            Buttons.Add(title);
            if(title==NextClickedButton)
            {NextClickedButton=null;return true;}
            return false;
        }
    }
}
namespace UnityEditor
{
    using UnityEngine;
    public sealed class DefaultAsset : UnityEngine.Object{}
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class MenuItem : Attribute {public MenuItem(string text){} }
    public class EditorWindow
    {
        public Vector2 minSize;
        public static T GetWindow<T>(string title) where T:EditorWindow,new()=>new T();
        public void Show(){}
        public void Repaint(){}
    }
    public enum MessageType {None,Info,Warning,Error}
    public static class EditorStyles
    {
        public static readonly object boldLabel=new object();
        public static readonly object miniLabel=new object();
        public static readonly object wordWrappedLabel=new object();
    }
    public static class EditorGUILayout
    {
        public static readonly List<string> Labels=new List<string>();
        public static readonly List<string> HelpBoxes=new List<string>();
        public static UnityEngine.Object ObjectField(string name,UnityEngine.Object value,
            Type type,bool sceneAllowed)=>value;
        public static int Popup(string label,int current,string[] choices)=>current;
        public static string CachedFocusedText;
        public static string LastDrawnText;
        public static string TextField(string label,string value)
        {
            LastDrawnText=GUIUtility.keyboardControl!=0&&EditorGUIUtility.editingTextField&&CachedFocusedText!=null?
                CachedFocusedText:value;
            return LastDrawnText;
        }
        public static bool Foldout(bool current,string title)
        {Labels.Add(title);return current;}
        public static void HelpBox(string msg,MessageType type){HelpBoxes.Add(msg);}
        public static void LabelField(string title,object style=null){Labels.Add(title);}
        public static void BeginHorizontal(){}
        public static void EndHorizontal(){}
        public static Vector2 BeginScrollView(Vector2 v)=>v;
        public static void EndScrollView(){}
    }
    public static class EditorGUI
    {
        public static void BeginDisabledGroup(bool disabled){}
        public static void EndDisabledGroup(){}
    }
    public static class EditorGUIUtility
    {public static bool editingTextField; public static void PingObject(UnityEngine.Object asset){} }
    public static class Selection {public static UnityEngine.Object activeObject;}
    public enum PlayModeStateChange {EnteredEditMode,ExitingEditMode,EnteredPlayMode,ExitingPlayMode}
    public static class EditorApplication
    {
        public static bool isCompiling,isUpdating,isPlayingOrWillChangePlaymode;
        public static event Action projectChanged;
        public static event Action<PlayModeStateChange> playModeStateChanged;
        public static void RaiseProjectChanged()=>projectChanged?.Invoke();
        public static void RaisePlayModeChanged(PlayModeStateChange state)=>playModeStateChanged?.Invoke(state);
    }
    public static class Undo
    {
        public static event Action undoRedoPerformed;
        public static void RaiseUndo()=>undoRedoPerformed?.Invoke();
    }
    public static class AssetDatabase
    {
        public static readonly List<string> RequestedPaths=new List<string>();
        static readonly Dictionary<string,string> Paths=new Dictionary<string,string>();
        static readonly Dictionary<string,UnityEngine.Object> Objects=new Dictionary<string,UnityEngine.Object>();
        public static string GetAssetPath(UnityEngine.Object asset)=>asset?.name??"";
        static string Absolute(string path)=>Path.Combine(Directory.GetParent(Application.dataPath).FullName,path);
        public static string AssetPathToGUID(string path)
        {
            string meta=Absolute(path)+".meta";
            if(!File.Exists(meta))return "";
            string guid=File.ReadAllText(meta).Trim();
            Paths[guid]=path;
            return guid;
        }
        public static string GUIDToAssetPath(string guid)=>Paths.TryGetValue(guid,out string path)?path:"";
        public static UnityEngine.Object LoadMainAssetAtPath(string path)
        {
            RequestedPaths.Add(path);
            if(!File.Exists(Absolute(path)))return null;
            if(!Objects.TryGetValue(path,out var asset))Objects[path]=asset=new DefaultAsset{name=path};
            return asset;
        }
        public static UnityEngine.Object[] LoadAllAssetsAtPath(string path)
        {
            var asset=LoadMainAssetAtPath(path);return asset==null?Array.Empty<UnityEngine.Object>():new[]{asset};
        }
    }
    public static class EditorUtility
    {
        public static bool IsDirty(UnityEngine.Object asset)=>false;
        public static string NextSavePath="";
        public static string SaveFilePanel(string title,string dir,string name,string ext)
        {var p=NextSavePath;NextSavePath="";return p;}
        public static string OpenFilePanel(string title,string dir,string ext)=>"";
    }
}
