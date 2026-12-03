#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
namespace HPR.EventWiringImpact
{
    public enum WireState { Compatible, MissingMethod, SignatureMismatch, ArgumentMismatch, Unresolved, Disabled, Empty }
    public sealed class WireRow
    {
        public Object source,target;
        public string sourceName,field,method,mode,detail,targetName;
        public int slot;
        public WireState state;
        public bool Attention=>state==WireState.MissingMethod||state==WireState.SignatureMismatch||state==WireState.ArgumentMismatch||state==WireState.Unresolved;
    }
    public sealed class ScanReport
    {
        public readonly List<WireRow> rows=new List<WireRow>();
        public int objects,events,properties,gaps;
        public bool limited;
        public string scope="";
        public bool Partial=>limited||gaps>0;
    }
    public static class EventWiringScan
    {
        public const int MaxObjects=2000,MaxProperties=200000,MaxRows=10000;
        const int MaxDepth=96;
        const string CallsSuffix=".m_PersistentCalls.m_Calls";
        static FieldInfo FindField(Type t,string name)
        {
            for(;t!=null;t=t.BaseType)
            {
                var f=t.GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
                if(f!=null)return f;
            }
            return null;
        }
        // Only actual fields, arrays and exact List<T>; never arbitrary getters/indexers.
        static object FieldValue(object value,string path)
        {
            var parts=path.Split('.');
            for(int i=0;i<parts.Length&&i<MaxDepth;i++)
            {
                if(value==null)return null;
                if(parts[i]=="Array"&&i+1<parts.Length&&parts[i+1].StartsWith("data[",StringComparison.Ordinal))
                {
                    var p=parts[++i];
                    if(!p.EndsWith("]",StringComparison.Ordinal)||!int.TryParse(p.Substring(5,p.Length-6),out int n)||n<0)return null;
                    if(value is Array a&&a.Rank==1&&n<a.Length)value=a.GetValue(n);
                    else if(value.GetType().IsGenericType&&value.GetType().GetGenericTypeDefinition()==typeof(List<>)&&value is IList list&&n<list.Count)value=list[n];
                    else return null;
                }
                else
                {
                    var f=FindField(value.GetType(),parts[i]);
                    if(f==null||f.IsStatic)return null;
                    value=f.GetValue(value);
                }
            }
            return parts.Length<=MaxDepth?value:null;
        }
        static Type[] EventArguments(Type t)
        {
            for(;t!=null;t=t.BaseType)
            {
                if(t==typeof(UnityEvent))return Type.EmptyTypes;
                if(t.IsGenericType)
                {
                    var g=t.GetGenericTypeDefinition();
                    if(g==typeof(UnityEvent<>)||g==typeof(UnityEvent<,>)||g==typeof(UnityEvent<,,>)||g==typeof(UnityEvent<,,,>))
                        return t.GetGenericArguments();
                }
            }
            return null;
        }
        static Type ResolveLoadedType(string name)
        {
            if(string.IsNullOrEmpty(name))return typeof(Object);
            // Do not load assemblies based on serialized arbitrary strings.
            try
            {
                return Type.GetType(name,
                    a=>{foreach(var x in AppDomain.CurrentDomain.GetAssemblies())if(x.GetName().Name==a.Name)return x;return null;},
                    (a,n,ignore)=>a==null?null:a.GetType(n,false,ignore),false);
            }
            catch(Exception){return null;}
        }
        static Type[] Arguments(UnityEventBase evt, PersistentListenerMode mode, Type objectType)
        {
            switch(mode)
            {
                case PersistentListenerMode.EventDefined:return EventArguments(evt.GetType());
                case PersistentListenerMode.Void:return Type.EmptyTypes;
                case PersistentListenerMode.Int:return new[]{typeof(int)};
                case PersistentListenerMode.Float:return new[]{typeof(float)};
                case PersistentListenerMode.String:return new[]{typeof(string)};
                case PersistentListenerMode.Bool:return new[]{typeof(bool)};
                case PersistentListenerMode.Object:return objectType==null?null:new[]{objectType};
                default:return null;
            }
        }
        static bool DelegateShape(MethodInfo m,Type[] args)
        {
            if(m==null||m.ReturnType!=typeof(void)||m.ContainsGenericParameters||m.IsAbstract)return false;
            var p=m.GetParameters();if(p.Length!=args.Length)return false;
            for(int i=0;i<p.Length;i++)
            {
                var t=p[i].ParameterType;var a=args[i];
                if(t.IsByRef||a.IsByRef||((a.IsValueType||t.IsValueType)?a!=t:!t.IsAssignableFrom(a)))return false;
            }
            return true;
        }
        static string PathName(Object o)
        {
            if(o==null)return "(unresolved)";
            string asset=AssetDatabase.GetAssetPath(o);
            var go=o is Component c?c.gameObject:o as GameObject;
            if(go==null)return (string.IsNullOrEmpty(asset)?"":asset+" / ")+o.name+" ("+o.GetType().Name+")";
            var names=new List<string>();
            for(var t=go.transform;t!=null&&names.Count<MaxDepth;t=t.parent)names.Add(t.name+" ["+t.GetSiblingIndex()+"]");
            names.Reverse();
            return (string.IsNullOrEmpty(asset)?go.scene.name:asset)+" / "+string.Join("/",names)+(o is Component?" ("+o.GetType().Name+")":"");
        }
        static WireRow Row(Object owner, string field, int i)
        {
            return new WireRow{source=owner,sourceName=PathName(owner),field=field,slot=i,method="",mode="",targetName="(unresolved)",state=WireState.Unresolved,detail="Listener could not be inspected."};
        }
        static bool HasReferenceId(SerializedProperty p)
        {
#if UNITY_6000_6_OR_NEWER
            return !p.objectReferenceEntityIdValue.Equals(EntityId.None);
#else
            return p.objectReferenceInstanceIDValue!=0;
#endif
        }
        static void Set(WireRow r,WireState s,string detail){r.state=s;r.detail=detail;}
        static WireRow Inspect(Object owner,string field,int i,UnityEventBase evt,SerializedProperty call)
        {
            var r=Row(owner,field,i);
            try
            {
                var target=call.FindPropertyRelative("m_Target");
                var method=call.FindPropertyRelative("m_MethodName");
                var mode=call.FindPropertyRelative("m_Mode");
                var state=call.FindPropertyRelative("m_CallState");
                var arguments=call.FindPropertyRelative("m_Arguments");
                if(target==null||method==null||mode==null||state==null||arguments==null||evt==null||i>=evt.GetPersistentEventCount())return r;
                r.target=target.objectReferenceValue;r.targetName=PathName(r.target);r.method=method.stringValue??"";
                var md=(PersistentListenerMode)mode.intValue;r.mode=md.ToString();
                var st=(UnityEventCallState)state.intValue;
                if(evt.GetPersistentTarget(i)!=r.target||evt.GetPersistentMethodName(i)!=r.method||evt.GetPersistentListenerState(i)!=st)
                {r.detail="Serialized and event API values disagree; rescan after serialization.";return r;}
                if(st==UnityEventCallState.Off){Set(r,WireState.Disabled,"Call is explicitly disabled.");return r;}
                if(st!=UnityEventCallState.RuntimeOnly&&st!=UnityEventCallState.EditorAndRuntime)return r;
                if(string.IsNullOrEmpty(r.method))
                {
                    if(r.target==null&&!HasReferenceId(target))Set(r,WireState.Empty,"Unassigned slot.");
                    else Set(r,WireState.MissingMethod,"Assigned target but no method selected.");
                    return r;
                }
                if(r.target==null){Set(r,WireState.Unresolved,"Saved method has no resolved target. A static method may still resolve at runtime.");return r;}
                Type objectType=null;SerializedProperty arg=null;
                if(md==PersistentListenerMode.Object)
                {
                    var name=arguments.FindPropertyRelative("m_ObjectArgumentAssemblyTypeName");
                    arg=arguments.FindPropertyRelative("m_ObjectArgument");
                    if(name==null||arg==null)return r;
                    objectType=ResolveLoadedType(name.stringValue);
                    if(objectType==null||!typeof(Object).IsAssignableFrom(objectType))
                    {Set(r,WireState.Unresolved,"Saved object argument type is not resolved.");return r;}
                }
                var args=Arguments(evt,md,objectType);
                if(args==null){Set(r,WireState.Unresolved,"Unsupported event signature or listener mode.");return r;}
                var resolved=UnityEventBase.GetValidMethodInfo(r.target,r.method,args);
                if(resolved==null){Set(r,WireState.MissingMethod,"No method resolved for the saved argument signature.");return r;}
                if(!DelegateShape(resolved,args)){Set(r,WireState.SignatureMismatch,"Resolved method cannot match the expected void callback signature.");return r;}
                if(arg!=null)
                {
                    var v=arg.objectReferenceValue;
                    if(v==null&&HasReferenceId(arg)||v!=null&&!objectType.IsInstanceOfType(v))
                    {Set(r,WireState.ArgumentMismatch,"Saved constant object is missing or incompatible; Unity may substitute null.");return r;}
                }
                Set(r,WireState.Compatible,"Method signature resolves. Runtime invocation is not tested.");
            }
            catch(Exception){Set(r,WireState.Unresolved,"Inspection or method resolution failed; no compatibility claimed.");}
            return r;
        }
        static void ObjectRows(Object o,ScanReport r)
        {
            if(o==null){r.gaps++;return;}
            if(r.objects>=MaxObjects){r.limited=true;return;}
            r.objects++;
            try
            {
                using(var so=new SerializedObject(o))
                {
                    var p=so.GetIterator();bool enter=true;
                    while(p.Next(enter))
                    {
                        enter=true;
                        if(++r.properties>MaxProperties){r.limited=true;return;}
                        var path=p.propertyPath;
                        if(!path.EndsWith(CallsSuffix,StringComparison.Ordinal))continue;
                        // Avoid reporting arbitrary user objects whose field names imitate UnityEvent serialization.
                        var field=path.Substring(0,path.Length-CallsSuffix.Length);
                        var evt=FieldValue(o,field) as UnityEventBase;
                        if(evt==null||!p.isArray){r.gaps++;enter=false;continue;}
                        r.events++;enter=false;
                        if(p.arraySize!=evt.GetPersistentEventCount()){r.gaps++;continue;}
                        for(int i=0;i<p.arraySize;i++)
                        {
                            if(r.rows.Count>=MaxRows){r.limited=true;return;}
                            r.rows.Add(Inspect(o,field,i,evt,p.GetArrayElementAtIndex(i)));
                        }
                    }
                }
            }
            catch(Exception){r.gaps++;}
        }
        static void AddRoot(GameObject root,ScanReport r,HashSet<Object> seen)
        {
            if(root==null)return;
            var stack=new Stack<Transform>();stack.Push(root.transform);
            int traversed=0;
            while(stack.Count>0&&!r.limited)
            {
                var t=stack.Pop();if(t==null)continue;
                if(++traversed>MaxObjects){r.limited=true;break;}
                foreach(var c in t.GetComponents<Component>())
                {
                    if(r.limited)break;
                    if(c==null){r.gaps++;continue;}
                    if(seen.Add(c))ObjectRows(c,r);
                }
                for(int i=t.childCount-1;i>=0;i--)
                {if(stack.Count>=MaxObjects){r.limited=true;break;}stack.Push(t.GetChild(i));}
            }
        }
        public static ScanReport Selected(IEnumerable<Object> roots)
        {
            var r=new ScanReport{scope="Selected roots and assets"};var seen=new HashSet<Object>();
            foreach(var o in roots)
            {
                if(r.limited)break;
                if(o is GameObject go)AddRoot(go,r,seen);
                else if(o is Component c)AddRoot(c.gameObject,r,seen);
                else if(o is ScriptableObject){if(seen.Add(o))ObjectRows(o,r);}
                else r.gaps++;
            }
            return r;
        }
        public static ScanReport LoadedScenes()
        {
            var r=new ScanReport{scope="Loaded non-preview scenes"};var seen=new HashSet<Object>();
            for(int i=0;i<SceneManager.sceneCount&&!r.limited;i++)
            {
                var scene=SceneManager.GetSceneAt(i);
                if(!scene.IsValid()||!scene.isLoaded||EditorSceneManager.IsPreviewScene(scene))continue;
                foreach(var go in scene.GetRootGameObjects())
                {if(r.limited)break;AddRoot(go,r,seen);}
            }
            return r;
        }
        public static bool Targets(WireRow r,Object target)
        {
            if(target==null)return true;
            if(r.target==null)return false;
            if(r.target==target)return true;
            return target is GameObject go&&r.target is Component c&&c.gameObject==go;
        }
    }
}
#endif
