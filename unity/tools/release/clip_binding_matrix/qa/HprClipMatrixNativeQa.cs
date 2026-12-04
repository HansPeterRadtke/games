#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HPR.ClipBindingMatrix;
using HPR.AnimationEventAudit;
using Object=UnityEngine.Object;
public static class HprClipMatrixNativeQa
{
 const string Root="Assets/HprPrivateClipMatrixQA";
 static string Out=>Environment.GetEnvironmentVariable("HPR_MATRIX_OUT");
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static ClipBindingMatrixWindow matrixWindow;static HprAnimationEventAuditWindow eventWindow;
 static double deadline;static string[] before;static bool seen;static bool eventMode;
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Scope(){Check(Application.dataPath.StartsWith("/data/tmp/hpr-private-native-candidate-matrix-6b592c9a-",StringComparison.Ordinal)&&Directory.Exists(Out)&&Out.Contains("wave221-CALTASK_6b592c9aa300504108f9"),"private scope");}
 static void Record(string n,string s){using(var f=new FileStream(Path.Combine(Out,n),FileMode.CreateNew))using(var w=new StreamWriter(f))w.WriteLine(s);}
 static string[] Hashes()
 {
  var files=Directory.GetFiles("Assets","*",SearchOption.AllDirectories).Where(p=>!p.EndsWith(".cs")&&!p.EndsWith(".cs.meta")).Concat(new[]{"Packages/manifest.json"}).OrderBy(p=>p,StringComparer.Ordinal);
  return files.Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant()+"  "+p;}).ToArray();
 }
 static GameObject Load(string n)=>AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/"+n+".prefab");
 static AnimationClip Clip()=>AssetDatabase.LoadAssetAtPath<AnimationClip>(Root+"/Shared.anim");
 static Transform Child(Transform p,string name){var g=new GameObject(name);g.transform.SetParent(p,false);return g.transform;}
 static void Make(string name,bool arm,bool sprite,bool dup,bool anim=true,bool dupComponent=false,bool slash=false)
 {
  var g=new GameObject(name);try{
   if(anim)g.AddComponent<Animator>();
   var a=Child(g.transform,arm?"Arm":"RenamedArm");
   Child(a,"Tip");
   if(dup)Child(g.transform,"Arm");
   var visual=Child(g.transform,"Visual");
   if(sprite)visual.gameObject.AddComponent<SpriteRenderer>();
   visual.gameObject.AddComponent<HprMatrixFixtureComponent>();
   if(dupComponent)visual.gameObject.AddComponent<HprMatrixFixtureComponent>();
   if(slash)Child(g.transform,"Illegal/Path");
   Check(PrefabUtility.SaveAsPrefabAsset(g,Root+"/"+name+".prefab")!=null,"save "+name);
  }finally{Object.DestroyImmediate(g);}
 }
 public static void Export()
 {
  Scope();Check(Application.isBatchMode,"private batch export");
  foreach(var pair in new[]{("Assets/HPRClipBindingMatrix","HPR_Clip_Binding_Matrix_PRIVATE.unitypackage"),("Assets/HPRAnimationEventAudit","HPR_Animation_Event_Receiver_Audit_PRIVATE.unitypackage")})
  {
   var path=Path.Combine(Out,pair.Item2);Check(!File.Exists(path),"new export only");

#if UNITY_6000_6_OR_NEWER
   UnityEditor.AssetPackage.Package.Export(new UnityEditor.AssetPackage.ExportPackageParameters(pair.Item1,path,"",ExportPackageOptions.Recurse));
#else
   AssetDatabase.ExportPackage(pair.Item1,path,ExportPackageOptions.Recurse);
#endif
   Check(new FileInfo(path).Length>1000,"actual native archive");
  }
  Record("export.txt","HPR_NATIVE_DUAL_EXPORT_PASS");
 }
 public static void Prepare()
 {
  Scope();Check(Application.isBatchMode&&!AssetDatabase.IsValidFolder(Root),"fresh private batch");
  AssetDatabase.CreateFolder("Assets","HprPrivateClipMatrixQA");
  var texture=new Texture2D(8,8,TextureFormat.RGBA32,false);texture.SetPixels(Enumerable.Repeat(Color.white,64).ToArray());texture.Apply();
  AssetDatabase.CreateAsset(texture,Root+"/OriginalTexture.asset");
  var sprite=Sprite.Create(texture,new Rect(0,0,8,8),new Vector2(.5f,.5f),8);sprite.name="OriginalSprite";AssetDatabase.AddObjectToAsset(sprite,texture);
  var clip=new AnimationClip{name="Shared",frameRate=60};
  var curve=AnimationCurve.Linear(0,0,1,1);
  clip.SetCurve("",typeof(Transform),"m_LocalPosition.x",curve);
  clip.SetCurve("Arm/Tip",typeof(Transform),"m_LocalPosition.y",curve);
  clip.SetCurve("Visual",typeof(HprMatrixFixtureComponent),"amount",curve);
  AnimationUtility.SetObjectReferenceCurve(clip,EditorCurveBinding.PPtrCurve("Visual",typeof(SpriteRenderer),"m_Sprite"),
   new[]{new ObjectReferenceKeyframe{time=0,value=null},new ObjectReferenceKeyframe{time=1,value=sprite}});
  AssetDatabase.CreateAsset(clip,Root+"/Shared.anim");
  Make("Good",true,true,false);
  Make("Renamed",false,false,false);
  Make("Ambiguous",true,true,true,true,true);
  Make("NoAnimator",true,true,false,false);
  Make("Slash",true,true,false,true,false,true);
  var model=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/HprOriginalOptimized.fbx");
  Check(model!=null,"prior exact original FBX");
  var inst=(GameObject)PrefabUtility.InstantiatePrefab(model);
  try{
   var a=inst.GetComponent<Animator>();Check(a!=null&&!a.hasTransformHierarchy,"actual optimized original hierarchy");
   Check(PrefabUtility.SaveAsPrefabAsset(inst,Root+"/Optimized.prefab")!=null,"saved optimized model variant");
  }finally{Object.DestroyImmediate(inst);}
  AssetDatabase.SaveAssets();Record("matrix-prepare.txt","HPR_MATRIX_FIXTURES_SAVED");
 }
 static Cell At(MatrixReport r,string prop,int index)=>r.rows.Single(x=>x.property==prop).cells[index];
 static MatrixReport Verify(MatrixReport r)
 {
  Check(r.status=="DIFFERENCES"&&r.rows.Count==4&&r.roots.Count==6,"actual matrix counts "+r.status+" "+r.reason);
  Check(r.rows.All(x=>x.cells[0].code=="RESOLVED"),"good native property controls "+JsonUtility.ToJson(r));
  Check(At(r,"m_LocalPosition.y",1).code=="PATH_MISSING","renamed path");
  Check(At(r,"m_Sprite",1).code=="COMPONENT_MISSING","missing object-reference component");
  Check(At(r,"m_LocalPosition.y",2).code=="AMBIGUOUS_PATH","same-name ancestor even if only one terminal leaf");
  Check(At(r,"amount",2).code=="AMBIGUOUS_COMPONENT","duplicate same-type component");
  Check(r.rows.All(x=>x.cells.Skip(3).All(c=>c.code=="SCOPE_REVIEW")),"non-Animator, slash-name and actual optimized scope withheld");
  Check(r.rows.Single(x=>x.property=="m_Sprite").kind=="Object reference","actual object-reference curve");
  Check(r.resolved==8&&r.missing==2&&r.review==14,"matrix cell totals "+r.resolved+" "+r.missing+" "+r.review);
  return r;
 }
 static GameObject[] Roots()=>new[]{"Good","Renamed","Ambiguous","NoAnimator","Slash","Optimized"}.Select(Load).ToArray();
 public static void Run()
 {
  Scope();var roots=Roots();Check(roots.All(g=>g!=null)&&!roots[5].GetComponent<Animator>().hasTransformHierarchy,"reopened actual optimized saved variant");
  before=Hashes();var r=Verify(ClipMatrix.Inspect(Clip(),roots));
  Check(ClipMatrix.Inspect(Clip(),new[]{roots[0],roots[0]}).status=="INCOMPLETE","duplicate input refused");
  Check(ClipMatrix.Inspect(Clip(),new[]{roots[0]}).status=="INCOMPLETE","one root refused");
  Check(ClipMatrix.Inspect(null,roots).status=="INCOMPLETE","missing clip refused");
  Check(before.SequenceEqual(Hashes()),"private native scanner modified saved content");
  Record("matrix-report.json",JsonUtility.ToJson(r,true));Record("matrix-native.txt","HPR_CLIP_MATRIX_NATIVE_PASS");
 }
 static void Set(object w,string name,object value){var f=w.GetType().GetField(name,Flags);Check(f!=null,"actual window input "+name);f.SetValue(w,value);}
 public static void StartMatrix(){Start(false);}
 public static void StartEvent(){Start(true);}
 static void Start(bool ev)
 {
  try{
   Scope();Check(!Application.isBatchMode,"actual graphical editor");eventMode=ev;seen=false;
   // Narrow buyer workflow, inputs set by fixture; actual scan button must be clicked.
   if(ev){eventWindow=HprAnimationEventAuditWindow.Open();eventWindow.position=new Rect(100,100,1040,850);Set(eventWindow,"selectedFolder",AssetDatabase.LoadAssetAtPath<DefaultAsset>("Assets/HprPrivateDispatchQA"));}
   else{matrixWindow=ClipBindingMatrixWindow.Open();matrixWindow.position=new Rect(100,100,1040,850);Set(matrixWindow,"clip",Clip());Set(matrixWindow,"prefabs",Roots().ToList());}
   before=Hashes();Record("click-before.sha256",string.Join("\n",before));
   deadline=EditorApplication.timeSinceStartup+100;EditorApplication.update+=Tick;Record("READY.txt","READY");
  }catch(Exception e){Fail(e);}
 }
 static void Tick()
 {
  try{
   Check(EditorApplication.timeSinceStartup<deadline,"actual GUI timed out");
   var w=eventMode?(EditorWindow)eventWindow:matrixWindow;
   var r=w.GetType().GetField("report",Flags).GetValue(w);
   if(r!=null&&!seen)
   {
    if(eventMode){var x=(HprEventAuditReport)r;Check(x.prefabsInspected==6&&x.failures==2&&x.reviews==3,"actual event GUI scan");}
    else Verify((MatrixReport)r);
    Check(before.SequenceEqual(Hashes()),"actual GUI changed saved assets");
    seen=true;Record("INSPECT_PASS.txt","ACTUAL_CLICK_NATIVE_STATE_PASS");
   }
   if(seen&&File.Exists(Path.Combine(Out,"FINISH.go")))
   {
    Check(before.SequenceEqual(Hashes()),"saved files after capture");
    Record("click-after.sha256",string.Join("\n",Hashes()));
    Record("gui-result.txt","HPR_ACTUAL_GUI_ACCEPTANCE_PASS");EditorApplication.update-=Tick;w.Close();EditorApplication.Exit(0);
   }
  }catch(Exception e){Fail(e);}
 }
 static void Fail(Exception e){EditorApplication.update-=Tick;Debug.LogException(e);if(Directory.Exists(Out))File.WriteAllText(Path.Combine(Out,"FAIL.txt"),e.ToString());EditorApplication.Exit(9);}
}
#endif
