// Private future licensed-editor test fixture. Never include under vendor Assets.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using HPR.ClipBindingMatrix;
using Object=UnityEngine.Object;
public static class HprClipSnapshotNativeQa
{
 const string Root="Assets/HprPrivateSnapshotQA";
 static void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
 static string Out=>Environment.GetEnvironmentVariable("HPR_MATRIX_OUT");
 static void Scope(){Check(Application.isBatchMode&&(Application.dataPath=="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_91192aace64b3b7e4211/native/buyer-2022.3.22f1/project/Assets"||Application.dataPath=="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_dcc1d881f9d4fc7fa984/native/buyer-6000.6.8f1/project/Assets")&&Directory.Exists(Out)&&Out.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_dcc1d881f9d4fc7fa984/",StringComparison.Ordinal),"exact private licensed scope");}
 static GameObject Load(string n)=>AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/"+n+".prefab");
 static void Make(string n)
 {
  var g=new GameObject(n);
  try{
   g.AddComponent<Animator>();
   var arm=new GameObject("Arm");arm.transform.SetParent(g.transform,false);
   var tip=new GameObject("Tip");tip.transform.SetParent(arm.transform,false);tip.AddComponent<HprMatrixFixtureComponent>();
   Check(PrefabUtility.SaveAsPrefabAsset(g,Root+"/"+n+".prefab")!=null,"save fixture");
  }finally{Object.DestroyImmediate(g);}
 }
 static string[] Hashes()=>Directory.GetFiles(Root,"*",SearchOption.AllDirectories)
    .Concat(new[]{Root+".meta","Packages/manifest.json"}).OrderBy(p=>p,StringComparer.Ordinal)
    .Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))
      return p+" "+BitConverter.ToString(h.ComputeHash(f));}).ToArray();
 static BindingSnapshot Scan(AnimationClip clip,params GameObject[] roots)
 {
  var before=Hashes();var r=ClipMatrix.Inspect(clip,roots);
  Check(r.snapshot!=null,"actual snapshot identity unavailable: "+r.snapshotError+" / "+r.reason);
  Check(before.SequenceEqual(Hashes()),"read-only native scan changed saved assets");
  return r.snapshot;
 }
 public static void Run()
 {
  Scope();Check(!AssetDatabase.IsValidFolder(Root),"fresh private scope");
  AssetDatabase.CreateFolder("Assets","HprPrivateSnapshotQA");Make("First");Make("Second");
  var clip=new AnimationClip{name="Shared"};
  clip.SetCurve("Arm/Tip",typeof(HprMatrixFixtureComponent),"amount",AnimationCurve.Linear(0,0,1,1));
  AssetDatabase.CreateAsset(clip,Root+"/Shared.anim");AssetDatabase.SaveAssets();
  clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(Root+"/Shared.anim");
  var bindings=AnimationUtility.GetCurveBindings(clip);Check(bindings.Length==1&&bindings[0].path=="Arm/Tip"&&bindings[0].type==typeof(HprMatrixFixtureComponent)&&bindings[0].propertyName=="amount","exact single scalar native binding, not grouped transform axes");
  var a=Scan(clip,Load("First"),Load("Second"));
  Check(a.CurveCount==1&&a.Curve(0).Code(0)=="RESOLVED"&&a.Curve(0).Code(1)=="RESOLVED","native initial binding");
  string text=BindingSnapshots.Write(a);
  var b=Scan(clip,Load("Second"),Load("First"));
  Check(text==BindingSnapshots.Write(b),"native identity reorder");
  Check(BindingSnapshots.Write(BindingSnapshots.Read(text))==text,"native captured text roundtrip");
  var firstPath=Root+"/First.prefab";
  var instance=PrefabUtility.LoadPrefabContents(firstPath);
  try{
   instance.transform.Find("Arm").name="Renamed";
   Check(PrefabUtility.SaveAsPrefabAsset(instance,firstPath)!=null,"save private controlled rename");
  }finally{PrefabUtility.UnloadPrefabContents(instance);}
  AssetDatabase.SaveAssets();
  var after=Scan(clip,Load("Second"),Load("First"));
  var delta=BindingSnapshots.Compare(BindingSnapshots.Read(text),after);
  Check(delta.Comparable&&delta.Count==1&&delta.CountChange("RESOLUTION_LOST")==1&&delta.At(0).Root.Path==firstPath
      &&delta.At(0).Before=="RESOLVED"&&delta.At(0).After=="PATH_MISSING","real saved rename affects only selected prefab");
  // Actual saved clip loses its sole curve; must remain a distinct zero-curve observation.
  AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("Arm/Tip",typeof(HprMatrixFixtureComponent),"amount"),null);
  EditorUtility.SetDirty(clip);AssetDatabase.SaveAssets();
  var empty=Scan(AssetDatabase.LoadAssetAtPath<AnimationClip>(Root+"/Shared.anim"),Load("First"),Load("Second"));
  Check(empty.CurveCount==0,"actual curve removal");
  var removal=BindingSnapshots.Compare(after,empty);
  Check(removal.Comparable&&removal.CountChange("CURVE_REMOVED")==2&&removal.CountChange("RESOLUTION_LOST")==0,"removed rows distinct");
  using(var f=new FileStream(Path.Combine(Out,"snapshot-native.txt"),FileMode.CreateNew))
  using(var w=new StreamWriter(f))w.WriteLine("HPR_BINDING_SNAPSHOT_NATIVE_PASS");
 }
}
#endif
