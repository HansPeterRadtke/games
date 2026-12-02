// Private actual Unity saved-prefab fixture. Not buyer content.
#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using HPR.InputActionContracts;
public static class HprInputConsumerNativeQa
{
    const string Root="Assets/HprPrivateInputConsumerQA";
    const string ConsumerFolder=Root+"/Consumers";
    const string RefFolder=Root+"/ReferencedActions";
    const string Prefab=ConsumerFolder+"/InactiveConsumer.prefab";
    static string Out=>Environment.GetEnvironmentVariable("HPR_INPUT_CONSUMER_NATIVE_OUT");
    static void Check(bool value,string name)
    {if(!value)throw new InvalidOperationException("HPR_INPUT_CONSUMER_NATIVE_QA: "+name);}
    static string Sha(string path)
    {using(var s=SHA256.Create())using(var f=File.OpenRead(path))return BitConverter.ToString(s.ComputeHash(f)).Replace("-","").ToLowerInvariant();}
    static string[] Paths()=>Directory.GetFiles(Root,"*",SearchOption.AllDirectories).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
    static void Scope()
    {
        Check(Application.isBatchMode&&!string.IsNullOrEmpty(Out)&&Path.IsPathRooted(Out)&&
            Path.GetFullPath(Out).StartsWith("/data/var/marketplace-account-setup/unity-producer-current/",StringComparison.Ordinal)&&
            Directory.Exists(Out),"private batch output");
    }
    public static void Prepare()
    {
        Scope();
        Check(!AssetDatabase.IsValidFolder(Root),"fresh private native fixture only");
        AssetDatabase.CreateFolder("Assets","HprPrivateInputConsumerQA");
        AssetDatabase.CreateFolder(Root,"Consumers");
        AssetDatabase.CreateFolder(Root,"ReferencedActions");
        string path=RefFolder+"/Actions.inputactions";
        var src=ScriptableObject.CreateInstance<InputActionAsset>();
        var map=src.AddActionMap("Gameplay");
        var action=map.AddAction("Move",InputActionType.Button,"<Keyboard>/space");
        Guid id=action.id;
        File.WriteAllText(path,src.ToJson());
        UnityEngine.Object.DestroyImmediate(src);
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var asset=AssetDatabase.LoadAssetAtPath<InputActionAsset>(path);
        Check(asset!=null,"real inputactions imported");
        action=asset.FindAction(id);
        Check(action!=null,"stable action id after importer");
        var valid=InputActionReference.Create(action);
        AssetDatabase.CreateAsset(valid,RefFolder+"/Valid.asset");
        var broken=InputActionReference.Create(action);
        AssetDatabase.CreateAsset(broken,RefFolder+"/Broken.asset");
        using(var s=new SerializedObject(broken))
        {
            s.FindProperty("m_ActionId").stringValue="aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";
            s.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorUtility.SetDirty(broken);
        var parent=new GameObject("Root");
        parent.SetActive(false);
        try
        {
            var child=new GameObject("Nested inactive consumer");
            child.transform.SetParent(parent.transform);
            var probe=child.AddComponent<HprInputConsumerNativeProbe>();
            probe.assignedValid=valid;
            probe.assignedBroken=broken;
            probe.ignoredArray=new[]{broken};
            probe.ignoredNonSerialized=broken;
            using(var s=new SerializedObject(probe))
            {
                var field=s.FindProperty("inherited");
                Check(field!=null&&field.propertyType==SerializedPropertyType.ObjectReference,"real inherited private serialized field");
                field.objectReferenceValue=valid;
                s.ApplyModifiedPropertiesWithoutUndo();
            }
            Check(PrefabUtility.SaveAsPrefabAsset(parent,Prefab)!=null,"real saved inactive prefab");
        }
        finally{UnityEngine.Object.DestroyImmediate(parent);}
        AssetDatabase.SaveAssets();
        File.WriteAllLines(Path.Combine(Out,"consumer-saved-fixture-sha.txt"),Paths().Select(p=>Sha(p)+" "+p));
        Debug.Log("HPR_INPUT_CONSUMER_NATIVE_PREPARE_PASS");
    }
    public static void Verify()
    {
        Scope();
        var original=File.ReadAllLines(Path.Combine(Out,"consumer-saved-fixture-sha.txt"));
        Action unchanged=()=>
        {
            Check(original.Select(x=>x.Substring(65)).SequenceEqual(Paths()),"saved fixture exact paths");
            foreach(var x in original)Check(Sha(x.Substring(65))==x.Substring(0,64),"saved prefab and source bytes unchanged");
        };
        unchanged();
        var legacy=Scanner.Scan(ConsumerFolder);
        Check(!legacy.consumerFieldsRequested&&legacy.consumerFieldsInspected==0&&
            legacy.status=="REVIEW_REQUIRED"&&legacy.findings.All(f=>!f.code.StartsWith("CONSUMER_")),
            "legacy default scope remains separate");
        var report=Scanner.Scan(ConsumerFolder,null,true);
        Check(report.status=="ISSUES_FOUND"&&report.errors==1&&report.reviews==1&&report.unverified==0&&
            report.consumerFieldsRequested&&report.consumerComponentsInspected==1&&report.consumerFieldsInspected==4,
            "actual direct prefab field coverage");
        Check(report.referencesInspected==0&&report.inputAssetsInspected==0&&report.playersInspected==0,
            "external dependency is checked through its actual consuming field");
        var missing=report.findings.Single(f=>f.code=="CONSUMER_MISSING_ACTION_ID");
        Check(missing.location.Contains("Nested inactive consumer")&&missing.location.Contains("assignedBroken")&&
            missing.severity=="ERROR"&&missing.path==Prefab&&Scanner.ResolveSource(missing)==AssetDatabase.LoadMainAssetAtPath(Prefab),
            "native error points to exact saved prefab field");
        var empty=report.findings.Single(f=>f.code=="CONSUMER_REFERENCE_NULL"||f.code=="CONSUMER_REFERENCE_UNRESOLVED");
        Check(empty.severity=="REVIEW"&&empty.location.Contains("unassigned"),"actual empty field review");
        Check(report.findings.All(f=>!f.location.Contains("ignored")&&!f.location.Contains("inherited")&&!f.location.Contains("assignedValid")),
            "valid and excluded saved fields not reported");
        string path=Path.Combine(Out,"consumer-native-findings.json");
        Scanner.Export(report,path);
        var read=JsonUtility.FromJson<Report>(File.ReadAllText(path));
        Check(read.consumerFieldsRequested&&read.consumerFieldsInspected==4&&read.errors==1&&read.reviews==1,
            "native JSON preserves opt-in and coverage");
        unchanged();
        Debug.Log("HPR_INPUT_CONSUMER_NATIVE_BUYER_PASS");
    }
}
#endif
