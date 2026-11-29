// PRIVATE first-party minimal UnityEngine/UnityEvent execution doubles.
// This is NOT a Unity native Editor, Animator, Player or real GUI test.
using System;
using System.Collections.Generic;
namespace UnityEngine
{
    public class Object
    {
        public string name;
        public static implicit operator bool(Object v)=>v!=null;
    }
    public class Component:Object {}
    public class MonoBehaviour:Component { public bool isActiveAndEnabled=true; }
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeField:Attribute {}
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class DisallowMultipleComponent:Attribute {}
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class AddComponentMenu:Attribute
    {
        public AddComponentMenu(string name){}
    }
    public static class Time
    {
        public static float deltaTime=.016f;
    }
    public static class Debug
    {
        public static readonly List<string> Errors=new List<string>();
        public static void LogError(object message,Object context)
        {Errors.Add(message.ToString());}
    }
    public sealed class GUILayoutOption {}
    public static class GUILayout
    {
        public static void Space(float h){}
    }
}
namespace UnityEngine.Events
{
    public sealed class UnityEvent
    {
        private readonly List<Action> actions=new List<Action>();
        public void AddListener(Action listener)
        {
            if(listener!=null)actions.Add(listener);
        }
        public void Invoke()
        {
            foreach(var action in actions.ToArray())action();
        }
    }
}
