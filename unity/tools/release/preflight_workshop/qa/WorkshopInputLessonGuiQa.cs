#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using HPR.PreflightWorkshop;
[InitializeOnLoad]
public static class WorkshopInputLessonGuiQa {
 const string Key="HPR.PrivateInputLessonGui",Name="GuiInputCase",Sentinel="Assets/UnrelatedInputSentinel.cs";
 static string Out=>Environment.GetEnvironmentVariable("HPR_INPUT_LESSON_OUT");
 static string Root=>HprWorkshop.InputFolder(Name);
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static HprWorkshopInputLessonWindow w;
 static WorkshopInputLessonGuiQa(){if(SessionState.GetBool(Key,false)&&!string.IsNullOrEmpty(Out))EditorApplication.update+=Tick;}
 static int Stage{get=>SessionState.GetInt(Key+".stage",0);set=>SessionState.SetInt(Key+".stage",value);}
 static bool Stable=>!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&!EditorApplication.isPlayingOrWillChangePlaymode;
 static bool Has(string n)=>File.Exists(Path.Combine(Out,n));
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string n,string s){using(var f=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))f.WriteLine(s);}
 static void Guard(){Check(!Application.isBatchMode&&Application.dataPath==Out+"/project/Assets","isolated graphical buyer");}
 static string Hash(string p){using(var h=SHA256.Create())using(var f=File.OpenRead(p))return Convert.ToBase64String(h.ComputeHash(f));}
 static string[] OriginalHashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
 .Where(x=>!x.StartsWith(Root+"/",StringComparison.Ordinal)&&x!=Root+".meta")
 .Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/ProjectSettings.asset","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset","ProjectSettings/EditorSettings.asset"})
 .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>p+"="+Hash(p)).ToArray();
 static void Unchanged(){Check(File.ReadAllLines(Path.Combine(Out,"original-before.sha256")).SequenceEqual(OriginalHashes()),"all saved originals and checked settings unchanged");}
 static HprWorkshopInputLessonWindow Window(){
  if(w!=null)return w;
  w=Resources.FindObjectsOfTypeAll<HprWorkshopInputLessonWindow>().FirstOrDefault();
  if(w==null){HprWorkshopInputLessonWindow.Open();w=EditorWindow.GetWindow<HprWorkshopInputLessonWindow>();}
  return w;
 }
 static X Get<X>(string name)=>(X)typeof(HprWorkshopInputLessonWindow).GetField(name,Flags).GetValue(Window());
 static void Set(string name,object value)=>typeof(HprWorkshopInputLessonWindow).GetField(name,Flags).SetValue(Window(),value);
 static void Show(){Window().position=new Rect(60,55,1400,850);Window().Focus();Window().Repaint();}
 static void SentinelSelect()=>Selection.activeObject=AssetDatabase.LoadAssetAtPath<MonoScript>(Sentinel);
 static string Selected()=>Selection.activeObject==null?"":AssetDatabase.GetAssetPath(Selection.activeObject);
 static bool Compiled(){
  var a=AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x=>x.GetName().Name=="Assembly-CSharp");
  if(a==null)return false;
  return a.GetTypes().Count(t=>t.Namespace!=null&&t.Namespace.StartsWith("HPR.PreflightWorkshop.Generated.N",StringComparison.Ordinal)&&
     (t.Name=="Guarded"||t.Name=="Unguarded")&&t.GetMethod("NeverCalled",BindingFlags.Static|BindingFlags.NonPublic)!=null)==2;
 }
 public static void Run(){try{
  Guard();Check(Stable&&!Directory.Exists(Root)&&!File.Exists(Root+".meta")&&!SessionState.GetBool(Key,false),"fresh GUI exercise");
  HprWorkshopInputLessonWindow.Open();Set("suffix",Name);Show();
  Write("original-before.sha256",string.Join("\n",OriginalHashes()));
  SessionState.SetString(Key+".deadline",DateTime.UtcNow.AddMinutes(8).ToString("O"));SessionState.SetBool(Key,true);Stage=0;
  EditorApplication.update-=Tick;EditorApplication.update+=Tick;
 }catch(Exception e){Fail(e);}}
 static void Tick(){try{
  Guard();Check(DateTime.UtcNow<DateTime.Parse(SessionState.GetString(Key+".deadline",""),null,System.Globalization.DateTimeStyles.RoundtripKind),"actual graphical timeout");
  if(!Stable)return;
  if(Stage==0){Show();Write("ready.txt","Fresh actual input lesson window.");Stage=1;return;}
  if(Stage==1&&Has("cancel-sent.txt")){
   Check(!Directory.Exists(Root)&&!File.Exists(Root+".meta"),"actual Cancel creates nothing");Unchanged();Show();Write("cancel-ready.txt","Actual confirmation canceled, no source created.");Stage=2;return;
  }
  if(Stage==2&&Has("confirm-sent.txt")&&Directory.Exists(Root)&&Compiled()){
   Check(Get<string>("suffix")==Name,"selected lesson name survived actual script compilation");
   var r=HprWorkshop.ReviewInputLesson(Name);
   Check(!r.incomplete&&r.expectedCasesObserved,"actual created and compiled pair: "+r.reason);
   Unchanged();Show();Write("compiled-ready.txt","Two new source classes compiled; same name retained.");Stage=3;return;
  }
  if(Stage==3&&Has("review-sent.txt")&&Get<InputLessonResult>("last")!=null){
   var r=Get<InputLessonResult>("last");
   Check(!r.incomplete&&r.expectedCasesObserved&&r.unguardedFindings==1&&r.guardedFindings==0&&r.report.definiteRisks>=2&&!Get<bool>("stale"),"actual GUI review result and unrelated finding");
   Unchanged();Write("review.json",JsonUtility.ToJson(r,true));SentinelSelect();Show();Write("review-ready.txt","Actual GUI shows one versus zero plus full project risk count.");Stage=4;return;
  }
  if(Stage==4&&Has("select-unguarded-sent.txt")&&Selected()==Root+"/Unguarded.cs"){
   Unchanged();Write("unguarded-selected.txt",AssetDatabase.AssetPathToGUID(Selected()));SentinelSelect();Show();Write("unguarded-ready.txt","Actual unguarded source selection verified.");Stage=5;return;
  }
  if(Stage==5&&Has("select-guarded-sent.txt")&&Selected()==Root+"/Guarded.cs"){
   Unchanged();Write("guarded-selected.txt",AssetDatabase.AssetPathToGUID(Selected()));Show();Write("final-ready.txt","Actual guarded source selection verified.");Stage=6;return;
  }
  if(Stage==6&&Has("finish.go")){
   Unchanged();Write("original-after.sha256",string.Join("\n",OriginalHashes()));
   Write("result.txt","HPR_WORKSHOP_INPUT_LESSON_GUI_PASS");
   SessionState.EraseBool(Key);SessionState.EraseInt(Key+".stage");SessionState.EraseString(Key+".deadline");
   EditorApplication.update-=Tick;EditorApplication.Exit(0);
  }
 }catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError("HPR_WORKSHOP_INPUT_LESSON_GUI_FAIL "+e);try{Write("failure.txt",e.ToString());}catch{}SessionState.EraseBool(Key);EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
