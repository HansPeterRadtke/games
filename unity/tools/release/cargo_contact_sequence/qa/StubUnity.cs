// PRIVATE first-party UnityEngine test double; buyer never receives this file.
using System;
using System.Collections.Generic;
namespace UnityEngine
{
    public class Object
    {
        public string name;
        public static implicit operator bool(Object instance)=>instance!=null;
    }
    public class Component : Object {}
    public class MonoBehaviour : Component {}
    public struct Vector3
    {
        public float x,y,z;
        public Vector3(float x,float y,float z)
        {this.x=x;this.y=y;this.z=z;}
        public static Vector3 operator +(Vector3 a,Vector3 b)=>
            new Vector3(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator -(Vector3 a,Vector3 b)=>
            new Vector3(a.x-b.x,a.y-b.y,a.z-b.z);
        public static Vector3 one=>new Vector3(1,1,1);
        public static float Distance(Vector3 a,Vector3 b)
        {
            var d=a-b;
            return (float)Math.Sqrt(d.x*d.x+d.y*d.y+d.z*d.z);
        }
    }
    public struct Quaternion
    {
        public float x,y,z,w;
        public Quaternion(float x,float y,float z,float w)
        {this.x=x;this.y=y;this.z=z;this.w=w;}
        public static Quaternion identity=>new Quaternion(0,0,0,1);
        public static float Angle(Quaternion a,Quaternion b)
        {
            var dot=a.x*b.x+a.y*b.y+a.z*b.z+a.w*b.w;
            return (float)(2*Math.Acos(Math.Min(1,Math.Abs(dot)))*180/Math.PI);
        }
    }
    public class Rigidbody : Component {}
    public class Transform : Component
    {
        public Transform parent;
        public readonly List<Transform> children=new List<Transform>();
        public Rigidbody body;
        public Quaternion rotation=Quaternion.identity;
        public Vector3 lossyScale=Vector3.one;
        private Vector3 world;
        public Transform(string name,Vector3 initial)
        {this.name=name;world=initial;}
        public Vector3 position
        {
            get=>world;
            set
            {
                var delta=value-world;
                world=value;
                foreach(var child in children)child.position=child.position+delta;
            }
        }
        public void AttachChild(Transform child)
        {
            if(child.parent!=null)child.parent.children.Remove(child);
            child.parent=this;children.Add(child);
        }
        public bool IsChildOf(Transform root)
        {
            for(var node=this;node!=null;node=node.parent)
                if(node==root)return true;
            return false;
        }
        public T GetComponentInParent<T>() where T:Component
        {
            for(var node=this;node!=null;node=node.parent)
                if(node.body is T hit)return hit;
            return null;
        }
    }
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class DisallowMultipleComponent : Attribute {}
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class AddComponentMenu : Attribute
    {
        public AddComponentMenu(string path){}
    }
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeField : Attribute {}
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class ContextMenu : Attribute
    {
        public ContextMenu(string menu){}
    }
    public static class Time
    {
        public static float deltaTime=0.016f;
    }
    public static class Debug
    {
        public static readonly List<string> messages=new List<string>();
        public static void Log(object value,Object context)
        {messages.Add(value.ToString());}
        public static void LogWarning(object value,Object context)
        {messages.Add("WARN: "+value);}
    }
}
