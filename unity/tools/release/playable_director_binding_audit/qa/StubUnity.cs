// PRIVATE simulated Unity APIs for source behavior QA. NOT Unity Editor.
using System;
using System.Collections.Generic;
using System.Linq;
namespace UnityEngine
{
    public class Object { public string name; }
    public class Component : Object { public GameObject gameObject; }
    public class GameObject : Object
    {
        public readonly List<Component> components = new List<Component>();
        public T[] GetComponentsInChildren<T>(bool includeInactive) where T : Component =>
            components.OfType<T>().ToArray();
        public void Add(Component component) { component.gameObject = this; components.Add(component); }
    }
    public struct Vector2 { public Vector2(float x, float y) { } }
    public static class Application
    {
        public static string unityVersion = "private-simulated-editor";
        public static string dataPath = "/private/fake-unity-project/Assets";
    }
    public static class JsonUtility
    {
        public static string ToJson(object value, bool pretty) =>
            System.Text.Json.JsonSerializer.Serialize(value,
                new System.Text.Json.JsonSerializerOptions { IncludeFields = true, WriteIndented = pretty });
    }
    public class GUILayoutOption { }
    public static class GUILayout
    {
        public static readonly List<string> Buttons = new List<string>();
        public static void Space(int n) { }
        public static void Label(string text, object style) { }
        public static GUILayoutOption Height(int n) => new GUILayoutOption();
        public static bool Button(string text, params GUILayoutOption[] options)
        { Buttons.Add(text); return false; }
    }
}
namespace UnityEngine.Playables
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    public class PlayableAsset : UnityEngine.Object
    {
        public IEnumerable<PlayableBinding> outputs;
    }
    public struct PlayableBinding
    {
        public string streamName;
        public Type outputTargetType;
        public UnityEngine.Object sourceObject;
    }
    public class PlayableDirector : UnityEngine.Component
    {
        public PlayableAsset playableAsset;
        public readonly Dictionary<UnityEngine.Object, UnityEngine.Object> bindings =
            new Dictionary<UnityEngine.Object, UnityEngine.Object>();
        public bool throwOnGenericBinding;
        public UnityEngine.Object GetGenericBinding(UnityEngine.Object key)
        {
            if (throwOnGenericBinding) throw new InvalidOperationException("Playable bindings not readable");
            return bindings.TryGetValue(key, out var o) ? o : null;
        }
    }
}
namespace UnityEditor
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    public class DefaultAsset : UnityEngine.Object { }
    [AttributeUsage(AttributeTargets.Method)] public class MenuItem : Attribute
    { public MenuItem(string menu) { } }
    public class EditorWindow
    {
        public Vector2 minSize;
        public static T GetWindow<T>(string text) where T: EditorWindow,new() => new T();
        public void Show() { }
    }
    public enum MessageType { None, Info, Warning, Error }
    public static class EditorStyles
    {
        public static readonly object boldLabel = new object();
        public static readonly object miniLabel = new object();
        public static readonly object wordWrappedLabel = new object();
    }
    public static class EditorGUILayout
    {
        public static readonly List<string> Labels = new List<string>();
        public static readonly List<string> HelpBoxes = new List<string>();
        public static UnityEngine.Object ObjectField(string text,UnityEngine.Object obj,Type type,bool allowScene) => obj;
        public static void HelpBox(string text, MessageType kind) { HelpBoxes.Add(text); }
        public static void LabelField(string text, object style=null) { Labels.Add(text); }
        public static Vector2 BeginScrollView(Vector2 v) => v;
        public static void EndScrollView() { }
    }
    public static class EditorGUIUtility { public static void PingObject(UnityEngine.Object target) { } }
    public static class Selection { public static UnityEngine.Object activeObject; }
    public static class EditorApplication { public static bool isCompiling; }
    public static class EditorUtility
    {
        public static int progressCalls;
        public static int progressClears;
        public static int cancelOnCall;
        public static bool throwOnProgress;
        public static bool DisplayCancelableProgressBar(string title,string status,float progress)
        {
            progressCalls++;
            if (throwOnProgress) throw new InvalidOperationException("progress unavailable");
            return cancelOnCall>0 && progressCalls>=cancelOnCall;
        }
        public static void ClearProgressBar() { progressClears++; }
        public static string SaveFilePanel(string title,string dir,string file,string ext) => "";
    }
    public static class AssetDatabase
    {
        public static string[] guids = Array.Empty<string>();
        public static readonly Dictionary<string,string> paths = new Dictionary<string,string>();
        public static string[] FindAssets(string filter,string[] folders) => guids;
        public static string GUIDToAssetPath(string guid) => guid=="throws" ?
            throw new InvalidOperationException("unresolved") : paths.GetValueOrDefault(guid,"");
        public static bool IsValidFolder(string path) => path=="Assets" || path.StartsWith("Assets/");
        public static string GetAssetPath(DefaultAsset folder) => "Assets";
        public static UnityEngine.Object LoadMainAssetAtPath(string path) => new DefaultAsset();
    }
    public static class PrefabUtility
    {
        public static readonly Dictionary<string,GameObject> prefabs = new Dictionary<string,GameObject>();
        public static int unloadCount;
        public static bool throwOnUnload;
        public static GameObject LoadPrefabContents(string path) => prefabs[path];
        public static void UnloadPrefabContents(GameObject loaded)
        { unloadCount++; if (throwOnUnload) throw new InvalidOperationException("unload error"); }
    }
}
