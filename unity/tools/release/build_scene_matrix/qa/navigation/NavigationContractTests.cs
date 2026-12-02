// Private deterministic test of the actual OnGUI Find branch with a fake
// asset database. The same test executes the exact predecessor window.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Linq;
using HPR.BuildSceneMatrix;
using UnityEditor;
using UnityEngine;
static class NavigationContractTests
{
    const string A="aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    const string B="bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    const string Old="Assets/Original.unity",Moved="Assets/Moved.unity";
    static int checks;
    static readonly Type Window=typeof(HprBuildSceneMatrixWindow);
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool ok,string context){checks++;if(!ok)throw new Exception(context);}
    static void Set(HprBuildSceneMatrixWindow w,string field,object value)=>Window.GetField(field,Flags).SetValue(w,value);
    static string Status(HprBuildSceneMatrixWindow w)=>(string)Window.GetField("status",Flags).GetValue(w);
    static HprSceneProfile Profile(string id,string guid=null,string path=Old)
    {
        var p=new HprSceneProfile{Id=id,Title=id,Source="synthetic",AssetPath=""};
        if(guid!=null)p.Rows.Add(new HprSceneRow{Guid=guid,Path=path,Name="Original",Enabled=true,ListIndex=0,BuildIndex=0});
        return p;
    }
    static HprBuildSceneMatrixWindow Make(HprSceneProfile left,HprSceneProfile right,HprSceneBaseline history=null)
    {
        var w=new HprBuildSceneMatrixWindow();
        Set(w,"profiles",new List<HprSceneProfile>{left,right});Set(w,"left",0);Set(w,"right",1);
        Set(w,"differencesOnly",false);Set(w,"baseline",history);
        Window.GetMethod("Recompare",Flags).Invoke(w,null);
        return w;
    }
    static void Find(HprBuildSceneMatrixWindow w)
    {
        EditorGUIUtility.Pinged=null;AssetDatabase.Loaded.Clear();
        GUILayout.Offered.Clear();EditorGUILayout.HelpBoxes.Clear();GUILayout.NextButton="Find";
        Window.GetMethod("OnGUI",Flags).Invoke(w,null);
        GUILayout.NextButton=null;
        Check(GUILayout.Offered.Contains("Find")&&GUILayout.Disabled==0,"actual Find UI and balanced disabled scopes");
    }
    static SceneAsset Add(string guid,string path)
    {
        var scene=new SceneAsset{path=path};AssetDatabase.Paths[guid]=path;
        AssetDatabase.Guids[path]=guid;AssetDatabase.Scenes[path]=scene;return scene;
    }
    static void Main(string[] args)
    {
        var left=Profile("left",A);var right=Profile("right",A);
        AssetDatabase.Reset();var original=Add(A,Moved);var replacement=Add(B,Old);
        var w=Make(left,right);Find(w);
        Check(ReferenceEquals(EditorGUIUtility.Pinged,original),
            "Find must select original GUID rather than replacement at stale path");
        Check(!ReferenceEquals(EditorGUIUtility.Pinged,replacement)&&AssetDatabase.Loaded.SequenceEqual(new[]{Moved}),
            "replacement was never loaded");
        Check(Status(w).Contains(Moved),"moved asset location visible");
        AssetDatabase.Paths.Remove(A);Find(w);
        Check(EditorGUIUtility.Pinged==null&&AssetDatabase.Loaded.Count==0&&Status(w).Contains("Find refused"),
            "deleted original never selects replacement");
        AssetDatabase.Reset();original=Add(A,Old);Find(w);
        Check(ReferenceEquals(EditorGUIUtility.Pinged,original),"unchanged scene still navigates");
        AssetDatabase.Guids[Old]=B;Find(w);
        Check(EditorGUIUtility.Pinged==null&&AssetDatabase.Loaded.Count==0,"wrong reverse GUID refused before load");
        AssetDatabase.Guids[Old]=A;AssetDatabase.AfterLoad=()=>AssetDatabase.Guids[Old]=B;Find(w);
        Check(EditorGUIUtility.Pinged==null&&AssetDatabase.Loaded.Count==1,"identity changed during load refused");
        AssetDatabase.Reset();original=Add(A,Old);AssetDatabase.Scenes[Old]=new SceneAsset{path=Moved};Find(w);
        Check(EditorGUIUtility.Pinged==null,"wrong loaded object path refused");
        AssetDatabase.Reset();original=Add(A,Old);AssetDatabase.AfterLoad=()=>AssetDatabase.Paths[A]=Moved;Find(w);
        Check(EditorGUIUtility.Pinged==null,"forward mapping changed during load refused");
        AssetDatabase.Reset();Add(A,"Assets/NotScene.asset");Find(w);
        Check(EditorGUIUtility.Pinged==null&&AssetDatabase.Loaded.Count==0,"non-scene path refused");
        AssetDatabase.Reset();Add(A,Old);AssetDatabase.Scenes.Remove(Old);Find(w);
        Check(EditorGUIUtility.Pinged==null,"missing scene object refused");
        AssetDatabase.Reset();Add(A,Old);AssetDatabase.ThrowLookup=true;Find(w);
        Check(EditorGUIUtility.Pinged==null&&Status(w).Contains("Find failed"),"asset database failure handled");
        AssetDatabase.Reset();original=Add(A,Moved);replacement=Add(B,Old);
        var liveOnly=Make(left,Profile("empty"));Find(liveOnly);
        Check(ReferenceEquals(EditorGUIUtility.Pinged,original),"live reference-only row still navigates exact identity");
        var historicalPath=Path.Combine(args[0],"synthetic-reference.hpr-scenes");
        HprSceneBaseline.SaveNew(historicalPath,left,DateTimeOffset.UtcNow);
        var baseline=HprSceneBaseline.Load(historicalPath);
        var historicalOnly=Make(left,Profile("empty"),baseline);Find(historicalOnly);
        Check(EditorGUIUtility.Pinged==null&&AssetDatabase.Loaded.Count==0,"historical-only row cannot navigate");
        var historicalLive=Make(left,right,baseline);Find(historicalLive);
        Check(ReferenceEquals(EditorGUIUtility.Pinged,original),"historical row with live counterpart resolves original");
        foreach(string invalid in new[]{"","00000000000000000000000000000000","bad-guid","AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA"})
        {
            var unbound=Make(Profile("left",invalid),Profile("right",invalid));Find(unbound);
            Check(EditorGUIUtility.Pinged==null&&AssetDatabase.Loaded.Count==0,"unverified identity refuses path fallback: "+invalid);
        }
        Console.WriteLine("PRIVATE_SCENE_NAVIGATION_WINDOW_PASS assertions="+checks);
    }
}
