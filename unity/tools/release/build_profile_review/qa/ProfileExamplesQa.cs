#if UNITY_EDITOR && UNITY_6000_1_OR_NEWER
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;
using HPR.BuildProfileReview;

// Private native example author/verification; this script is not exported.
public static class ProfileExamplesQa
{
 const string Root="Assets/HPRBuildProfileReviewExamples";
 static string Out=>Environment.GetEnvironmentVariable("HPR_BUILD_REVIEW_OUT");
 static string Archive=>Environment.GetEnvironmentVariable("HPR_PROFILE_EXAMPLE_ARCHIVE");
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string n,string s){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))w.WriteLine(s);}
 static void Guard(){Check(Application.isBatchMode&&Application.dataPath==Out+"/project/Assets","isolated evaluation project");}
 static string Hash(string p){using(var f=File.OpenRead(p))using(var h=SHA256.Create())return Convert.ToBase64String(h.ComputeHash(f));}
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
 .Concat(Directory.GetFiles("Packages","*",SearchOption.AllDirectories))
 .Concat(new[]{"ProjectSettings/ProjectSettings.asset","ProjectSettings/EditorBuildSettings.asset","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset","ProjectSettings/EditorSettings.asset"}.Where(File.Exists))
 .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>p+"="+Hash(p)).ToArray();
 static string Active()=>AssetDatabase.GetAssetPath(BuildProfile.GetActiveBuildProfile());
 static void Text(string name,string message,float y,int size,Font font)
 {
  var go=new GameObject(name);go.transform.position=new Vector3(0,y,0);
  var text=go.AddComponent<TextMesh>();text.font=font;text.text=message;text.fontSize=size;
  text.characterSize=.105f;text.anchor=TextAnchor.MiddleCenter;text.alignment=TextAlignment.Center;
  text.color=Color.white;go.GetComponent<MeshRenderer>().sharedMaterial=font.material;
 }
 static string Scene(string name,string title,string subtitle,Color color)
 {
  var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var go=new GameObject("Example Camera");var cam=go.AddComponent<Camera>();go.tag="MainCamera";
  go.transform.position=new Vector3(0,0,-10);cam.clearFlags=CameraClearFlags.SolidColor;
  cam.backgroundColor=color;cam.orthographic=true;cam.orthographicSize=4.5f;cam.nearClipPlane=.1f;cam.farClipPlane=50;
  var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");Check(font!=null,"native builtin font");
  Text("Scene title",title,.75f,64,font);Text("Scene caption",subtitle,-.65f,28,font);
  string path=Root+"/"+name+".unity";
  Check(EditorSceneManager.SaveScene(scene,path),"native scene saved");return path;
 }
 static BuildProfile Profile(string name,EditorBuildSettingsScene[] scenes,string[] symbols)
 {
  // Reflection is confined to this private author, never shipped.
  var factory=typeof(BuildProfile).GetMethod("CreateInstance",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,
   null,new[]{typeof(BuildTarget),typeof(StandaloneBuildSubtarget)},null);
  Check(factory!=null,"native profile factory");
  var p=(BuildProfile)factory.Invoke(null,new object[]{BuildTarget.StandaloneLinux64,StandaloneBuildSubtarget.Player});
  Check(p!=null,"profile created");p.name=name;p.overrideGlobalScenes=true;p.scenes=scenes;p.scriptingDefines=symbols;
  AssetDatabase.CreateAsset(p,Root+"/"+name+".asset");return p;
 }
 static EditorBuildSettingsScene Row(string p,bool enabled)=>new EditorBuildSettingsScene(p,enabled);
 static BuildProfile Load(string name)=>AssetDatabase.LoadAssetAtPath<BuildProfile>(Root+"/"+name+".asset");
 public static void Author()
 {
  Guard();Check(!Directory.Exists(Root)&&!File.Exists(Archive),"new private sample only");
  Check(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline==null,"Built-in author");
  Directory.CreateDirectory(Root);AssetDatabase.Refresh();
  var boot=Scene("ReleaseBoot","RELEASE BOOT","First enabled scene in the Release example",new Color(.06f,.20f,.34f));
  var level=Scene("DemoStart","DEMO START","First enabled scene in the Demo example",new Color(.36f,.15f,.05f));
  var optional=Scene("OptionalDiagnostics","OPTIONAL DIAGNOSTICS","Declared but disabled in both example profiles",new Color(.20f,.10f,.32f));
  Profile("ReleaseExample",new[]{Row(boot,true),Row(optional,false),Row(level,true)},new[]{"FEATURE_SHARED","RELEASE_BUILD"});
  Profile("DemoExample",new[]{Row(level,true),Row(optional,false),Row(boot,true)},new[]{"FEATURE_SHARED","DEMO_BUILD"});
  Profile("DisabledOrderExample",new[]{Row(boot,true),Row(level,true),Row(optional,false)},new[]{"FEATURE_SHARED","RELEASE_BUILD"});
  File.WriteAllText(Root+"/README.md","Private Build Profile Review 0.1.0 examples. Import only into a fresh disposable Unity 6000.6.8f1 Built-in evaluation project after the exact private vendor package. These three explicit Linux standalone profile overrides are independent of the global scene list. Open Tools > HPR > Build Profile Review; select ReleaseExample and DemoExample, then Compare. Expect two changed scene indices, two changed declared positions, and two explicit symbol differences. Select DisabledOrderExample instead: expect zero enabled scene changes and symbol changes, two declared positions. The three native scenes show their role labels; open a scene and inspect its Camera/Game view. Symbols illustrate declared configuration, not runtime feature toggles. No activation, Player build, project settings change or commercial grant. Other platforms/editors untested.");
  File.WriteAllText(Root+"/LICENSE.md","Copyright (c) Multiverse. All rights reserved. Private engineering evaluation only. No public submission, resale, redistribution or commercial grant without separate authorization.");
  File.WriteAllText(Root+"/ThirdPartyNotices.md","Original sample scenes and profiles created with OpenAI ChatGPT assistance using native Unity Editor APIs and the built-in Unity font. No external art, scripts, plugins or binary assets. Unity resources remain subject to their own terms.");
  AssetDatabase.SaveAssets();AssetDatabase.Refresh();
  AssetDatabase.ExportPackage(Root,Archive,ExportPackageOptions.Recurse);
  Check(File.Exists(Archive)&&new FileInfo(Archive).Length>1000,"native sample archive");
  Write("author-result.txt","HPR_PROFILE_NATIVE_EXAMPLES_EXPORT_PASS");
 }
 static void RenderScene(string scene,string title,string filename)
 {
  var s=EditorSceneManager.OpenScene(Root+"/"+scene+".unity",OpenSceneMode.Single);
  Check(s.IsValid()&&!s.isDirty,"sample scene saved");
  var cam=UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Single();
  var labels=UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None);
  Check(labels.Length==2&&labels.Any(x=>x.text==title)&&labels.All(x=>x.font!=null),"actual native scene labels");
  var rt=RenderTexture.GetTemporary(960,540,24,RenderTextureFormat.ARGB32);
  var tex=new Texture2D(960,540,TextureFormat.RGB24,false);
  var old=RenderTexture.active;var previous=cam.targetTexture;
  try{
   cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
   tex.ReadPixels(new Rect(0,0,960,540),0,0);tex.Apply();
   var pixels=tex.GetPixels32();var background=pixels[0];
   int different=pixels.Count(c=>Math.Abs(c.r-background.r)+Math.Abs(c.g-background.g)+Math.Abs(c.b-background.b)>90);
   Check(different>250&&different<pixels.Length/2,"native rendered title must differ from background");
   File.WriteAllBytes(Path.Combine(Out,filename),tex.EncodeToPNG());
  }finally{cam.targetTexture=previous;RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(tex);}
 }
 public static void Verify()
 {
  Guard();Check(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline==null,"Built-in buyer");
  var active=Active();var before=Hashes();
  var a=Load("ReleaseExample");var b=Load("DemoExample");var c=Load("DisabledOrderExample");
  Check(a!=null&&b!=null&&c!=null&&a.overrideGlobalScenes&&b.overrideGlobalScenes&&c.overrideGlobalScenes,"three actual saved override profiles");
  var r=ProfileReview.Compare(a,b);var moved=ProfileReview.Compare(a,c);
  Check(r.Reference.Scenes.First==Root+"/ReleaseBoot.unity"&&r.Compared.Scenes.First==Root+"/DemoStart.unity","correct launch scenes");
  Check(r.SceneChanges==2&&r.SceneWarnings==0&&r.Declared.Positions.Count==2&&r.SymbolChanges==2,"exact Release/Demo comparison");
  Check(moved.SceneChanges==0&&moved.SceneWarnings==0&&moved.Declared.Positions.Count==2&&moved.SymbolChanges==0,"exact disabled-only comparison");
  Check(before.SequenceEqual(Hashes())&&Active()==active,"read-only comparison");
  Write("release-demo.txt",r.Report);Write("disabled-order.txt",moved.Report);
  RenderScene("ReleaseBoot","RELEASE BOOT","release-boot.png");
  RenderScene("DemoStart","DEMO START","demo-start.png");
  RenderScene("OptionalDiagnostics","OPTIONAL DIAGNOSTICS","optional-diagnostics.png");
  Check(before.SequenceEqual(Hashes())&&Active()==active,"all saved files unchanged after preview");
  Write("before.sha256",string.Join("\n",before));Write("after.sha256",string.Join("\n",Hashes()));
  Write("result.txt","HPR_PROFILE_NATIVE_EXAMPLES_IMPORT_AND_COMPARE_PASS");
 }
}
#endif
