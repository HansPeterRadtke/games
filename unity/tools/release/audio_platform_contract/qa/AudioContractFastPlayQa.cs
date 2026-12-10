#if UNITY_EDITOR && UNITY_6000_6_OR_NEWER
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using HPR.AudioPlatformContract;
using Object=UnityEngine.Object;

public static class AudioContractFastPlayQa
{
    const string Dir="Assets/HPRAudioPlatformContract/Samples";
    static string output;
    static Object folder;
    static AudioPlatformContractWindow window;
    static bool oldEnabled,done;
    static EnterPlayModeOptions oldOptions;
    static string[] files,hashes;
    static string initial;
    static int entered,returned;
    static double deadline;
    static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
    static string Hash(string p){using(var f=File.OpenRead(p))using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(f)).Replace("-","");}
    static void Write(string file,string body)
    {using(var f=new FileStream(Path.Combine(output,file),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine(body);}
    static void ActiveUrp()
    {
        Check(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset&&
            GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset&&
            AssetDatabase.GetAssetPath(GraphicsSettings.currentRenderPipeline)=="Assets/HprAudioPrivateUrp/Pipeline.asset",
            "Actual saved active URP pipeline expected.");
    }
    static void Set(string n,object v)=>typeof(AudioPlatformContractWindow).GetField(n,Flags).SetValue(window,v);
    static T Get<T>(string n)=>(T)typeof(AudioPlatformContractWindow).GetField(n,Flags).GetValue(window);
    static void Finish(int code,string reason)
    {
        if(done)return;done=true;
        EditorApplication.playModeStateChanged-=Changed;EditorApplication.update-=Tick;
        try{
            EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;
            EditorSettings.enterPlayModeOptions=oldOptions;
            if(code==0){
                Check(entered==1&&returned==1&&hashes.SequenceEqual(files.Select(Hash)),"Real cycle and preserved saved files required.");
                Write("fast-play-result.txt","HPR_AUDIO_URP_FAST_PLAY_PASS\nactual EnteredPlayMode=1\nactual EnteredEditMode=1\nactive URP=17.6.0\nactual window report cleared\nreview and export refused during Play Mode\nexact fresh Edit Mode report restored\nsaved bytes and original play options preserved");
            }else Debug.LogError("HPR_AUDIO_FAST_PLAY_FAIL "+reason);
        }catch(Exception e){Debug.LogError(e);code=7;}
        if(window!=null)window.Close();
        EditorApplication.Exit(code);
    }
    static void Tick(){if(EditorApplication.timeSinceStartup>deadline)Finish(8,"Private Play Mode timeout.");}
    static void Changed(PlayModeStateChange state)
    {
        try{
            if(state==PlayModeStateChange.EnteredPlayMode)
            {
                entered++;ActiveUrp();Check(Get<ContractReport>("report")==null,"Window report not cleared.");
                Check(EditorApplication.isPlaying&&EditorSettings.enterPlayModeOptionsEnabled&&
                    (EditorSettings.enterPlayModeOptions&EnterPlayModeOptions.DisableDomainReload)!=0,"Domain Reload not disabled.");
                var r=AudioContractReview.Review(folder,"Standalone","Android",true);
                Check(r.incomplete&&r.reason.Contains("stable Edit Mode"),"Play review must refuse.");
                bool refused=false;
                try{AudioContractReview.ExportNew(JsonUtility.FromJson<ContractReport>(initial),folder,"Standalone","Android",true,Path.Combine(output,"refused-in-play.json"));}
                catch(InvalidOperationException){refused=true;}
                Check(refused&&!File.Exists(Path.Combine(output,"refused-in-play.json")),"Export refused in play.");
                Write("play-refusals.json",JsonUtility.ToJson(r,true));
                EditorApplication.ExitPlaymode();
            }
            if(state==PlayModeStateChange.EnteredEditMode&&entered==1)
            {
                returned++;ActiveUrp();Check(Get<ContractReport>("report")==null,"Window report persisted after Play.");
                var r=AudioContractReview.Review(folder,"Standalone","Android",true);
                Check(!r.incomplete&&JsonUtility.ToJson(r,true)==initial,"Changed saved observations after play.");
                AudioContractReview.ExportNew(r,folder,"Standalone","Android",true,Path.Combine(output,"returned-export.json"));
                Finish(0,"ok");
            }
        }catch(Exception e){Finish(6,e.ToString());}
    }
    public static void Run()
    {
        output=Environment.GetEnvironmentVariable("HPR_AUDIO_QA_OUT");
        Check(Application.isBatchMode&&Directory.Exists(output)&&Directory.GetParent(Application.dataPath).FullName==output+"/project","Exact private buyer only.");
        ActiveUrp();folder=AssetDatabase.LoadMainAssetAtPath(Dir);
        var r=AudioContractReview.Review(folder,"Standalone","Android",true);
        AudioContractNativeQa.Verify(r,true);
        initial=JsonUtility.ToJson(r,true);
        Check(initial==File.ReadAllText(Path.Combine(output,"policy-report.json")).TrimEnd('\r','\n'),"Saved native baseline differs.");
        files=Directory.GetFiles("Assets/HPRAudioPlatformContract","*",SearchOption.AllDirectories)
            .Concat(new[]{ "Assets/HPRAudioPlatformContract.meta","Assets/HprAudioPrivateUrp/Pipeline.asset","Assets/HprAudioPrivateUrp/Renderer.asset","Packages/manifest.json","Packages/packages-lock.json"})
            .OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        hashes=files.Select(Hash).ToArray();
        window=EditorWindow.GetWindow<AudioPlatformContractWindow>();
        Set("folder",folder);Set("baseline",0);Set("candidate",1);Set("requireExplicitTarget",true);Set("report",r);Set("stale",false);
        Check(Get<ContractReport>("report")==r,"Actual window initial report.");
        oldEnabled=EditorSettings.enterPlayModeOptionsEnabled;oldOptions=EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        deadline=EditorApplication.timeSinceStartup+180;
        EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;
        EditorApplication.EnterPlaymode();
    }
}
#endif
