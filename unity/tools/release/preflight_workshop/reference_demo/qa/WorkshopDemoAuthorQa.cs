#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using HPR.AnimatorContract;
using HPR.RenderReadiness;
public static class WorkshopDemoAuthorQa
{
 const string Vendor="Assets/HPRProjectPreflightSuite";
 const string Demo=Vendor+"/HPRPreflightWorkshop/Examples";
 const string ScenePath=Demo+"/WorkshopReference.unity";
 static string Out=>Environment.GetEnvironmentVariable("HPR_WORKSHOP_DEMO_OUT");
 static string ShaderSource=>Environment.GetEnvironmentVariable("HPR_WORKSHOP_DEMO_SHADER");
 static string Archive=>Environment.GetEnvironmentVariable("HPR_WORKSHOP_DEMO_ARCHIVE");
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Guard(){Check(Application.isBatchMode&&Application.dataPath==Out+"/project/Assets","exact private author project");}
 static void Write(string n,string s){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))w.WriteLine(s);}
 static void NewPath(string p){Check(!File.Exists(p)&&!Directory.Exists(p)&&!File.Exists(p+".meta")&&string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(p)),"create-only path "+p);}
 static Color C(string s){Check(ColorUtility.TryParseHtmlString(s,out Color c),"palette");return c;}
 static Material Mat(Shader shader,string name,string hex)
 {
  string path=Demo+"/"+name+".mat";NewPath(path);
  var m=new Material(shader){name=name};m.SetColor("_Color",C(hex));AssetDatabase.CreateAsset(m,path);AssetDatabase.SaveAssetIfDirty(m);return m;
 }
 static GameObject Box(Transform parent,string name,Vector3 position,Vector3 size,Material material)
 {
  var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;
  if(parent!=null)g.transform.SetParent(parent,false);
  g.transform.localPosition=position;g.transform.localScale=size;
  UnityEngine.Object.DestroyImmediate(g.GetComponent<BoxCollider>());
  g.GetComponent<MeshRenderer>().sharedMaterial=material;return g;
 }
 static GameObject Ball(Transform parent,string name,Vector3 position,float diameter,Material material)
 {
  var g=GameObject.CreatePrimitive(PrimitiveType.Sphere);g.name=name;g.transform.SetParent(parent,false);
  g.transform.localPosition=position;g.transform.localScale=Vector3.one*diameter;
  UnityEngine.Object.DestroyImmediate(g.GetComponent<SphereCollider>());
  g.GetComponent<MeshRenderer>().sharedMaterial=material;return g;
 }
 static GameObject Root(string name,Vector3 p){var o=new GameObject(name);o.transform.position=p;return o;}
 static AnimationClip Clip(string name,float height)
 {
  string path=Demo+"/"+name+".anim";NewPath(path);
  var clip=new AnimationClip{name=name,frameRate=30};
  AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("MovingPanel",typeof(Transform),"m_LocalPosition.y"),
   AnimationCurve.Constant(0,1,height));
  AssetDatabase.CreateAsset(clip,path);AssetDatabase.SaveAssetIfDirty(clip);return clip;
 }
 static AnimatorController Controller()
 {
  string path=Demo+"/ReferenceGate.controller";NewPath(path);
  var c=AnimatorController.CreateAnimatorControllerAtPath(path);Check(c!=null,"native controller");
  c.AddParameter("Ready",AnimatorControllerParameterType.Bool);
  var sm=c.layers[0].stateMachine;var a=sm.AddState("Closed",new Vector3(100,100,0));var b=sm.AddState("Raised",new Vector3(400,100,0));
  a.motion=Clip("Closed",.75f);b.motion=Clip("Raised",2.45f);sm.defaultState=a;
  var t=a.AddTransition(b);t.hasExitTime=false;t.duration=.18f;t.hasFixedDuration=true;t.AddCondition(AnimatorConditionMode.If,0,"Ready");
  var q=b.AddTransition(a);q.hasExitTime=false;q.duration=.18f;q.hasFixedDuration=true;q.AddCondition(AnimatorConditionMode.IfNot,0,"Ready");
  foreach(var o in new UnityEngine.Object[]{a,b,t,q,sm,c})EditorUtility.SetDirty(o);
  AssetDatabase.SaveAssetIfDirty(c);return c;
 }
 static void Label(Transform parent,string name,string text,Vector3 local,float size,Font font,Quaternion rotation,Color color)
 {
  var g=new GameObject(name,typeof(TextMesh));g.transform.SetParent(parent,false);g.transform.localPosition=local;g.transform.rotation=rotation;
  var t=g.GetComponent<TextMesh>();t.text=text;t.font=font;t.fontSize=96;t.characterSize=size;t.anchor=TextAnchor.MiddleCenter;t.alignment=TextAlignment.Center;t.color=color;
  g.GetComponent<MeshRenderer>().sharedMaterial=font.material;
 }
 public static void Build()
 {
  Guard();Check(GraphicsSettings.currentRenderPipeline==null,"author Built-in");
  NewPath(Demo);string guid=AssetDatabase.CreateFolder(Vendor+"/HPRPreflightWorkshop","Examples");
  Check(AssetDatabase.GUIDToAssetPath(guid)==Demo,"exact new example folder");
  string shaderPath=Demo+"/WorkshopReference.shader";NewPath(shaderPath);
  using(var f=new FileStream(shaderPath,FileMode.CreateNew)){var bytes=File.ReadAllBytes(ShaderSource);f.Write(bytes,0,bytes.Length);}
  AssetDatabase.ImportAsset(shaderPath,ImportAssetOptions.ForceSynchronousImport);
  var shader=AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);Check(shader!=null&&shader.name=="HPR/PreflightWorkshop/ReferenceColor"&&shader.isSupported,"actual shader loaded");
  var slate=Mat(shader,"Slate","#233749");var neutral=Mat(shader,"Neutral","#C9DAE1");var teal=Mat(shader,"Teal","#42B9AC");var amber=Mat(shader,"Amber","#E7AC61");
  var c=Controller();
  var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  // A real, reusable reference prefab with a saved controller and two clips.
  var gate=Root("ReferenceGate",Vector3.zero);var anim=gate.AddComponent<Animator>();anim.runtimeAnimatorController=c;anim.applyRootMotion=false;
  Box(gate.transform,"Pedestal",new Vector3(0,-.08f,0),new Vector3(3.0f,.16f,1.85f),slate);
  foreach(float x in new[]{-1.10f,1.10f})Box(gate.transform,x<0?"Left upright":"Right upright",new Vector3(x,1.55f,0),new Vector3(.20f,3.10f,.26f),neutral);
  Box(gate.transform,"Top rail",new Vector3(0,3.06f,0),new Vector3(2.40f,.17f,.26f),neutral);
  var leaf=new GameObject("MovingPanel");leaf.transform.SetParent(gate.transform,false);leaf.transform.localPosition=new Vector3(0,.75f,0);
  Box(leaf.transform,"Panel body",Vector3.zero,new Vector3(1.84f,1.08f,.18f),teal);
  foreach(float y in new[]{-.33f,0f,.33f})Box(leaf.transform,"Panel rib",new Vector3(0,y,-.105f),new Vector3(1.66f,.075f,.05f),neutral);
  string prefabPath=Demo+"/ReferenceGate.prefab";NewPath(prefabPath);
  var saved=PrefabUtility.SaveAsPrefabAsset(gate,prefabPath);Check(saved!=null,"saved real reference prefab");
  UnityEngine.Object.DestroyImmediate(gate);
  FinishScene(saved,slate,neutral,teal,amber,c);
 }
 public static void ResumeScene()
 {
  Guard();Check(GraphicsSettings.currentRenderPipeline==null,"author Built-in");NewPath(ScenePath);
  var saved=AssetDatabase.LoadAssetAtPath<GameObject>(Demo+"/ReferenceGate.prefab");
  var c=AssetDatabase.LoadAssetAtPath<AnimatorController>(Demo+"/ReferenceGate.controller");
  var slate=AssetDatabase.LoadAssetAtPath<Material>(Demo+"/Slate.mat");
  var neutral=AssetDatabase.LoadAssetAtPath<Material>(Demo+"/Neutral.mat");
  var teal=AssetDatabase.LoadAssetAtPath<Material>(Demo+"/Teal.mat");
  var amber=AssetDatabase.LoadAssetAtPath<Material>(Demo+"/Amber.mat");
  Check(saved!=null&&c!=null&&slate!=null&&neutral!=null&&teal!=null&&amber!=null,"retained exact partial native assets");
  FinishScene(saved,slate,neutral,teal,amber,c);
 }
 static void FinishScene(GameObject saved,Material slate,Material neutral,Material teal,Material amber,AnimatorController c)
 {
  var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var placed=(GameObject)PrefabUtility.InstantiatePrefab(saved,scene);placed.transform.position=new Vector3(-2.0f,0,0);
  var floor=Root("Workshop platform",Vector3.zero);
  Box(floor.transform,"Base",new Vector3(0,-.23f,0),new Vector3(8.7f,.22f,3.55f),slate);
  Box(floor.transform,"Center divider",new Vector3(0,-.105f,0),new Vector3(.035f,.025f,3.28f),neutral);
  var station=Root("Reference materials",new Vector3(2.0f,0,0));
  Box(station.transform,"Sample base",new Vector3(0,.04f,0),new Vector3(3.0f,.16f,1.85f),slate);
  Box(station.transform,"Teal sample",new Vector3(-.84f,.72f,.02f),new Vector3(.92f,1.20f,.92f),teal);
  Ball(station.transform,"Amber sample",new Vector3(.68f,.78f,.05f),1.20f,amber);
  Box(station.transform,"Neutral sample plinth",new Vector3(0,.12f,-.85f),new Vector3(2.7f,.18f,.18f),neutral);
  var cameraObject=Root("ReferenceCamera",new Vector3(0,5.6f,-11f));var cam=cameraObject.AddComponent<Camera>();
  cam.transform.LookAt(new Vector3(0,1.5f,0));cam.orthographic=true;cam.orthographicSize=3.08f;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=C("#15202D");cam.nearClipPlane=.1f;cam.farClipPlane=50;
  cameraObject.tag="MainCamera";
  var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");Check(font!=null&&font.material!=null,"native built-in text font");
  var labels=Root("Reference labels",Vector3.zero);var rot=cam.transform.rotation;
  Label(labels.transform,"Title","PREFLIGHT WORKSHOP",new Vector3(0,3.73f,0),.065f,font,rot,C("#EAF3F5"));
  Label(labels.transform,"Animator title","01  ANIMATOR REFERENCE",new Vector3(-2,3.22f,-.45f),.040f,font,rot,C("#8FE2D3"));
  Label(labels.transform,"Material title","02  MATERIAL REFERENCE",new Vector3(2,2.1f,-.15f),.040f,font,rot,C("#F2CD92"));
  Label(labels.transform,"Animator instruction","Ready = false  /  true",new Vector3(-2,-.12f,-1.47f),.035f,font,rot,C("#EAF3F5"));
  Label(labels.transform,"Material instruction","Inspect saved shader references",new Vector3(2,-.12f,-1.47f),.035f,font,rot,C("#EAF3F5"));
  NewPath(ScenePath);Check(EditorSceneManager.SaveScene(scene,ScenePath),"save original native reference scene");
  var ra=HprAnimatorContractAudit.ScanController(c,AssetDatabase.GetAssetPath(c));
  var rr=HprRenderReadinessScanner.Scan(Demo);
  Check(!ra.incomplete&&ra.transitionsChecked==2&&ra.definiteFindings==0&&ra.findings.Count==0,"valid reference controller audit");
  Check(rr.status=="CLEAR_WITH_LIMITS"&&rr.definiteFailures==0&&rr.findings.Count==0&&rr.materialSubassetsInspected==4&&rr.prefabPathsInspected==1,"actual reference material and prefab audit "+rr.status);
  Check(!scene.isDirty&&scene.GetRootGameObjects().Length==5,"actual nonempty saved reference scene");
  Write("author-animator.json",JsonUtility.ToJson(ra,true));Write("author-rendering.json",JsonUtility.ToJson(rr,true));Write("author-result.txt","HPR_WORKSHOP_DEMO_AUTHOR_PASS");
 }
 public static void Export()
 {
  Guard();Check(File.Exists(ScenePath)&&!string.IsNullOrEmpty(Archive)&&!File.Exists(Archive),"new exact native package");
  AssetDatabase.ExportPackage(Vendor,Archive,ExportPackageOptions.Recurse);
  Check(File.Exists(Archive)&&new FileInfo(Archive).Length>2000,"actual native archive");
  Write("export-result.txt","HPR_WORKSHOP_DEMO_NATIVE_EXPORT_PASS");
 }
}
#endif
