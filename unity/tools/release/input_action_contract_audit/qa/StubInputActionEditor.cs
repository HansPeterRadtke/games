// Private synthetic editor contracts, never included in the product.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
namespace UnityEngine
{
    public class Object {public string name;public string guid;public long localId; public readonly Dictionary<string,UnityEditor.SerializedProperty> Fields=new Dictionary<string,UnityEditor.SerializedProperty>();}
    public class Component:Object {public Transform transform;}
    public class MonoBehaviour:Component {}
    public sealed class SerializeField:Attribute {}
    public class Transform:Component {public Transform parent;public int GetSiblingIndex()=>0;}
    public class GameObject:Object {public Component[] Components=Array.Empty<Component>();public Component[] GetComponentsInChildren(Type type,bool inactive)=>Components.Where(c=>type.IsInstanceOfType(c)||(c==null&&type==typeof(MonoBehaviour))).ToArray();}
    public struct Vector2 {public Vector2(float x,float y){}}
    public class GUIStyle {public int fontSize;public bool wordWrap;public GUIStyle(object style){}}
    public class GUILayoutOption {}
    public static class Application {public static string dataPath="/private/project/Assets";public static string unityVersion="synthetic";}
    public static class JsonUtility
    {
        public static string ToJson(object value,bool pretty)=>JsonSerializer.Serialize(value,new JsonSerializerOptions{IncludeFields=true,WriteIndented=pretty});
        public static T FromJson<T>(string text)=>JsonSerializer.Deserialize<T>(text,new JsonSerializerOptions{IncludeFields=true});
    }
    public static class GUIUtility {public static int keyboardControl;}
    public static class GUI
    {
        public static int Releases;
        public static void FocusControl(string value){GUIUtility.keyboardControl=0;Releases++;}
    }
    public static class GUILayout
    {
        public static string NextButton;
        public static readonly List<string> Labels=new List<string>();
        public static readonly List<string> Buttons=new List<string>();
        public static GUILayoutOption Height(int height)=>new GUILayoutOption();
        public static void Label(string value,object style){Labels.Add(value);}
        public static void Space(int height){}
        public static bool Button(string title,params GUILayoutOption[] options)
        {
            Buttons.Add(title);
            if(title!=NextButton)return false;
            NextButton=null;return true;
        }
    }
}
namespace UnityEditor
{
    using UnityEngine;
    using Object=UnityEngine.Object;
    public class DefaultAsset:Object {public string path;}
    public class EditorWindow
    {
        public Vector2 minSize;
        public static T GetWindow<T>(string title) where T:EditorWindow,new()=>new T();
        public void Show(){}
        public void Repaint(){}
    }
    public class MenuItem:Attribute{public MenuItem(string path){}}
    public enum SerializedPropertyType{ObjectReference,String}
    public class SerializedProperty
    {
        public SerializedPropertyType propertyType;public Object objectReferenceValue;public string stringValue;public int objectReferenceInstanceIDValue {get;set;}
    }
    public class SerializedObject:IDisposable
    {
        readonly Object target;
        public SerializedObject(Object obj){target=obj;}
        public SerializedProperty FindProperty(string name)=>target.Fields.TryGetValue(name,out var p)?p:null;
        public void Dispose(){}
    }
    public enum MessageType{None,Info,Warning,Error}
    public static class EditorApplication {public static bool isCompiling,isUpdating,isPlayingOrWillChangePlaymode;}
    public static class EditorStyles
    {
        public static readonly object boldLabel=new object(),largeLabel=new object(),wordWrappedLabel=new object();
    }
    public static class EditorGUI
    {
        public static readonly List<bool> Disabled=new List<bool>();
        public static void BeginDisabledGroup(bool value){Disabled.Add(value);}
        public static void EndDisabledGroup(){}
    }
    public static class EditorGUIUtility {public static bool editingTextField;public static void PingObject(Object value){}}
    public static class EditorGUILayout
    {
        public static readonly List<string> Labels=new List<string>(),HelpBoxes=new List<string>();
        public static int? NextSeverity;
        public static bool? NextConsumerToggle;
        public static readonly List<string> FullRowToggles=new List<string>();
        public static bool ToggleLeft(string label,bool value){FullRowToggles.Add(label);return Toggle(label,value);}
        public static bool Toggle(string label,bool value){if(!NextConsumerToggle.HasValue)return value;bool v=NextConsumerToggle.Value;NextConsumerToggle=null;return v;}
        public static string NextSearch;
        public static string CachedFocusedText;
        public static string LastDrawnText;
        public static Object ObjectField(string label,Object value,Type type,bool allowScene)=>value;
        public static int Popup(string label,int selected,string[] choices)
        {if(!NextSeverity.HasValue)return selected;int v=NextSeverity.Value;NextSeverity=null;return v;}
        public static string TextField(string label,string value)
        {
            LastDrawnText=NextSearch??(GUIUtility.keyboardControl!=0&&EditorGUIUtility.editingTextField&&CachedFocusedText!=null?CachedFocusedText:value);
            NextSearch=null;return LastDrawnText;
        }
        public static void LabelField(string value,object style=null){Labels.Add(value);}
        public static void HelpBox(string value,MessageType type){HelpBoxes.Add(value);}
        public static void BeginHorizontal(){}
        public static void EndHorizontal(){}
        public static Vector2 BeginScrollView(Vector2 scroll)=>scroll;
        public static void EndScrollView(){}
    }
    public static class Selection {public static Object activeObject;}
    public static class AssetDatabase
    {
        public static readonly Dictionary<string,Object[]> Assets=new Dictionary<string,Object[]>();
        public static readonly List<string> Loads=new List<string>();
        public static string GetAssetPath(Object folder)=>folder is DefaultAsset a?a.path:"";
        public static bool IsValidFolder(string folder)=>folder!=null&&folder.StartsWith("Assets",StringComparison.Ordinal);
        public static string[] FindAssets(string filter,string[] folders)=>Assets.Where(pair=>
            folders.Any(f=>pair.Key.StartsWith(f+"/",StringComparison.Ordinal)) &&
            pair.Value.Any(o=>filter=="t:Prefab"?o is GameObject:o.GetType().Name==filter.Substring(2)))
            .Select(pair=>pair.Value[0].guid).Distinct().ToArray();
        public static string GUIDToAssetPath(string guid)=>Assets.FirstOrDefault(x=>x.Value.Any(v=>v.guid==guid)).Key??"";
        public static string AssetPathToGUID(string path)=>Assets.TryGetValue(path,out var a)&&a.Length>0?a[0].guid:"";
        public static Object[] LoadAllAssetsAtPath(string path)
        {Loads.Add("all:"+path);return Assets.TryGetValue(path,out var a)?a:Array.Empty<Object>();}
        public static Object LoadMainAssetAtPath(string path)
        {Loads.Add("main:"+path);return Assets.TryGetValue(path,out var a)?a.FirstOrDefault():null;}
        public static T LoadAssetAtPath<T>(string path) where T:Object=>LoadMainAssetAtPath(path) as T;
        public static bool TryGetGUIDAndLocalFileIdentifier(Object obj,out string guid,out long id)
        {guid=obj?.guid;id=obj?.localId??0;return guid!=null&&id!=0;}
    }
    public static class EditorUtility
    {
        public static bool DisplayCancelableProgressBar(string title,string text,float v)=>false;
        public static void ClearProgressBar(){}
        public static string SaveFilePanel(string title,string dir,string name,string ext)=>"";
    }
}

namespace UnityEngine.Events
{
    public enum UnityEventCallState {Off,EditorAndRuntime,RuntimeOnly}
    public class UnityEventBase
    {
        public readonly List<(UnityEventCallState state,string method)> Calls=new List<(UnityEventCallState,string)>();
        public readonly Dictionary<int,UnityEngine.Object> Targets=new Dictionary<int,UnityEngine.Object>();
        public UnityEngine.Object GetPersistentTarget(int i)=>Targets.TryGetValue(i,out var target)?target:null;
        public int GetPersistentEventCount()=>Calls.Count;
        public UnityEventCallState GetPersistentListenerState(int i)=>Calls[i].state;
        public string GetPersistentMethodName(int i)=>Calls[i].method;
    }
}
