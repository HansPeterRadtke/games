#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using HPR.TimelineSignalContract;
public static class TimelineGuiQa {
 static string Out=>Environment.GetEnvironmentVariable("HPR_TIMELINE_OUT");
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static HprTimelineSignalContractWindow w;
 static int stage;static double deadline;static string[] before;
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string n,string s){using(var f=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))f.WriteLine(s);}
 static bool Has(string n)=>File.Exists(Path.Combine(Out,n));
 static SignalContractReport Report=>(SignalContractReport)typeof(HprTimelineSignalContractWindow).GetField("report",Flags).GetValue(w);
 static string Hash(string p){using(var h=SHA256.Create())using(var f=File.OpenRead(p))return Convert.ToBase64String(h.ComputeHash(f));}
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
 .Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/ProjectSettings.asset"})
 .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>p+"="+Hash(p)).ToArray();
 static void Guard(){Check(!Application.isBatchMode&&Application.dataPath==Out+"/project/Assets","isolated graphical buyer");}
 static void Unchanged(){Check(before.SequenceEqual(Hashes()),"saved files unchanged");}
 static void Show(){w.Focus();w.Repaint();}
 public static void Run(){
  try{
   Guard();Check(!EditorApplication.isCompiling&&!EditorApplication.isUpdating,"stable editor");
   w=EditorWindow.GetWindow<HprTimelineSignalContractWindow>("HPR Timeline Signal Contract");w.position=new Rect(60,55,1480,1000);Show();
   before=Hashes();Write("before.sha256",string.Join("\n",before));
   deadline=EditorApplication.timeSinceStartup+360;stage=0;EditorApplication.update+=Tick;
  }catch(Exception e){Finish(9,e.ToString());}
 }
 static void Tick(){
  try{
   Guard();Check(EditorApplication.timeSinceStartup<deadline,"native GUI timeout");
   if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
   if(stage==0){Show();Write("ready.txt","Actual native auditor open");stage=1;return;}
   if(stage==1&&Has("scan-sent.txt")&&Report!=null){
    var r=Report;Check(r.schema=="HPR_TIMELINE_SIGNAL_CONTRACT_V4"&&r.coverageComplete&&r.status=="REVIEW_REQUIRED"&&r.issueCount==7&&r.emittersInspected==10&&r.directorsInspected==9,"actual graphical full saved scan");
    Check(r.findings.All(x=>x.directorOrdinal>0&&!string.IsNullOrEmpty(x.trackId)),"display exact identities");
    Unchanged();Write("report.json",JsonUtility.ToJson(r,true));
    Selection.activeObject=null;Show();Write("scan-ready.txt","Actual scan button reports 7 findings for 10 emitters.");stage=2;return;
   }
   if(stage==2&&Has("select-sent.txt")&&Selection.activeObject!=null){
    Check(AssetDatabase.GetAssetPath(Selection.activeObject)==Report.findings[0].prefabPath,"actual first finding selected exact prefab");
    Unchanged();Write("selected.txt",AssetDatabase.GetAssetPath(Selection.activeObject));Show();Write("selected-ready.txt","Actual select button selected first finding prefab.");stage=3;return;
   }
   if(stage==3&&Has("finish.go")){
    // Exercise the real private export method; the native file chooser is not
    // claimed tested. No buyer script or actual fixture is mutated.
    var export=typeof(HprTimelineSignalContractWindow).GetMethod("ExportCreateOnly",BindingFlags.Static|BindingFlags.NonPublic);
    var path=Path.Combine(Out,"external-report.json");
    string payload=JsonUtility.ToJson(Report,true);
    Func<string,bool> call=p=>(bool)export.Invoke(null,new object[]{p,payload});
    Check(call(path)&&File.ReadAllText(path)==payload,"actual external JSON create-only");
    Check(!call(path)&&File.ReadAllText(path)==payload,"existing target preserved");
    var internalPath=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"forbidden.json");
    Check(!call(internalPath)&&!File.Exists(internalPath),"in-project target refused");
    Check(!call(Path.Combine(Out,"other.txt")),"non-JSON refused");
    Check(!call(Path.Combine(Out,"nonexistent-parent/report.json")),"missing directory refused");
    Check(!call(Path.Combine(Out,"linked-project/forbidden.json"))&&!File.Exists(internalPath),"linked project alias refused");
    Unchanged();Write("export-result.txt","HPR_NATIVE_TIMELINE_EXPORT_GUARDS_PASS");
    Finish(0,"");
   }
  }catch(Exception e){Finish(9,e.ToString());}
 }
 static void Finish(int code,string error){
  EditorApplication.update-=Tick;
  try{
   if(code==0){Unchanged();Write("after.sha256",string.Join("\n",Hashes()));Write("result.txt","HPR_NATIVE_TIMELINE_GUI_PASS");}
   else{Debug.LogError("HPR_NATIVE_TIMELINE_GUI_FAIL "+error);if(Directory.Exists(Out))Write("failure.txt",error);}
  }catch(Exception e){Debug.LogError(e);code=9;}
  EditorApplication.Exit(code);
 }
}
#endif
