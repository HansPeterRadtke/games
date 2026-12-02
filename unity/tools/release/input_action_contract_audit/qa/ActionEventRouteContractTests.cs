// Private synthetic test double for the official public Input System API.
// Deliberately compiled with AssemblyName Unity.InputSystem to exercise the
// product's actual optional-dependency reflection boundary. Not native QA.
using System;
using System.Collections.Generic;
using System.Linq;
using HPR.InputActionContracts;
using UnityEngine;
using UnityEngine.Events;
using UnityEditor;
using Object=UnityEngine.Object;

namespace UnityEngine.InputSystem
{
    public enum PlayerNotifications {SendMessages,BroadcastMessages,InvokeUnityEvents,InvokeCSharpEvents}
    public class InputAction
    {
        public Guid id;
        public string name;
    }
    public class InputActionAsset:Object
    {
        public readonly List<InputAction> Items=new List<InputAction>();
        public InputAction FindAction(Guid id)=>Items.SingleOrDefault(a=>a.id==id);
        public InputAction FindAction(string name,bool throwIfNotFound=false)
        {
            if(name.StartsWith("/")||name.EndsWith("/"))throw new ArgumentException("malformed action path");
            if(Guid.TryParse(name,out Guid id))return FindAction(id);
            return Items.FirstOrDefault(a=>a.name==name);
        }
        public object FindActionMap(string name,bool fail=false)=>name=="Gameplay"?this:null;
        public int FindControlSchemeIndex(string name)=>name=="Keyboard"?0:-1;
    }
    public class InputActionReference:Object {}
    public class PlayerInput:MonoBehaviour
    {
        public PlayerNotifications notificationBehavior {get;set;}
        public IEnumerable<ActionEvent> actionEvents {get;set;}=Array.Empty<ActionEvent>();
        public class ActionEvent:UnityEventBase
        {
            public string actionId {get;set;}
            public string actionName {get;set;}
        }
    }
}
public static class ActionEventRouteContractTests
{
    static int checks;
    static void Need(bool b,string why){checks++;if(!b)throw new Exception(why);}
    static readonly Guid Valid=Guid.Parse("eeeeeeee-aaaa-4444-bbbb-cccccccccccc");
    static readonly Guid Gone=Guid.Parse("dddddddd-aaaa-4444-bbbb-cccccccccccc");
    class ParentTarget:Object {private void InheritedCallback(){throw new Exception("must not invoke callback");}}
    class CallbackTarget:ParentTarget
    {
        public void OnInput(){throw new Exception("must not invoke callback");}
        public static void StaticCallback(){throw new Exception("must not invoke callback");}
        public void Overloaded(int n){throw new Exception("must not invoke callback");}
        public void Overloaded(string s){throw new Exception("must not invoke callback");}
    }
    static UnityEngine.InputSystem.PlayerInput.ActionEvent Event(string id,string name,bool configured=true,bool enabled=true)
    {
        var e=new UnityEngine.InputSystem.PlayerInput.ActionEvent{actionId=id,actionName=name};
        if(configured){e.Calls.Add((enabled?UnityEventCallState.RuntimeOnly:UnityEventCallState.Off,"OnInput"));e.Targets[0]=new CallbackTarget();}
        return e;
    }
    static UnityEngine.InputSystem.PlayerInput Player(UnityEngine.InputSystem.PlayerNotifications mode,params UnityEngine.InputSystem.PlayerInput.ActionEvent[] events)
    {
        var asset=new UnityEngine.InputSystem.InputActionAsset{name="Actions",guid="11111111111111111111111111111111",localId=10};
        asset.Items.Add(new UnityEngine.InputSystem.InputAction{id=Valid,name="Move"});
        var p=new UnityEngine.InputSystem.PlayerInput{notificationBehavior=mode,actionEvents=events,transform=new Transform{name="Child"}};
        p.Fields["m_Actions"]=new SerializedProperty{propertyType=SerializedPropertyType.ObjectReference,objectReferenceValue=asset};
        p.Fields["m_DefaultActionMap"]=new SerializedProperty{propertyType=SerializedPropertyType.String,stringValue="Gameplay"};
        p.Fields["m_DefaultControlScheme"]=new SerializedProperty{propertyType=SerializedPropertyType.String,stringValue="Keyboard"};
        AssetDatabase.Assets["Assets/Actions.inputactions"]=new Object[]{asset};
        AssetDatabase.Assets["Assets/Player.prefab"]=new Object[]{new GameObject{name="Player",guid="22222222222222222222222222222222",localId=20,Components=new Component[]{p}}};
        return p;
    }
    static Finding One(Report r,string code)=>r.findings.Single(f=>f.code==code);
    static void Run()
    {
        var mode=UnityEngine.InputSystem.PlayerNotifications.InvokeUnityEvents;
        Player(mode,Event(Valid.ToString(),"Gameplay/Move"),Event(Gone.ToString(),"Gameplay/Gone"));
        var r=Scanner.Scan();
        Need(r.status=="ISSUES_FOUND"&&r.errors==1,"disconnected configured action event must not produce clear status");
        Need(One(r,"MISSING_EVENT_ACTION").severity=="ERROR","deleted saved action event");
        Need(One(r,"MISSING_EVENT_ACTION").sourceKind=="prefab"&&Scanner.ResolveSource(One(r,"MISSING_EVENT_ACTION"))!=null,"event finding retains prefab identity");
        Player(mode,Event("",null),Event(Gone.ToString(),"old",false),Event(Gone.ToString(),"off",true,false));
        r=Scanner.Scan();
        Need(r.status=="ISSUES_FOUND"&&r.errors==1&&r.reviews==2,"unconfigured or disabled stale routes are review, configured empty identifier is error");
        Need(One(r,"EVENT_ACTION_ID_UNSET").severity=="ERROR","configured empty route flagged");
        Need(r.findings.Count(f=>f.code=="MISSING_EVENT_ACTION"&&f.severity=="REVIEW")==2,"stale empty/off listener rows review only");
        Need(r.actionEventRoutesInspected==3&&r.persistentListenerEntriesInspected==2&&r.playersUsingUnityEvents==1,"actual coverage counters");
        Player(mode,Event(Valid.ToString(),"old display name"));
        r=Scanner.Scan();
        Need(r.status=="CLEAR_WITH_LIMITS"&&r.findings.Count==0,"stable GUID remains valid when label changes");
        var callback=Event(Valid.ToString(),"connected");
        callback.Calls[0]=(UnityEventCallState.RuntimeOnly,"DeletedCallback");
        Player(mode,callback);r=Scanner.Scan();
        Need(r.status=="ISSUES_FOUND"&&r.errors==1,"connected route with removed callback must not produce clear status");
        Need(r.connectedCallbackEntriesInspected==1,"connected callback coverage");
        Need(One(r,"MISSING_EVENT_CALLBACK_METHOD").location.Contains("Listener [0]"),"listener finding identifies exact row");
        Need(Scanner.ResolveSource(One(r,"MISSING_EVENT_CALLBACK_METHOD"))!=null,"callback finding navigates to saved prefab");
        callback.Targets.Clear();
        r=Scanner.Scan();Need(r.errors==0&&r.reviews==1&&One(r,"EVENT_CALLBACK_TARGET_UNRESOLVED").severity=="REVIEW","null target may be static or missing; review only");
        callback.Targets[0]=new CallbackTarget();
        callback.Calls[0]=(UnityEventCallState.Off,"DeletedCallback");
        r=Scanner.Scan();Need(r.status=="CLEAR_WITH_LIMITS"&&r.connectedCallbackEntriesInspected==0,"disabled callback ignored");
        foreach(var method in new[]{"InheritedCallback","StaticCallback","Overloaded","OnInput"})
        {
            callback.Calls[0]=(UnityEventCallState.RuntimeOnly,method);
            r=Scanner.Scan();Need(r.status=="CLEAR_WITH_LIMITS","existing method name is not a missing-method finding: "+method);
        }
        callback.Calls[0]=(UnityEventCallState.RuntimeOnly,"");
        r=Scanner.Scan();Need(r.status=="CLEAR_WITH_LIMITS"&&r.connectedCallbackEntriesInspected==0,"empty unconfigured row ignored");
        callback.actionId=Gone.ToString();callback.Calls[0]=(UnityEventCallState.RuntimeOnly,"DeletedCallback");
        r=Scanner.Scan();Need(r.errors==1&&r.connectedCallbackEntriesInspected==0&&One(r,"MISSING_EVENT_ACTION")!=null,"disconnected route does not create cascading callback findings");
        Player(mode,Event("Move","name-based"),Event("Gameplay/","malformed"));
        r=Scanner.Scan();
        Need(r.errors==1&&r.reviews==1,"runtime name lookup not treated as missing");
        Need(One(r,"EVENT_ACTION_NAME_LOOKUP").severity=="REVIEW","name lookup review");
        Need(One(r,"INVALID_EVENT_ACTION").severity=="ERROR","malformed path error");
        Player(mode,Event(Valid.ToString(),"first"),Event(Valid.ToString("B"),"duplicate"),Event(Valid.ToString(),"disabled",true,false));
        r=Scanner.Scan();
        Need(r.errors==0&&r.reviews==1&&One(r,"DUPLICATE_CONFIGURED_EVENT_ROUTE").severity=="REVIEW","duplicate configured GUID, not disabled row");
        foreach(var inactive in new[]{UnityEngine.InputSystem.PlayerNotifications.SendMessages,
            UnityEngine.InputSystem.PlayerNotifications.BroadcastMessages,UnityEngine.InputSystem.PlayerNotifications.InvokeCSharpEvents})
        {
            Player(inactive,Event(Gone.ToString(),"inactive"));
            r=Scanner.Scan();
            Need(r.status=="CLEAR_WITH_LIMITS"&&r.actionEventRoutesInspected==0&&r.playersUsingUnityEvents==0,"inactive serialized event rows ignored");
        }
        var p=Player(mode,Event(Gone.ToString(),"missing asset"));
        p.Fields["m_Actions"].objectReferenceValue=null;
        r=Scanner.Scan();
        Need(r.status=="REVIEW_REQUIRED"&&r.reviews==1&&r.actionEventRoutesInspected==0,"runtime-assigned asset cannot resolve event routes");
        Need(One(r,"PLAYER_ACTION_ASSET_UNASSIGNED").message.Contains("cannot be resolved"),"missing coverage explicit");
        Player((UnityEngine.InputSystem.PlayerNotifications)99,Event(Valid.ToString(),"future"));
        r=Scanner.Scan();Need(r.status=="INCOMPLETE"&&r.unverified==1,"unknown notification mode fails closed");
        Player(mode,Event(Valid.ToString(),"valid"),null);
        r=Scanner.Scan();Need(r.status=="INCOMPLETE"&&r.actionEventRoutesInspected==1,"null event after valid preserves partial coverage");
        p=Player(mode);p.actionEvents=null;
        r=Scanner.Scan();Need(r.status=="INCOMPLETE","unavailable event collection fails closed");
        var badState=Event(Valid.ToString(),"unknown state",false);
        badState.Calls.Add(((UnityEventCallState)99,"Unknown"));
        Player(mode,badState);
        r=Scanner.Scan();Need(r.status=="INCOMPLETE","unknown listener state fails closed");
        var blankMethod=Event(Gone.ToString(),"unconfigured method",false);
        blankMethod.Calls.Add((UnityEventCallState.RuntimeOnly,""));
        Player(mode,blankMethod);
        r=Scanner.Scan();Need(r.errors==0&&r.reviews==1,"blank method slot not a configured listener");
        Player(mode,Enumerable.Repeat(Event(Valid.ToString(),"bounded",false),Scanner.MaxEventRoutes+1).ToArray());
        r=Scanner.Scan();Need(r.status=="INCOMPLETE"&&r.actionEventRoutesInspected==Scanner.MaxEventRoutes,"route cap preserves bounded coverage");
        var many=Event(Valid.ToString(),"many listeners",false);
        for(int i=0;i<Scanner.MaxListenerEntries+1;i++)many.Calls.Add((UnityEventCallState.Off,""));
        Player(mode,many);
        r=Scanner.Scan();Need(r.status=="INCOMPLETE"&&r.persistentListenerEntriesInspected==0&&r.actionEventRoutesInspected==0,"listener cap stops before partial route");
        Player(mode,Event(Valid.ToString(),"valid"));
        r=Scanner.Scan("Assets",(n,total)=>true);
        Need(r.status=="INCOMPLETE"&&r.actionEventRoutesInspected==0,"canceled scan not clear");
        // Mixed asset/reference count previously permitted one extra asset
        // after hitting the reference cap. Use a single shared path to exercise it.
        AssetDatabase.Assets.Clear();
        var asset=new UnityEngine.InputSystem.InputActionAsset{guid="33333333333333333333333333333333",localId=9001,name="Cap"};
        asset.Items.Add(new UnityEngine.InputSystem.InputAction{id=Valid,name="Move"});
        var refs=new List<Object>();
        for(int i=0;i<Scanner.MaxObjects;i++)
        {
            var reference=new UnityEngine.InputSystem.InputActionReference{name="Reference",guid=asset.guid,localId=i+1};
            reference.Fields["m_Asset"]=new SerializedProperty{propertyType=SerializedPropertyType.ObjectReference,objectReferenceValue=asset};
            reference.Fields["m_ActionId"]=new SerializedProperty{propertyType=SerializedPropertyType.String,stringValue=Valid.ToString()};
            refs.Add(reference);
        }
        refs.Add(asset);
        AssetDatabase.Assets["Assets/Cap.inputactions"]=refs.ToArray();
        r=Scanner.Scan();
        Need(r.status=="INCOMPLETE"&&r.referencesInspected==Scanner.MaxObjects&&r.inputAssetsInspected==0,"combined object cap applies regardless of order");
        Console.WriteLine("PRIVATE_ACTION_EVENT_ROUTE_PASS assertions="+checks);
    }
    public static int Main()
    {
        try{Run();return 0;}
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
