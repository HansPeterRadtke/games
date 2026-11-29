// Private TEST STUB ONLY. NOT shipped in the buyer package.
using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityEngine
{
    public class Object { public string name; }
    public class GameObject : Object
    {
        public bool isInstanceRoot;
        public Transform[] nodes = Array.Empty<Transform>();
        public T[] GetComponentsInChildren<T>(bool active) => nodes.Cast<T>().ToArray();
    }
    public class Transform : Object { public GameObject gameObject; }
    public struct Vector2 { public Vector2(float x, float y) { } }
    public static class JsonUtility
    {
        public static string ToJson(object value, bool pretty) =>
            System.Text.Json.JsonSerializer.Serialize(value,
                new System.Text.Json.JsonSerializerOptions { IncludeFields = true, WriteIndented = pretty });
    }
    public static class Application
    {
        public static string unityVersion = "stub-2022";
        public static string dataPath = "/private/fake-unity-project/Assets";
    }
    public class GUILayoutOption { }
    public static class GUILayout
    {
        public static List<string> Buttons = new List<string>();
        public static void Space(int n) { }
        public static void Label(string s, object style) { }
        public static GUILayoutOption Height(int n) => new GUILayoutOption();
        public static bool Button(string s, params GUILayoutOption[] o)
        {
            Buttons.Add(s);
            return false;
        }
    }
}
namespace UnityEditor
{
    using UnityEngine;
    public class DefaultAsset : UnityEngine.Object { }
    [AttributeUsage(AttributeTargets.Method)]
    public class MenuItem : Attribute { public MenuItem(string path) { } }
    public class EditorWindow
    {
        public Vector2 minSize;
        public static T GetWindow<T>(string name) where T: EditorWindow, new() => new T();
        public void Show() { }
    }
    public static class EditorStyles
    {
        public static readonly object boldLabel = new object();
        public static readonly object miniLabel = new object();
        public static readonly object wordWrappedLabel = new object();
    }
    public enum MessageType { None, Info, Warning, Error }
    public static class EditorGUILayout
    {
        public static List<string> Labels = new List<string>();
        public static List<string> HelpBoxes = new List<string>();
        public static UnityEngine.Object ObjectField(string s, UnityEngine.Object obj, Type t, bool scenes) => obj;
        public static void HelpBox(string s, MessageType t) { HelpBoxes.Add(s); }
        public static void LabelField(string s, object style = null) { Labels.Add(s); }
        public static Vector2 BeginScrollView(Vector2 v) => v;
        public static void EndScrollView() { }
    }
    public static class EditorGUIUtility { public static void PingObject(UnityEngine.Object obj) { } }
    public static class EditorUtility
    {
        public static int progressCalls;
        public static int progressClears;
        public static bool cancelProgress;
        public static int cancelOnCall;
        public static bool throwProgress;
        public static string SaveFilePanel(string title, string dir, string name, string ext) => "";
        public static bool DisplayCancelableProgressBar(string title, string detail, float fraction)
        {
            progressCalls++;
            if (throwProgress) throw new InvalidOperationException("progress UI unavailable");
            return cancelProgress || cancelOnCall > 0 && progressCalls >= cancelOnCall;
        }
        public static void ClearProgressBar() { progressClears++; }
    }
    public static class Selection { public static UnityEngine.Object activeObject; }
    public static class EditorApplication { public static bool isCompiling = false; }
    public static class AssetDatabase
    {
        public static string[] guids = Array.Empty<string>();
        public static Dictionary<string, string> paths = new Dictionary<string, string>();
        public static string[] FindAssets(string filter, string[] folders) => guids;
        public static string GUIDToAssetPath(string guid) => guid == "throw" ?
            throw new InvalidOperationException("unavailable asset database") : paths.GetValueOrDefault(guid, "");
        public static bool IsValidFolder(string folder) => folder == "Assets" || folder.StartsWith("Assets/");
        public static string GetAssetPath(DefaultAsset folder) => "Assets";
        public static UnityEngine.Object LoadMainAssetAtPath(string path) => new DefaultAsset();
    }
    public class PropertyModification
    {
        public UnityEngine.Object target;
        public string propertyPath;
        public bool isDefault;
    }
    public class FakeTarget : UnityEngine.Object { public HashSet<string> properties = new HashSet<string>(); }
    public class SerializedProperty { }
    public class SerializedObject
    {
        private FakeTarget target;
        public SerializedObject(UnityEngine.Object obj) { target = obj as FakeTarget ?? throw new InvalidOperationException("unknown target"); }
        public SerializedProperty FindProperty(string p) => target.properties.Contains(p) ? new SerializedProperty() : null;
    }
    public static class PrefabUtility
    {
        public static Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        public static Dictionary<GameObject, PropertyModification[]> mods = new Dictionary<GameObject, PropertyModification[]>();
        public static int unloadCount = 0;
        public static bool throwOnUnload;
        public static bool otherNonDefaultOverrides;
        public static bool throwOnOverrideSummary;
        public static bool throwOnStructuralQuery;
        public static Dictionary<GameObject, List<int>> addedComponents = new Dictionary<GameObject, List<int>>();
        public static Dictionary<GameObject, List<int>> removedComponents = new Dictionary<GameObject, List<int>>();
        public static Dictionary<GameObject, List<int>> addedObjects = new Dictionary<GameObject, List<int>>();
        public static Dictionary<GameObject, List<int>> removedObjects = new Dictionary<GameObject, List<int>>();
        public static GameObject LoadPrefabContents(string p) => prefabs[p];
        public static void UnloadPrefabContents(GameObject g)
        { unloadCount++; if (throwOnUnload) throw new InvalidOperationException("preview close failed"); }
        public static bool IsAnyPrefabInstanceRoot(GameObject g) => g.isInstanceRoot;
        public static PropertyModification[] GetPropertyModifications(GameObject g) => mods.GetValueOrDefault(g);
        public static List<int> GetAddedComponents(GameObject g) => Structural(addedComponents, g);
        public static List<int> GetRemovedComponents(GameObject g) => Structural(removedComponents, g);
        public static List<int> GetAddedGameObjects(GameObject g) => Structural(addedObjects, g);
        public static List<int> GetRemovedGameObjects(GameObject g) => Structural(removedObjects, g);
        private static List<int> Structural(Dictionary<GameObject, List<int>> records, GameObject g)
        {
            if (throwOnStructuralQuery) throw new InvalidOperationException("Structural override API failed");
            return records.TryGetValue(g, out var result) ? result : new List<int>();
        }
        public static bool HasPrefabInstanceAnyOverrides(GameObject g, bool includeDefaultOverrides)
        {
            if (throwOnOverrideSummary) throw new InvalidOperationException("Prefab override API unavailable");
            return otherNonDefaultOverrides;
        }
        public static bool IsDefaultOverride(PropertyModification m) => m.isDefault;
    }
}
