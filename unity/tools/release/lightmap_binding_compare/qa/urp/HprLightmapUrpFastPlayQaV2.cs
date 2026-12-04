#if UNITY_EDITOR
// Private lifecycle acceptance, not distributed vendor code. Synthetic lighting
// assignments use actual renderer properties; no claim of rendered-pixel quality.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using HPR.LightmapBindingCompare;
using Object=UnityEngine.Object;

public static class HprLightmapUrpFastPlayQa
{
    static string Out=>Environment.GetEnvironmentVariable("HPR_LIGHTMAP_FAST_OUT");
    static readonly object domain=new object();
    static object originalDomain;
    static LightmapBindingWindow window;
    static int stage,cycle;
    static double deadline,phase;
    static bool oldEnabled;
    static EnterPlayModeOptions oldOptions;
    static Snapshot Captured(string name)=>(Snapshot)typeof(LightmapBindingWindow).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(window);
    static void Call(string name)=>typeof(LightmapBindingWindow).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(window,null);
    static void Check(bool v,string why){if(!v)throw new InvalidOperationException(why);}
    static void Active()=>Check(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset,"active native URP");
    static void Mark(string v){File.AppendAllText(Path.Combine(Out,"fast-play-cases.txt"),v+"\n");Debug.Log("HPR_LIGHTMAP_FAST "+v);}
    static Renderer Wall()
    {
        var g=GameObject.Find("QA wall A");
        Check(g!=null&&g.scene.path=="Assets/HprPrivateLightmapQa.unity","actual loaded saved fixture");
        return g.GetComponent<Renderer>();
    }
    static void OpenFresh()
    {
        if(window!=null)window.Close();
        window=LightmapBindingWindow.Open();window.Show();
        Check(Captured("baseline")==null&&Captured("current")==null,"fresh window resets captures");
    }
    static void Probe(bool playing)
    {
        Active();var r=Wall();Check(r!=null,"real renderer");
        var a=LightmapBindingProbe.Capture(new[]{r},"Private lifecycle fixture");
        Check(a.playing==playing&&a.rows.Count==1&&!a.partial,"actual mode and one real renderer");
        var b=a.rows[0];var actual=LightmapBindingProbe.Compare(a,a);
        if(b.state=="Unresolved"&&string.IsNullOrEmpty(b.id))
            Check(actual.Count==2&&actual.All(x=>x.state=="Unresolved"),"unresolved identities on both sides, no equality claim");
        else Check(actual.Count==1,"one observed identity comparison");
        if(b.state=="Bound")Check(actual[0].state=="Same binding"&&!string.IsNullOrEmpty(b.id),"bound identity equality");
        else if(b.state=="Unassigned"||b.state=="Contributor only")Check(actual[0].state=="Same assignment state"&&!string.IsNullOrEmpty(b.id),"unassigned identity equality only");
        else if(b.state=="Unresolved")Check(actual.All(x=>x.state=="Unresolved"),"unresolved must never certify equality");
        else Check(actual[0].state=="Review required","invalid/missing map must require review");
        Mark("cycle "+cycle+" actual "+(playing?"Play":"Edit")+" mode: "+b.state+" -> "+actual[0].state);
    }
    public static void Start()
    {
        try {
            Check(!Application.isBatchMode&&!EditorApplication.isPlayingOrWillChangePlaymode,"native graphical edit start");
            Check(Application.dataPath=="/data/tmp/hpr-private-native-candidate-lightmap-beee77b8-urp/buyer/Assets"&&Directory.Exists(Out)&&Out.EndsWith("/wave216-CALTASK_beee77b87c1da878ec75/fast-play"),"isolated fixture only");
            Check(!File.Exists(Path.Combine(Out,"fast-play-cases.txt")),"fresh result");
            EditorSceneManager.OpenScene("Assets/HprPrivateLightmapQa.unity",OpenSceneMode.Single);
            Active();oldEnabled=EditorSettings.enterPlayModeOptionsEnabled;oldOptions=EditorSettings.enterPlayModeOptions;
            originalDomain=domain;EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            OpenFresh();cycle=1;stage=0;deadline=EditorApplication.timeSinceStartup+180;phase=EditorApplication.timeSinceStartup;
            EditorApplication.update+=Tick;EditorApplication.isPlaying=true;
        }catch(Exception e){Fail(e);}
    }
    static void Tick()
    {
        try {
            Check(EditorApplication.timeSinceStartup<deadline,"lifecycle timeout stage "+stage);
            Check(ReferenceEquals(domain,originalDomain),"same managed domain");
            Check(EditorSettings.enterPlayModeOptionsEnabled&&EditorSettings.enterPlayModeOptions==EnterPlayModeOptions.DisableDomainReload,"native fast Play settings");
            if(stage==0&&EditorApplication.isPlaying&&EditorApplication.timeSinceStartup-phase>1)
            {
                Probe(true);
                // No claim that saved identities remain valid after scene reload.
                // The live inspector must display actual state, not stale data.
                Selection.objects=new Object[]{Wall().gameObject};
                phase=EditorApplication.timeSinceStartup;stage=1;
            }
            else if(stage==1&&EditorApplication.isPlaying&&EditorApplication.timeSinceStartup-phase>1)
            {
                Check(Selection.gameObjects.Length==1&&Selection.gameObjects[0]==Wall().gameObject,"actual selected runtime scene object");
                Call("CaptureBase");
                var a=Captured("baseline");Check(a!=null&&a.playing&&a.rows.Count==1,"window captures actual Play Mode observation");
                Call("CaptureCurrent");var b=Captured("current");Check(b!=null&&b.playing&&b.rows.Count==1,"window captures current Play Mode observation");
                var delta=LightmapBindingProbe.Compare(a,b);Check(delta.Count>=1&&delta.Count<=2,"window comparison available");
                if(string.IsNullOrEmpty(a.rows[0].id)||string.IsNullOrEmpty(b.rows[0].id))Check(delta.All(x=>x.state=="Unresolved"||x.state=="Newly selected"||x.state=="Not selected now"),"unresolved runtime identity cannot certify equality");
                Mark("cycle "+cycle+" actual window lifecycle comparison: "+delta[0].state+" (private direct button actions, not GUI clicks)");
                EditorApplication.isPlaying=false;stage=2;phase=EditorApplication.timeSinceStartup;
            }
            else if(stage==2&&!EditorApplication.isPlayingOrWillChangePlaymode&&EditorApplication.timeSinceStartup-phase>1)
            {
                Probe(false);OpenFresh();Mark("cycle "+cycle+" returned to Edit Mode; fresh window cleared captures");
                if(cycle==1){cycle=2;stage=0;phase=EditorApplication.timeSinceStartup;EditorApplication.isPlaying=true;}
                else{
                    EditorApplication.update-=Tick;
                    EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;
                    Check(EditorSettings.enterPlayModeOptionsEnabled==oldEnabled&&EditorSettings.enterPlayModeOptions==oldOptions,"settings restored");
                    AssetDatabase.SaveAssets();
                    Mark("HPR_LIGHTMAP_FAST_PLAY_TWO_CYCLES_PASS");
                    File.WriteAllText(Path.Combine(Out,"native-result.txt"),"HPR_LIGHTMAP_FAST_PLAY_TWO_CYCLES_PASS\n");
                    EditorApplication.Exit(0);
                }
            }
        }catch(Exception e){Fail(e);}
    }
    static void Fail(Exception e)
    {
        EditorApplication.update-=Tick;Debug.LogError("HPR_LIGHTMAP_FAST_FAIL "+e);
        if(Directory.Exists(Out))File.WriteAllText(Path.Combine(Out,"FAIL.txt"),e.ToString());
        if(originalDomain!=null){EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;}
        EditorApplication.Exit(9);
    }
}
#endif
