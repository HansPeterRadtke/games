#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using HPR.ParticleLifecycleContract;

public static class ParticleLifecycleGuiQa
{
    static string output;
    static ParticleLifecycleWindow window;
    static int stage;static double next,deadline;
    static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool v,string m){if(!v)throw new Exception(m);}
    static void Write(string file,string body)
    {using(var f=new FileStream(Path.Combine(output,file),FileMode.CreateNew,FileAccess.Write))using(var w=new StreamWriter(f))w.WriteLine(body);}
    static bool Exists(string n)=>File.Exists(Path.Combine(output,n));
    static void Set(string n,object v)=>typeof(ParticleLifecycleWindow).GetField(n,Flags).SetValue(window,v);
    static T Get<T>(string n)=>(T)typeof(ParticleLifecycleWindow).GetField(n,Flags).GetValue(window);
    static void Delay(int s){stage=s;next=EditorApplication.timeSinceStartup+1.5;window.Repaint();}
    static void Verify(LifecycleReport r)
    {Check(r!=null&&r.naturalFinish&&r.preserveObjects&&r.rootCallback,"Three explicitly selected policies.");ParticleLifecycleNativeQa.Verify(r,true,true);}
    public static void Open()
    {
        output=Environment.GetEnvironmentVariable("HPR_PARTICLE_GUI_OUT")??"";
        Check(!Application.isBatchMode&&Directory.Exists(output)&&Directory.GetParent(Application.dataPath).FullName==Environment.GetEnvironmentVariable("HPR_PARTICLE_GUI_PROJECT"),"Exact private graphical buyer only.");
        ParticleLifecycleWindow.Open();window=EditorWindow.GetWindow<ParticleLifecycleWindow>();
        window.position=new Rect(60,55,1560,850);window.Focus();
        Set("prefab",ParticleLifecycleNativeQa.Sample("MixedLifecycle"));
        Set("rootCallback",true);Set("naturalFinish",true);Set("preserveObjects",true);
        Set("onlyFlagged",true);Set("search","");Set("view",0);Set("report",null);
        deadline=EditorApplication.timeSinceStartup+360;Delay(0);EditorApplication.update+=Tick;
    }
    static void Tick()
    {
        try{
            Check(window!=null&&EditorApplication.timeSinceStartup<deadline,"Native GUI timeout.");
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
            var r=Get<LifecycleReport>("report");
            if(stage==0){Write("ready.txt","Actual sample selected; all three policies on.");stage=1;return;}
            if(stage==1&&r!=null){Verify(r);Delay(2);return;}
            if(stage==2){Write("report.json",JsonUtility.ToJson(r,true));stage=3;return;}
            if(stage==3&&Get<string>("search")=="LoopChild"){Verify(r);Delay(4);return;}
            if(stage==4){Write("filter-ready.txt","Actual filter typed; LoopChild row.");stage=5;return;}
            if(stage==5&&Get<string>("search")==""){Verify(r);Delay(6);return;}
            if(stage==6){Write("clear-ready.txt","Actual filter cleared.");stage=7;return;}
            if(stage==7&&Get<int>("view")==1){Verify(r);Delay(8);return;}
            if(stage==8){Write("edges-ready.txt","Actual sub-emitter references tab; one flagged death edge.");stage=9;return;}
            if(stage==9&&!Get<bool>("naturalFinish")&&r==null){Delay(10);return;}
            if(stage==10){Write("policy-off-ready.txt","Actual policy change invalidates prior report.");stage=11;return;}
            if(stage==11&&r!=null){
                Check(!r.incomplete&&!r.naturalFinish&&r.preserveObjects&&r.rootCallback&&r.flaggedEmitters==2&&r.flaggedEdges==1,"Actual policy-adjusted review.");
                Delay(12);return;}
            if(stage==12){Write("policy-adjusted-report.json",JsonUtility.ToJson(r,true));stage=13;return;}
            if(stage==13&&Exists("finish")){Write("result.txt","HPR_PARTICLE_GUI_PASS");EditorApplication.update-=Tick;EditorApplication.Exit(0);}
        }catch(Exception e){Debug.LogError("HPR_PARTICLE_GUI_FAIL "+e);EditorApplication.update-=Tick;EditorApplication.Exit(7);}
    }
}
#endif
