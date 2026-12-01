#if UNITY_EDITOR
// Private typed native fixture; official Input System installed only in buyer.
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.Events;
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
    const string EventPrefab=Root+"/SavedActionEvents.prefab";
    const string InactiveEvents=Root+"/InactiveActionEvents.prefab";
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
    static void SavePlayer(string path,InputActionAsset asset,string map,string scheme,
        Action<PlayerInput,GameObject> configure=null)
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
            if(configure!=null)configure(pi,child);
            Need(PrefabUtility.SaveAsPrefabAsset(root,path)!=null,"Native fixture prefab saved");
        }
        finally{UnityEngine.Object.DestroyImmediate(root);}
    }
    static void SaveEventRoutes(PlayerInput pi,GameObject target,InputAction valid,bool active)
    {
        // Real InputSystem ActionEvent objects and public Unity persistent
        // listener APIs. Never invoke these callbacks in the private fixture.
        var gone=Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        var good=new PlayerInput.ActionEvent(valid);
        var broken=new PlayerInput.ActionEvent(gone,"Deleted action");
        var disabled=new PlayerInput.ActionEvent(gone,"Disabled listener");
        var empty=new PlayerInput.ActionEvent();
        var duplicate=new PlayerInput.ActionEvent(valid.id,"Renamed display label");
        foreach(var evt in new[]{good,broken,disabled,duplicate})
            UnityEventTools.AddBoolPersistentListener(evt,target.SetActive,true);
        disabled.SetPersistentListenerState(0,UnityEventCallState.Off);
        pi.actionEvents=new ReadOnlyArray<PlayerInput.ActionEvent>(new[]{good,broken,disabled,empty,duplicate});
        pi.notificationBehavior=active?PlayerNotifications.InvokeUnityEvents:PlayerNotifications.SendMessages;
        // A real persisted renamed-method fixture: add a second valid listener
        // first, then corrupt only its saved method name on this private prefab.
        var events=pi.actionEvents.ToArray();
        UnityEventTools.AddBoolPersistentListener(events[0],target.SetActive,true);
        pi.actionEvents=new ReadOnlyArray<PlayerInput.ActionEvent>(events);
        using(var serialized=new SerializedObject(pi))
        {
            var rows=serialized.FindProperty("m_ActionEvents");
            Need(rows!=null&&rows.isArray&&rows.arraySize==5,"actual serialized event rows");
            var calls=rows.GetArrayElementAtIndex(0).FindPropertyRelative("m_PersistentCalls.m_Calls");
            Need(calls!=null&&calls.isArray&&calls.arraySize==2,"actual serialized persistent listener entries");
            var method=calls.GetArrayElementAtIndex(1).FindPropertyRelative("m_MethodName");
            Need(method!=null&&method.stringValue=="SetActive","actual saved method before simulated rename");
            method.stringValue="HprRemovedCallbackName";
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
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
        SavePlayer(EventPrefab,asset,"Gameplay","Keyboard",(pi,target)=>SaveEventRoutes(pi,target,move,true));
        SavePlayer(InactiveEvents,asset,"Gameplay","Keyboard",(pi,target)=>SaveEventRoutes(pi,target,move,false));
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
        Need(report.status=="ISSUES_FOUND"&&report.errors==6&&report.reviews==4&&report.unverified==0&&report.playersInspected==5,
            "original saved errors plus disconnected event and removed callback, disabled/empty/duplicate reviews");
        Need(report.playersUsingUnityEvents==1&&report.actionEventRoutesInspected==5&&
            report.persistentListenerEntriesInspected==5&&report.connectedCallbackEntriesInspected==3,"actual saved event and listener coverage");
        Need(report.findings.Count(f=>f.path==EventPrefab&&f.code=="MISSING_EVENT_ACTION"&&f.severity=="ERROR")==1,
            "configured missing event route is error");
        Need(report.findings.Count(f=>f.path==EventPrefab&&f.code=="MISSING_EVENT_ACTION"&&f.severity=="REVIEW")==1,
            "disabled missing event route is review");
        Need(report.findings.Count(f=>f.path==EventPrefab&&f.code=="EVENT_ACTION_ID_UNSET"&&f.severity=="REVIEW")==1,
            "unconfigured empty event row is review");
        Need(report.findings.Count(f=>f.path==EventPrefab&&f.code=="DUPLICATE_CONFIGURED_EVENT_ROUTE"&&f.severity=="REVIEW")==1,
            "duplicate configured stable GUID is review");
        Need(report.findings.Count(f=>f.path==EventPrefab&&f.code=="MISSING_EVENT_CALLBACK_METHOD"&&
            f.severity=="ERROR"&&f.location.Contains("Listener [1]")&&f.message.Contains("HprRemovedCallbackName"))==1,
            "saved renamed callback detected after reopen without invocation");
        Need(!report.findings.Any(f=>f.path==InactiveEvents),"inactive notification mode ignores retained event rows");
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
        Need(saved.playersUsingUnityEvents==1&&saved.actionEventRoutesInspected==5&&
            saved.persistentListenerEntriesInspected==5&&saved.connectedCallbackEntriesInspected==3,"native JSON event coverage roundtrip");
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
            "cancellation_and_create_only_export=PASS\nsaved_fixtures_unchanged=PASS\nexact_native_source_identity=PASS\nsaved_action_event_routes_and_listener_states=PASS\n"+
            "errors="+report.errors+"\nreviews="+report.reviews+"\n");
        Debug.Log("HPR_INPUT_ACTION_NATIVE_BUYER_PASS");
    }
}
#endif
