// Private synthetic saved-field contracts. Never a real Unity import claim.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HPR.InputActionContracts;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEditor;
using Object=UnityEngine.Object;
#pragma warning disable 0649,0169,0414
public static class ConsumerFieldContractTests
{
    static int checks;
    static readonly Guid Valid=Guid.Parse("eeeeeeee-aaaa-4444-bbbb-cccccccccccc");
    static readonly Guid Gone=Guid.Parse("dddddddd-aaaa-4444-bbbb-cccccccccccc");
    const string PrefabPath="Assets/Selected/Consumer.prefab";
    class Parent:MonoBehaviour
    {
        [SerializeField] private InputActionReference inherited;
    }
    class Consumer:Parent
    {
        public InputActionReference direct;
        [SerializeField] private InputActionReference privateField;
        [NonSerialized] public InputActionReference ignoredNonSerialized;
        private InputActionReference ignoredPrivate;
        public static InputActionReference ignoredStatic;
        public readonly InputActionReference ignoredReadonly;
        public InputActionReference[] ignoredArray;
        public List<InputActionReference> ignoredList;
        public Object ignoredGeneralObject;
        public InputActionReference NotAField=>throw new Exception("do not call customer getter");
    }
    class ShadowParent:MonoBehaviour
    {
        public InputActionReference duplicate;
    }
    class Shadow:ShadowParent
    {
        public new InputActionReference duplicate;
    }
    class Empty:MonoBehaviour {}
    class OneField:MonoBehaviour { public InputActionReference direct; }
    static void Check(bool value,string name){checks++;if(!value)throw new Exception(name);}
    static Report Scan(bool enabled,Func<int,int,bool> stop=null)
    {
        // The negative control uses the real predecessor API if the optional
        // coverage entrypoint does not exist. Both versions compile this test.
        MethodInfo method=typeof(Scanner).GetMethod("Scan",new[]{typeof(string),typeof(Func<int,int,bool>),typeof(bool)});
        return method==null?Scanner.Scan("Assets/Selected",stop):
            (Report)method.Invoke(null,new object[]{"Assets/Selected",stop,enabled});
    }
    static int Count(Report r,string name)=>(int)typeof(Report).GetField(name).GetValue(r);
    static bool Requested(Report r)=>(bool)typeof(Report).GetField("consumerFieldsRequested").GetValue(r);
    static SerializedProperty Field(Object target=null,int id=0)=>new SerializedProperty{
        propertyType=SerializedPropertyType.ObjectReference,objectReferenceValue=target,objectReferenceInstanceIDValue=id};
    static InputActionReference Ref(InputActionAsset a,string id)
    {
        var r=new InputActionReference{name="Reference"};
        r.Fields["m_Asset"]=Field(a);
        r.Fields["m_ActionId"]=new SerializedProperty{propertyType=SerializedPropertyType.String,stringValue=id};
        return r;
    }
    static GameObject Setup(params Component[] components)
    {
        AssetDatabase.Assets.Clear();
        var asset=new InputActionAsset{name="Actions",guid="11111111111111111111111111111111",localId=10};
        asset.Items.Add(new InputAction{id=Valid,name="Move"});
        var valid=Ref(asset,Valid.ToString());valid.guid=asset.guid;valid.localId=11;
        AssetDatabase.Assets["Assets/Outside/Actions.inputactions"]=new Object[]{asset,valid};
        foreach(var c in components)if(c!=null)c.transform=new Transform{name="Nested inactive"};
        var prefab=new GameObject{name="Consumer",guid="22222222222222222222222222222222",localId=20,Components=components};
        AssetDatabase.Assets[PrefabPath]=new Object[]{prefab};
        return prefab;
    }
    static InputActionAsset OutsideAsset()=>(InputActionAsset)AssetDatabase.Assets["Assets/Outside/Actions.inputactions"][0];
    static UnityEngine.InputSystem.PlayerInput PlayerInputFor(UnityEngine.InputSystem.InputActionAsset asset)
    {
        var p=new UnityEngine.InputSystem.PlayerInput();
        p.Fields["m_Actions"]=new SerializedProperty{propertyType=SerializedPropertyType.ObjectReference,objectReferenceValue=asset};
        p.Fields["m_DefaultActionMap"]=new SerializedProperty{propertyType=SerializedPropertyType.String,stringValue="Gameplay"};
        p.Fields["m_DefaultControlScheme"]=new SerializedProperty{propertyType=SerializedPropertyType.String,stringValue="Keyboard"};
        return p;
    }
    static void Main()
    {
        var c=new Consumer();
        var prefab=Setup(c);
        c.Fields["direct"]=Field();
        c.Fields["privateField"]=Field(Ref(OutsideAsset(),Gone.ToString()));
        c.Fields["inherited"]=Field(Ref(OutsideAsset(),Valid.ToString()));
        // Default legacy scan remains unchanged. The optional scan discovers
        // a null assignment and a nonresolving assigned reference even
        // when the action asset itself is outside the chosen folder.
        var r=Scan(true);
        Check(r.findings.Any(f=>f.code=="CONSUMER_REFERENCE_NULL"),"opt-in direct consumer field must expose empty saved reference");
        Check(r.status=="ISSUES_FOUND"&&r.errors==1&&r.reviews==1,"assigned broken action and optional empty field separated");
        Check(Requested(r)&&Count(r,"consumerFieldsInspected")==3&&Count(r,"consumerComponentsInspected")==1,"actual direct field coverage");
        Check(r.referencesInspected==0&&r.inputAssetsInspected==0,"outside dependencies are checked through consumer without expanding asset index");
        var bad=r.findings.Single(f=>f.code=="CONSUMER_MISSING_ACTION_ID");
        Check(bad.severity=="ERROR"&&bad.location.Contains("privateField")&&bad.location.Contains("Nested inactive"),"precise field and hierarchy location");
        Check(ReferenceEquals(Scanner.ResolveSource(bad),prefab),"exact prefab selection");
        Check(!r.findings.Any(f=>f.location.Contains("ignored")||f.location.Contains("inherited")),"valid inherited field and unsupported/nonserialized fields not falsely flagged");
        Check(AuditWindow.FilterFindings(r,"privateField",1).Single()==bad,"field-level search and severity");
        var saved=JsonUtility.FromJson<Report>(JsonUtility.ToJson(r,true));
        Check(Requested(saved)&&Count(saved,"consumerFieldsInspected")==3,"JSON retains explicit coverage");
        r=Scan(false);
        Check(!Requested(r)&&Count(r,"consumerFieldsInspected")==0&&r.findings.All(f=>!f.code.StartsWith("CONSUMER_")),"legacy scope remains opt-out");
        c.Fields["direct"]=Field(null,42);
        r=Scan(true);
        Check(r.findings.Single(f=>f.code=="CONSUMER_REFERENCE_UNRESOLVED").severity=="REVIEW","nonzero missing object identity does not certify runtime failure");
        c.Fields["direct"]=Field(Ref(null,""));
        r=Scan(true);Check(r.findings.Single(f=>f.code=="CONSUMER_REFERENCE_WITHOUT_ACTION_ASSET").severity=="REVIEW","unconfigured reference object review");
        c.Fields["direct"]=Field(Ref(null,Valid.ToString()));
        r=Scan(true);Check(r.findings.Single(f=>f.code=="CONSUMER_REFERENCE_WITHOUT_ACTION_ASSET").severity=="ERROR","assigned reference with saved id but absent asset");
        c.Fields["direct"]=Field(Ref(OutsideAsset(),"malformed"));
        r=Scan(true);Check(r.findings.Single(f=>f.code=="CONSUMER_INVALID_ACTION_ID").severity=="ERROR","malformed assigned action identifier");
        c.Fields["direct"]=Field(Ref(OutsideAsset(),Valid.ToString()));
        c.Fields["privateField"]=Field(Ref(OutsideAsset(),Valid.ToString()));
        r=Scan(true);
        Check(r.status=="CLEAR_WITH_LIMITS"&&r.findings.Count==0&&Count(r,"consumerFieldsInspected")==3,"all direct saved fields valid without indexed standalone assets");
        var playerAsset=new InputActionAsset{name="PlayerActions",guid="33333333333333333333333333333333",localId=30};
        playerAsset.Items.Add(new InputAction{id=Valid,name="Move"});
        var player=PlayerInputFor(playerAsset);
        c.Fields["direct"]=Field(Ref(OutsideAsset(),Valid.ToString()));
        c.Fields["privateField"]=Field(Ref(OutsideAsset(),Valid.ToString()));
        var withPlayer=Setup(c);
        withPlayer.Components=new Component[]{player,c};
        r=Scan(true);
        Check(r.findings.Count(f=>f.code=="CONSUMER_REFERENCE_ASSET_MISMATCH")==3,"direct references from a different action asset are explicitly reviewed");
        c.Fields["direct"]=Field(Ref(playerAsset,Valid.ToString()));
        c.Fields["privateField"]=Field(Ref(playerAsset,Valid.ToString()));
        c.Fields["inherited"]=Field(Ref(playerAsset,Valid.ToString()));
        r=Scan(true);
        Check(!r.findings.Any(f=>f.code=="CONSUMER_REFERENCE_ASSET_MISMATCH"),"matching PlayerInput action asset does not produce false mismatch");
        c.Fields.Remove("privateField");
        r=Scan(true);
        Check(r.status=="INCOMPLETE"&&r.unverified==1,"declared field absent from saved API fails closed");
        c.Fields["privateField"]=new SerializedProperty{propertyType=SerializedPropertyType.String,stringValue="bad"};
        r=Scan(true);Check(r.status=="INCOMPLETE","wrong saved property type fails closed");
        c.Fields["privateField"]=Field(new Object{name="wrong type"});
        r=Scan(true);Check(r.status=="INCOMPLETE","unexpected referenced object type fails closed");
        var shadow=new Shadow();Setup(shadow);shadow.Fields["duplicate"]=Field();
        r=Scan(true);Check(r.status=="INCOMPLETE"&&r.findings.Last().message.Contains("Ambiguous"),"shadowed serialized field name fails closed");
        Setup(new Empty(),null);
        r=Scan(true);Check(r.status=="INCOMPLETE"&&r.unverified==1,"unavailable script component prevents opt-in coverage claim");
        var a=new OneField();var b=new OneField();Setup(a,b);
        a.Fields["direct"]=Field();b.Fields["direct"]=Field();
        r=Scan(true);
        var locs=r.findings.Where(f=>f.code=="CONSUMER_REFERENCE_NULL").Select(f=>f.location).ToArray();
        Check(locs.Length==2&&locs.Distinct().Count()==2,"duplicate component type has distinct location");
        Setup(new Empty());
        r=Scan(true);
        Check(Requested(r)&&Count(r,"consumerComponentsInspected")==1&&Count(r,"consumerFieldsInspected")==0&&r.status=="REVIEW_REQUIRED","no matching field is explicit coverage, not false clear");
        Setup(Enumerable.Range(0,8001).Select(_=>(Component)new Empty()).ToArray());
        r=Scan(true);Check(r.status=="INCOMPLETE"&&Count(r,"consumerComponentsInspected")==8000,"component cap bounded and fail closed");
        Setup(new Empty());
        int ticks=0;
        r=Scan(true,(n,total)=>++ticks==2);
        Check(r.status=="INCOMPLETE"&&r.unverified==1&&Count(r,"consumerComponentsInspected")==0,"cancel inside prefab before consuming component");
        Console.WriteLine("PRIVATE_INPUT_CONSUMER_FIELDS_PASS assertions="+checks);
    }
}
