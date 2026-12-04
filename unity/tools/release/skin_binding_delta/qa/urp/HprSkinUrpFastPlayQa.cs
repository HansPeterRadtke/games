#if UNITY_EDITOR
// Private lifecycle fixture. Actual native mode changes, not actual GUI clicks.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using HPR.SkinBindingDelta;
using Object=UnityEngine.Object;

public static class HprSkinUrpFastPlayQa
{
    static string Out=>Environment.GetEnvironmentVariable("HPR_SKIN_FAST_OUT");
    static readonly object domain=new object();
    static object original;
    static SkinBindingWindow window;
    static int stage,cycle;
    static double deadline,phase;
    static bool oldEnabled;
    static EnterPlayModeOptions oldOptions;
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool v,string why){if(!v)throw new InvalidOperationException(why);}
    static void Active()=>Check(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset,"active native URP");
    static void Mark(string v){File.AppendAllText(Path.Combine(Out,"fast-play-cases.txt"),v+"\n");Debug.Log("HPR_SKIN_FAST "+v);}
    static Capture Captured(string name)=>(Capture)typeof(SkinBindingWindow).GetField(name,Flags).GetValue(window);
    static void Call(string name)=>typeof(SkinBindingWindow).GetMethod(name,Flags).Invoke(window,null);
    static SkinnedMeshRenderer Renderer()
    {
        var g=GameObject.Find("QA equipment");
        Check(g!=null&&g.scene.path=="Assets/HprPrivateSkinQa.unity","actual loaded saved skin fixture");
        var r=g.GetComponent<SkinnedMeshRenderer>();Check(r!=null&&r.sharedMesh!=null,"real renderer");return r;
    }
    static void CaptureEdit()
    {
        Active();Check(!EditorApplication.isPlayingOrWillChangePlaymode,"stable native Edit Mode");
        var r=Renderer();
        typeof(SkinBindingWindow).GetField("target",Flags).SetValue(window,r);
        Call("CaptureBase");Call("CaptureCurrent");
        var a=Captured("baseline");var b=Captured("current");
        Check(a!=null&&b!=null&&a.complete&&b.complete,"actual Edit captures");
        var d=SkinBindingProbe.Compare(a,b);
        Check(d.comparable&&d.rows.Count==5&&d.rows.All(x=>x.state=="Same live reference"),"five saved actual weighted slots agree");
        Mark("cycle "+cycle+" stable Edit Mode captures five weighted slots");
    }
    public static void Start()
    {
        try {
            Check(!Application.isBatchMode&&!EditorApplication.isPlayingOrWillChangePlaymode,"native graphical Edit Mode");
            Check(Application.dataPath=="/data/tmp/hpr-private-native-candidate-lightmap-beee77b8-urp/buyer/Assets"&&Directory.Exists(Out)&&Out.EndsWith("/wave216-CALTASK_beee77b87c1da878ec75/skin-fast-play"),"isolated fixture only");
            Check(!File.Exists(Path.Combine(Out,"fast-play-cases.txt")),"fresh result");
            EditorSceneManager.OpenScene("Assets/HprPrivateSkinQa.unity",OpenSceneMode.Single);Active();
            oldEnabled=EditorSettings.enterPlayModeOptionsEnabled;oldOptions=EditorSettings.enterPlayModeOptions;
            original=domain;
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            window=SkinBindingWindow.Open();window.Show();
            Check(Captured("baseline")==null&&Captured("current")==null,"fresh window");
            // Native non-readable runtime mesh clone: accept only actual
            // complete observed data or explicit not-comparable result.
            var renderer=Renderer();var source=renderer.sharedMesh;
            var clone=Object.Instantiate(source);clone.UploadMeshData(true);
            Check(!clone.isReadable,"actual non-readable mesh clone");
            try {
                renderer.sharedMesh=clone;
                var c=SkinBindingProbe.Read(renderer);
                if(c.complete)Check(c.applicable&&c.vertices==4&&c.weights==8&&c.used.Count==5,"actual complete non-readable Editor observation");
                else Check(c.used.Count==0&&!SkinBindingProbe.Compare(c,c).comparable,"non-readable data fails closed");
                Mark("non-readable native mesh clone: "+(c.complete?"complete actual weight observation":"explicitly incomplete; no equality claim"));
            }finally{renderer.sharedMesh=source;Object.DestroyImmediate(clone);}
            // All fixture assignments are restored; preserve saved scene.
            Check(EditorSceneManager.SaveScene(renderer.gameObject.scene),"save restored private fixture");
            cycle=1;CaptureEdit();stage=0;deadline=EditorApplication.timeSinceStartup+180;phase=EditorApplication.timeSinceStartup;
            EditorApplication.update+=Tick;EditorApplication.isPlaying=true;
        }catch(Exception e){Fail(e);}
    }
    static void Tick()
    {
        try{
            Check(EditorApplication.timeSinceStartup<deadline,"native lifecycle timeout stage "+stage);
            Check(ReferenceEquals(domain,original),"same managed domain");
            Check(EditorSettings.enterPlayModeOptionsEnabled&&EditorSettings.enterPlayModeOptions==EnterPlayModeOptions.DisableDomainReload,"fast Play Mode settings");
            Active();Check(window!=null,"same live window");
            if(stage==0&&EditorApplication.isPlaying&&EditorApplication.timeSinceStartup-phase>1)
            {
                Check(Captured("baseline")==null&&Captured("current")==null,"Play Mode clears previous captures");
                var actual=SkinBindingProbe.Read(Renderer());
                Check(!actual.complete&&actual.reason.Contains("Edit Mode")&&!SkinBindingProbe.Compare(actual,actual).comparable,"native Play Mode capture refuses safely");
                Mark("cycle "+cycle+" actual Play Mode: prior captures cleared; Edit-only capture refuses");
                EditorApplication.isPlaying=false;stage=1;phase=EditorApplication.timeSinceStartup;
            }
            else if(stage==1&&!EditorApplication.isPlayingOrWillChangePlaymode&&EditorApplication.timeSinceStartup-phase>1)
            {
                Check(Captured("baseline")==null&&Captured("current")==null,"Edit Mode return has no stale captures");
                Mark("cycle "+cycle+" returned to Edit Mode with empty captures");
                CaptureEdit();
                if(cycle==1){cycle=2;stage=0;phase=EditorApplication.timeSinceStartup;EditorApplication.isPlaying=true;}
                else{
                    EditorApplication.update-=Tick;
                    EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;
                    Check(EditorSettings.enterPlayModeOptionsEnabled==oldEnabled&&EditorSettings.enterPlayModeOptions==oldOptions,"settings restored");
                    window.Close();AssetDatabase.SaveAssets();
                    Mark("HPR_SKIN_FAST_PLAY_TWO_CYCLES_PASS");
                    File.WriteAllText(Path.Combine(Out,"native-result.txt"),"HPR_SKIN_FAST_PLAY_TWO_CYCLES_PASS\n");
                    EditorApplication.Exit(0);
                }
            }
        }catch(Exception e){Fail(e);}
    }
    static void Fail(Exception e)
    {
        EditorApplication.update-=Tick;Debug.LogError("HPR_SKIN_FAST_FAIL "+e);
        if(Directory.Exists(Out))File.WriteAllText(Path.Combine(Out,"FAIL.txt"),e.ToString());
        if(original!=null){EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;}
        EditorApplication.Exit(9);
    }
}
#endif
