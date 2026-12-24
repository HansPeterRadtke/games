#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using HPR.AnimationEventAudit;
using Object=UnityEngine.Object;
public static class HprDispatchProbe
{
 const string Root="Assets/HprPrivateDispatchQA";
 static string Out=>Environment.GetEnvironmentVariable("HPR_MATRIX_OUT");
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Scope(){Check(Application.dataPath.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_c222261c9cc28954fc66/native/",StringComparison.Ordinal)&&Directory.Exists(Out)&&Out.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_c222261c9cc28954fc66/native/",StringComparison.Ordinal),"private scope");}
 static void Record(string n,string s){using(var f=new FileStream(Path.Combine(Out,n),FileMode.CreateNew))using(var w=new StreamWriter(f))w.WriteLine(s);}
 static void Make(string name,RuntimeAnimatorController controller,bool enabled,bool active,bool nested,bool receiver,bool fire=true)
 {
  var root=new GameObject(name);try{
   var parent=root;
   if(nested){parent=new GameObject("Inactive container");parent.transform.SetParent(root.transform,false);}
   var g=parent;
   if(nested){g=new GameObject("Animated child");g.transform.SetParent(parent.transform,false);}
   var a=g.AddComponent<Animator>();a.runtimeAnimatorController=controller;a.enabled=enabled;a.fireEvents=fire;
   if(receiver)g.AddComponent<HprEventAuditFixtureReceiver>();
   parent.SetActive(active);
   Check(PrefabUtility.SaveAsPrefabAsset(root,Root+"/"+name+".prefab")!=null,"save "+name);
  }finally{Object.DestroyImmediate(root);}
 }
 public static void Prepare()
 {
  Scope();Check(Application.isBatchMode&&!AssetDatabase.IsValidFolder(Root),"fresh private batch fixture");
  AssetDatabase.CreateFolder("Assets","HprPrivateDispatchQA");
  var original=AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/HPRPrivateEventAuditQA/Good.anim");
  Check(original!=null,"previous exact baseline native fixture");
  var second=Object.Instantiate(original);second.name="SecondValid";AssetDatabase.CreateAsset(second,Root+"/SecondValid.anim");
  var ctrl=AnimatorController.CreateAnimatorControllerAtPath(Root+"/Valid.controller");
  ctrl.layers[0].stateMachine.AddState("First").motion=original;ctrl.layers[0].stateMachine.AddState("Second").motion=second;
  var empty=new AnimationClip{name="NoEvents"};empty.SetCurve("",typeof(Transform),"m_LocalPosition.x",AnimationCurve.Linear(0,0,1,1));
  AssetDatabase.CreateAsset(empty,Root+"/Empty.anim");
  var emptyCtrl=AnimatorController.CreateAnimatorControllerAtPath(Root+"/Empty.controller");emptyCtrl.layers[0].stateMachine.AddState("Empty").motion=empty;
  Make("Active",ctrl,true,true,false,true);
  Make("Disabled",ctrl,false,true,false,true);
  Make("InactiveAncestor",ctrl,true,false,true,true);
  Make("DisabledMissing",ctrl,false,true,false,false);
  Make("NoEvents",emptyCtrl,false,true,false,true);
  Make("FireEventsProbe",ctrl,true,true,false,true,false);
  AssetDatabase.SaveAssets();Record("dispatch-prepare.txt","HPR_DISPATCH_FIXTURES_SAVED");
 }
 static HprEventAuditReport Scan()
 {
  Scope();var d=HprEventReceiverScanner.Scan(Root);Check(d.prefabsInspected==6&&d.animatorsWithControllers==6&&d.animationEventsInspected==10,"native scoped fixture coverage "+d.status+" "+d.animationEventsInspected);
  return d;
 }
 static void SavedState()
 {
  var dis=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Disabled.prefab");var nested=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/InactiveAncestor.prefab");
  Check(!dis.GetComponent<Animator>().enabled&&nested.activeSelf&&!nested.transform.GetChild(0).gameObject.activeSelf&&nested.GetComponentInChildren<Animator>(true).enabled,"actual reopened saved disabled and inactive ancestor");
  var probe=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/FireEventsProbe.prefab").GetComponent<Animator>();
  Record("fire-events-observed.txt","Assigned false before prefab save; fresh editor observed fireEvents="+probe.fireEvents+". No persistence or delivery assumption.");
 }
 public static void Baseline()
 {
  SavedState();var r=Scan();Check(r.failures==2&&r.reviews==0,"old exact native omission");
  Record("old-dispatch.json",JsonUtility.ToJson(r,true));
  Record("old-dispatch.txt","HPR_OLD_DISPATCH_OMISSION_REPRODUCED: valid but disabled and inactive roots omitted; latent missing receiver retained.");
 }
 public static void Corrected()
 {
  var r=Scan();
  Check(r.failures==2&&r.reviews==4,"corrected scoped counts: "+r.failures+" "+r.reviews);
  Check(r.findings.Count(x=>x.code=="ANIMATOR_DISABLED_SAVED")==2&&r.findings.Count(x=>x.code=="ANIMATOR_INACTIVE_SAVED")==1,"once per Animator across two clips");
  Check(r.findings.Count(x=>x.code=="ANIMATION_EVENTS_DISABLED")==1&&r.findings.Single(x=>x.code=="ANIMATION_EVENTS_DISABLED").prefabPath.EndsWith("/FireEventsProbe.prefab"),"saved fireEvents=false is surfaced once");
  Check(r.findings.Single(x=>x.code=="ANIMATOR_INACTIVE_SAVED").animatorPath=="Inactive container/Animated child","nested saved ancestor");
  Check(!r.findings.Any(x=>x.prefabPath.EndsWith("/NoEvents.prefab")||x.prefabPath.EndsWith("/Active.prefab")),"negative and runtime-only controls");
  Check(r.findings.Count(x=>x.prefabPath.EndsWith("/DisabledMissing.prefab")&&x.code=="NO_RECEIVER_METHOD")==2,"latent receiver checks not suppressed");
  var prior=HprEventReceiverScanner.Scan("Assets/HPRPrivateEventAuditQA");Check(prior.failures==3&&prior.reviews==5&&prior.animationEventsInspected==10,"eight original native regressions preserved");
  Record("new-dispatch.json",JsonUtility.ToJson(r,true));Record("new-dispatch.txt","HPR_EVENT_DISPATCH_SAVED_STATE_PASS");
 }
}
#endif
