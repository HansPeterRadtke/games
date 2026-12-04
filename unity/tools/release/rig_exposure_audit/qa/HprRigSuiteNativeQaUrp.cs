#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HPR.SkinBindingDelta;
using HPR.RigExposureAudit;
using Object=UnityEngine.Object;
public static class HprRigSuiteNativeQa
{
 const string ScenePath="Assets/HprPrivateRigProbe.unity",Variant="Assets/HprPrivateRigVariant.prefab";
 const string Shoulder="QA_Rig/Torso/ShoulderL",Collar="QA_Rig/Torso/Collar";
 static string Out=>Environment.GetEnvironmentVariable("HPR_RIG_OUT");
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static SkinBindingWindow skinWindow;static RigExposureWindow rigWindow;static SkinnedMeshRenderer r;static Animator animator;
 static int stage;static double phase,deadline;static string[] immutable;
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Scope(){Check(Application.dataPath.StartsWith("/data/tmp/hpr-private-native-candidate-rig-b2e15d69-",StringComparison.Ordinal)&&Directory.Exists(Out)&&Out.Contains("wave219-CALTASK_b2e15d6938b212d1a112"),"private scope");}
 static void Mark(string s){File.AppendAllText(Path.Combine(Out,"rig-suite-cases.txt"),s+"\n");Debug.Log("HPR_RIG "+s);}
 static void Write(string name,string text){using(var f=new FileStream(Path.Combine(Out,name),FileMode.CreateNew))using(var w=new StreamWriter(f))w.WriteLine(text);}
 static string[] Hashes()
 {
  string[] files={ScenePath,ScenePath+".meta","Assets/HprPrivateRigQualified.unity","Assets/HprPrivateRigQualified.unity.meta","Assets/HprOriginalPlain.fbx","Assets/HprOriginalPlain.fbx.meta","Assets/HprOriginalOptimized.fbx","Assets/HprOriginalOptimized.fbx.meta","Assets/HprOriginalExposed.fbx","Assets/HprOriginalExposed.fbx.meta",Variant,Variant+".meta","Packages/manifest.json","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset"};
  return files.Where(File.Exists).Select(p=>{using(var f=File.OpenRead(p))using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant()+"  "+p;}).ToArray();
 }
 static void SameFiles(string why){Check(immutable.SequenceEqual(Hashes()),why);}
 static GameObject Find(string name){var g=GameObject.Find(name);Check(g!=null,"saved fixture "+name);return g;}
 static SkinnedMeshRenderer Skin(GameObject g)=>g.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
 static Animator Anim(GameObject g)=>g.GetComponentsInChildren<Animator>(true).Single();
 static Capture Read(SkinnedMeshRenderer s){var c=SkinBindingProbe.Read(s);Check(c.complete&&c.applicable&&c.used.Count==5,"actual stored capture "+c.reason);return c;}
 static void Hidden(SkinnedMeshRenderer s)
 {
  var c=Read(s);Check(s.bones.Length==0&&!Anim(s.transform.root.gameObject).hasTransformHierarchy,"actual internal skeleton fixture");
  Check(!c.liveBindings&&c.used.All(x=>x.State=="Live binding not observable")&&!SkinBindingProbe.Compare(c,c).comparable,"hidden bindings withheld "+c.reason);
  Check(c.weights>0&&c.poseCount==5&&c.maxStoredInfluences==5,"actual stored data retained");
 }
 static RigObservation Audit(Animator a,string p)
 {var c=RigExposureProbe.Read(a,p);Check(c.complete,"actual source observation "+c.reason);return c;}
 static ExposureRow Row(RigObservation c,string path)=>c.rows.Single(x=>x.requested==path);
 public static void Export()
 {
  Scope();Check(Application.isBatchMode,"private batch");
  foreach(var pair in new[]{("Assets/HPRSkinBindingDelta","HPR_Skin_Binding_Delta_PRIVATE.unitypackage"),("Assets/HPRRigExposureAudit","HPR_Rig_Exposure_Audit_PRIVATE.unitypackage")})
  {
   var path=Path.Combine(Out,pair.Item2);Check(!File.Exists(path),"create-only export");
   AssetDatabase.ExportPackage(pair.Item1,path,ExportPackageOptions.Recurse);Check(new FileInfo(path).Length>1000,"actual native package");
  }
  Mark("HPR_RIG_NATIVE_EXPORT_PASS");
 }
 public static void Prepare()
 {
  try {
   Scope();Check(Application.isBatchMode,"batch");
   var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
   var p=Find("QA ordinary original");var h=Find("QA optimized original");var e=Find("QA exposed shoulder");
   var plain=Skin(p);var normal=Read(plain);
   Check(normal.liveBindings&&normal.used.All(x=>x.State=="Assigned")&&SkinBindingProbe.Compare(normal,normal).comparable,"ordinary live bindings still available");
   var originals=plain.bones;var clone=(Transform[])originals.Clone();clone[4]=null;plain.bones=clone;
   var missing=Read(plain);Check(missing.liveBindings&&missing.used.Single(x=>x.index==4).State=="Missing weighted bone","ordinary real missing weighted slot");
   plain.bones=Array.Empty<Transform>();var empty=Read(plain);
   Check(empty.liveBindings&&empty.used.All(x=>x.State=="Missing weighted bone"),"ordinary entirely empty array remains missing");
   plain.bones=originals;Check(SkinBindingProbe.Compare(normal,Read(plain)).rows.All(x=>x.state=="Same live reference"),"ordinary exact restoration");
   Mark("ordinary original FBX assigned, deliberately missing one and all weighted references, then restoration");
   Hidden(Skin(h));Hidden(Skin(e));Mark("actual optimized and exposed original FBX: five stored slots, zero exposed live bone references, neither missing nor comparable");
   var hr=Skin(h);var old=hr.quality;try{hr.quality=SkinQuality.Bone1;var a=Read(hr);hr.quality=SkinQuality.Bone4;var b=Read(hr);var d=SkinBindingProbe.Compare(a,b);Check(!d.comparable&&d.qualityState=="Rendering-quality settings changed","quality separate while hidden");}finally{hr.quality=old;}
   Mark("actual optimized quality change remains separate while live comparison is withheld");
   var ordinary=Audit(Anim(p),Shoulder);var op=Row(ordinary,Shoulder);
   Check(!ordinary.optimized&&ordinary.originalAnimator&&ordinary.comparableFlags&&!ordinary.flagMismatch&&op.sourceCandidates==1&&op.linkedInstances==1&&op.matchKind=="Exact imported path"&&!op.configured,"ordinary exact original path");
   var hidden=Audit(Anim(h),Shoulder);var hp=Row(hidden,Shoulder);
   Check(hidden.optimized&&!hidden.instanceHierarchy&&hp.sourceCandidates==0&&hp.linkedInstances==0&&!hp.configured,"actual hidden requested path");
   var exposed=Audit(Anim(e),Collar);var ep=Row(exposed,Shoulder);var ec=Row(exposed,Collar);
   Check(exposed.optimized&&exposed.comparableFlags&&!exposed.flagMismatch&&ep.configured&&ep.sourceCandidates==1&&ep.linkedInstances==1&&ep.matchKind.StartsWith("Leaf-name")&&ep.linkedPaths.SequenceEqual(new[]{"ShoulderL"})&&ec.sourceCandidates==0&&!ec.configured,"actual flattened exposure and unconfigured hidden path");
   Mark("actual ordinary exact path, optimized hidden path, configured flattened ShoulderL source-linked candidate and unconfigured Collar");
   var attachment=e.transform.Find("ShoulderL");Check(attachment!=null,"actual flattened transform");
   var extra=new GameObject("ShoulderL");extra.transform.SetParent(e.transform,false);
   var duplicate=Row(Audit(Anim(e),Shoulder),Shoulder);
   Check(duplicate.namedInstances==2&&duplicate.linkedInstances==1&&duplicate.state.StartsWith("Multiple same-name"),"unrelated duplicate not source-linked");
   Object.DestroyImmediate(extra);attachment.name="RenamedAttachment";
   var renamed=Row(Audit(Anim(e),Shoulder),Shoulder);
   Check(renamed.namedInstances==0&&renamed.linkedInstances==1&&renamed.linkedPaths.SequenceEqual(new[]{"RenamedAttachment"}),"renamed exact source object retained");
   attachment.name="ShoulderL";Mark("same-name added scene object not confused with source link; renamed linked attachment distinguished");
   var avatar=Anim(e).avatar;Anim(e).avatar=null;
   var missingAvatar=Audit(Anim(e),Shoulder);Check(!missingAvatar.comparableFlags&&!missingAvatar.flagMismatch,"different/missing avatar not compared");
   Anim(e).avatar=avatar;
   var manual=new GameObject("Private manual Animator");var ma=manual.AddComponent<Animator>();ma.avatar=avatar;
   Check(!RigExposureProbe.Read(ma,Shoulder).complete,"unlinked manual animator not certified");Object.DestroyImmediate(manual);
   Check(!RigExposureProbe.Read(Anim(e),"bad//path").complete,"invalid path not certified");
   Mark("missing Avatar, unlinked manual Animator, invalid path not falsely certified");
   // A real native prefab variant, not a fabricated serialized flag.
   var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/HprOriginalExposed.fbx");
   var inst=(GameObject)PrefabUtility.InstantiatePrefab(asset);inst.name="QA rig variant author";
   var orig=Anim(inst);var av=orig.avatar;
   // Native removal and addition on this disposable connected instance.
   Object.DestroyImmediate(orig);
   var replacement=inst.AddComponent<Animator>();replacement.avatar=av;
   var observed=Audit(replacement,Shoulder);
   Check(!observed.originalAnimator&&observed.comparableFlags&&observed.flagMismatch==(observed.sourceHierarchy!=observed.instanceHierarchy),"actual replacement flag observation");
   Mark("actual replaced Animator before variant save: source="+observed.sourceHierarchy+" instance="+observed.instanceHierarchy+" mismatch="+observed.flagMismatch);
   var saved=PrefabUtility.SaveAsPrefabAsset(inst,Variant);Check(saved!=null,"native saved variant");
   Check(PrefabUtility.GetPrefabAssetType(saved)==PrefabAssetType.Variant,"actual native prefab variant type");
   Object.DestroyImmediate(inst);
   var variant=(GameObject)PrefabUtility.InstantiatePrefab(saved);variant.name="QA replaced Animator variant";
   var va=Audit(Anim(variant),Shoulder);
   Check(!va.originalAnimator&&va.comparableFlags&&va.flagMismatch==(va.sourceHierarchy!=va.instanceHierarchy),"actual variant source and flags");
   Mark("actual saved variant replacement: source="+va.sourceHierarchy+" instance="+va.instanceHierarchy+" mismatch="+va.flagMismatch+" | "+va.sourceLink);
   Check(EditorSceneManager.SaveScene(scene,"Assets/HprPrivateRigQualified.unity"),"save private qualified scene");AssetDatabase.SaveAssets();
   Mark("HPR_RIG_SUITE_PREPARE_PASS");Write("PREPARED.txt",Application.unityVersion);
  }catch(Exception e){Fail(e);}
 }
 static void Pipeline(){if(Environment.GetEnvironmentVariable("HPR_RIG_EXPECT_URP")=="1")Check(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.GetType().FullName=="UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset","actual active URP");}
 static void OpenFixture(){Scope();Pipeline();Mark("actual pipeline "+(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?.GetType().FullName??"Built-in"));Check(!Application.isBatchMode,"graphical");EditorSceneManager.OpenScene("Assets/HprPrivateRigQualified.unity",OpenSceneMode.Single);}
 public static void StartSkin()
 {
  try{OpenFixture();r=Skin(Find("QA exposed shoulder"));Hidden(r);skinWindow=SkinBindingWindow.Open();skinWindow.position=new Rect(40,40,1040,850);skinWindow.Focus();stage=0;phase=EditorApplication.timeSinceStartup;deadline=phase+150;EditorApplication.update+=SkinTick;}catch(Exception e){Fail(e);}
 }
 static Capture Cap(string field)=>(Capture)typeof(SkinBindingWindow).GetField(field,Flags).GetValue(skinWindow);
 static void SkinTick()
 {
  try{
   Pipeline();Check(skinWindow!=null&&EditorApplication.timeSinceStartup<deadline,"native skin GUI timeout");
   if(stage==0&&EditorApplication.timeSinceStartup-phase>5&&!EditorApplication.isUpdating&&!EditorApplication.isCompiling){
    typeof(SkinBindingWindow).GetField("target",Flags).SetValue(skinWindow,r);Check(Cap("baseline")==null,"fresh window");skinWindow.Repaint();phase=EditorApplication.timeSinceStartup;stage=1;
   }else if(stage==1&&EditorApplication.timeSinceStartup-phase>2&&!EditorApplication.isUpdating){
    immutable=Hashes();Write("click-before.sha256",string.Join("\n",immutable));Write("READY.txt",Application.unityVersion);stage=2;
   }else if(stage==2&&Cap("baseline")!=null){
    var c=Cap("baseline");Check(c.complete&&!c.liveBindings&&c.used.All(x=>x.State=="Live binding not observable"),"actual clicked hidden baseline");SameFiles("click changed source");
    Mark("actual optimized baseline GUI click withheld missing-bone verdict");Write("BASELINE_PASS.txt","Actual clicked optimized baseline");stage=3;
   }else if(stage==3&&Cap("current")!=null){
    var d=SkinBindingProbe.Compare(Cap("baseline"),Cap("current"));Check(!d.comparable&&d.rows.Count==0&&d.rootState==null,"actual clicked live comparison withheld");
    SameFiles("comparison changed source");Mark("actual optimized comparison GUI click not comparable");skinWindow.Repaint();Write("COMPARE_PASS.txt","Actual comparison withheld");stage=4;
   }else if(stage==4&&File.Exists(Path.Combine(Out,"FINISH.go"))){
    SameFiles("final click scope changed");Write("click-after.sha256",string.Join("\n",Hashes()));
    Mark("HPR_RIG_SKIN_GUI_PASS");EditorApplication.update-=SkinTick;EditorApplication.Exit(0);
   }
  }catch(Exception e){Fail(e);}
 }
 public static void StartExposure()
 {
  try{OpenFixture();animator=Anim(Find("QA replaced Animator variant"));var c=Audit(animator,Collar);Check(!c.originalAnimator&&c.comparableFlags,"actual variant");rigWindow=RigExposureWindow.Open();rigWindow.position=new Rect(40,40,1040,850);rigWindow.Focus();stage=0;phase=EditorApplication.timeSinceStartup;deadline=phase+150;EditorApplication.update+=ExposureTick;}catch(Exception e){Fail(e);}
 }
 static RigObservation Captured()=>(RigObservation)typeof(RigExposureWindow).GetField("result",Flags).GetValue(rigWindow);
 static void ExposureTick()
 {
  try{
   Pipeline();Check(rigWindow!=null&&EditorApplication.timeSinceStartup<deadline,"native exposure GUI timeout");
   if(stage==0&&EditorApplication.timeSinceStartup-phase>5&&!EditorApplication.isUpdating&&!EditorApplication.isCompiling){
    typeof(RigExposureWindow).GetField("target",Flags).SetValue(rigWindow,animator);typeof(RigExposureWindow).GetField("requested",Flags).SetValue(rigWindow,Collar);
    Check(Captured()==null,"fresh window");rigWindow.Repaint();phase=EditorApplication.timeSinceStartup;stage=1;
   }else if(stage==1&&EditorApplication.timeSinceStartup-phase>2&&!EditorApplication.isUpdating){
    immutable=Hashes();Write("click-before.sha256",string.Join("\n",immutable));Write("READY.txt",Application.unityVersion);stage=2;
   }else if(stage==2&&Captured()!=null){
    var c=Captured();var expected=Audit(animator,Collar);Check(c.complete&&c.flagMismatch==expected.flagMismatch&&!c.originalAnimator&&c.rows.Count==2&&Row(c,Shoulder).configured&&!Row(c,Collar).configured,"actual clicked variant observations");
    SameFiles("click changed source");Mark("actual graphical variant inspection: flags mismatch="+c.flagMismatch+", configured ShoulderL, unconfigured Collar");rigWindow.Repaint();Write("INSPECT_PASS.txt","Actual variant exposure observation");stage=3;
   }else if(stage==3&&File.Exists(Path.Combine(Out,"FINISH.go"))){
    SameFiles("final click scope changed");Write("click-after.sha256",string.Join("\n",Hashes()));
    Mark("HPR_RIG_EXPOSURE_GUI_PASS");EditorApplication.update-=ExposureTick;EditorApplication.Exit(0);
   }
  }catch(Exception e){Fail(e);}
 }
 static void Fail(Exception e)
 {EditorApplication.update-=SkinTick;EditorApplication.update-=ExposureTick;Debug.LogException(e);if(Directory.Exists(Out))File.WriteAllText(Path.Combine(Out,"FAIL.txt"),e.ToString());EditorApplication.Exit(9);}
}
#endif
