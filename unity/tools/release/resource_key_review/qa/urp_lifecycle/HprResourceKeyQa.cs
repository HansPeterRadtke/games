#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine.Rendering;
using UnityEngine;
using HPR.ResourceKeyReview;
using Object=UnityEngine.Object;

public static class HprResourceKeyQa
{
 const string Scope="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_8fd81a47730e90f4449e/";
 const string Root="Assets/HprPrivateResourceKeyQA",A=Root+"/A",B=Root+"/B";
 const string Vendor="Assets/HPRResourceKeyReview",Session="HPR.ResourceKeyReview.baseline.v1";
 static string Out=>Environment.GetEnvironmentVariable("HPR_KEY_OUT");
 static int checks;
 static void Check(bool v,string m){checks++;if(!v)throw new InvalidOperationException(m);}
 static void Guard(bool batch){Check(Application.isBatchMode==batch&&Application.dataPath.StartsWith(Scope,StringComparison.Ordinal)&&Directory.Exists(Out)&&Out.StartsWith(Scope,StringComparison.Ordinal),"exact private receipt scope");}
 static void Write(string name,string text){using(var w=new StreamWriter(new FileStream(Path.Combine(Out,name),FileMode.CreateNew)))w.WriteLine(text);}
 static void Text(string path,string value){Check(!File.Exists(path),"create-only fixture "+path);Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,value);}
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories).OrderBy(x=>x,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+" "+BitConverter.ToString(h.ComputeHash(f));}).Concat(new[]{"Packages/manifest.json "+Convert.ToBase64String(File.ReadAllBytes("Packages/manifest.json"))}).ToArray();
 static void Move(string old,string next){Check(File.Exists(old)&&!File.Exists(next),"exact owned move");Check(AssetDatabase.MoveAsset(old,next)=="","native move "+old);}
 static void Build(){
  Check(!Directory.Exists(Root),"fresh owned fixture");
  Text(A+"/Resources/Items/Unique.txt","first unique");
  Text(B+"/Resources/Other/Unique.txt","second unique");
  Text(A+"/Resources/Stable.txt","stable");
  Text(A+"/Resources/Move.txt","move");
  Text(A+"/Resources/Swap.txt","original");
  Text(A+"/Resources/Shared.txt","shared text");
  AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
 }
 static KeyInventory Initial(){
  var before=Hashes();var x=HprResourceKeys.Scan();Check(x.status=="CLEAR_WITH_LIMITS"&&x.assets.Count==6&&x.findings.Count==0,"exact six clear file-level candidates "+x.status+" "+x.reason+" "+x.assets.Count);
  var unique=Resources.Load<TextAsset>("items/unique");Check(unique!=null&&unique.text=="first unique"&&AssetDatabase.GetAssetPath(unique)==A+"/Resources/Items/Unique.txt","actual case-insensitive unique runtime API lookup in Editor");
  var other=Resources.Load<TextAsset>("Other/Unique");Check(other!=null&&other.text=="second unique","same basename different relative key");
  Check(before.SequenceEqual(Hashes()),"actual baseline scan preserves bytes");
  return x;
 }
 static void Change(){
  Move(A+"/Resources/Stable.txt",B+"/Resources/Stable.txt");
  Move(A+"/Resources/Move.txt",A+"/Resources/NewName.txt");
  Move(A+"/Resources/Swap.txt",A+"/OutsideSwap.txt");
  Text(A+"/Resources/Swap.txt","replacement");
  Text(A+"/Resources/Items/Collision.txt","first");
  Text(B+"/Resources/Other/Temporary.txt","temporary");
  Directory.CreateDirectory(B+"/Resources/Items");
  Text(B+"/Resources/Items/collision.txt","second");
  Text(Root+"/Editor/Resources/Hidden.txt","editor only");
  Text(Root+"/Odd/resources/Unusual.txt","noncanonical");
  Text(Root+"/Outer/Resources/Nested/Resources/Unknown.txt","nested");
  AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
  var go=new GameObject("Shared prefab");try{Check(PrefabUtility.SaveAsPrefabAsset(go,B+"/Resources/Shared.prefab")!=null,"real different-type collision");}finally{Object.DestroyImmediate(go);}
  AssetDatabase.SaveAssets();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
 }
 static KeyInventory Observe(){
  var before=Hashes();var x=HprResourceKeys.Scan();
  Check(x.status=="REVIEW"&&x.assets.Count==10&&x.editorExcluded==1&&x.unsupported==2,"exact candidate/exclusion counts "+x.status+" assets="+x.assets.Count+" editor="+x.editorExcluded+" uncertain="+x.unsupported+" reason="+x.reason);
  Check(x.findings.Count==6&&x.findings.Count(f=>f.code=="KEY_COLLISION")==4,"two pairs plus two unusual paths");
  var same=x.findings.Where(f=>f.code=="KEY_COLLISION"&&string.Equals(f.key,"Items/Collision",StringComparison.OrdinalIgnoreCase)).ToArray();
  Check(same.Length==2&&same.All(f=>f.after=="UnityEngine.TextAsset")&&same.Select(f=>f.guid).Distinct().Count()==2,"case-insensitive same-type pair");
  var mixed=x.findings.Where(f=>f.code=="KEY_COLLISION"&&f.key=="Shared").ToArray();
  Check(mixed.Length==2&&mixed.Select(f=>f.after).OrderBy(s=>s).SequenceEqual(new[]{"UnityEngine.GameObject","UnityEngine.TextAsset"}),"different main types remain a review pair");
  Check(x.findings.Any(f=>f.code=="NESTED_RESOURCES")&&x.findings.Any(f=>f.code=="UNUSUAL_SPECIAL_FOLDER_CASE"),"unusual paths not guessed");
  Check(!x.assets.Any(a=>a.path.Contains("/Editor/")||a.path.Contains("/resources/")||a.path.Contains("/Nested/")),"excluded paths not invented");
  Check(before.SequenceEqual(Hashes()),"current inventory read-only");
  return x;
 }
 static KeyComparison Verify(KeyInventory baseline,KeyInventory current){
  var d=HprResourceKeys.Compare(baseline,current);
  Check(d.status=="REVIEW"&&d.changes.Count==9,"exact change rows "+d.changes.Count+" "+d.reason+" "+string.Join(",",d.changes.Select(x=>x.code)));
  Check(d.changes.Count(x=>x.code=="ADDED_CANDIDATE")==5,"five added candidates including replacement");
  Check(d.changes.Single(x=>x.code=="PATH_MOVED_KEY_STABLE").key=="Stable","actual stable key moved");
  var moved=d.changes.Single(x=>x.code=="KEY_CHANGED");Check(moved.before=="Move"&&moved.after=="NewName"&&baseline.assets.Single(x=>x.key=="Move").guid==moved.guid,"actual GUID-preserving key change");
  var swap=d.changes.Single(x=>x.code=="KEY_REASSIGNED");Check(swap.key=="Swap"&&swap.guid!=baseline.assets.Single(x=>x.key=="Swap").guid,"actual unique key replacement");
  Check(d.changes.Single(x=>x.code=="REMOVED_OR_OUT_OF_SCOPE").guid==baseline.assets.Single(x=>x.key=="Swap").guid,"old asset out of scope");
  return d;
 }
 public static void Export(){
  Guard(true);var a=Environment.GetEnvironmentVariable("HPR_KEY_ARCHIVE");
  Check(a==Scope+"native/HPR_Resource_Key_Review_PRIVATE.unitypackage"&&!File.Exists(a)&&AssetDatabase.IsValidFolder(Vendor),"exact fresh archive");
  AssetDatabase.ExportPackage(Vendor,a,ExportPackageOptions.Recurse);
  Check(File.Exists(a)&&new FileInfo(a).Length>1000,"actual native package");Debug.Log("HPR_RESOURCE_KEY_EXPORT_PASS");
 }
 public static void Run(){
  Guard(true);Build();var baseline=Initial();Write("baseline.json",JsonUtility.ToJson(baseline,true));Change();var x=Observe();var before=Hashes();var d=Verify(baseline,x);
  var canceled=HprResourceKeys.Scan((a,b)=>true);Check(canceled.status=="INCOMPLETE"&&!HprResourceKeys.Usable(canceled)&&HprResourceKeys.Compare(canceled,x).status=="INCOMPLETE","canceled incomplete, cannot compare");
  string why;Check(HprResourceKeys.CandidateKey("Assets/StreamingAssets/Resources/Raw.txt",out why)==null&&why=="STREAMING_EXCLUDED","raw streaming path exclusion");
  Check(HprResourceKeys.CandidateKey("Assets/A/Resources/Foo.bar.txt",out why)=="Foo.bar","only final extension removed");
  Check(HprResourceKeys.CandidateKey("Packages/com.example/Resources/Example.txt",out why)==null,"package outside scope");
  Check(before.SequenceEqual(Hashes()),"comparison/cancellation read-only");
  Write("current.json",JsonUtility.ToJson(x,true));Write("comparison.json",JsonUtility.ToJson(d,true));Write("saved-hashes.txt",string.Join("\n",before));Write("result.txt","HPR_RESOURCE_KEY_NATIVE_PASS "+Application.unityVersion+" checks="+checks);
 }
 public static void Reopen(){
  Guard(true);var before=Hashes();var x=Observe();var baseline=JsonUtility.FromJson<KeyInventory>(File.ReadAllText(Path.Combine(Out,"baseline.json")));Verify(baseline,x);
  Check(before.SequenceEqual(Hashes())&&File.ReadAllText(Path.Combine(Out,"saved-hashes.txt")).TrimEnd()==string.Join("\n",before),"fresh process preserves saved fixture and vendor bytes");
  Write("reopen.txt","HPR_RESOURCE_KEY_REOPEN_PASS "+Application.unityVersion+" checks="+checks);
 }

 // Actual graphical test: baseline capture click, owned mutation, real assembly reload,
 // restored baseline, and current comparison click. Only own private test project.
 static HprResourceKeyReviewWindow w;static int stage;static double deadline,next;
 static readonly object DomainToken=new object();static object originalDomain;
 static int cycle,entered,returned;static bool oldEnabled,settingsCaptured;
 static EnterPlayModeOptions oldOptions;
 static void ActiveUrp(){var p=GraphicsSettings.currentRenderPipeline;Check(p!=null&&p.GetType().FullName=="UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset"&&AssetDatabase.GetAssetPath(p)=="Assets/HprPrivateResourceKeyPipeline/Pipeline.asset","actual active URP");}
 static void Changed(PlayModeStateChange state){if(state==PlayModeStateChange.EnteredPlayMode)entered++;if(state==PlayModeStateChange.EnteredEditMode)returned++;}
 static void Restore(){EditorApplication.playModeStateChanged-=Changed;if(settingsCaptured){EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;settingsCaptured=false;}}
 static void Saved(){Check(File.ReadAllText(Path.Combine(Out,"gui-before-compare.sha256")).TrimEnd()==string.Join("\n",Hashes()),"real GUI/lifecycle preserved all saved source");}
 static void StartFast(){ActiveUrp();Saved();originalDomain=DomainToken;oldEnabled=EditorSettings.enterPlayModeOptionsEnabled;oldOptions=EditorSettings.enterPlayModeOptions;settingsCaptured=true;EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;EditorApplication.playModeStateChanged+=Changed;cycle=1;stage=7;deadline=EditorApplication.timeSinceStartup+180;EditorApplication.EnterPlaymode();}
 static void FastTick(){
  Check(ReferenceEquals(originalDomain,DomainToken)&&w!=null,"same native managed domain and window");
  Check(EditorSettings.enterPlayModeOptionsEnabled&&EditorSettings.enterPlayModeOptions==EnterPlayModeOptions.DisableDomainReload,"actual fast play settings");
  ActiveUrp();
  if(stage==7&&EditorApplication.isPlaying&&entered==cycle){
   Check(Field<bool>("stale")&&HprResourceKeys.Scan().status=="INCOMPLETE","Play Mode results stale and scan refused");
   Check(Field<KeyInventory>("baseline")!=null&&Field<KeyInventory>("baseline").assets.Count==6,"session baseline retained in Play Mode");
   Saved();Write("play-"+cycle+".txt","HPR_RESOURCE_KEY_PLAY_REFUSED_PASS");stage=8;EditorApplication.ExitPlaymode();return;
  }
  if(stage==8&&HprResourceKeys.Stable&&returned==cycle){
   Check(Field<bool>("stale")&&Field<KeyInventory>("baseline")!=null,"return retains historical baseline and stale flag");
   var report=Verify(Field<KeyInventory>("baseline"),Observe());Saved();
   Write("returned-edit-"+cycle+".json",JsonUtility.ToJson(report,true));
   if(cycle==1){cycle=2;stage=7;EditorApplication.EnterPlaymode();return;}
   Check(entered==2&&returned==2,"two actual cycles");
   Restore();Check(EditorSettings.enterPlayModeOptionsEnabled==oldEnabled&&EditorSettings.enterPlayModeOptions==oldOptions,"play settings restored");Saved();
   SessionState.EraseString(Session);Write("lifecycle.txt","HPR_RESOURCE_KEY_URP_FAST_PLAY_PASS\nentered=2\nreturned=2\nsettings_restored=true");
   Write("result.txt","HPR_RESOURCE_KEY_GUI_RELOAD_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);
  }
 }
 const string ReloadKey="HPR.PrivateResourceKeyQA.reload";
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static X Field<X>(string name)=>(X)typeof(HprResourceKeyReviewWindow).GetField(name,Flags).GetValue(w);
 static void Open(){w=HprResourceKeyReviewWindow.Open();w.position=new Rect(60,55,1320,1060);w.Focus();}
 static void Begin(int s){stage=s;deadline=EditorApplication.timeSinceStartup+180;next=EditorApplication.timeSinceStartup+1;EditorApplication.update-=Tick;EditorApplication.update+=Tick;}
 public static void GuiResume(){try{Guard(false);ActiveUrp();Check(SessionState.GetString(Session,"")==""&&!SessionState.GetBool(ReloadKey,false),"new session");Initial();Write("gui-before-capture.sha256",string.Join("\n",Hashes()));Open();Begin(0);}catch(Exception e){Fail(e);}}
 public static void Gui(){try{Guard(false);ActiveUrp();Check(SessionState.GetString(Session,"")==""&&!SessionState.GetBool(ReloadKey,false),"new session");Build();Initial();Write("gui-before-capture.sha256",string.Join("\n",Hashes()));Open();Begin(0);}catch(Exception e){Fail(e);}}
 [DidReloadScripts] static void Reloaded(){
  if(!SessionState.GetBool(ReloadKey,false))return;
  try{Guard(false);SessionState.EraseBool(ReloadKey);Check(File.Exists(Path.Combine(Out,"baseline-click.json"))&&!File.Exists(Path.Combine(Out,"reload-ready.txt")),"exact own reload marker");Open();Check(Field<KeyInventory>("baseline")!=null,"actual session baseline restored after script reload");Begin(3);}catch(Exception e){Fail(e);}
 }
 static void Tick(){try{
  Check(EditorApplication.timeSinceStartup<deadline,"GUI timeout");if(stage>=7){FastTick();return;}if(!HprResourceKeys.Stable||EditorApplication.timeSinceStartup<next)return;
  if(stage==0){Write("ready.txt","Fresh baseline ready");stage=1;return;}
  if(stage==1&&Field<KeyInventory>("baseline")!=null){
   var b=Field<KeyInventory>("baseline");Check(b.status=="CLEAR_WITH_LIMITS"&&b.assets.Count==6,"actual capture click");
   Write("baseline-click.json",JsonUtility.ToJson(b,true));Check(SessionState.GetString(Session,"")!="","actual session baseline");Check(File.ReadAllText(Path.Combine(Out,"gui-before-capture.sha256")).TrimEnd()==string.Join("\n",Hashes()),"actual baseline button preserved source");
   Change();Observe();Write("gui-before-compare.sha256",string.Join("\n",Hashes()));SessionState.SetBool(ReloadKey,true);EditorApplication.update-=Tick;EditorUtility.RequestScriptReload();return;
  }
  if(stage==3){Check(Field<KeyInventory>("baseline").assets.Count==6,"restored six baseline candidates");Write("reload-ready.txt","Actual domain reload restored session baseline");stage=4;return;}
  if(stage==4&&File.Exists(Path.Combine(Out,"compare-click-sent.txt"))&&!Field<bool>("stale")&&Field<KeyComparison>("comparison")!=null){
   Verify(Field<KeyInventory>("baseline"),Field<KeyInventory>("current"));
   var d=Field<KeyComparison>("comparison");Check(d.status=="REVIEW"&&d.changes.Count==9&&!Field<bool>("stale"),"actual comparison click");
   Write("report.json",JsonUtility.ToJson(d,true));next=EditorApplication.timeSinceStartup+1;stage=5;w.Repaint();return;
  }
  if(stage==5){Write("scan-ready.txt","Actual current comparison ready");stage=6;return;}
  if(stage==6&&File.Exists(Path.Combine(Out,"finish.go"))){Check(!Field<bool>("stale"),"current results not stale");Check(File.ReadAllText(Path.Combine(Out,"gui-before-compare.sha256")).TrimEnd()==string.Join("\n",Hashes()),"actual reload and compare preserved source");StartFast();}
 }catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError("HPR_RESOURCE_KEY_QA_FAIL "+e);Restore();SessionState.EraseBool(ReloadKey);EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
