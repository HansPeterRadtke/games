// Producer-only GUI acceptance for the exact saved-dispatch revision.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using HPR.AnimationEventAudit;
public static class HprDispatchGuiQa
{
 const string ScopeRoot="/data/var/marketplace-account-setup/unity-producer-current/receipt-CALTASK_c222261c9cc28954fc66/gui-retry/";
 static string Out=>Environment.GetEnvironmentVariable("HPR_EVENT_GUI_OUT");
 static HprAnimationEventAuditWindow w;static int stage;static double next,deadline;static string[] before;
 static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
 static T Field<T>(string n)=>(T)typeof(HprAnimationEventAuditWindow).GetField(n,Flags).GetValue(w);
 static void Set(string n,object v)=>typeof(HprAnimationEventAuditWindow).GetField(n,Flags).SetValue(w,v);
 static void Write(string n,string s){using(var f=new StreamWriter(new FileStream(Path.Combine(Out,n),FileMode.CreateNew)))f.WriteLine(s);}
 static string[] Hashes()=>Directory.GetFiles("Assets","*",SearchOption.AllDirectories).Concat(new[]{"Packages/manifest.json"}).OrderBy(p=>p,StringComparer.Ordinal).Select(p=>{using(var h=SHA256.Create())using(var f=File.OpenRead(p))return p+" "+BitConverter.ToString(h.ComputeHash(f));}).ToArray();
 static void Delay(int n){stage=n;next=EditorApplication.timeSinceStartup+.85;w.Repaint();}
 static void Verify(HprEventAuditReport r){Check(r!=null&&r.status=="FAIL"&&r.prefabsInspected==6&&r.animatorsWithControllers==6&&r.animationEventsInspected==10&&r.failures==2&&r.reviews==3,"exact saved-dispatch report");Check(r.findings.Count(x=>x.code=="ANIMATOR_DISABLED_SAVED")==2&&r.findings.Count(x=>x.code=="ANIMATOR_INACTIVE_SAVED")==1&&r.findings.Count(x=>x.code=="NO_RECEIVER_METHOD")==2,"exact saved dispatch and latent receiver categories");Check(r.findings.Single(x=>x.code=="ANIMATOR_INACTIVE_SAVED").animatorPath=="Inactive container/Animated child","nested inactive ancestor");Check(before.SequenceEqual(Hashes()),"read-only actual GUI preserved assets");}
 public static void Open(){try{
  Check(!Application.isBatchMode&&Application.dataPath==ScopeRoot+"project/Assets"&&Directory.Exists(Out)&&Out==ScopeRoot.TrimEnd('/'),"exact private graphical scope");
  var folder=AssetDatabase.LoadAssetAtPath<DefaultAsset>("Assets/HprPrivateDispatchQA");Check(folder!=null,"actual saved dispatch fixture folder");w=HprAnimationEventAuditWindow.Open();w.position=new Rect(60,55,1320,1060);w.Focus();Set("selectedFolder",folder);Set("report",null);Set("showReview",true);Set("showFailures",true);before=Hashes();deadline=EditorApplication.timeSinceStartup+240;Delay(0);EditorApplication.update+=Tick;
 }catch(Exception e){Fail(e);}}
 static void Tick(){try{
  Check(EditorApplication.timeSinceStartup<deadline,"GUI timeout");if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
  if(stage==0){Write("ready.txt","Saved dispatch folder selected");stage=1;return;}
  if(stage==1&&Field<HprEventAuditReport>("report")!=null){Verify(Field<HprEventAuditReport>("report"));Write("report.json",JsonUtility.ToJson(Field<HprEventAuditReport>("report"),true));Delay(2);return;}
  if(stage==2){Write("scan-ready.txt","Actual scan produced two failures and three reviews");stage=3;return;}
  if(stage==3&&!Field<bool>("showFailures")){Check(Field<bool>("showReview"),"reviews-only filter");Verify(Field<HprEventAuditReport>("report"));Delay(4);return;}
  if(stage==4){Write("review-ready.txt","Actual reviews-only filter selected");stage=5;return;}
  if(stage==5&&Field<bool>("showFailures")&&!Field<bool>("showReview")){Verify(Field<HprEventAuditReport>("report"));Delay(6);return;}
  if(stage==6){Write("failure-ready.txt","Actual failures-only filter selected");stage=7;return;}
  if(stage==7&&File.Exists(Path.Combine(Out,"finish.go"))){Verify(Field<HprEventAuditReport>("report"));Write("asset-before.sha256",string.Join("\n",before));Write("asset-after.sha256",string.Join("\n",Hashes()));Write("result.txt","HPR_EVENT_DISPATCH_GUI_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);}
 }catch(Exception e){Fail(e);}}
 static void Fail(Exception e){Debug.LogError("HPR_EVENT_DISPATCH_GUI_FAIL "+e);EditorApplication.update-=Tick;EditorApplication.Exit(9);}
}
#endif
