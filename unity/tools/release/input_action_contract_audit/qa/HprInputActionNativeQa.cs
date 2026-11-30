#if UNITY_EDITOR
// Private typed native fixture; official Input System installed only in buyer.
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using HPR.InputActionContracts;
public static class HprInputActionNativeQa
{
    const string Root="Assets/HprPrivateInputActionQA";
    const string AssetPath=Root+"/Actions.inputactions";
    const string Good=Root+"/ValidReference.asset";
    const string Bad=Root+"/DeletedActionReference.asset";
    const string Invalid=Root+"/MalformedReference.asset";
    const string ValidPrefab=Root+"/ValidPlayer.prefab";
    const string InvalidPrefab=Root+"/MissingMapAndScheme.prefab";
    const string UnsetPrefab=Root+"/RuntimeAssignedPlayer.prefab";
    static string Out=>Environment.GetEnvironmentVariable("HPR_INPUT_ACTION_NATIVE_OUT");
    static void Need(bool value,string reason){if(!value)throw new Exception("HPR_INPUT_ACTION_QA: "+reason);}
    static string Sha(string p){using(var s=SHA256.Create())using(var f=File.OpenRead(p))return BitConverter.ToString(s.ComputeHash(f)).Replace("-","").ToLowerInvariant();}
    static void SaveRef(string path, InputAction action,string overrideId=null)
    {
        var reference=InputActionReference.Create(action);
        AssetDatabase.CreateAsset(reference,path);
        if(overrideId!=null)
        {
            using(var s=new SerializedObject(reference))
            {
                s.FindProperty("m_ActionId").stringValue=overrideId;
                s.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(reference);
        }
    }
    static void SavePlayer(string path,InputActionAsset asset,string map,string scheme)
    {
        var root=new GameObject("Test player");
        root.SetActive(false);
        try
        {
            var child=new GameObject("Input component");
            child.transform.SetParent(root.transform);
            var pi=child.AddComponent<PlayerInput>();
            using(var s=new SerializedObject(pi))
            {
                s.FindProperty("m_Actions").objectReferenceValue=asset;
                s.FindProperty("m_DefaultActionMap").stringValue=map;
                s.FindProperty("m_DefaultControlScheme").stringValue=scheme;
                s.ApplyModifiedPropertiesWithoutUndo();
            }
            Need(PrefabUtility.SaveAsPrefabAsset(root,path)!=null,"Native fixture prefab saved");
        }
        finally{UnityEngine.Object.DestroyImmediate(root);}
    }
    public static void Prepare()
    {
        Need(Application.isBatchMode&&!AssetDatabase.IsValidFolder(Root),"fresh private fixture");
        AssetDatabase.CreateFolder("Assets","HprPrivateInputActionQA");
        var source=ScriptableObject.CreateInstance<InputActionAsset>();
        var map=source.AddActionMap("Gameplay");
        var move=map.AddAction("Move",InputActionType.Button,"<Keyboard>/space");
        map.AddAction("Jump",InputActionType.Button,"<Keyboard>/j");
        source.AddControlScheme("Keyboard").WithRequiredDevice("<Keyboard>");
        string id=move.id.ToString();
        File.WriteAllText(AssetPath,source.ToJson());
        UnityEngine.Object.DestroyImmediate(source);
        AssetDatabase.ImportAsset(AssetPath,ImportAssetOptions.ForceSynchronousImport);
        var asset=AssetDatabase.LoadAssetAtPath<InputActionAsset>(AssetPath);
        Need(asset!=null,"real .inputactions importer");
        move=asset.FindAction(new Guid(id));
        Need(move!=null,"exact action id after import");
        Need(AssetDatabase.LoadAllAssetsAtPath(AssetPath).OfType<InputActionReference>().Any(),
            "actual imported action reference subassets present");
        SaveRef(Good,move);
        SavePlayer(ValidPrefab,asset,"Gameplay","Keyboard");
        AssetDatabase.SaveAssets();
        var control=Scanner.Scan(Root);
        Need(control.status=="CLEAR_WITH_LIMITS"&&control.errors==0&&control.reviews==0&&
            control.referencesInspected>=2&&control.playersInspected==1,"valid real importer and saved prefab baseline");
        Scanner.Export(control,Path.Combine(Out,"valid-control.json"));
        SaveRef(Bad,move,"aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        SaveRef(Invalid,move,"not-an-action-guid");
        SavePlayer(InvalidPrefab,asset,"RemovedMap","RemovedScheme");
        SavePlayer(UnsetPrefab,null,"","");
        AssetDatabase.SaveAssets();
        var paths=Directory.GetFiles(Root,"*",SearchOption.AllDirectories).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        File.WriteAllLines(Path.Combine(Out,"saved-fixture-sha.txt"),paths.Select(p=>Sha(p)+" "+p));
        Debug.Log("HPR_INPUT_ACTION_NATIVE_PREPARE_PASS");
    }
    public static void Verify()
    {
        Need(Application.isBatchMode,"fresh batch readback");
        var lines=File.ReadAllLines(Path.Combine(Out,"saved-fixture-sha.txt"));
        Action unchanged=()=>{foreach(var line in lines){string path=line.Substring(65);Need(Sha(path)==line.Substring(0,64),"saved original changed "+path);}};
        unchanged();
        var report=Scanner.Scan(Root);
        Need(report.status=="ISSUES_FOUND"&&report.errors==4&&report.reviews==1&&report.unverified==0&&report.playersInspected==3,
            "four actual broken saved contracts and one intentional runtime-assigned review");
        foreach(var pair in new[]{Bad+"|MISSING_ACTION_ID",Invalid+"|INVALID_ACTION_ID",InvalidPrefab+"|MISSING_DEFAULT_MAP",
            InvalidPrefab+"|MISSING_DEFAULT_SCHEME",UnsetPrefab+"|PLAYER_ACTION_ASSET_UNASSIGNED"})
        {
            var parts=pair.Split('|');Need(report.findings.Count(f=>f.path==parts[0]&&f.code==parts[1])==1,pair);
        }
        Need(!report.findings.Any(f=>f.path==Good||f.path==ValidPrefab||f.path==AssetPath),"valid native controls stay clear");
        // The real importer produces distinct saved references at a shared file
        // path; navigation must resolve their own local identities, not the main asset.
        var imported=AssetDatabase.LoadAllAssetsAtPath(AssetPath).OfType<InputActionReference>().ToArray();
        Need(imported.Length>=2,"multiple actual imported subassets required");
        foreach(var reference in imported)
        {
            Need(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(reference,out string guid,out long id),"imported reference identity");
            var finding=new Finding{path=AssetPath,sourceGuid=guid,sourceLocalId=id,sourceKind="reference"};
            Need(Scanner.ResolveSource(finding)==reference,"exact native imported reference selected");
        }
        foreach(var finding in report.findings)
        {
            var resolved=Scanner.ResolveSource(finding);
            Need(resolved!=null&&AssetDatabase.GetAssetPath(resolved)==finding.path,"actual finding source resolves");
            Need(finding.sourceKind=="reference"?resolved is InputActionReference:resolved is GameObject,
                "reference/prefab source type");
        }
        var canceled=Scanner.Scan(Root,(n,total)=>true);
        Need(canceled.status=="INCOMPLETE"&&canceled.unverified==1,"cancel cannot become clear");
        var invalid=Scanner.Scan("Assets/../Assets");
        Need(invalid.status=="INCOMPLETE","invalid scope");
        string output=Path.Combine(Out,"actual-native-findings.json");
        Scanner.Export(report,output);
        var saved=JsonUtility.FromJson<Report>(File.ReadAllText(output));
        Need(saved.status==report.status&&saved.findings.Count==report.findings.Count,"native JSON result/evidence");
        Need(saved.findings.Zip(report.findings,(a,b)=>a.sourceGuid==b.sourceGuid&&a.sourceLocalId==b.sourceLocalId&&
            a.sourceKind==b.sourceKind).All(x=>x),"native JSON retains exact source identity");
        var bytes=Sha(output);bool refused=false;
        try{Scanner.Export(report,output);}catch(IOException){refused=true;}
        Need(refused&&Sha(output)==bytes,"create-only export never overwritten");
        refused=false;
        try{Scanner.Export(report,Path.GetFullPath(Root+"/must-not-exist.json"));}catch(IOException){refused=true;}
        Need(refused&&!File.Exists(Root+"/must-not-exist.json"),"reject project write");
        unchanged();
        File.WriteAllText(Path.Combine(Out,"native-receipt.txt"),"HPR_INPUT_ACTION_NATIVE_BUYER_PASS\nunity="+Application.unityVersion+
            "\nactual_inputactions_subassets=PASS\nvalid_and_broken_references=PASS\nnested_inactive_PlayerInput=PASS\n"+
            "cancellation_and_create_only_export=PASS\nsaved_fixtures_unchanged=PASS\nexact_native_source_identity=PASS\n"+
            "errors="+report.errors+"\nreviews="+report.reviews+"\n");
        Debug.Log("HPR_INPUT_ACTION_NATIVE_BUYER_PASS");
    }
}
#endif
