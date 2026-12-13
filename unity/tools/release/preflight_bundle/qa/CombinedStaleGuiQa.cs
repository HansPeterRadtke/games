#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using HPR.PreflightWorkshop;
using HPR.ProjectPreflight;
public static class CombinedStaleGuiQa {
 const string Name="GuiCombined",Root="Assets/HPRPreflightWorkshop_GuiCombined",P=Root+"/Problem/Training.controller",Held="Assets/HprPrivateCombinedGuiHeld.controller",Sentinel="Assets/HprPrivateCombinedGuiSentinel.mat";
 static string Out=>Environment.GetEnvironmentVariable("HPR_COMBINED_IDENTITY_OUT");
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static HprProjectPreflightWindow w;static int stage;static double next,deadline;static string oldGuid,newGuid;static string[] baseline,replaced;
 static bool Stable=>!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&!EditorApplication.isPlayingOrWillChangePlaymode;
 static bool Sent(string n)=>File.Exists(Path.Combine(Out,n+"-sent.txt"));
 static X Get<X>(string name)=>(X)typeof(HprProjectPreflightWindow).GetField(name,Flags).GetValue(w);
 static void Set(string name,object value)=>typeof(HprProjectPreflightWindow).GetField(name,Flags).SetValue(w,value);
 static bool Current=>(bool)typeof(HprProjectPreflightWindow).GetProperty("CurrentAudit",Flags).GetValue(w);
 static string Selected()=>Selection.activeObject==null?"":AssetDatabase.GetAssetPath(Selection.activeObject);
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static void Write(string name,string text){using(var f=new StreamWriter(new FileStream(Path.Combine(Out,name),FileMode.CreateNew)))f.WriteLine(text);}
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories)
 .Concat(new[]{"Packages/manifest.json","Packages/packages-lock.json","ProjectSettings/GraphicsSettings.asset","ProjectSettings/QualitySettings.asset","ProjectSettings/EditorSettings.asset"})
 .OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+"="+Convert.ToBase64String(h.ComputeHash(f));}).ToArray();
 static void Delay(int s){stage=s;next=EditorApplication.timeSinceStartup+.7;w.Repaint();}
 static void Good(){var r=Get<HprProjectPreflightReport>("last");Check(r!=null&&r.animator.findings.Any(x=>x.asset==P&&x.rule=="UNSATISFIABLE_TRANSITION_CONDITIONS")&&Current,"actual combined current audit");Check(Get<System.Collections.Generic.Dictionary<string,string>>("savedNavigation").ContainsKey(P),"actual saved source identity");}
 public static void Run(){try{
  Check(!Application.isBatchMode&&Application.dataPath==Out+"/project/Assets"&&Stable&&!Directory.Exists(Root),"fresh private graphical buyer");
  var m=new Material(Shader.Find("Standard"));AssetDatabase.CreateAsset(m,Sentinel);AssetDatabase.SaveAssetIfDirty(m);Check(HprWorkshop.Create(Name)==Root,"actual teaching examples");
  baseline=Hashes();Write("before.sha256",string.Join("\n",baseline));
  HprProjectPreflightWindow.Open();w=EditorWindow.GetWindow<HprProjectPreflightWindow>();w.position=new Rect(60,55,1500,1050);w.Focus();
  Set("renderingFolder",AssetDatabase.LoadAssetAtPath<DefaultAsset>(Root+"/Problem"));Set("searchText",P);Set("categoryFilter",2);
  deadline=EditorApplication.timeSinceStartup+900;Delay(0);EditorApplication.update+=Tick;
 }catch(Exception e){Fail(e);}}
 static void Tick(){try{
  Check(EditorApplication.timeSinceStartup<deadline,"native GUI timeout");
  if(!Stable||EditorApplication.timeSinceStartup<next)return;
  if(stage==0){Write("ready.txt","Fresh combined window");stage=1;return;}
  if(stage==1&&Sent("scan")&&Current){Good();Check(baseline.SequenceEqual(Hashes()),"actual audit read-only");Write("first-report.json",JsonUtility.ToJson(Get<HprProjectPreflightReport>("last"),true));Delay(2);return;}
  if(stage==2){Write("scan-ready.txt","Current actual filtered finding");stage=3;return;}
  if(stage==3&&Sent("inspect")&&Get<object>("selectedGroup")!=null){Delay(4);return;}
  if(stage==4){Write("inspect-ready.txt","Actual finding detail");stage=5;return;}
  if(stage==5&&Sent("select")&&Selected()==P){
   Good();oldGuid=AssetDatabase.AssetPathToGUID(P);Check(baseline.SequenceEqual(Hashes()),"actual original selection read-only");Write("original-selected.txt",oldGuid);Delay(6);return;}
  if(stage==6){
   Check(!File.Exists(Held)&&AssetDatabase.MoveAsset(P,Held)==""&&AssetDatabase.CopyAsset(Held,P),"actual owned path replacement");AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
   newGuid=AssetDatabase.AssetPathToGUID(P);Check(newGuid!=oldGuid&&AssetDatabase.GUIDToAssetPath(oldGuid)==Held,"distinct actual replacement");
   Selection.activeObject=AssetDatabase.LoadMainAssetAtPath(Sentinel);replaced=Hashes();Write("replacement.sha256",string.Join("\n",replaced));Delay(7);return;}
  if(stage==7&&Get<bool>("historical")&&!Current){Write("stale-ready.txt","Actual project-change notification invalidated audit");stage=8;return;}
  if(stage==8&&Sent("stale-select")){Check(Selected()==Sentinel&&!Current&&replaced.SequenceEqual(Hashes()),"actual disabled stale selection refused");Write("stale-refused.txt","HPR_COMBINED_STALE_MOUSE_REFUSED");Delay(9);return;}
  if(stage==9){Write("rescan-ready.txt","Fresh audit required");stage=10;return;}
  if(stage==10&&Sent("rescan")&&Current){Good();Check(replaced.SequenceEqual(Hashes()),"actual re-audit read-only");Write("fresh-report.json",JsonUtility.ToJson(Get<HprProjectPreflightReport>("last"),true));Delay(11);return;}
  if(stage==11){Write("fresh-scan-ready.txt","Current new source identity");stage=12;return;}
  if(stage==12&&Sent("fresh-inspect")&&Get<object>("selectedGroup")!=null){Delay(13);return;}
  if(stage==13){Write("fresh-inspect-ready.txt","Fresh finding detail");stage=14;return;}
  if(stage==14&&Sent("fresh-select")&&Selected()==P){Good();Check(AssetDatabase.AssetPathToGUID(P)==newGuid&&replaced.SequenceEqual(Hashes()),"actual selected reviewed replacement");Write("replacement-selected.txt",newGuid);Delay(15);return;}
  if(stage==15){Write("finish-ready.txt","Fresh actual selection confirmed");stage=16;return;}
  if(stage==16&&File.Exists(Path.Combine(Out,"finish.go"))){Check(replaced.SequenceEqual(Hashes()),"only owned deliberate replacement changed saved bytes");Write("after.sha256",string.Join("\n",Hashes()));Write("result.txt","HPR_COMBINED_STALE_GUI_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);}
 }catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError("HPR_COMBINED_STALE_GUI_FAIL "+e);try{Write("failure.txt",e.ToString());}catch{}EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
