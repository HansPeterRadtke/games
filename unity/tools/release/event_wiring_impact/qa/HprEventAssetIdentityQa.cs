#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using HPR.EventWiringImpact;
using Object=UnityEngine.Object;

public static class HprEventAssetIdentityQa
{
    const string Asset="Assets/HprPrivateEventAssetQa.asset";
    static void Check(bool v,string why){if(!v)throw new InvalidOperationException("HPR_ASSET_IDENTITY_FAIL "+why);}
    static string Sha(string p){using(var h=SHA256.Create())using(var f=File.OpenRead(p))return BitConverter.ToString(h.ComputeHash(f));}
    static long Id(Object o){Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out string g,out long id),"persistent ID");return id;}
    static string Label(MethodInfo m,params Object[] a)=>(string)m.Invoke(null,new object[]{a});
    static bool Same(MethodInfo m,Object[] a,Object[] b)=>(bool)m.Invoke(null,new object[]{a,b});
    public static void Run()
    {
        string mode=Environment.GetEnvironmentVariable("HPR_EVENT_ASSET_QA_EXPECT");
        string output=Environment.GetEnvironmentVariable("HPR_EVENT_WIRING_QA_OUT");
        Check(Application.isBatchMode&&Application.dataPath.StartsWith("/data/tmp/hpr-private-native-candidate-event-wiring-")&&
            output.StartsWith("/data/var/marketplace-account-setup/unity-producer-current/")&&Directory.Exists(output),"isolated scope");
        Check(mode=="baseline"||mode=="corrected","mode");
        bool fixedVersion=mode=="corrected";
        if(fixedVersion)HprEventWiringNativeQa.Verify();
        Check(!File.Exists(Asset),"new fixture");
        var root=ScriptableObject.CreateInstance<HprEventWireAsset>();root.name="Root";
        AssetDatabase.CreateAsset(root,Asset);
        var a=ScriptableObject.CreateInstance<HprEventWireAsset>();a.name="Same";
        var b=ScriptableObject.CreateInstance<HprEventWireAsset>();b.name="Same";
        var c=ScriptableObject.CreateInstance<HprEventWireAsset>();c.name="Other";
        var d=ScriptableObject.CreateInstance<HprEventWireAsset>();d.name="Other";
        foreach(var o in new[]{a,b,c,d})AssetDatabase.AddObjectToAsset(o,root);
        foreach(var o in new[]{a,b})
        {
            UnityEventTools.AddPersistentListener(root.calls,o.Receive);
            root.calls.SetPersistentListenerState(root.calls.GetPersistentEventCount()-1,UnityEventCallState.EditorAndRuntime);
        }
        EditorUtility.SetDirty(root);AssetDatabase.SaveAssets();
        long ai=Id(a),bi=Id(b),ci=Id(c),di=Id(d);
        AssetDatabase.ImportAsset(Asset,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
        var all=AssetDatabase.LoadAllAssetsAtPath(Asset).OfType<HprEventWireAsset>().ToArray();
        root=(HprEventWireAsset)AssetDatabase.LoadMainAssetAtPath(Asset);
        a=all.Single(x=>Id(x)==ai);b=all.Single(x=>Id(x)==bi);c=all.Single(x=>Id(x)==ci);d=all.Single(x=>Id(x)==di);
        Check(a!=b&&AssetDatabase.GetAssetPath(a)==AssetDatabase.GetAssetPath(b)&&a.name==b.name,"same-file same-name distinct assets");
        string before=Sha(Asset),meta=Sha(Asset+".meta");
        var distinct=EventWiringScan.Selected(new Object[]{root,a,b});
        var repeat=EventWiringScan.Selected(new Object[]{root,a,b,root,a});
        Check(distinct.rows.Count==2&&distinct.gaps==0&&!distinct.Partial,"saved distinct scan");
        Check(distinct.rows.All(x=>x.state==WireState.Compatible),"saved signatures");
        Check(distinct.rows.Count(x=>EventWiringScan.Targets(x,a))==1&&distinct.rows.Count(x=>EventWiringScan.Targets(x,b))==1,"exact target filtering");
        Check(repeat.rows.Count==2&&repeat.objects==distinct.objects,"no duplicated rows or objects");
        Check(repeat.gaps==(fixedVersion?0:2)&&repeat.Partial==!fixedVersion,"baseline duplicate gap versus corrected deduplication");
        var t=typeof(EventWiringWindow);
        var label=t.GetMethod("SelectionScope",BindingFlags.Static|BindingFlags.NonPublic);
        var same=t.GetMethod("SameSelection",BindingFlags.Static|BindingFlags.NonPublic);
        Check(label!=null,"real scope label");
        string la=Label(label,a),lb=Label(label,b);
        Check((la!=lb)==fixedVersion,"same-file label regression");
        var left=new Object[]{root,a,b,c};var right=new Object[]{root,a,b,d};
        Check(Label(label,left)==Label(label,right),"same shortened four-object label");
        if(fixedVersion)
        {
            Check(same!=null&&!Same(same,new Object[]{a},new Object[]{b})&&!Same(same,left,right),"exact scope change");
            Check(Same(same,left,new Object[]{c,b,a,root})&&Same(same,left,left),"same set, including reorder");
        }
        else Check(same==null,"exact old implementation");
        Check(all.All(x=>x.observed==0),"no listener invocation");
        Check(Sha(Asset)==before&&Sha(Asset+".meta")==meta&&!EditorUtility.IsDirty(root),"saved fixture unchanged");
        File.WriteAllText(Path.Combine(output,"asset-identity-result.txt"),
            "mode="+mode+"\nunity="+Application.unityVersion+"\nrows="+repeat.rows.Count+"\ngaps="+repeat.gaps+"\npartial="+repeat.Partial+"\nfirst="+la+"\nsecond="+lb+"\nasset SHA="+before+"\nmeta SHA="+meta+"\nHPR_ASSET_IDENTITY_PASS\n");
        Debug.Log("HPR_ASSET_IDENTITY_PASS "+mode);
    }
}
#endif
