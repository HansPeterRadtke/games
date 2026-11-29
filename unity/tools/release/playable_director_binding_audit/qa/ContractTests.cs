// Private executable .NET QA of simulated API calls, NOT native Unity Editor.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HPR.PlayableBindingAudit;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
public static class ContractTests
{
    static int verified;
    static void Assert(bool ok,string message) { if(!ok) throw new Exception("QA FAILED: "+message); verified++; }
    static PlayableDirector Setup(PlayableBinding[] outputs, bool assign = true)
    {
        AssetDatabase.guids = new[]{"aa"};
        AssetDatabase.paths.Clear();AssetDatabase.paths["aa"]="Assets/Test.prefab";
        PrefabUtility.prefabs.Clear(); PrefabUtility.unloadCount=0;PrefabUtility.throwOnUnload=false;
        EditorUtility.progressCalls=0;EditorUtility.progressClears=0;EditorUtility.cancelOnCall=0;
        EditorUtility.throwOnProgress=false; EditorApplication.isCompiling=false;
        var game=new GameObject {name="Test prefab"};
        var dir=new PlayableDirector {name="Director", playableAsset=new PlayableAsset { outputs=outputs }};
        game.Add(dir);PrefabUtility.prefabs.Add("Assets/Test.prefab",game);
        if(assign)
            foreach(var o in outputs.Where(x=>x.sourceObject!=null && x.outputTargetType!=null))
                dir.bindings[o.sourceObject] = new TestTrackTarget();
        return dir;
    }
    sealed class TestTrackTarget : UnityEngine.Object { }
    static PlayableBinding Required(UnityEngine.Object key=null,Type required=null) => new PlayableBinding
    {streamName="Camera track",sourceObject=key??new UnityEngine.Object(), outputTargetType=required??typeof(TestTrackTarget)};
    static void Main()
    {
        var sample=Required();
        Setup(new[]{sample}); var pass=BindingScanner.Scan();
        Assert(pass.status=="CLEAR_WITH_LIMITS" && pass.outputsWithBinding==1,"present correct binding clear within limits");
        Assert(pass.prefabsVisited==1 && pass.directorsVisited==1 && pass.outputsRequiringTarget==1,"visited exactly one valid typed output");
        Assert(PrefabUtility.unloadCount==1 && EditorUtility.progressClears==1,"successful scan unloaded and cleared progress");
        Setup(new[]{sample, new PlayableBinding {
            sourceObject = sample.sourceObject, outputTargetType = sample.outputTargetType,
            streamName = "Same key, distinct output" }});
        var shared = BindingScanner.Scan();
        Assert(shared.status == "REVIEW_REQUIRED" && shared.findings.Count == 1 &&
            shared.findings[0].category == "REUSED_OUTPUT_BINDING_KEY_REVIEW",
            "multiple required output streams sharing a key are reviewed, not broken automatically");
        Assert(shared.outputsRequiringTarget == 2 && shared.outputsWithBinding == 2,
            "shared keyed outputs still count as bound, without inventing missing bindings");
        Setup(new[]{sample},assign:false);var missing=BindingScanner.Scan();
        Assert(missing.status=="REVIEW_REQUIRED" && missing.outputsWithoutBinding==1,"missing expected generic binding review");
        Assert(missing.findings.Single().category=="MISSING_TRACK_BINDING_REVIEW","missing binding correctly classified");
        Setup(new[]{sample});var changed=PrefabUtility.prefabs["Assets/Test.prefab"].components.OfType<PlayableDirector>().Single();
        changed.bindings[sample.sourceObject] = new GameObject();var mismatch=BindingScanner.Scan();
        Assert(mismatch.status=="REVIEW_REQUIRED" && mismatch.findings.Single().category=="BINDING_TYPE_REVIEW","mismatched type is review only");
        Setup(new[]{new PlayableBinding {streamName="none",sourceObject=null,outputTargetType=typeof(TestTrackTarget)}});
        var unkeyed=BindingScanner.Scan();
        Assert(unkeyed.status=="REVIEW_REQUIRED" && unkeyed.outputsWithoutInspectableKey==1,"required but unkeyed output review");
        Setup(new[]{new PlayableBinding {streamName="signal",sourceObject=new UnityEngine.Object(),outputTargetType=null}});
        var optional=BindingScanner.Scan();
        Assert(optional.outputsNotRequiringTarget==1 && optional.status=="REVIEW_REQUIRED","no required outputs cannot certify project clear");
        Setup(new[]{sample});PrefabUtility.prefabs["Assets/Test.prefab"].components.OfType<PlayableDirector>().Single().playableAsset=null;
        var missingAsset=BindingScanner.Scan();
        Assert(missingAsset.directorsWithoutPlayableAsset==1 && missingAsset.status=="REVIEW_REQUIRED","director no asset review");
        Setup(new[]{sample});PrefabUtility.prefabs["Assets/Test.prefab"].components.Clear();
        Assert(BindingScanner.Scan().status=="REVIEW_REQUIRED","no director is not certified clear");
        Setup(new[]{sample});PrefabUtility.prefabs["Assets/Test.prefab"].components.OfType<PlayableDirector>().Single().throwOnGenericBinding=true;
        Assert(BindingScanner.Scan().status=="INCOMPLETE" && PrefabUtility.unloadCount==1,"binding API exception fails closed but unloads");
        Setup(new[]{sample});PrefabUtility.prefabs.Clear();
        Assert(BindingScanner.Scan().status=="INCOMPLETE","missing prefab load fails closed");
        Setup(new[]{sample});EditorUtility.cancelOnCall=1;
        var canceled=BindingScanner.Scan();
        Assert(canceled.status=="INCOMPLETE" && canceled.findings.Single().category=="SCAN_CANCELED","cancel not clean");
        Assert(PrefabUtility.unloadCount==0 && EditorUtility.progressClears==1,"cancel before preview unload clears progress");
        Setup(new[]{sample});EditorUtility.throwOnProgress=true;
        Assert(BindingScanner.Scan().status=="INCOMPLETE" && EditorUtility.progressClears==1,"unavailable progress fails closed");
        Setup(new[]{sample});EditorApplication.isCompiling=true;
        Assert(BindingScanner.Scan().status=="INCOMPLETE","compiling fails closed");
        Setup(new[]{sample});AssetDatabase.paths.Clear();
        Assert(BindingScanner.Scan().status=="INCOMPLETE","unresolvable GUID fails closed");
        Setup(new[]{sample});AssetDatabase.paths["aa"]="Packages/Other.prefab";
        Assert(BindingScanner.Scan().status=="INCOMPLETE","escaped asset path fails closed");
        Setup(new[]{sample});AssetDatabase.guids = Enumerable.Range(0,BindingScanner.MaximumPrefabs+1).Select(x=>"g"+x).ToArray();
        Assert(BindingScanner.Scan().status=="INCOMPLETE","prefab cap fails closed");
        Setup(new[]{sample});var over=Enumerable.Range(0,BindingScanner.MaximumOutputs+1)
            .Select(x=>new PlayableBinding {streamName="clip"+x,sourceObject=new UnityEngine.Object(),outputTargetType=null}).ToArray();
        Setup(over);Assert(BindingScanner.Scan().status=="INCOMPLETE","output cap fails closed");
        Setup(new[]{sample});PrefabUtility.throwOnUnload=true;
        Assert(BindingScanner.Scan().status=="INCOMPLETE","preview unload failure fails closed");
        Setup(new[]{sample});var only = PrefabUtility.prefabs["Assets/Test.prefab"]
            .components.OfType<PlayableDirector>().Single();
        only.playableAsset = new PlayableAsset { outputs = null };
        Assert(BindingScanner.Scan().status == "INCOMPLETE",
            "null outputs enumeration fails closed");
        Setup(new[]{sample});
        var second = new PlayableDirector { playableAsset = new PlayableAsset { outputs = new[]{Required()} } };
        second.name = "Missing second director";
        PrefabUtility.prefabs["Assets/Test.prefab"].Add(second);
        var mixed=BindingScanner.Scan();
        Assert(mixed.directorsVisited == 2 && mixed.status == "REVIEW_REQUIRED" &&
            mixed.outputsWithBinding == 1 && mixed.outputsWithoutBinding == 1,
            "mixed correct and missing directors are not reported clear");
        Setup(new[]{sample});
        AssetDatabase.guids = new[] {"aa", "bb"};
        AssetDatabase.paths["bb"] = "Assets/ZZ_Second.prefab";
        var secondPrefab = new GameObject {name="Second"};
        var secondDirector = new PlayableDirector {playableAsset=new PlayableAsset {outputs=new[]{sample}}};
        secondPrefab.Add(secondDirector);
        PrefabUtility.prefabs["Assets/ZZ_Second.prefab"] = secondPrefab;
        EditorUtility.cancelOnCall=2;
        var interrupted=BindingScanner.Scan();
        Assert(interrupted.status == "INCOMPLETE" && interrupted.prefabsVisited == 1,
            "cancel between prefab files remains incomplete");
        Assert(PrefabUtility.unloadCount == 1 && EditorUtility.progressClears == 1,
            "interrupted scan unloads visited preview and clears progress");
        Setup(new[]{sample});
        AssetDatabase.guids=null;
        Assert(BindingScanner.Scan().status=="INCOMPLETE", "null asset query fails closed");

        Setup(new[]{sample});
        string dir=Path.Combine(Path.GetTempPath(),"hpr-binding-qa-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string original=Application.dataPath;
        try
        {
            string project=Path.Combine(dir,"project"); Directory.CreateDirectory(Path.Combine(project,"Assets"));
            Application.dataPath=Path.Combine(project,"Assets");
            string newReport=Path.Combine(dir,"binding.json");
            BindingWindow.ExportFreshJson(newReport,BindingScanner.Scan());
            Assert(File.ReadAllText(newReport).Contains("CLEAR_WITH_LIMITS"),"create-only JSON output has status");
            bool denied=false;try{BindingWindow.ExportFreshJson(newReport,BindingScanner.Scan());}catch(IOException){denied=true;}
            Assert(denied,"existing report cannot be overwritten");
            denied=false;try{BindingWindow.ExportFreshJson(Path.Combine(project,"Assets","no.json"),BindingScanner.Scan());}catch(IOException){denied=true;}
            Assert(denied,"output inside buyer project rejected");
            string symlink=Path.Combine(dir,"alias");Directory.CreateSymbolicLink(symlink,Path.Combine(project,"Assets"));
            denied=false;try{BindingWindow.ExportFreshJson(Path.Combine(symlink,"no.json"),BindingScanner.Scan());}catch(IOException){denied=true;}
            Assert(denied && !File.Exists(Path.Combine(project,"Assets","no.json")),"linked output cannot bypass project guard");
            Directory.Delete(symlink);
        }
        finally {Application.dataPath=original;Directory.Delete(dir,true);}
        Setup(new[]{sample});var window=BindingWindow.Open();var field=typeof(BindingWindow).GetField("report",BindingFlags.NonPublic|BindingFlags.Instance);
        var ongui=typeof(BindingWindow).GetMethod("OnGUI",BindingFlags.NonPublic|BindingFlags.Instance);
        Assert(field!=null && ongui!=null,"UI accepts introspection in private fake API");
        var large=new BindingReport {status="REVIEW_REQUIRED",directorsVisited=1};
        for(int i=0;i<100;i++)large.findings.Add(new BindingFinding {prefab=i%2==0?"Assets/A.prefab":"Assets/B.prefab",
            category="MISSING_TRACK_BINDING_REVIEW",output="Output"+i,details="Check playback"});
        field.SetValue(window,large);GUILayout.Buttons.Clear();EditorGUILayout.Labels.Clear();EditorGUILayout.HelpBoxes.Clear();
        ongui.Invoke(window,null);
        Assert(GUILayout.Buttons.Count(x=>x.StartsWith("Select prefab:"))==2,"one navigation button per group");
        Assert(EditorGUILayout.Labels.Count(x=>x.StartsWith("MISSING_TRACK_BINDING_REVIEW"))==80,"UI capped at eighty rows");
        Assert(large.findings.Count==100 && EditorGUILayout.HelpBoxes.Any(x=>x.Contains("100")),"full report retained with visible count warning");
        Console.WriteLine("SIMULATED_PLAYABLE_BINDING_CONTRACT_PASS assertions="+verified);
        Console.WriteLine("NOT_NATIVE_UNITY_EDITOR_IMPORT_OR_BUYER_ACCEPTANCE");
    }
}
