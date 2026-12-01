#if UNITY_EDITOR
// Private native GUI witness. Real mouse and keyboard drive the product.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using HPR.InputActionContracts;
public static class HprInputActionNativeGuiQa
{
    static AuditWindow active;
    static string output;
    static int step;
    static double start;
    static bool badGui;
    const string Query="DeletedActionReference";
    const string PathToSelect="Assets/HprPrivateInputActionQA/DeletedActionReference.asset";
    static T Read<T>(string name)=>(T)typeof(AuditWindow).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(active);
    static void Need(bool value,string reason){if(!value)throw new Exception(reason);}
    static void Mark(string name)
    {
        using(var f=new FileStream(Path.Combine(output,name+".txt"),FileMode.CreateNew,FileAccess.Write,FileShare.Read))
        using(var w=new StreamWriter(f))w.WriteLine(name+"\n"+Application.unityVersion);
        Debug.Log("HPR_INPUT_ACTION_GUI_"+name);
    }
    static void Error(string text,string trace,LogType type)
    {
        if((type==LogType.Error||type==LogType.Exception)&&
            (text.Contains("GUILayout")||text.Contains("Getting control")||text.Contains("Mismatched LayoutGroup")))badGui=true;
    }
    public static void Open()
    {
        output=Environment.GetEnvironmentVariable("HPR_INPUT_ACTION_GUI_OUT");
        Need(Directory.Exists(output),"private output missing");
        active=AuditWindow.Open();
        active.position=new Rect(80,65,1180,880);
        active.Focus();active.Repaint();
        Need(Read<Report>("report")==null,"fresh unscanned window");
        start=EditorApplication.timeSinceStartup;
        Application.logMessageReceived+=Error;
        EditorApplication.update+=Observe;
        Mark("READY");
    }
    static void Observe()
    {
        try
        {
            Need(active!=null&&!badGui&&EditorApplication.timeSinceStartup-start<300,"window, layout or interaction timeout");
            var r=Read<Report>("report");
            if(r==null)return;
            var search=Read<string>("search");
            if(step==0)
            {
                Need(r.status=="ISSUES_FOUND"&&r.errors==6&&r.reviews==4&&r.findings.Count==10&&
                    r.actionEventRoutesInspected==5&&r.persistentListenerEntriesInspected==5&&r.connectedCallbackEntriesInspected==3,
                    "actual clicked scan must find original and saved event issues");
                Mark("SCAN_PASS");step++;
            }
            else if(step==1&&search==Query)
            {
                Need(r.findings.Count(x=>(x.code+" "+x.path+" "+x.location+" "+x.message).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0)==1,
                    "real search should isolate exact missing action");
                Mark("SEARCH_PASS");step++;
            }
            else if(step==2&&Selection.activeObject!=null&&AssetDatabase.GetAssetPath(Selection.activeObject)==PathToSelect)
            {
                var finding=r.findings.Single(f=>f.path==PathToSelect&&f.code=="MISSING_ACTION_ID");
                Need(Selection.activeObject==Scanner.ResolveSource(finding),"actual selected exact saved reference");
                Mark("SELECT_PASS");step++;
            }
            else if(step==3&&search=="")
            {
                Need(r.status=="ISSUES_FOUND"&&r.findings.Count==10,"clear preserves evidence");
                Mark("CLEAR_PASS");step++;
            }
            else if(step==4&&search=="MissingMapAndScheme")
            {
                Mark("RETYPE_PASS");Mark("ACTUAL_GUI_PASS");
                EditorApplication.update-=Observe;Application.logMessageReceived-=Error;step++;
            }
        }
        catch(Exception e){EditorApplication.update-=Observe;Application.logMessageReceived-=Error;
            Debug.LogError("HPR_INPUT_ACTION_GUI_FAILED "+e);EditorApplication.Exit(7);}
    }
}
#endif
