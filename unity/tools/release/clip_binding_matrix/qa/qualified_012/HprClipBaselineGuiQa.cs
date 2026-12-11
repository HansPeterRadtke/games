#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using HPR.ClipBindingMatrix;
using Object=UnityEngine.Object;
public static class HprClipBaselineGuiQa
{
 const string Root="Assets/HprPrivateBaselineGUI";
 const string ScopeRoot="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_dcc1d881f9d4fc7fa984/";
 static string Out=>Environment.GetEnvironmentVariable("HPR_MATRIX_OUT");
 static ClipBindingMatrixWindow w;static int stage;static double next,deadline;static string[] before,after;static string copied;static AnimationClip clip;
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static T Field<T>(string n)=>(T)typeof(ClipBindingMatrixWindow).GetField(n,Flags).GetValue(w);
 static void Set(string n,object v)=>typeof(ClipBindingMatrixWindow).GetField(n,Flags).SetValue(w,v);
 static void Write(string n,string s){using(var f=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))f.WriteLine(s);}
 static string[] Hashes()=>Directory.GetFiles(Root,"*",SearchOption.AllDirectories).Concat(new[]{Root+".meta","Packages/manifest.json"}).OrderBy(p=>p,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+" "+BitConverter.ToString(h.ComputeHash(f));}).ToArray();
 static GameObject Load(string n)=>AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/"+n+".prefab");
 static void Make(string n){var g=new GameObject(n);try{g.AddComponent<Animator>();var a=new GameObject("Arm");a.transform.SetParent(g.transform,false);var b=new GameObject("Tip");b.transform.SetParent(a.transform,false);b.AddComponent<HprMatrixFixtureComponent>();Check(PrefabUtility.SaveAsPrefabAsset(g,Root+"/"+n+".prefab")!=null,"fixture save");}finally{Object.DestroyImmediate(g);}}
 static void Delay(int n){stage=n;next=EditorApplication.timeSinceStartup+.85;w.Repaint();}
 static void Fail(Exception e){Debug.LogError("HPR_CLIP_BASELINE_GUI_FAIL "+e);EditorApplication.update-=Tick;EditorApplication.Exit(9);}
 public static void Open()
 {try{
  Check(!Application.isBatchMode&&Application.dataPath.StartsWith(ScopeRoot,StringComparison.Ordinal)&&Directory.Exists(Out)&&Out.StartsWith(ScopeRoot,StringComparison.Ordinal),"exact private scope");
  Check(!AssetDatabase.IsValidFolder(Root),"create-only fixture root");AssetDatabase.CreateFolder("Assets","HprPrivateBaselineGUI");Make("First");Make("Second");clip=new AnimationClip{name="Shared"};clip.SetCurve("Arm/Tip",typeof(HprMatrixFixtureComponent),"amount",AnimationCurve.Linear(0,0,1,1));AssetDatabase.CreateAsset(clip,Root+"/Shared.anim");AssetDatabase.SaveAssets();
  clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(Root+"/Shared.anim");w=ClipBindingMatrixWindow.Open();w.position=new Rect(60,55,1320,1060);w.Focus();Set("clip",clip);Set("prefabs",new List<GameObject>{Load("First"),Load("Second")});before=Hashes();EditorGUIUtility.systemCopyBuffer="HPR_PRIVATE_CLIPBOARD_SENTINEL";deadline=EditorApplication.timeSinceStartup+420;Delay(0);EditorApplication.update+=Tick;
 }catch(Exception e){Fail(e);}}
 static void Tick()
 {try{
  Check(EditorApplication.timeSinceStartup<deadline,"GUI deadline");if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
  if(stage==0){Write("ready.txt","Saved two-root fixture ready");stage=1;return;}
  if(stage==1&&Field<MatrixReport>("report")!=null){var r=Field<MatrixReport>("report");Check(r.resolved==2&&r.missing==0&&r.rows.Count==1&&r.snapshot!=null&&before.SequenceEqual(Hashes()),"actual initial scan");Write("initial.json",JsonUtility.ToJson(r,true));Delay(2);return;}
  if(stage==2){Write("scan-ready.txt","Actual initial inspection passed");stage=3;return;}
  if(stage==3&&Field<bool>("baselinePanel")){Delay(4);return;}
  if(stage==4){Write("panel-ready.txt","Actual foldout expanded");stage=5;return;}
  if(stage==5&&Field<BindingSnapshot>("baseline")!=null){Check(Field<BindingComparison>("comparison").Comparable&&Field<BindingComparison>("comparison").Count==0,"capture baseline");Delay(6);return;}
  if(stage==6){Write("capture-ready.txt","Actual capture passed");stage=7;return;}
  if(stage==7&&EditorGUIUtility.systemCopyBuffer!="HPR_PRIVATE_CLIPBOARD_SENTINEL"){copied=EditorGUIUtility.systemCopyBuffer;Check(copied==BindingSnapshots.Write(Field<BindingSnapshot>("baseline")),"exact clipboard text");Write("baseline.txt",copied);Delay(8);return;}
  if(stage==8){Write("copy-ready.txt","Actual clipboard copy passed");stage=9;return;}
  if(stage==9&&Field<BindingSnapshot>("baseline")==null){Check(Field<BindingComparison>("comparison")==null,"clear comparison");Delay(10);return;}
  if(stage==10){Write("clear-ready.txt","Actual clear passed");stage=11;return;}
  if(stage==11&&Field<BindingSnapshot>("baseline")!=null){Check(BindingSnapshots.Write(Field<BindingSnapshot>("baseline"))==copied,"paste restores exact baseline");Delay(12);return;}
  if(stage==12){Write("paste-ready.txt","Actual valid paste passed");EditorGUIUtility.systemCopyBuffer="malformed-private-baseline";stage=13;return;}
  if(stage==13&&Field<string>("baselineNotice").StartsWith("Paste refused",StringComparison.Ordinal)){Check(BindingSnapshots.Write(Field<BindingSnapshot>("baseline"))==copied&&before.SequenceEqual(Hashes()),"invalid paste preserves baseline and assets");Delay(14);return;}
  if(stage==14){Write("invalid-ready.txt","Actual malformed paste refused");stage=15;return;}
  if(stage==15&&File.Exists(Path.Combine(Out,"change.go"))){
   Check(before.SequenceEqual(Hashes()),"before deliberate edit");var path=Root+"/First.prefab";var g=PrefabUtility.LoadPrefabContents(path);try{g.transform.Find("Arm").name="Renamed";Check(PrefabUtility.SaveAsPrefabAsset(g,path)!=null,"deliberate private rename");}finally{PrefabUtility.UnloadPrefabContents(g);}AssetDatabase.SaveAssets();after=Hashes();Check(before.Length==after.Length&&before.Zip(after,(a,b)=>a==b).Count(x=>!x)==1,"only intended prefab changed");
   Set("prefabs",new List<GameObject>{Load("Second"),Load("First")});Set("report",null);Set("comparison",null);Write("before-sha.txt",string.Join("\n",before));Write("after-deliberate-sha.txt",string.Join("\n",after));Delay(16);return;}
  if(stage==16){Write("change-ready.txt","Private saved rename, reversed root order; ready to inspect");stage=17;return;}
  if(stage==17&&Field<MatrixReport>("report")!=null){var d=Field<BindingComparison>("comparison");Check(d!=null&&d.Comparable&&d.Count==1&&d.CountChange("RESOLUTION_LOST")==1&&d.At(0).Root.Path==Root+"/First.prefab"&&d.At(0).Before=="RESOLVED"&&d.At(0).After=="PATH_MISSING"&&after.SequenceEqual(Hashes()),"actual changed root comparison");Write("changed.json",JsonUtility.ToJson(Field<MatrixReport>("report"),true));Delay(18);return;}
  if(stage==18){Write("compare-ready.txt","One exact resolution-loss cell");stage=19;return;}
  if(stage==19&&Field<bool>("showComparison")){Check(after.SequenceEqual(Hashes()),"changed-cell view read-only");Delay(20);return;}
  if(stage==20){Write("detail-ready.txt","Actual changed-cell view passed");stage=21;return;}
  if(stage==21&&File.Exists(Path.Combine(Out,"finish.go"))){Check(after.SequenceEqual(Hashes()),"final read-only check");Write("final-sha.txt",string.Join("\n",Hashes()));Write("result.txt","HPR_CLIP_BASELINE_GUI_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);}
 }catch(Exception e){Fail(e);}}
}
#endif
