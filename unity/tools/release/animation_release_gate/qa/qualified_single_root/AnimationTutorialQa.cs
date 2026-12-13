#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using HPR.AnimationReleaseGate;
using HPR.AnimationReleaseGate.Examples;
using Object=UnityEngine.Object;
public static class AnimationTutorialQa {
 const string Vendor="Assets/HPRAnimationReleaseGate",Root=Vendor+"/Examples",Copies="Assets/HprTutorialPracticeCopies",ScenePath=Root+"/AnimationGatePractice.unity";
 static readonly string[] Names={"BlueController","OrangeReceiver","GreenNested"};
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static string Out=>Environment.GetEnvironmentVariable("HPR_GATE_TUTORIAL_OUT");
 static HprAnimationReleaseGateWindow w;static EditorWindow game;static int stage;static double next,deadline;
 static string[] vendor,initial,copyBefore,copyAfter;
 static HprAnimationReleaseReport fault;
 static bool Stable=>!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&!EditorApplication.isPlayingOrWillChangePlaymode;
 static bool Signal(string n)=>File.Exists(Path.Combine(Out,n));
 static X Field<X>(string n)=>(X)typeof(HprAnimationReleaseGateWindow).GetField(n,Flags).GetValue(w);
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string n,string s){using(var f=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))f.WriteLine(s);}
 static string Hash(string p){using(var h=SHA256.Create())using(var f=File.OpenRead(p))return Convert.ToBase64String(h.ComputeHash(f));}
 static string[] Tree(string root)=>Directory.GetFiles(root,"*",SearchOption.AllDirectories).Concat(new[]{root+".meta"}).OrderBy(x=>x,StringComparer.Ordinal).Select(p=>p+"="+Hash(p)).ToArray();
 static string[] Originals()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories).Where(p=>!p.StartsWith(Copies+"/",StringComparison.Ordinal)&&p!=Copies+".meta").Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset","ProjectSettings/EditorSettings.asset"}).OrderBy(x=>x,StringComparer.Ordinal).Select(p=>p+"="+Hash(p)).ToArray();
 static void Unchanged(){Check(vendor.SequenceEqual(Tree(Vendor))&&initial.SequenceEqual(Originals())&&!SceneManager.GetActiveScene().isDirty,"original saved vendor and private project settings unchanged");}
 static AnimatorController Ctrl(string root)=>AssetDatabase.LoadAssetAtPath<AnimatorController>(root+"/ReadyController.controller");
 static AnimatorStateTransition Go(AnimatorController c)=>c.layers.Single().stateMachine.states.Single(x=>x.state.name=="Idle").state.transitions.Single(x=>x.destinationState.name=="Ready");
 static Animator Animated(GameObject g)=>g.GetComponentInChildren<Animator>(true);
 static void Change(string n,Action<GameObject> a){var p=Copies+"/"+n+".prefab";var g=PrefabUtility.LoadPrefabContents(p);try{a(g);Check(PrefabUtility.SaveAsPrefabAsset(g,p)!=null,"save exact disposable prefab "+n);}finally{PrefabUtility.UnloadPrefabContents(g);}}
 static void Clear(HprAnimationReleaseReport r,int count,string scope){Check(r!=null&&r.status=="CLEAR_WITH_LIMITS"&&r.eventScope=="Saved prefab event receivers under "+scope&&r.animator.controllersChecked==count&&r.animator.definiteFindings==0&&r.events.prefabsInspected==3&&r.events.animationEventsInspected==3&&r.events.failures==0&&r.events.reviews==0,"actual scoped clear scan");}
 static void Fault(HprAnimationReleaseReport r){Check(r!=null&&r.status=="ERRORS_FOUND"&&r.eventScope=="Saved prefab event receivers under "+Copies&&r.animator.controllersChecked==2&&r.animator.definiteFindings==1&&r.animator.findings.Single().rule=="UNSATISFIABLE_TRANSITION_CONDITIONS"&&r.animator.findings.Single().asset==Copies+"/ReadyController.controller","actual copied controller contradiction");
 Check(r.events.prefabsInspected==3&&r.events.animationEventsInspected==3&&r.events.failures==1&&r.events.reviews==2,"actual copied callback and review counts");
 Check(r.events.findings.Single(x=>x.code=="NO_RECEIVER_METHOD").prefabPath==Copies+"/OrangeReceiver.prefab"&&r.events.findings.Single(x=>x.code=="NO_RECEIVER_METHOD").functionName=="OnPracticePulse","actual missing callback");
 Check(r.events.findings.Single(x=>x.code=="ANIMATOR_DISABLED_SAVED").prefabPath==Copies+"/OrangeReceiver.prefab","actual disabled Animator");
 Check(r.events.findings.Single(x=>x.code=="ANIMATOR_INACTIVE_SAVED").animatorPath=="Active container/Animated child","actual nested inactive Animator");}
 static void Delay(int s){stage=s;next=EditorApplication.timeSinceStartup+.85;if(w!=null)w.Repaint();}
 static void SelectFolder(string path){typeof(HprAnimationReleaseGateWindow).GetField("selectedPrefabFolder",Flags).SetValue(w,AssetDatabase.LoadAssetAtPath<DefaultAsset>(path));Selection.activeObject=AssetDatabase.LoadAssetAtPath<DefaultAsset>(path);EditorGUIUtility.PingObject(Selection.activeObject);w.Focus();}
 static void NativeSceneImage(){
  var cam=GameObject.Find("PracticeCamera").GetComponent<Camera>();Check(cam!=null,"native saved camera");
  var rt=new RenderTexture(1280,720,24);var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);var old=RenderTexture.active;
  try{cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();File.WriteAllBytes(Path.Combine(Out,"scene-render.png"),tex.EncodeToPNG());}
  finally{cam.targetTexture=null;RenderTexture.active=old;Object.DestroyImmediate(tex);rt.Release();Object.DestroyImmediate(rt);}
 }
 public static void Run(){try{
  Check(!Application.isBatchMode&&Application.dataPath==Out+"/project/Assets"&&Stable&&!Directory.Exists(Copies)&&!File.Exists(Copies+".meta"),"exact private imported project");
  Check(GraphicsSettings.currentRenderPipeline==null,"actual Built-in");
  var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);Check(scene.isLoaded&&!scene.isDirty&&scene.GetRootGameObjects().Length==6,"actual original scene");
  Check(Go(Ctrl(Root)).conditions.Length==1&&Go(Ctrl(Root)).conditions[0].mode==AnimatorConditionMode.If,"valid original transition");
  NativeSceneImage();vendor=Tree(Vendor);initial=Originals();Write("original-before.sha256",string.Join("\n",initial));Write("vendor-before.sha256",string.Join("\n",vendor));
  // Native Game view, no new scene objects or runtime playback.
  game=EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));game.position=new Rect(60,55,1320,900);game.Show();game.Focus();game.Repaint();
  deadline=EditorApplication.timeSinceStartup+720;Delay(0);EditorApplication.update+=Tick;
 }catch(Exception e){Fail(e);}}
 static void Tick(){try{
  Check(EditorApplication.timeSinceStartup<deadline,"tutorial timeout");if(!Stable||EditorApplication.timeSinceStartup<next)return;
  if(stage==0){Unchanged();Write("scene-ready.txt","Real imported saved scene and native camera.");stage=1;return;}
  if(stage==1&&Signal("open-gate.go")){
   w=HprAnimationReleaseGateWindow.Open();w.position=new Rect(60,55,1500,1000);SelectFolder(Root);Delay(2);return;}
  if(stage==2){Write("clean-ready.txt","Original examples selected for actual combined audit.");stage=3;return;}
  if(stage==3&&Signal("clean-scan-sent.txt")&&Field<HprAnimationReleaseReport>("report")!=null){
   var r=Field<HprAnimationReleaseReport>("report");Clear(r,1,Root);Unchanged();Write("clean-original.json",JsonUtility.ToJson(r,true));Delay(4);return;}
  if(stage==4){Write("clean-scanned.txt","Original clear report.");stage=5;return;}
  if(stage==5&&Signal("make-copies.go")){
   Check(!Directory.Exists(Copies)&&!File.Exists(Copies+".meta"),"create-only copies");
   AssetDatabase.CreateFolder("Assets","HprTutorialPracticeCopies");
   Check(AssetDatabase.CopyAsset(Root+"/ReadyController.controller",Copies+"/ReadyController.controller"),"copy controller");
   foreach(string n in Names)Check(AssetDatabase.CopyAsset(Root+"/"+n+".prefab",Copies+"/"+n+".prefab"),"copy "+n);
   Change(Names[0],g=>Animated(g).runtimeAnimatorController=Ctrl(Copies));Unchanged();
   copyBefore=Tree(Copies);Write("copies-clean.sha256",string.Join("\n",copyBefore));
   SelectFolder(Copies);Delay(6);return;}
  if(stage==6){Write("copies-ready.txt","Four disposable copies created and blue copy assigned the copied controller.");stage=7;return;}
  if(stage==7&&Signal("copy-scan-sent.txt")){
   var r=Field<HprAnimationReleaseReport>("report");if(r==null||r.eventScope!="Saved prefab event receivers under "+Copies)return;
   Clear(r,2,Copies);Unchanged();Check(copyBefore.SequenceEqual(Tree(Copies)),"clean copies unchanged by scan");Write("clean-copies.json",JsonUtility.ToJson(r,true));Delay(8);return;}
  if(stage==8){Write("copies-scanned.txt","Clean copied-scope report, two controllers project-wide.");stage=9;return;}
  if(stage==9&&Signal("make-faults.go")){
   var c=Ctrl(Copies);var tr=Go(c);tr.AddCondition(AnimatorConditionMode.IfNot,0,"Ready");EditorUtility.SetDirty(tr);EditorUtility.SetDirty(c);AssetDatabase.SaveAssetIfDirty(c);
   Change(Names[1],g=>{var a=Animated(g);a.enabled=false;Object.DestroyImmediate(a.GetComponent<HprGatePracticeReceiver>());});
   Change(Names[2],g=>Animated(g).transform.parent.gameObject.SetActive(false));
   Unchanged();copyAfter=Tree(Copies);Check(copyBefore.Length==copyAfter.Length,"copy paths preserved");
   var changed=copyBefore.Zip(copyAfter,(a,b)=>a==b?null:a.Split('=')[0]).Where(x=>x!=null).OrderBy(x=>x).ToArray();
   Check(changed.SequenceEqual(new[]{Copies+"/GreenNested.prefab",Copies+"/OrangeReceiver.prefab",Copies+"/ReadyController.controller"}),"only exact three copied payloads changed");
   Write("copies-fault.sha256",string.Join("\n",copyAfter));
   var orange=Animated(AssetDatabase.LoadAssetAtPath<GameObject>(Copies+"/OrangeReceiver.prefab"));
   var green=Animated(AssetDatabase.LoadAssetAtPath<GameObject>(Copies+"/GreenNested.prefab"));
   Check(Go(c).conditions.Length==2&&Go(c).conditions.Any(x=>x.mode==AnimatorConditionMode.IfNot)&&!orange.enabled&&orange.GetComponent<HprGatePracticeReceiver>()==null&&!green.transform.parent.gameObject.activeSelf&&green.enabled,"actual saved fault states");
   Write("fault-state.txt","Copied transition: Ready=true AND Ready=false. Orange: Animator disabled, required receiver removed. Green: parent Active container inactive, child Animator enabled.");
   SelectFolder(Copies);Delay(10);return;}
  if(stage==10){Write("fault-ready.txt","Three intentional changes saved only in disposable copies.");stage=11;return;}
  if(stage==11&&Signal("fault-scan-sent.txt")){
   var r=Field<HprAnimationReleaseReport>("report");if(r==null||r.status!="ERRORS_FOUND")return;
   Fault(r);Unchanged();Check(copyAfter.SequenceEqual(Tree(Copies)),"fault scan read-only");fault=r;Write("fault-copies.json",JsonUtility.ToJson(r,true));Delay(12);return;}
  if(stage==12){Write("fault-scanned.txt","Actual combined finding output.");stage=13;return;}
  if(stage==13&&Signal("export-sent.txt")&&File.Exists(Path.Combine(Out,"buyer-report.json"))){
   Check(File.ReadAllText(Path.Combine(Out,"buyer-report.json"))==JsonUtility.ToJson(fault,true),"actual UI export exact full report");Unchanged();Check(copyAfter.SequenceEqual(Tree(Copies)),"export read-only");
   Write("export-ready.txt","Actual new external JSON file matches entire fault report.");Delay(14);return;}
  if(stage==14&&Signal("restore-copies.go")){
   // Restore only deliberately owned copies, via the native Editor delete.
   Check(copyAfter.SequenceEqual(Tree(Copies)),"exact owned fixture before deletion");
   Check(AssetDatabase.DeleteAsset(Copies)&&!Directory.Exists(Copies)&&!File.Exists(Copies+".meta"),"remove only disposable exercise folder");
   SelectFolder(Root);Unchanged();Delay(15);return;}
  if(stage==15){Write("restore-ready.txt","Only the isolated practice copies removed; originals remain unchanged.");stage=16;return;}
  if(stage==16&&Signal("final-scan-sent.txt")){
   var r=Field<HprAnimationReleaseReport>("report");if(r==null||r.eventScope!="Saved prefab event receivers under "+Root)return;
   Clear(r,1,Root);Unchanged();Write("final-report.json",JsonUtility.ToJson(r,true));Write("original-after.sha256",string.Join("\n",Originals()));Write("vendor-after.sha256",string.Join("\n",Tree(Vendor)));Delay(17);return;}
  if(stage==17){Write("final-ready.txt","Final actual saved clear scan.");stage=18;return;}
  if(stage==18&&Signal("finish.go")){Unchanged();Write("result.txt","HPR_ANIMATION_NATIVE_TUTORIAL_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);}
 }catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError("HPR_ANIMATION_NATIVE_TUTORIAL_FAIL "+e);try{Write("failure.txt",e.ToString());}catch{}EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
