// PRIVATE synthetic subset of UnityEditor + Timeline for source scanner contracts.
// NOT a real Unity Editor and NOT distributed in buyer Assets.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
namespace UnityEngine
{
    public class Object
    {
        public string name;
        public string sourcePath;
        public long localFileId=11400000;
        public static implicit operator bool(Object value)=>value!=null;
    }
    public class Component : Object {public Transform transform;}
    public class MonoBehaviour : Component {}
    public class ScriptableObject : Object {}
    public sealed class Transform : Component
    {
        public Transform parent;
    }
    public sealed class GameObject : Object
    {
        public Transform transform;
        public List<Component> components=new List<Component>();
        public GameObject(string name)
        {
            this.name=name;
            transform=new Transform{name=name};
        }
        public T Add<T>(T component) where T:Component
        {
            component.transform=transform;
            components.Add(component);
            return component;
        }
        public T[] GetComponentsInChildren<T>(bool inactive) where T:Component
            =>components.OfType<T>().ToArray();
    }
    public struct Vector2
    {
        public Vector2(float x,float y){}
    }
    public class GUILayoutOption{}
    public static class GUILayout
    {
        public static GUILayoutOption Height(int v)=>new GUILayoutOption();
        public static bool Button(string label,params GUILayoutOption[] options)=>false;
    }
    public static class Application {public static string dataPath="/tmp/unity-buyer/Assets";}
    public static class JsonUtility
    {
        public static string ToJson(object value,bool pretty)
            =>JsonSerializer.Serialize(value,new JsonSerializerOptions {
                IncludeFields=true,WriteIndented=pretty});
    }
    public static class Debug {public static void LogException(Exception e){}}
}
namespace UnityEngine.Events
{
    public enum UnityEventCallState { Off=0, EditorAndRuntime=1, RuntimeOnly=2 }
    public abstract class UnityEventBase
    {
        public abstract int GetPersistentEventCount();
        public abstract UnityEventCallState GetPersistentListenerState(int index);
    }
}
namespace UnityEngine.Playables
{
    public sealed class PlayableDirector:UnityEngine.Component
    {
        public UnityEngine.Object playableAsset;
        public readonly Dictionary<UnityEngine.Object,UnityEngine.Object> bindings=
            new Dictionary<UnityEngine.Object,UnityEngine.Object>();
        public UnityEngine.Object GetGenericBinding(UnityEngine.Object track)=>
            track!=null && bindings.TryGetValue(track,out var target)?target:null;
    }
}
namespace UnityEngine.Timeline
{
    public sealed class SignalAsset:UnityEngine.ScriptableObject{}
    public sealed class SignalEmitter
    {
        public SignalAsset asset {get;set;}
    }
    public class TrackAsset:UnityEngine.Object
    {
        public readonly List<object> markers=new List<object>();
        public readonly List<TrackAsset> children=new List<TrackAsset>();
        public IEnumerable<TrackAsset> GetChildTracks()=>children;
        public IEnumerable GetMarkers()=>markers;
    }
    public sealed class TimelineAsset:UnityEngine.ScriptableObject
    {
        public TrackAsset markerTrack {get;set;}
        public readonly List<TrackAsset> roots=new List<TrackAsset>();
        public IEnumerable<TrackAsset> GetRootTracks()=>roots;
    }
    public sealed class SignalReceiver:UnityEngine.MonoBehaviour
    {
        public Dictionary<SignalAsset,FakeEvent> reactions=
            new Dictionary<SignalAsset,FakeEvent>();
        public FakeEvent GetReaction(SignalAsset key)=>
            reactions.TryGetValue(key,out var reaction)?reaction:null;
    }
    public sealed class FakeEvent:UnityEngine.Events.UnityEventBase
    {
        public int calls;
        public UnityEngine.Events.UnityEventCallState[] states;
        public override int GetPersistentEventCount()=>calls;
        public override UnityEngine.Events.UnityEventCallState GetPersistentListenerState(int index)
            =>states==null?UnityEngine.Events.UnityEventCallState.RuntimeOnly:states[index];
    }
}
namespace UnityEditor
{
    using UnityEngine;
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class MenuItem : Attribute {public MenuItem(string value){}}
    public class EditorWindow
    {
        public Vector2 minSize;
        public static T GetWindow<T>(string label) where T:EditorWindow,new()=>new T();
    }
    public enum MessageType {None,Info,Warning,Error}
    public static class EditorStyles
    {
        public static readonly object boldLabel=new object();
        public static readonly object wordWrappedLabel=new object();
    }
    public static class EditorGUILayout
    {
        public static void LabelField(string label,object style=null){}
        public static void HelpBox(string content,MessageType severity){}
        public static Vector2 BeginScrollView(Vector2 prior)=>prior;
        public static void EndScrollView(){}
    }
    public static class Selection {public static Object activeObject;}
    public static class AssetDatabase
    {
        public static string[] prefabGuids=new string[0];
        public static readonly Dictionary<string,string> prefabPaths=
            new Dictionary<string,string>();
        public static string[] FindAssets(string filter,string[] folders)=>
            prefabGuids.ToArray();
        public static string GUIDToAssetPath(string guid)=>
            prefabPaths.TryGetValue(guid,out var value)?value:null;
        public static string GetAssetPath(Object obj)=>obj?.sourcePath;
        public static string AssetPathToGUID(string path)=>
            !string.IsNullOrEmpty(path)&&path.StartsWith("Assets/")?
            "guid-"+path:null;
        public static bool TryGetGUIDAndLocalFileIdentifier(
            Object obj,out string guid,out long localId)
        {
            guid=obj==null?null:AssetPathToGUID(obj.sourcePath);
            localId=obj==null?0:obj.localFileId;
            // Real native Unity signed persistent IDs may be negative.
            return !string.IsNullOrEmpty(guid)&&localId!=0;
        }
        public static Object LoadMainAssetAtPath(string path)=>
            new Object{name=path};
    }
    public static class PrefabUtility
    {
        public static readonly Dictionary<string,GameObject> prefabs=
            new Dictionary<string,GameObject>();
        public static int loaded;
        public static int unloaded;
        public static bool throwOnLoad;
        public static GameObject LoadPrefabContents(string path)
        {
            if(throwOnLoad)throw new InvalidOperationException("synthetic import error");
            loaded++;
            return prefabs.TryGetValue(path,out var item)?item:null;
        }
        public static void UnloadPrefabContents(GameObject prefab)
        {
            unloaded++;
        }
    }
    public static class EditorUtility
    {
        public static bool cancel;
        public static bool cleared;
        public static bool DisplayCancelableProgressBar(
            string title,string info,float progress)=>cancel;
        public static void ClearProgressBar(){cleared=true;}
        public static string SaveFilePanel(
            string title,string directory,string proposed,string extension)=>"";
    }
}
