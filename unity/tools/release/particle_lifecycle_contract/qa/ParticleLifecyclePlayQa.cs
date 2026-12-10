#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
using HPR.ParticleLifecycleContract;

// Private independent Play Mode witness. Never included in the buyer archive.
public static class ParticleLifecyclePlayQa
{
    static string output;
    static GameObject root;
    static ParticleSystem finite, looping;
    static float started;
    static double deadline;
    static bool oldEnabled, done;
    static EnterPlayModeOptions oldOptions;
    static int stage, entered, returned;
    static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
    static void Write(string name,string body)
    {using(var f=new FileStream(Path.Combine(output,name),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine(body);}
    static ParticleSystem New(string name,Transform parent,bool loop)
    {
        var g=new GameObject(name);if(parent!=null)g.transform.SetParent(parent,false);
        var ps=g.AddComponent<ParticleSystem>();ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
        var m=ps.main;m.playOnAwake=false;m.loop=loop;m.duration=1;m.startLifetime=.2f;m.startDelay=0;
        m.simulationSpeed=1;m.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;m.stopAction=ParticleSystemStopAction.None;
        var em=ps.emission;em.enabled=true;em.rateOverTime=20;
        g.GetComponent<ParticleSystemRenderer>().enabled=false;return ps;
    }
    static string State()=> "time="+Time.time+" rootAlive="+finite.IsAlive(false)+" rootStopped="+finite.isStopped+
        " rootParticles="+finite.particleCount+" childAlive="+looping.IsAlive(false)+" childStopped="+looping.isStopped+
        " childParticles="+looping.particleCount+" hierarchyAlive="+finite.IsAlive(true);
    static void Finish(int code,string reason)
    {
        if(done)return;done=true;
        EditorApplication.playModeStateChanged-=Changed;EditorApplication.update-=Tick;
        if(root!=null)Object.DestroyImmediate(root);
        EditorSettings.enterPlayModeOptionsEnabled=oldEnabled;EditorSettings.enterPlayModeOptions=oldOptions;
        if(code!=0)Debug.LogError("HPR_PARTICLE_PLAY_FAIL "+reason);
        EditorApplication.Exit(code);
    }
    static void Changed(PlayModeStateChange state)
    {
        try{
            if(state==PlayModeStateChange.EnteredPlayMode)
            {
                entered++;
                Check(EditorApplication.isPlaying&&EditorSettings.enterPlayModeOptionsEnabled&&
                    (EditorSettings.enterPlayModeOptions&EnterPlayModeOptions.DisableDomainReload)!=0,"Actual Play Mode and retained test state.");
                var p=ParticleLifecycleNativeQa.Sample("MixedLifecycle");
                var review=LifecycleReview.Review(p,true,true,true);
                Check(review.incomplete&&review.reason.Contains("stable Edit Mode"),"Read-only tool refuses during Play Mode.");
                finite=New("PrivateFinite",null,false);root=finite.gameObject;looping=New("PrivateLoop",root.transform,true);
                finite.Play(false);looping.Play(false);started=Time.time;stage=1;
                Write("entered.txt",State());
            }
            if(state==PlayModeStateChange.EnteredEditMode&&entered==1)
            {
                returned++;Check(stage==3&&returned==1,"Actual returned Edit Mode.");
                var report=LifecycleReview.Review(ParticleLifecycleNativeQa.Sample("MixedLifecycle"),true,true,true);
                ParticleLifecycleNativeQa.Verify(report,true,true);
                Write("returned-report.json",JsonUtility.ToJson(report,true));
                Write("result.txt","HPR_PARTICLE_PLAY_WITNESS_PASS "+Application.unityVersion);
                Finish(0,"ok");
            }
        }catch(Exception e){Finish(6,e.ToString());}
    }
    static void Tick()
    {
        try{
            Check(EditorApplication.timeSinceStartup<deadline,"Private Play Mode witness timeout.");
            if(stage==1&&Time.time-started>=2.5f)
            {
                string observed=State();Write("natural-drain.txt",observed);
                Check(!finite.IsAlive(false)&&finite.isStopped&&finite.particleCount==0&&looping.IsAlive(false)&&finite.IsAlive(true),"Actual root/child completion distinction: "+observed);
                looping.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);stage=2;
            }
            else if(stage==2)
            {
                string observed=State();Write("explicit-stop.txt",observed);
                Check(!looping.IsAlive(false)&&looping.particleCount==0&&!finite.IsAlive(true),"Actual explicit stop cleared child and hierarchy: "+observed);
                Object.Destroy(root);root=null;stage=3;EditorApplication.ExitPlaymode();
            }
        }catch(Exception e){Finish(7,e.ToString());}
    }
    public static void Run()
    {
        output=Environment.GetEnvironmentVariable("HPR_PARTICLE_PLAY_OUT")??"";
        Check(Application.isBatchMode&&Directory.Exists(output)&&Directory.GetParent(Application.dataPath).FullName==Environment.GetEnvironmentVariable("HPR_PARTICLE_QA_PROJECT"),"Exact isolated private project only.");
        oldEnabled=EditorSettings.enterPlayModeOptionsEnabled;oldOptions=EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        deadline=EditorApplication.timeSinceStartup+180;
        EditorApplication.playModeStateChanged+=Changed;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
    }
}
#endif
