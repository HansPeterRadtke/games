#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using HPR.EventWiringImpact;
using Object=UnityEngine.Object;

public static class HprEventWiringNativeQa
{
    const string Root="Assets/HPREventWiringImpact";
    const string ScenePath="Assets/HprPrivateEventWireQa.unity";
    const string PrefabPath="Assets/HprPrivateEventWireQa.prefab";
    static string Out=>Environment.GetEnvironmentVariable("HPR_EVENT_WIRING_QA_OUT");
    static void Check(bool v,string why){if(!v)throw new InvalidOperationException("HPR_EVENT_WIRING_QA "+why);}
    static string Sha(string p){using(var h=SHA256.Create())using(var f=File.OpenRead(p))return BitConverter.ToString(h.ComputeHash(f));}
    static void Scope()
    {
        Check(Application.isBatchMode&&Directory.Exists(Out)&&
            Application.dataPath.StartsWith("/data/tmp/hpr-private-native-candidate-event-wiring-",StringComparison.Ordinal)
            &&Path.GetFullPath(Out).StartsWith("/data/var/marketplace-account-setup/unity-producer-current/",StringComparison.Ordinal),"private fixture only");
    }
    public static void Export()
    {
        Scope();string a=Path.Combine(Out,"HPR_Event_Wiring_Impact_PRIVATE.unitypackage");
        Check(AssetDatabase.IsValidFolder(Root)&&!File.Exists(a),"new private archive");
        AssetDatabase.ExportPackage(Root,a,ExportPackageOptions.Recurse);
        Check(new FileInfo(a).Length>1000,"native package");
        Debug.Log("HPR_EVENT_WIRING_AUTHOR_PASS");
    }
    static void Add(UnityEvent e,HprEventWireFixture target)
    {UnityEventTools.AddPersistentListener(e,target.ReceiveVoid);e.SetPersistentListenerState(e.GetPersistentEventCount()-1,UnityEventCallState.EditorAndRuntime);}
    static void Change(HprEventWireFixture owner,string field,int index,string method=null,bool clearTarget=false,Object argument=null,bool changeArgument=false)
    {
        using(var so=new SerializedObject(owner))
        {
            var p=so.FindProperty(field+".m_PersistentCalls.m_Calls").GetArrayElementAtIndex(index);
            if(method!=null)p.FindPropertyRelative("m_MethodName").stringValue=method;
            if(clearTarget)p.FindPropertyRelative("m_Target").objectReferenceValue=null;
            if(changeArgument)p.FindPropertyRelative("m_Arguments.m_ObjectArgument").objectReferenceValue=argument;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
    [Serializable] public sealed class Case {public string id,state,field,method,detail;public int slot;}
    [Serializable] public sealed class Evidence {public string unity;public List<Case> cases=new List<Case>();public int rows,objects,gaps,prefabRows,reverseTargetRows;}
    static WireRow Expect(Evidence ev,ScanReport r,string field,int slot,params WireState[] states)
    {
        var row=r.rows.SingleOrDefault(x=>x.field==field&&x.slot==slot);
        Check(row!=null,"missing "+field+" #"+slot+"; rows "+string.Join(",",r.rows.Select(x=>x.field+":"+x.slot)));
        ev.cases.Add(new Case{id=field+":"+slot,state=row.state.ToString(),field=field,slot=slot,method=row.method,detail=row.detail});
        Check(states.Contains(row.state),field+" #"+slot+" expected "+string.Join("/",states)+" got "+row.state+" "+row.detail);
        return row;
    }
    public static void Verify()
    {
        Scope();
        var ev=new Evidence{unity=Application.unityVersion};
        try
        {
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root=new GameObject("QA root");
            var senderGo=new GameObject("Sender");senderGo.transform.SetParent(root.transform);
            var targetGo=new GameObject("Receiver");targetGo.transform.SetParent(root.transform);
            var otherGo=new GameObject("Receiver");otherGo.transform.SetParent(root.transform);
            var s=senderGo.AddComponent<HprEventWireFixture>();
            var t=targetGo.AddComponent<HprEventWireFixture>();
            var other=otherGo.AddComponent<HprEventWireFixture>();
            // Same display name, different exact targets.
            Add(s.calls,t);Add(s.calls,t);Add(s.calls,t);Add(s.calls,t);
            s.calls.SetPersistentListenerState(3,UnityEventCallState.Off);
            UnityEventTools.AddPersistentListener(s.calls);
            Add(s.calls,t);Add(s.calls,t);Add(s.calls,other);
            UnityEventTools.AddObjectPersistentListener<GameObject>(s.calls,t.ReceiveGameObject,targetGo);
            s.calls.SetPersistentListenerState(8,UnityEventCallState.EditorAndRuntime);
            UnityEventTools.AddObjectPersistentListener<GameObject>(s.calls,t.ReceiveGameObject,targetGo);
            s.calls.SetPersistentListenerState(9,UnityEventCallState.EditorAndRuntime);
            Change(s,"calls",1,"RenamedMethod");
            Change(s,"calls",2,"WrongReturn");
            Change(s,"calls",3,"DisabledRenamed");
            Change(s,"calls",5,null,true);
            Change(s,"calls",6,"ReceiveInt");
            Change(s,"calls",9,argument:other,changeArgument:true);
            UnityEventTools.AddPersistentListener<int>(s.numbers,t.ReceiveInt);
            UnityEventTools.AddPersistentListener<int>(s.numbers,t.ReceiveInt);
            Change(s,"numbers",1,"ReceiveFloat");
            UnityEventTools.AddIntPersistentListener(s.numbers,t.ReceiveInt,7);
            UnityEventTools.AddPersistentListener<int>(s.invokeProof,t.ReceiveInt);
            s.invokeProof.SetPersistentListenerState(0,UnityEventCallState.EditorAndRuntime);
            UnityEventTools.AddVoidPersistentListener(s.invokeProof,t.ReceiveVoid);
            s.invokeProof.SetPersistentListenerState(1,UnityEventCallState.EditorAndRuntime);
            Add(s.groups[0].callback,t);Add(s.items[0].callback,t);Add(s.managed.callback,t);Add(s.HiddenForFixture,t);
            EditorUtility.SetDirty(s);
            Check(PrefabUtility.SaveAsPrefabAsset(root,PrefabPath)!=null,"real saved prefab");
            Check(EditorSceneManager.SaveScene(scene,ScenePath),"real saved scene");
            var sceneHash=Sha(ScenePath);var prefabHash=Sha(PrefabPath);
            scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            root=scene.GetRootGameObjects().Single(x=>x.name=="QA root");
            s=root.transform.GetChild(0).GetComponent<HprEventWireFixture>();
            t=root.transform.GetChild(1).GetComponent<HprEventWireFixture>();
            other=root.transform.GetChild(2).GetComponent<HprEventWireFixture>();
            var report=EventWiringScan.Selected(new Object[]{root,s.gameObject});
            ev.rows=report.rows.Count;ev.objects=report.objects;ev.gaps=report.gaps;
            Check(!report.Partial,"fixture should have no inspection gaps");
            Expect(ev,report,"calls",0,WireState.Compatible);
            Expect(ev,report,"calls",1,WireState.MissingMethod);
            Expect(ev,report,"calls",2,WireState.SignatureMismatch,WireState.MissingMethod);
            Expect(ev,report,"calls",3,WireState.Disabled);
            Expect(ev,report,"calls",4,WireState.Empty);
            Expect(ev,report,"calls",5,WireState.Unresolved);
            Expect(ev,report,"calls",6,WireState.MissingMethod);
            var different=Expect(ev,report,"calls",7,WireState.Compatible);
            Check(!EventWiringScan.Targets(different,t)&&!EventWiringScan.Targets(different,t.gameObject)&&EventWiringScan.Targets(different,other),"exact duplicate-name target filter");
            Expect(ev,report,"calls",8,WireState.Compatible);
            Expect(ev,report,"calls",9,WireState.ArgumentMismatch);
            Expect(ev,report,"numbers",0,WireState.Compatible);
            Expect(ev,report,"numbers",1,WireState.SignatureMismatch,WireState.MissingMethod);
            Expect(ev,report,"numbers",2,WireState.Compatible);
            Expect(ev,report,"invokeProof",0,WireState.Compatible);
            Expect(ev,report,"invokeProof",1,WireState.Compatible);
            Expect(ev,report,"groups.Array.data[0].callback",0,WireState.Compatible);
            Expect(ev,report,"items.Array.data[0].callback",0,WireState.Compatible);
            Expect(ev,report,"managed.callback",0,WireState.Compatible);
            Expect(ev,report,"hiddenCallback",0,WireState.Compatible);
            Check(report.rows.Count==ev.cases.Count,"no duplicate rows or missed saved calls");
            ev.reverseTargetRows=report.rows.Count(x=>EventWiringScan.Targets(x,t));
            Check(ev.reverseTargetRows==report.rows.Count(x=>x.target==t),"exact target count");
            Check(EventWiringScan.LoadedScenes().rows.Count==report.rows.Count,"loaded scene scope");
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var pr=EventWiringScan.Selected(new Object[]{prefab});
            ev.prefabRows=pr.rows.Count;
            Check(!pr.Partial&&pr.rows.Count==report.rows.Count&&
              pr.rows.Select(x=>x.state).SequenceEqual(report.rows.Select(x=>x.state)),"saved prefab scope and results");
            Check(t.observed==0&&other.observed==0,"audit invoked no callback");
            // Only the isolated fixture explicitly invokes its two known-good calls.
            s.invokeProof.Invoke(11);Check(t.observed==12&&other.observed==0,"actual Unity invocation agrees with checked signatures");
            Check(Sha(ScenePath)==sceneHash&&Sha(PrefabPath)==prefabHash&&!scene.isDirty,"read-only audit preserved saved scene and prefab");
        }
        finally
        {
            using(var f=new FileStream(Path.Combine(Out,"event-cases.json"),FileMode.CreateNew,FileAccess.Write))
            using(var w=new StreamWriter(f))w.WriteLine(JsonUtility.ToJson(ev,true));
        }
        Debug.Log("HPR_EVENT_WIRING_NATIVE_PASS cases="+ev.cases.Count);
    }
}
#endif
