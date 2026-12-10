#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using HPR.ParticleLifecycleContract;
using Object=UnityEngine.Object;

public static class ParticleLifecycleNativeQa
{
    const string Root="Assets/HPRParticleLifecycleContract", Samples=Root+"/Samples";
    static string Output=>Environment.GetEnvironmentVariable("HPR_PARTICLE_QA_OUT");
    static void Check(bool v,string m){if(!v)throw new InvalidOperationException(m);}
    static void Scope()
    {
        Check(Application.isBatchMode&&Directory.Exists(Output)&&
              Directory.GetParent(Application.dataPath).FullName==(Environment.GetEnvironmentVariable("HPR_PARTICLE_QA_PROJECT")??Output+"/project"),"Exact private project only.");
    }
    static void Write(string name,LifecycleReport r)
    {using(var f=new FileStream(Path.Combine(Output,name),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine(JsonUtility.ToJson(r,true));}
    static void Marker(string file,string body)
    {using(var f=new FileStream(Path.Combine(Output,file),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine(body);}
    static ParticleSystem Create(string name,Transform parent=null)
    {
        var g=new GameObject(name);
        if(parent!=null)g.transform.SetParent(parent,false);
        var ps=g.AddComponent<ParticleSystem>();
        ps.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
        var m=ps.main;m.playOnAwake=false;m.loop=false;m.duration=1;
        m.startLifetime=.25f;m.startDelay=0;m.simulationSpeed=1;m.maxParticles=64;
        m.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
        m.ringBufferMode=ParticleSystemRingBufferMode.Disabled;m.stopAction=ParticleSystemStopAction.None;
        var em=ps.emission;em.enabled=true;em.rateOverTime=5;em.SetBursts(Array.Empty<ParticleSystem.Burst>());
        // Configuration-only samples. No visual effect artwork, no runtime scripts.
        var renderer=g.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=null;renderer.enabled=false;
        return ps;
    }
    static void Save(ParticleSystem root,string path)
    {
        try{Check(!File.Exists(path),"Only new private prefab.");Check(PrefabUtility.SaveAsPrefabAsset(root.gameObject,path)!=null,"Native saved prefab.");}
        finally{Object.DestroyImmediate(root.gameObject);}
    }
    public static void Build()
    {
        Scope();Check(!File.Exists(Samples+"/FiniteReference.prefab")&&!File.Exists(Samples+"/MixedLifecycle.prefab"),"Fresh author only.");
        var finite=Create("FiniteReference");var fm=finite.main;fm.stopAction=ParticleSystemStopAction.Callback;
        var burst=Create("DeathBurst",finite.transform);var em=burst.emission;
        em.rateOverTime=0;em.SetBursts(new[]{new ParticleSystem.Burst(0,(short)3)});
        var sub=finite.subEmitters;sub.enabled=true;sub.AddSubEmitter(burst,ParticleSystemSubEmitterType.Death,ParticleSystemSubEmitterProperties.InheritNothing,1);
        Save(finite,Samples+"/FiniteReference.prefab");
        var root=Create("MixedLifecycle");
        var loop=Create("LoopChild",root.transform);var lm=loop.main;lm.loop=true;lm.ringBufferMode=ParticleSystemRingBufferMode.PauseUntilReplaced;lm.cullingMode=ParticleSystemCullingMode.Pause;
        var destroy=Create("DestroyChild",root.transform);var dm=destroy.main;dm.stopAction=ParticleSystemStopAction.Destroy;
        var inactive=Create("InactiveChild",root.transform);var im=inactive.main;im.loop=true;im.stopAction=ParticleSystemStopAction.Destroy;inactive.gameObject.SetActive(false);
        var noBurst=Create("NoBurstChild",root.transform);
        sub=root.subEmitters;sub.enabled=true;sub.AddSubEmitter(noBurst,ParticleSystemSubEmitterType.Death,ParticleSystemSubEmitterProperties.InheritNothing,1);
        Save(root,Samples+"/MixedLifecycle.prefab");
        Debug.Log("HPR_PARTICLE_BUILD_PASS");
    }
    public static GameObject Sample(string name)=>AssetDatabase.LoadMainAssetAtPath(Samples+"/"+name+".prefab") as GameObject;
    static EmitterRow Row(LifecycleReport r,string n)=>r.emitters.Single(x=>x.path.Split('/').Last().StartsWith(n+"[",StringComparison.Ordinal));
    public static void Verify(LifecycleReport r,bool mixed,bool all)
    {
        Check(!r.incomplete,r.reason);
        Check(r.emitterCount==(mixed?5:2)&&r.activeEmitters==(mixed?4:2)&&r.edgeCount==1&&r.rootFindings.Count==0,"Exact saved emitter/edge counts.");
        Check(r.emitters.Select(x=>x.localId).Distinct().Count()==r.emitterCount,"Distinct source IDs.");
        var e=r.edges.Single();Check(e.eventType=="Death"&&e.moduleEnabled&&e.probability==1&&e.scope=="Inside selected prefab"&&
            e.sourceId==r.emitters.Single(x=>x.root).localId,"Native edge identity.");
        if(!mixed)
        {
            Check(r.flaggedEmitters==0&&r.flaggedEdges==0&&Row(r,"FiniteReference").stopAction=="Callback"&&
                  e.targetId==Row(r,"DeathBurst").localId&&Row(r,"DeathBurst").burstCount==1,"Finite reference configured as intended.");
        }
        else
        {
            var root=Row(r,"MixedLifecycle");var loop=Row(r,"LoopChild");var destroy=Row(r,"DestroyChild");
            var inactive=Row(r,"InactiveChild");var target=Row(r,"NoBurstChild");
            Check(root.stopAction=="None"&&loop.loop&&loop.ringBufferMode=="PauseUntilReplaced"&&loop.cullingMode=="Pause"&&destroy.stopAction=="Destroy","Exact native lifecycle settings.");
            Check(!inactive.enabledHierarchy&&inactive.loop&&inactive.stopAction=="Destroy"&&inactive.findings.Count==0,"Inactive observations not treated as active.");
            Check(target.burstCount==0&&e.targetId==target.localId&&e.findings.SequenceEqual(new[]{"NON_BIRTH_EVENT_BURST_REVIEW"}),"Exact sub-emitter witness.");
            Check(r.flaggedEmitters==(all?3:0)&&r.flaggedEdges==1,"Expected selected-policy counts.");
            Check(root.findings.SequenceEqual(all?new[]{"ROOT_CALLBACK_NOT_CONFIGURED"}:Array.Empty<string>()),"Root policy.");
            Check(loop.findings.SequenceEqual(all?new[]{"LOOP_REQUIRES_EXPLICIT_STOP","RETAINED_PARTICLES_REVIEW","OFFSCREEN_PAUSE_REVIEW"}:Array.Empty<string>()),"Loop policy.");
            Check(destroy.findings.SequenceEqual(all?new[]{"DESTROY_CONFLICTS_WITH_REUSE"}:Array.Empty<string>()),"Reuse policy.");
        }
        var prefab=Sample(mixed?"MixedLifecycle":"FiniteReference");
        foreach(var ps in prefab.GetComponentsInChildren<ParticleSystem>(true))
        {
            Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ps,out string g,out long id)&&g==r.prefabGuid,"Native source identity.");
            var x=r.emitters.Single(y=>y.localId==id.ToString(System.Globalization.CultureInfo.InvariantCulture));var m=ps.main;
            Check(x.stopAction==m.stopAction.ToString()&&x.loop==m.loop&&x.ringBufferMode==m.ringBufferMode.ToString()&&
                 x.cullingMode==m.cullingMode.ToString()&&x.duration==m.duration&&x.simulationSpeed==m.simulationSpeed&&
                 x.burstCount==ps.emission.burstCount&&x.emissionEnabled==ps.emission.enabled,"Native settings correspondence.");
        }
    }
    public static void Run()
    {
        Scope();var mixed=Sample("MixedLifecycle");var finite=Sample("FiniteReference");
        Check(mixed!=null&&finite!=null,"Both saved samples imported.");
        var a=LifecycleReview.Review(mixed,true,true,true);Verify(a,true,true);Write("mixed-report.json",a);
        var b=LifecycleReview.Review(finite,true,true,true);Verify(b,false,true);Write("finite-report.json",b);
        var off=LifecycleReview.Review(mixed,false,false,false);Verify(off,true,false);Write("policy-off-report.json",off);
        Check(LifecycleReview.Review(null,true,true,true).incomplete,"Null scope refused.");
        Check(LifecycleReview.Review(mixed.transform.GetChild(0).gameObject,true,true,true).incomplete,"Child scope refused.");
        Check(LifecycleReview.Review(mixed,true,true,true,()=>true).incomplete,"Cancellation incomplete.");
        var test=new GameObject("LiveScope");
        try{Check(LifecycleReview.Review(test,true,true,true).incomplete,"Live scene object refused.");}
        finally{Object.DestroyImmediate(test);}
        var export=Path.Combine(Output,"mixed-export.json");LifecycleReview.ExportNew(a,mixed,true,true,true,export);
        bool refused=false;try{LifecycleReview.ExportNew(a,mixed,true,true,true,export);}catch(IOException){refused=true;}Check(refused,"Overwrite refused.");
        refused=false;try{LifecycleReview.ExportNew(a,mixed,true,true,true,Path.Combine(Directory.GetParent(Application.dataPath).FullName,"forbidden.json"));}catch(IOException){refused=true;}Check(refused,"In-project destination refused.");
        refused=false;try{LifecycleReview.ExportNew(a,mixed,false,false,false,Path.Combine(Output,"stale.json"));}catch(InvalidOperationException){refused=true;}
        Check(refused&&!File.Exists(Path.Combine(Output,"stale.json")),"Changed policy refused.");
        Marker("result.txt","HPR_PARTICLE_NATIVE_PASS "+Application.unityVersion);
        Debug.Log("HPR_PARTICLE_NATIVE_PASS "+Application.unityVersion);
    }
    public static void Export()
    {
        Scope();var p=Environment.GetEnvironmentVariable("HPR_PARTICLE_EXPORT");
        Check(Path.IsPathRooted(p)&&!File.Exists(p),"New private archive only.");
#pragma warning disable 0618
        AssetDatabase.ExportPackage(Root,p,ExportPackageOptions.Recurse);
#pragma warning restore 0618
        Check(File.Exists(p),"Native export missing.");Debug.Log("HPR_PARTICLE_EXPORT_PASS");
    }
}
#endif
