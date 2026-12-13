#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
[InitializeOnLoad]
public static class ImportTutorialQa {
 const string Key="HPR.PrivateAnimationTutorialImport";
 const string Vendor="Assets/HPRAnimationReleaseGate";
 static string Out=>Environment.GetEnvironmentVariable("HPR_GATE_TUTORIAL_OUT");
 static string Archive=>Environment.GetEnvironmentVariable("HPR_GATE_TUTORIAL_ARCHIVE");
 static ImportTutorialQa(){if(SessionState.GetBool(Key,false)&&!string.IsNullOrEmpty(Out))EditorApplication.update+=Tick;}
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string n,string s){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))w.WriteLine(s);}
 static void Guard(){Check(!Application.isBatchMode&&Directory.Exists(Out)&&Application.dataPath==Out+"/project/Assets","isolated graphical buyer");}
 public static void Run(){try{
  Guard();Check(!Directory.Exists(Vendor)&&!File.Exists(Vendor+".meta"),"no installed vendor before actual import");
  Check(File.Exists(Archive)&&new FileInfo(Archive).Length==37574,"pinned native archive");
  Check(!SessionState.GetBool(Key,false),"fresh import session");
  SessionState.SetBool(Key,true);
  SessionState.SetString(Key+".deadline",DateTime.UtcNow.AddMinutes(6).ToString("O"));
  Write("import-ready.txt","Fresh private project, no vendor package present.");
  EditorApplication.update-=Tick;EditorApplication.update+=Tick;
 }catch(Exception e){Fail(e);}}
 static void Tick(){try{
  Guard();Check(DateTime.UtcNow<DateTime.Parse(SessionState.GetString(Key+".deadline",""),null,System.Globalization.DateTimeStyles.RoundtripKind),"actual import timeout");
  if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
  if(File.Exists(Path.Combine(Out,"begin-import.go"))&&!SessionState.GetBool(Key+".started",false)){
   SessionState.SetBool(Key+".started",true);
   Write("import-invoked.txt","Actual Unity interactive ImportPackage invoked for exact archive.");
   AssetDatabase.ImportPackage(Archive,true);return;
  }
  if(!SessionState.GetBool(Key+".started",false)||!Directory.Exists(Vendor))return;
  if(Directory.GetFiles(Vendor,"*",SearchOption.AllDirectories).Length!=50||!File.Exists(Vendor+".meta"))return;
  var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("HPR.AnimationReleaseGate.HprAnimationReleaseGateWindow",false)).FirstOrDefault(t=>t!=null);
  if(type==null)return;
  if(!File.Exists(Path.Combine(Out,"import-complete.txt"))){
   Selection.activeObject=AssetDatabase.LoadAssetAtPath<DefaultAsset>(Vendor);EditorGUIUtility.PingObject(Selection.activeObject);
   Write("import-complete.txt","51 vendor files and native editor type present after actual interactive import.");
  }
  if(File.Exists(Path.Combine(Out,"import-finish.go"))){
   SessionState.EraseBool(Key);SessionState.EraseBool(Key+".started");SessionState.EraseString(Key+".deadline");
   EditorApplication.update-=Tick;EditorApplication.Exit(0);
  }
 }catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError("HPR_GATE_TUTORIAL_IMPORT_FAIL "+e);try{Write("import-failure.txt",e.ToString());}catch{}SessionState.EraseBool(Key);EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
