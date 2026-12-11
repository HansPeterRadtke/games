// Producer-only native example construction and acceptance. Never shipped.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using HPR.ClipBindingMatrix;
using Object=UnityEngine.Object;
public static class HprClipPracticeQa
{
 const string ScopeRoot="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_1c1fc3e379bdc476672a/";
 const string Vendor="Assets/HPRClipBindingMatrix", Root=Vendor+"/Examples", Scratch="Assets/HprPrivatePracticeQA";
 const string ScenePath=Root+"/ClipBindingPractice.unity";
 static string Out=>Environment.GetEnvironmentVariable("HPR_CLIP_OUT");
 static int checks;
 static void Check(bool v,string m){checks++;if(!v)throw new InvalidOperationException(m);}
 static void Scope(bool batch){Check(Application.isBatchMode==batch&&Application.dataPath.StartsWith(ScopeRoot,StringComparison.Ordinal)&&Directory.Exists(Out)&&Out.StartsWith(ScopeRoot,StringComparison.Ordinal),"exact private receipt scope");}
 static void Write(string n,string s){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))w.WriteLine(s);}
 static Material Mat(string n,Color c){var shader=Shader.Find("Standard");Check(shader!=null,"built-in Standard shader");var m=new Material(shader){name=n,color=c};m.SetFloat("_Glossiness",.28f);AssetDatabase.CreateAsset(m,Root+"/"+n+".mat");return m;}
 static GameObject Box(Transform p,string n,Vector3 pos,Vector3 scale,Material m){var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=n;g.transform.SetParent(p,false);g.transform.localPosition=pos;g.transform.localScale=scale;Object.DestroyImmediate(g.GetComponent<Collider>());g.GetComponent<Renderer>().sharedMaterial=m;return g;}
 static Transform Joint(Transform p,string n,Vector3 pos){var g=new GameObject(n);g.transform.SetParent(p,false);g.transform.localPosition=pos;return g.transform;}
 static void Make(string n,string armName,Material accent,Material steel){var g=new GameObject(n);try{
  g.AddComponent<Animator>();Box(g.transform,"Plinth",new Vector3(0,.12f,0),new Vector3(1.75f,.24f,1.3f),steel);
  Box(g.transform,"Pedestal",new Vector3(-.48f,.65f,0),new Vector3(.38f,.9f,.46f),accent);
  var arm=Joint(g.transform,armName,new Vector3(-.48f,1.10f,0));Box(arm,"GuideBeam",new Vector3(.44f,0,0),new Vector3(1.16f,.22f,.33f),steel);
  var tip=Joint(arm,"Tip",new Vector3(.88f,0,0));Box(tip,"Slider",Vector3.zero,new Vector3(.27f,.32f,.48f),accent);Box(tip,"Tool",new Vector3(0,-.26f,0),new Vector3(.14f,.22f,.18f),steel);
  Check(PrefabUtility.SaveAsPrefabAsset(g,Root+"/"+n+".prefab")!=null,"saved original prefab "+n);
 }finally{Object.DestroyImmediate(g);}}
 static GameObject Load(string n)=>AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/"+n+".prefab");
 static AnimationClip Clip()=>AssetDatabase.LoadAssetAtPath<AnimationClip>(Root+"/TipTravel.anim");
 public static void Build(){Scope(true);Check(!AssetDatabase.IsValidFolder(Root),"create-only example");EditorSettings.serializationMode=SerializationMode.ForceText;Check(!string.IsNullOrEmpty(AssetDatabase.CreateFolder(Vendor,"Examples")),"example folder");
  var steel=Mat("Steel",new Color(.32f,.36f,.42f));var blue=Mat("Blue",new Color(.08f,.42f,.83f));var green=Mat("Green",new Color(.10f,.66f,.35f));var orange=Mat("Orange",new Color(.96f,.42f,.10f));
  Make("CompatibleBlue","Arm",blue,steel);Make("CompatibleGreen","Arm",green,steel);Make("RenamedOrange","RenamedArm",orange,steel);
  var clip=new AnimationClip{name="TipTravel",frameRate=60};clip.SetCurve("Arm/Tip",typeof(Transform),"m_LocalPosition.x",AnimationCurve.Linear(0,.88f,1,.60f));clip.SetCurve("Arm/Tip",typeof(Transform),"m_LocalPosition.y",AnimationCurve.Constant(0,1,0));clip.SetCurve("Arm/Tip",typeof(Transform),"m_LocalPosition.z",AnimationCurve.Constant(0,1,0));AssetDatabase.CreateAsset(clip,Root+"/TipTravel.anim");
  var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);string[] names={"CompatibleBlue","CompatibleGreen","RenamedOrange"};for(int i=0;i<names.Length;i++){var instance=(GameObject)PrefabUtility.InstantiatePrefab(Load(names[i]));instance.name=names[i];instance.transform.position=new Vector3((i-1)*2.35f,0,0);}
  Box(null,"PracticeDisplayPlatform",new Vector3(0,-.075f,0),new Vector3(7.5f,.14f,2.1f),steel);
  var c=new GameObject("PracticeCamera").AddComponent<Camera>();c.transform.position=new Vector3(0,4.7f,-9);c.transform.LookAt(new Vector3(0,.65f,0));c.orthographic=true;c.orthographicSize=2.55f;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(.065f,.09f,.14f);c.nearClipPlane=.1f;c.farClipPlane=50;
  var light=new GameObject("PracticeKeyLight").AddComponent<Light>();light.type=LightType.Directional;light.transform.rotation=Quaternion.Euler(48,-32,0);light.intensity=1.3f;light.shadows=LightShadows.None;RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.55f,.55f,.55f);
  AssetDatabase.SaveAssets();Check(EditorSceneManager.SaveScene(scene,ScenePath),"saved genuine scene");Write("build.txt","HPR_CLIP_PRACTICE_BUILD_PASS checks="+checks);
 }
 static string[] Hashes(string root)=>Directory.GetFiles(root,"*",SearchOption.AllDirectories).Concat(new[]{root+".meta"}).OrderBy(p=>p,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+" "+BitConverter.ToString(h.ComputeHash(f));}).ToArray();
 static void ValidateClip(AnimationClip c){var b=AnimationUtility.GetCurveBindings(c);Check(b.Length==3&&AnimationUtility.GetObjectReferenceCurveBindings(c).Length==0,"three saved position axes");Check(b.Select(x=>x.propertyName).OrderBy(x=>x).SequenceEqual(new[]{"m_LocalPosition.x","m_LocalPosition.y","m_LocalPosition.z"})&&b.All(x=>x.path=="Arm/Tip"&&x.type==typeof(Transform)),"exact grouped identity");foreach(var x in b){var v=AnimationUtility.GetEditorCurve(c,x);Check(v!=null&&v.length>=2,"saved curve keys");float end=x.propertyName.EndsWith(".x")?.6f:0f;Check(Math.Abs(v.Evaluate(1)-end)<.0001f,"saved end position");}}
 static MatrixReport Scan(AnimationClip clip,params GameObject[] roots){var r=ClipMatrix.Inspect(clip,roots);Check(r.rows.Count==3&&r.roots.Count==roots.Length&&r.snapshot!=null,"native practice report "+r.reason+" "+r.snapshotError);Check(r.rows.All(x=>x.path=="Arm/Tip"&&x.typeName==typeof(Transform).FullName&&x.kind=="Numeric"),"exact native row identity");return r;}
 static void Match(MatrixReport r){Check(r.status=="RESOLVED_WITH_LIMITS"&&r.resolved==6&&r.missing==0&&r.review==0&&r.rows.All(x=>x.cells.Count==2&&x.cells.All(c=>c.code=="RESOLVED")),"matching two saved roots");}
 static void Mismatch(MatrixReport r){Check(r.status=="DIFFERENCES"&&r.resolved==6&&r.missing==3&&r.review==0&&r.rows.All(x=>x.cells.Select(c=>c.code).SequenceEqual(new[]{"RESOLVED","RESOLVED","PATH_MISSING"})),"exact intentional missing third root");}
 static void ValidateScene(){var s=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);Check(s.isLoaded&&!s.isDirty,"saved practice scene");var roots=s.GetRootGameObjects();Check(roots.Length==6,"three prefab instances, platform, camera, light");var names=new[]{"CompatibleBlue","CompatibleGreen","RenamedOrange"};for(int i=0;i<names.Length;i++){var name=names[i];var asset=Load(name);var inst=roots.Single(x=>x.name==name);Check(PrefabUtility.GetCorrespondingObjectFromSource(inst)==asset&&inst.GetComponent<Animator>()!=null,"exact saved prefab connection "+name);Check(inst.GetComponentsInChildren<MeshRenderer>().Length==5,"five meaningful geometry parts "+name);Check(Math.Abs(inst.transform.position.x-(i-1)*2.35f)<.001f,"sample position");var expected=i==2?"RenamedArm/Tip":"Arm/Tip";Check(inst.transform.Find(expected)!=null&&inst.transform.Find(i==2?"Arm/Tip":"RenamedArm/Tip")==null,"matching actual hierarchy");}Check(roots.Single(x=>x.name=="PracticeCamera").GetComponent<Camera>().orthographic&&roots.Single(x=>x.name=="PracticeKeyLight").GetComponent<Light>().type==LightType.Directional,"purposeful view and light");}
 public static void Verify(){Scope(true);var before=Hashes(Vendor);ValidateScene();var clip=Clip();ValidateClip(clip);var a=Load("CompatibleBlue");var b=Load("CompatibleGreen");var c=Load("RenamedOrange");Check(a!=null&&b!=null&&c!=null,"saved prefab assets");var good=Scan(clip,a,b);Match(good);var diff=Scan(clip,a,b,c);Mismatch(diff);Write("matching.json",JsonUtility.ToJson(good,true));Write("mismatch.json",JsonUtility.ToJson(diff,true));
  Check(!AssetDatabase.IsValidFolder(Scratch),"create-only disposable sample copies");AssetDatabase.CreateFolder("Assets","HprPrivatePracticeQA");string ap=Scratch+"/BlueCopy.prefab",bp=Scratch+"/GreenCopy.prefab";Check(AssetDatabase.CopyAsset(Root+"/CompatibleBlue.prefab",ap)&&AssetDatabase.CopyAsset(Root+"/CompatibleGreen.prefab",bp),"copy exact sample prefabs outside vendor");
  var aa=AssetDatabase.LoadAssetAtPath<GameObject>(ap);var bb=AssetDatabase.LoadAssetAtPath<GameObject>(bp);var initial=Scan(clip,aa,bb);Match(initial);var text=BindingSnapshots.Write(initial.snapshot);Check(BindingSnapshots.Write(BindingSnapshots.Read(text))==text,"baseline roundtrip");var saved=Hashes(Scratch);var inst=PrefabUtility.LoadPrefabContents(bp);try{inst.transform.Find("Arm").name="RefactoredArm";Check(PrefabUtility.SaveAsPrefabAsset(inst,bp)!=null,"deliberate copy refactor");}finally{PrefabUtility.UnloadPrefabContents(inst);}AssetDatabase.SaveAssets();var changed=Hashes(Scratch);Check(saved.Length==changed.Length&&saved.Zip(changed,(x,y)=>x==y).Count(x=>!x)==1,"only deliberate copied prefab changed");var fresh=Scan(clip,AssetDatabase.LoadAssetAtPath<GameObject>(bp),aa);var delta=BindingSnapshots.Compare(BindingSnapshots.Read(text),fresh.snapshot);Check(delta.Comparable&&delta.Count==3&&delta.CountChange("RESOLUTION_LOST")==3&&delta.Unchanged==3,"three lost and three unchanged cells");for(int i=0;i<delta.Count;i++)Check(delta.At(i).Root.Path==bp&&delta.At(i).Before=="RESOLVED"&&delta.At(i).After=="PATH_MISSING","one changed saved identity");Check(changed.SequenceEqual(Hashes(Scratch))&&before.SequenceEqual(Hashes(Vendor))&&!SceneManager.GetActiveScene().isDirty,"exact read-only preserved sample and other copy");Write("baseline.txt",text);Write("result.txt","HPR_CLIP_PRACTICE_NATIVE_PASS "+Application.unityVersion+" checks="+checks);
 }
 public static void Export(){Scope(true);Check(!File.Exists(Path.Combine(Out,"HPR_Clip_Binding_Matrix_0.1.3_PRIVATE.unitypackage")),"create-only export");AssetDatabase.ExportPackage(Vendor,Path.Combine(Out,"HPR_Clip_Binding_Matrix_0.1.3_PRIVATE.unitypackage"),ExportPackageOptions.Recurse);Write("export.txt","HPR_CLIP_PRACTICE_EXPORT_PASS");}
 static ClipBindingMatrixWindow window;static int stage;static double next,deadline;static string[] beforeGui;
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static T Field<T>(string n)=>(T)typeof(ClipBindingMatrixWindow).GetField(n,Flags).GetValue(window);
 static void Set(string n,object v)=>typeof(ClipBindingMatrixWindow).GetField(n,Flags).SetValue(window,v);
 static void Delay(int n){stage=n;next=EditorApplication.timeSinceStartup+.85;window.Repaint();}
 static void RenderPreview(){var cam=GameObject.Find("PracticeCamera").GetComponent<Camera>();var prior=RenderTexture.active;var rt=new RenderTexture(1280,720,24);var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);try{cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(Out,"scene-render.png"),tex.EncodeToPNG());}finally{cam.targetTexture=null;RenderTexture.active=prior;Object.DestroyImmediate(tex);rt.Release();Object.DestroyImmediate(rt);}}
 public static void OpenGui(){try{Scope(false);ValidateScene();beforeGui=Hashes(Vendor);RenderPreview();window=ClipBindingMatrixWindow.Open();window.position=new Rect(60,55,1320,1060);window.Focus();Set("clip",Clip());Set("prefabs",new List<GameObject>{Load("CompatibleBlue"),Load("CompatibleGreen"),Load("RenamedOrange")});deadline=EditorApplication.timeSinceStartup+240;Delay(0);EditorApplication.update+=Tick;}catch(Exception e){Fail(e);}}
 static void Tick(){try{Check(EditorApplication.timeSinceStartup<deadline,"GUI timeout");if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;if(stage==0){Write("ready.txt","Actual saved example assets loaded");stage=1;return;}if(stage==1&&Field<MatrixReport>("report")!=null){Mismatch(Field<MatrixReport>("report"));Check(beforeGui.SequenceEqual(Hashes(Vendor)),"actual sample GUI read-only");Delay(2);return;}if(stage==2){Write("inspect-ready.txt","Actual sample inspection passed");stage=3;return;}if(stage==3&&!Field<bool>("issuesOnly")){Delay(4);return;}if(stage==4){Write("all-ready.txt","All three native rows shown");stage=5;return;}if(stage==5&&File.Exists(Path.Combine(Out,"finish.go"))){Check(beforeGui.SequenceEqual(Hashes(Vendor))&&!SceneManager.GetActiveScene().isDirty,"final read-only sample");Write("result.txt","HPR_CLIP_PRACTICE_GUI_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);}}catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError("HPR_CLIP_PRACTICE_GUI_FAIL "+e);EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
